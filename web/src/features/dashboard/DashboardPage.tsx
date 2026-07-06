import { useMemo, useState } from 'react'
import { useQuery } from '@tanstack/react-query'
import { useTranslation } from 'react-i18next'
import { Link } from '@tanstack/react-router'
import { PageHero } from '../../components/PageHero'
import { apiBaseUrl, getHealth } from '../../lib/api'
import { formatCurrency, formatDate, parseIsoDate } from '../../lib/format'
import { listTenders, type TenderDto, type TenderStatus } from '../../lib/estaleiro-api'
import { TenderCreateDialog } from '../tenders/TenderCreateDialog'
import { useAuth } from '../auth/auth-context'
import './dashboard.css'

const statuses: readonly TenderStatus[] = ['proposta', 'adjudicada', 'em_execucao', 'concluida']
const dayMs = 24 * 60 * 60 * 1000

function localDay(date: Date): Date {
  return new Date(date.getFullYear(), date.getMonth(), date.getDate())
}

function dateOrNull(value?: string | null): Date | null {
  return value ? parseIsoDate(value.slice(0, 10)) : null
}

function daysUntil(date: Date, today: Date): number {
  return Math.ceil((localDay(date).getTime() - localDay(today).getTime()) / dayMs)
}

function deadlineTone(days: number): 'late' | 'soon' | 'calm' {
  if (days < 0) return 'late'
  if (days <= 14) return 'soon'
  return 'calm'
}

function nextDate(tender: TenderDto): Date | null {
  return dateOrNull(tender.proposalDeadline) ?? dateOrNull(tender.executionStart)
}

function TenderLine({ tender, today }: { tender: TenderDto; today: Date }) {
  const { t } = useTranslation()
  const date = nextDate(tender)
  const days = date ? daysUntil(date, today) : null

  return (
    <Link className="dashboard-tender-line" to="/tenders/$tenderId" params={{ tenderId: tender.id }}>
      <span className="tender-line-main">
        <strong>{tender.reference}</strong>
        <span>{tender.title}</span>
      </span>
      <span className={`status-badge ${tender.status}`}>{t(`tenders.status.${tender.status}`)}</span>
      {date && days !== null ? (
        <span className={`deadline-pill ${deadlineTone(days)}`}>
          {formatDate(date)}
        </span>
      ) : (
        <span className="muted">—</span>
      )}
    </Link>
  )
}

