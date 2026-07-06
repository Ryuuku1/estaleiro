import { useState } from 'react'
import { useMutation } from '@tanstack/react-query'
import { useTranslation } from 'react-i18next'
import { deleteChapterWindow, putChapterWindow, type TaskDto } from '../../lib/estaleiro-api'

function WindowRow({
  revisionId,
  chapter,
  onChanged,
}: {
  revisionId: string
  chapter: TaskDto
  onChanged: () => void
}) {
  const { t } = useTranslation()
  const [startDay, setStartDay] = useState(
    chapter.windowStartDay !== null && chapter.windowStartDay !== undefined
      ? String(chapter.windowStartDay)
      : '',
  )
  const [durationDays, setDurationDays] = useState(
    chapter.windowDurationDays !== null && chapter.windowDurationDays !== undefined
      ? String(chapter.windowDurationDays)
      : '',
  )

  const save = useMutation({
    mutationFn: () =>
      putChapterWindow(revisionId, chapter.id, {
        startDay: Number(startDay),
        durationDays: Number(durationDays),
      }),
    onSuccess: onChanged,
  })

  const clear = useMutation({
    mutationFn: () => deleteChapterWindow(revisionId, chapter.id),
    onSuccess: onChanged,
  })

  const hasWindow =
    chapter.windowStartDay !== null &&
    chapter.windowStartDay !== undefined &&
    chapter.windowDurationDays !== null &&
    chapter.windowDurationDays !== undefined
  const valid = startDay.trim() !== '' && durationDays.trim() !== '' && Number(durationDays) > 0
  const busy = save.isPending || clear.isPending

  return (
    <tr className={save.isError || clear.isError ? 'row-error' : undefined}>
      <td
        className="chapter-name"
        style={{ paddingLeft: 6 + Math.max(chapter.outlineLevel - 1, 0) * 12 }}
        title={chapter.name}
      >
        {chapter.name}
      </td>
      <td>
        <input
          type="number"
          min={0}
          value={startDay}
          aria-label={t('workspace.windows.startDay')}
          onChange={(event) => setStartDay(event.target.value)}
        />
      </td>
      <td>
        <input
          type="number"
          min={1}
          value={durationDays}
          aria-label={t('workspace.windows.durationDays')}
          onChange={(event) => setDurationDays(event.target.value)}
        />
      </td>
      <td className="row-actions">
        <button type="button" disabled={!valid || busy} onClick={() => save.mutate()}>
          {t('workspace.windows.save')}
        </button>
        {hasWindow && (
          <button
            type="button"
            className="secondary"
            disabled={busy}
            onClick={() => clear.mutate()}
          >
            {t('workspace.windows.clear')}
          </button>
        )}
      </td>
    </tr>
  )
}

/**
 * Chapter windows table (§10.1 inputs): windowStartDay/windowDurationDays per
 * summary task, inline-editable → PUT/DELETE window, then the caller
 * refreshes the plan.
 */
export function WindowsPanel({
  revisionId,
  chapters,
  onChanged,
}: {
  revisionId: string
  chapters: TaskDto[]
  onChanged: () => void
}) {
  const { t } = useTranslation()

  if (chapters.length === 0) {
    return (
      <div className="panel-body">
        <p className="muted">{t('workspace.windows.empty')}</p>
      </div>
    )
  }

  return (
    <div className="panel-body">
      <table className="panel-table windows-table">
        <thead>
          <tr>
            <th>{t('workspace.windows.chapter')}</th>
            <th>{t('workspace.windows.startDay')}</th>
            <th>{t('workspace.windows.durationDays')}</th>
            <th />
          </tr>
        </thead>
        <tbody>
          {chapters.map((chapter) => (
            <WindowRow
              key={`${chapter.id}:${chapter.windowStartDay ?? ''}:${chapter.windowDurationDays ?? ''}`}
              revisionId={revisionId}
              chapter={chapter}
              onChanged={onChanged}
            />
          ))}
        </tbody>
      </table>
    </div>
  )
}
