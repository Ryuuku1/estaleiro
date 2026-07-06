import { useEffect, useMemo, useState, type KeyboardEvent } from 'react'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { Link } from '@tanstack/react-router'
import { useTranslation } from 'react-i18next'
import { PageHero } from '../../components/PageHero'
import { parseIsoDate } from '../../lib/format'
import {
  listTenders,
  updateTender,
  type PrazoKind,
  type TenderDto,
  type TenderInput,
  type TenderStatus,
} from '../../lib/estaleiro-api'
import { TenderCreateDialog } from './TenderCreateDialog'
import './tenders.css'

const statuses: readonly TenderStatus[] = ['proposta', 'adjudicada', 'em_execucao', 'concluida']
type StatusFilter = TenderStatus | 'all'
type SortKey = 'recent' | 'reference' | 'deadline' | 'prazo'

function tenderInput(tender: TenderDto, patch: Partial<TenderInput> = {}): TenderInput {
  return {
    reference: tender.reference,
    title: tender.title,
    donoDaObra: tender.donoDaObra ?? null,
    municipality: tender.municipality ?? null,
    prazoDays: tender.prazoDays,
    prazoKind: tender.prazoKind,
    contractPrice: tender.contractPrice ?? null,
    proposalDeadline: tender.proposalDeadline ?? null,
    adjudicacao: tender.adjudicacao ?? null,
    consignacao: tender.consignacao ?? null,
    pssApproval: tender.pssApproval ?? null,
    status: tender.status,
    ...patch,
  }
}

function dateValue(value?: string | null): string {
  return value ? value.slice(0, 10) : ''
}

function dateOrMax(value?: string | null): number {
  return value ? parseIsoDate(value.slice(0, 10)).getTime() : Number.POSITIVE_INFINITY
}

function matchesTender(tender: TenderDto, query: string): boolean {
  const normalized = query.trim().toLocaleLowerCase()
  if (!normalized) return true
  return [
    tender.reference,
    tender.title,
    tender.donoDaObra ?? '',
    tender.municipality ?? '',
    tender.status,
  ].some((value) => value.toLocaleLowerCase().includes(normalized))
}

function EditableText({
  value,
  label,
  onCommit,
  required = false,
}: {
  value: string
  label: string
  onCommit: (value: string) => void
  required?: boolean
}) {
  const [draft, setDraft] = useState(value)

  useEffect(() => setDraft(value), [value])

  function commit() {
    const next = draft.trim()
    if (required && next === '') {
      setDraft(value)
      return
    }
    if (next !== value) onCommit(next)
  }

  function onKeyDown(event: KeyboardEvent<HTMLInputElement>) {
    if (event.key === 'Enter') {
      event.preventDefault()
      event.currentTarget.blur()
    } else if (event.key === 'Escape') {
      event.preventDefault()
      setDraft(value)
      event.currentTarget.blur()
    }
  }

  return (
    <input
      className="inline-edit"
      aria-label={label}
      value={draft}
      onChange={(event) => setDraft(event.target.value)}
      onBlur={commit}
      onKeyDown={onKeyDown}
      required={required}
    />
  )
}

function EditableNumber({
  value,
  label,
  onCommit,
}: {
  value: number
  label: string
  onCommit: (value: number) => void
}) {
  const [draft, setDraft] = useState(String(value))

  useEffect(() => setDraft(String(value)), [value])

  function commit() {
    const next = Number(draft)
    if (!Number.isFinite(next) || next <= 0) {
      setDraft(String(value))
      return
    }
    if (next !== value) onCommit(Math.round(next))
  }

  return (
    <input
      className="inline-edit number"
      type="number"
      min={1}
      aria-label={label}
      value={draft}
      onChange={(event) => setDraft(event.target.value)}
      onBlur={commit}
      onKeyDown={(event) => {
        if (event.key === 'Enter') event.currentTarget.blur()
        if (event.key === 'Escape') {
          setDraft(String(value))
          event.currentTarget.blur()
        }
      }}
    />
  )
}

function EditableDate({
  value,
  label,
  onCommit,
}: {
  value: string
  label: string
  onCommit: (value: string | null) => void
}) {
  return (
    <input
      className="inline-edit date"
      type="date"
      aria-label={label}
      value={value}
      onChange={(event) => onCommit(event.target.value || null)}
    />
  )
}