export function DashboardPage() {
  const { t } = useTranslation()
  const { user } = useAuth()
  const [createOpen, setCreateOpen] = useState(false)
  const [today] = useState(() => new Date())

  const health = useQuery({
    queryKey: ['health'],
    queryFn: getHealth,
    refetchInterval: 30_000,
    retry: 1,
  })

  const tenders = useQuery({ queryKey: ['tenders'], queryFn: listTenders })

  const model = useMemo(() => {
    const items = tenders.data ?? []
    const counts = new Map<TenderStatus, number>(statuses.map((status) => [status, 0]))
    let dueSoon = 0
    let portfolioValue = 0

    for (const tender of items) {
      counts.set(tender.status, (counts.get(tender.status) ?? 0) + 1)
      if (tender.contractPrice) portfolioValue += tender.contractPrice
      const deadline = dateOrNull(tender.proposalDeadline)
      if (deadline) {
        const days = daysUntil(deadline, today)
        if (days >= 0 && days <= 14) dueSoon += 1
      }
    }

    const active = items.filter((tender) => tender.status !== 'concluida').length
    const recent = [...items]
      .sort((left, right) => right.createdAt.localeCompare(left.createdAt))
      .slice(0, 5)
    const deadlineQueue = [...items]
      .filter((tender) => nextDate(tender) !== null && tender.status !== 'concluida')
      .sort((left, right) => nextDate(left)!.getTime() - nextDate(right)!.getTime())
      .slice(0, 5)

    return { active, counts, deadlineQueue, dueSoon, portfolioValue, recent, total: items.length }
  }, [tenders.data, today])

  return (
    <div className="dashboard">
      <PageHero
        kicker={t('dashboard.kicker')}
        title={t('dashboard.title')}
        description={t('dashboard.description')}
        meta={user ? t('dashboard.signedInAs', { email: user.email }) : undefined}
        stats={[
          { label: t('dashboard.total'), value: model.total },
          { label: t('dashboard.active'), value: model.active },
          { label: t('dashboard.dueSoon'), value: model.dueSoon, tone: model.dueSoon > 0 ? 'fair' : 'good' },
          {
            label: t('dashboard.portfolioValue'),
            value: model.portfolioValue > 0 ? formatCurrency(model.portfolioValue) : '—',
          },
        ]}
        actions={
          <>
          <button type="button" onClick={() => setCreateOpen(true)}>
            {t('tenders.new')}
          </button>
          <Link className="button-link secondary-link" to="/plan">
            {t('dashboard.openPlan')}
          </Link>
          </>
        }
      />

      <div className="dashboard-grid">
        <section className="dashboard-panel">
          <div className="panel-heading">
            <h2>{t('dashboard.tendersByStatus')}</h2>
            <Link to="/tenders">{t('dashboard.openTenders')}</Link>
          </div>
          {tenders.isPending && <p className="muted">{t('dashboard.checking')}</p>}
          {tenders.isError && <p className="health error">{t('dashboard.tendersError')}</p>}
          {tenders.isSuccess && (
            <div className="dashboard-status-grid">
              {statuses.map((status) => (
                <Link
                  key={status}
                  className="dashboard-status"
                  to="/tenders"
                >
                  <strong>{model.counts.get(status) ?? 0}</strong>
                  <span className={`status-badge ${status}`}>
                    {t(`tenders.status.${status}`)}
                  </span>
                </Link>
              ))}
            </div>
          )}
        </section>

        <section className="dashboard-panel">
          <div className="panel-heading">
            <h2>{t('dashboard.deadlineQueue')}</h2>
          </div>
          {model.deadlineQueue.length === 0 ? (
            <p className="muted">{t('dashboard.noDeadlines')}</p>
          ) : (
            <div className="dashboard-list">
              {model.deadlineQueue.map((tender) => (
                <TenderLine key={tender.id} tender={tender} today={today} />
              ))}
            </div>
          )}
        </section>

        <section className="dashboard-panel wide">
          <div className="panel-heading">
            <h2>{t('dashboard.recentWork')}</h2>
            <button type="button" className="secondary tiny" onClick={() => setCreateOpen(true)}>
              {t('tenders.new')}
            </button>
          </div>
          {model.recent.length === 0 ? (
            <div className="dashboard-empty">
              <img src="/theme/workplan-studio.png" alt="" />
              <div>
                <strong>{t('tenders.empty')}</strong>
                <button type="button" onClick={() => setCreateOpen(true)}>
                  {t('tenders.new')}
                </button>
              </div>
            </div>
          ) : (
            <div className="dashboard-list">
              {model.recent.map((tender) => (
                <TenderLine key={tender.id} tender={tender} today={today} />
              ))}
            </div>
          )}
        </section>

        <section className="dashboard-panel service-panel">
          <div className="panel-heading">
            <h2>{t('dashboard.apiHealth')}</h2>
          </div>
          <p>
            {health.isPending && (
              <span className="health checking">{t('dashboard.checking')}</span>
            )}
            {health.isError && <span className="health error">{t('dashboard.unreachable')}</span>}
            {health.isSuccess && (
              <span className="health ok">
                {t('dashboard.healthy', { status: health.data.status })}
              </span>
            )}
          </p>
          <p className="muted">
            {t('dashboard.apiUrl')}: <code>{apiBaseUrl}</code>
          </p>
        </section>
      </div>

      {createOpen && <TenderCreateDialog onClose={() => setCreateOpen(false)} />}
    </div>
  )
}
