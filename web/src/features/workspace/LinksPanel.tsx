import { useMemo, useState } from 'react'
import { useMutation } from '@tanstack/react-query'
import { useTranslation } from 'react-i18next'
import {
  createLink,
  deleteLink,
  type LinkDto,
  type TaskDto,
} from '../../lib/estaleiro-api'
import { formatLink, type LinkType } from '../../lib/format'

interface LinkForm {
  predecessorId: string
  successorId: string
  type: LinkType
  lagDays: string
}

const defaultForm: LinkForm = {
  predecessorId: '',
  successorId: '',
  type: 'FS',
  lagDays: '0',
}

function shortTaskName(task: TaskDto | undefined): string {
  if (!task) return '—'
  return `${task.id} · ${task.name}`
}

function parseLag(value: string): number {
  return Number(value.replace(',', '.')) || 0
}

export function LinksPanel({
  revisionId,
  tasks,
  links,
  onChanged,
  onFocusTask,
}: {
  revisionId: string
  tasks: TaskDto[]
  links: LinkDto[]
  onChanged: () => void
  onFocusTask: (taskId: number) => void
}) {
  const { t } = useTranslation()
  const [form, setForm] = useState<LinkForm>(defaultForm)
  const [filter, setFilter] = useState('')

  const byId = useMemo(() => new Map(tasks.map((task) => [task.id, task])), [tasks])
  const sortedLinks = useMemo(
    () =>
      [...links].sort(
        (left, right) =>
          left.successorId - right.successorId || left.predecessorId - right.predecessorId,
      ),
    [links],
  )

  const visibleLinks = useMemo(() => {
    const query = filter.trim().toLocaleLowerCase()
    if (!query) return sortedLinks
    return sortedLinks.filter((link) => {
      const pred = byId.get(link.predecessorId)?.name.toLocaleLowerCase() ?? ''
      const succ = byId.get(link.successorId)?.name.toLocaleLowerCase() ?? ''
      return (
        pred.includes(query) ||
        succ.includes(query) ||
        String(link.predecessorId).includes(query) ||
        String(link.successorId).includes(query)
      )
    })
  }, [byId, filter, sortedLinks])

  const add = useMutation({
    mutationFn: () =>
      createLink(revisionId, {
        predecessorId: Number(form.predecessorId),
        successorId: Number(form.successorId),
        type: form.type,
        lagDays: parseLag(form.lagDays),
      }),
    onSuccess: () => {
      setForm(defaultForm)
      onChanged()
    },
  })

  const remove = useMutation({
    mutationFn: (link: LinkDto) =>
      deleteLink(revisionId, {
        predecessorId: link.predecessorId,
        successorId: link.successorId,
        type: link.type,
      }),
    onSuccess: onChanged,
  })

  function set<K extends keyof LinkForm>(key: K, value: LinkForm[K]) {
    setForm((previous) => ({ ...previous, [key]: value }))
  }

  const predecessor = byId.get(Number(form.predecessorId))
  const successor = byId.get(Number(form.successorId))
  const valid =
    predecessor !== undefined &&
    successor !== undefined &&
    predecessor.id !== successor.id &&
    Number.isFinite(Number(form.lagDays.replace(',', '.')))
  const busy = add.isPending || remove.isPending

  return (
    <div className="panel-body links-panel">
      <div className="link-form">
        <label className="field">
          {t('workspace.links.predecessor')}
          <input
            type="number"
            min={1}
            value={form.predecessorId}
            onChange={(event) => set('predecessorId', event.target.value)}
          />
        </label>
        <label className="field">
          {t('workspace.links.successor')}
          <input
            type="number"
            min={1}
            value={form.successorId}
            onChange={(event) => set('successorId', event.target.value)}
          />
        </label>
        <label className="field">
          {t('workspace.links.type')}
          <select
            value={form.type}
            onChange={(event) => set('type', event.target.value as LinkType)}
          >
            <option value="FS">{t('workspace.links.types.FS')}</option>
            <option value="SS">{t('workspace.links.types.SS')}</option>
            <option value="FF">{t('workspace.links.types.FF')}</option>
            <option value="SF">{t('workspace.links.types.SF')}</option>
          </select>
        </label>
        <label className="field">
          {t('workspace.links.lagDays')}
          <input
            inputMode="decimal"
            value={form.lagDays}
            onChange={(event) => set('lagDays', event.target.value)}
          />
        </label>
      </div>

      <div className="link-preview">
        <button
          type="button"
          className="secondary tiny"
          disabled={!predecessor}
          onClick={() => predecessor && onFocusTask(predecessor.id)}
        >
          {shortTaskName(predecessor)}
        </button>
        <span>{formatLink(Number(form.predecessorId) || 0, form.type, parseLag(form.lagDays))}</span>
        <button
          type="button"
          className="secondary tiny"
          disabled={!successor}
          onClick={() => successor && onFocusTask(successor.id)}
        >
          {shortTaskName(successor)}
        </button>
      </div>

      <button type="button" disabled={!valid || busy} onClick={() => add.mutate()}>
        {t('workspace.links.add')}
      </button>

      {(add.isError || remove.isError) && (
        <p className="feedback error">
          {t('workspace.actions.error', {
            message: (add.error ?? remove.error)?.message,
          })}
        </p>
      )}

      <label className="field">
        {t('workspace.links.filter')}
        <input value={filter} onChange={(event) => setFilter(event.target.value)} />
      </label>

      <div className="links-list" role="list">
        {visibleLinks.length === 0 ? (
          <p className="muted">{t('workspace.links.empty')}</p>
        ) : (
          visibleLinks.slice(0, 80).map((link) => (
            <div
              key={`${link.predecessorId}:${link.successorId}:${link.type}:${link.lagDays}`}
              className="link-row"
              role="listitem"
            >
              <button
                type="button"
                className="link-task"
                onClick={() => onFocusTask(link.predecessorId)}
                title={shortTaskName(byId.get(link.predecessorId))}
              >
                {link.predecessorId}
              </button>
              <span className="link-code">
                {formatLink(link.predecessorId, link.type, link.lagDays)}
              </span>
              <button
                type="button"
                className="link-task successor"
                onClick={() => onFocusTask(link.successorId)}
                title={shortTaskName(byId.get(link.successorId))}
              >
                {link.successorId}
              </button>
              <button
                type="button"
                className="secondary tiny"
                disabled={remove.isPending}
                onClick={() => remove.mutate(link)}
              >
                {t('workspace.links.delete')}
              </button>
            </div>
          ))
        )}
      </div>
      {visibleLinks.length > 80 && (
        <p className="muted">
          {t('workspace.links.limited', { visible: 80, total: visibleLinks.length })}
        </p>
      )}
    </div>
  )
}