function TenderRow({
  tender,
  busy,
  onPatch,
}: {
  tender: TenderDto
  busy: boolean
  onPatch: (tender: TenderDto, patch: Partial<TenderInput>) => void
}) {
  const { t } = useTranslation()

  return (
    <tr className={busy ? 'saving' : undefined}>
      <td className="reference-cell">
        <Link to="/tenders/$tenderId" params={{ tenderId: tender.id }}>
          {tender.reference}
        </Link>
        <EditableText
          label={t('tenders.create.reference')}
          value={tender.reference}
          required
          onCommit={(reference) => onPatch(tender, { reference })}
        />
      </td>
      <td className="title-cell">
        <EditableText
          label={t('tenders.create.tenderTitle')}
          value={tender.title}
          required
          onCommit={(title) => onPatch(tender, { title })}
        />
        <span className="muted">{tender.donoDaObra ?? t('tenders.noOwner')}</span>
      </td>
      <td>
        <EditableText
          label={t('tenders.columns.municipality')}
          value={tender.municipality ?? ''}
          onCommit={(municipality) => onPatch(tender, { municipality: municipality || null })}
        />
      </td>
      <td>
        <div className="prazo-edit">
          <EditableNumber
            label={t('tenders.create.prazoDays')}
            value={tender.prazoDays}
            onCommit={(prazoDays) => onPatch(tender, { prazoDays })}
          />
          <select
            aria-label={t('tenders.create.prazoKind')}
            value={tender.prazoKind}
            onChange={(event) =>
              onPatch(tender, { prazoKind: event.target.value as PrazoKind })
            }
          >
            <option value="corridos">{t('tenders.prazoKind.corridos')}</option>
            <option value="uteis">{t('tenders.prazoKind.uteis')}</option>
          </select>
        </div>
      </td>
      <td>
        <EditableDate
          label={t('tenders.columns.proposalDeadline')}
          value={dateValue(tender.proposalDeadline)}
          onCommit={(proposalDeadline) => onPatch(tender, { proposalDeadline })}
        />
      </td>
      <td>
        <select
          className="status-select"
          aria-label={t('tenders.columns.status')}
          value={tender.status}
          onChange={(event) => onPatch(tender, { status: event.target.value as TenderStatus })}
        >
          {statuses.map((status) => (
            <option key={status} value={status}>
              {t(`tenders.status.${status}`)}
            </option>
          ))}
        </select>
      </td>
      <td className="row-open">
        <span className={busy ? 'saving-dot active' : 'saving-dot'} />
        <Link className="button-link secondary-link" to="/tenders/$tenderId" params={{ tenderId: tender.id }}>
          {t('tenders.open')}
        </Link>
      </td>
    </tr>
  )
}

export function TendersPage() {
  const { t } = useTranslation()
  const queryClient = useQueryClient()
  const [createOpen, setCreateOpen] = useState(false)
  const [query, setQuery] = useState('')
  const [statusFilter, setStatusFilter] = useState<StatusFilter>('all')
  const [sort, setSort] = useState<SortKey>('recent')

  const tenders = useQuery({ queryKey: ['tenders'], queryFn: listTenders })

  const saveTender = useMutation({
    mutationFn: ({
      tender,
      patch,
    }: {
      tender: TenderDto
      patch: Partial<TenderInput>
      previous?: TenderDto[]
    }) =>
      updateTender(tender.id, tenderInput(tender, patch)),
    onSuccess: (updated) => {
      queryClient.setQueryData<TenderDto[]>(['tenders'], (previous) =>
        previous?.map((tender) => (tender.id === updated.id ? updated : tender)) ?? [updated],
      )
    },
    onError: (_error, variables) => {
      queryClient.setQueryData(['tenders'], variables.previous)
    },
  })

  function patchTender(tender: TenderDto, patch: Partial<TenderInput>) {
    const previous = queryClient.getQueryData<TenderDto[]>(['tenders'])
    queryClient.setQueryData<TenderDto[]>(['tenders'], (previous) =>
      previous?.map((item) => (item.id === tender.id ? { ...item, ...patch } : item)) ?? previous,
    )
    saveTender.mutate({ tender, patch, previous })
  }

  const filtered = useMemo(() => {
    const rows = (tenders.data ?? []).filter(
      (tender) =>
        (statusFilter === 'all' || tender.status === statusFilter) && matchesTender(tender, query),
    )

    return rows.sort((left, right) => {
      if (sort === 'reference') return left.reference.localeCompare(right.reference)
      if (sort === 'deadline') {
        return dateOrMax(left.proposalDeadline) - dateOrMax(right.proposalDeadline)
      }
      if (sort === 'prazo') return left.prazoDays - right.prazoDays
      return right.createdAt.localeCompare(left.createdAt)
    })
  }, [query, sort, statusFilter, tenders.data])

  const counts = useMemo(() => {
    const result = new Map<StatusFilter, number>([['all', tenders.data?.length ?? 0]])
    for (const status of statuses) result.set(status, 0)
    for (const tender of tenders.data ?? []) {
      result.set(tender.status, (result.get(tender.status) ?? 0) + 1)
    }
    return result
  }, [tenders.data])

  const busyId = saveTender.variables?.tender.id ?? null

  return (
    <div className="tenders-page">
      <PageHero
        kicker={t('tenders.kicker')}
        title={t('tenders.title')}
        description={t('tenders.description')}
        stats={[
          { label: t('tenders.stats.total'), value: counts.get('all') ?? 0 },
          { label: t('tenders.stats.visible'), value: filtered.length },
          { label: t('tenders.status.proposta'), value: counts.get('proposta') ?? 0 },
          { label: t('tenders.status.em_execucao'), value: counts.get('em_execucao') ?? 0 },
        ]}
        actions={
          <>
            <button type="button" onClick={() => setCreateOpen(true)}>
              {t('tenders.new')}
            </button>
            <Link className="button-link secondary-link" to="/">
              {t('nav.dashboard')}
            </Link>
          </>
        }
      />

      <section className="tenders-controls">
        <div className="status-filter" role="tablist" aria-label={t('tenders.filters.status')}>
          {(['all', ...statuses] satisfies StatusFilter[]).map((status) => (
            <button
              key={status}
              type="button"
              className={statusFilter === status ? 'active' : ''}
              onClick={() => setStatusFilter(status)}
            >
              {status === 'all' ? t('tenders.filters.all') : t(`tenders.status.${status}`)}
              <span>{counts.get(status) ?? 0}</span>
            </button>
          ))}
        </div>
        <div className="tenders-searchbar">
          <input
            value={query}
            placeholder={t('tenders.filters.search')}
            aria-label={t('tenders.filters.search')}
            onChange={(event) => setQuery(event.target.value)}
          />
          <select
            value={sort}
            aria-label={t('tenders.filters.sort')}
            onChange={(event) => setSort(event.target.value as SortKey)}
          >
            <option value="recent">{t('tenders.sort.recent')}</option>
            <option value="deadline">{t('tenders.sort.deadline')}</option>
            <option value="reference">{t('tenders.sort.reference')}</option>
            <option value="prazo">{t('tenders.sort.prazo')}</option>
          </select>
        </div>
      </section>

      {saveTender.isError && (
        <p className="feedback error">
          {t('tenders.updateError', { message: saveTender.error.message })}
        </p>
      )}

      {tenders.isPending && <p className="page-status">{t('common.loading')}</p>}
      {tenders.isError && <p className="page-status error">{t('tenders.loadError')}</p>}

      {tenders.isSuccess &&
        (tenders.data.length === 0 ? (
          <div className="tenders-empty">
            <img src="/theme/workplan-studio.png" alt="" />
            <div>
              <strong>{t('tenders.empty')}</strong>
              <button type="button" onClick={() => setCreateOpen(true)}>
                {t('tenders.new')}
              </button>
            </div>
          </div>
        ) : filtered.length === 0 ? (
          <p className="page-status">{t('tenders.noMatches')}</p>
        ) : (
          <div className="tenders-table-wrap">
            <table className="tenders-table">
              <thead>
                <tr>
                  <th>{t('tenders.columns.reference')}</th>
                  <th>{t('tenders.columns.title')}</th>
                  <th>{t('tenders.columns.municipality')}</th>
                  <th>{t('tenders.columns.prazo')}</th>
                  <th>{t('tenders.columns.proposalDeadline')}</th>
                  <th>{t('tenders.columns.status')}</th>
                  <th>{t('tenders.columns.actions')}</th>
                </tr>
              </thead>
              <tbody>
                {filtered.map((tender) => (
                  <TenderRow
                    key={tender.id}
                    tender={tender}
                    busy={busyId === tender.id && saveTender.isPending}
                    onPatch={patchTender}
                  />
                ))}
              </tbody>
            </table>
          </div>
        ))}

      {createOpen && <TenderCreateDialog onClose={() => setCreateOpen(false)} />}
    </div>
  )
}
