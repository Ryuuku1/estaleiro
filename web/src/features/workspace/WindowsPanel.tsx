import {
  useEffect,
  useRef,
  useState,
  type PointerEvent as ReactPointerEvent,
} from 'react'
import { useMutation } from '@tanstack/react-query'
import { useTranslation } from 'react-i18next'
import { deleteChapterWindow, putChapterWindow, type TaskDto } from '../../lib/estaleiro-api'
import { formatDurationDays } from '../../lib/format'

const WINDOW_DAY_WIDTH = 7
const WINDOW_ROW_HEIGHT = 34

interface DraftWindow {
  startDay: number
  durationDays: number
}

type DragKind = 'move' | 'start' | 'end'

function chapterWindow(chapter: TaskDto): DraftWindow {
  return {
    startDay: chapter.windowStartDay ?? chapter.startDay ?? 0,
    durationDays: Math.max(1, Math.ceil(chapter.windowDurationDays ?? chapter.durationDays)),
  }
}

function inputWindow(startDay: string, durationDays: string): DraftWindow | null {
  const start = Number(startDay)
  const duration = Number(durationDays)
  if (!Number.isFinite(start) || !Number.isFinite(duration) || start < 0 || duration <= 0) {
    return null
  }
  return { startDay: Math.round(start), durationDays: Math.round(duration) }
}

function WindowRow({
  revisionId,
  chapter,
  timelineDays,
  onChanged,
}: {
  revisionId: string
  chapter: TaskDto
  timelineDays: number
  onChanged: () => void
}) {
  const { t } = useTranslation()
  const initialWindow = chapterWindow(chapter)
  const [draft, setDraft] = useState<DraftWindow>(initialWindow)
  const draftRef = useRef(draft)
  const [startDay, setStartDay] = useState(String(initialWindow.startDay))
  const [durationDays, setDurationDays] = useState(String(initialWindow.durationDays))
  const drag = useRef<{
    kind: DragKind
    pointerId: number
    originX: number
    startDay: number
    durationDays: number
  } | null>(null)

  useEffect(() => {
    const next = chapterWindow(chapter)
    draftRef.current = next
    setDraft(next)
    setStartDay(String(next.startDay))
    setDurationDays(String(next.durationDays))
  }, [chapter])

  const save = useMutation({
    mutationFn: (window: DraftWindow) =>
      putChapterWindow(revisionId, chapter.id, {
        startDay: window.startDay,
        durationDays: window.durationDays,
      }),
    onSuccess: onChanged,
  })

  const clear = useMutation({
    mutationFn: () => deleteChapterWindow(revisionId, chapter.id),
    onSuccess: onChanged,
  })

  function setDraftWindow(next: DraftWindow) {
    draftRef.current = next
    setDraft(next)
    setStartDay(String(next.startDay))
    setDurationDays(String(next.durationDays))
  }

  function onWindowPointerDown(
    event: ReactPointerEvent<HTMLElement>,
    kind: DragKind,
  ) {
    event.preventDefault()
    event.stopPropagation()
    event.currentTarget.setPointerCapture(event.pointerId)
    drag.current = {
      kind,
      pointerId: event.pointerId,
      originX: event.clientX,
      startDay: draftRef.current.startDay,
      durationDays: draftRef.current.durationDays,
    }
  }

  function onWindowPointerMove(event: ReactPointerEvent<HTMLButtonElement>) {
    if (!drag.current || drag.current.pointerId !== event.pointerId) return
    const deltaDays = Math.round((event.clientX - drag.current.originX) / WINDOW_DAY_WIDTH)
    const source = drag.current
    const endDay = source.startDay + source.durationDays
    let next: DraftWindow

    if (source.kind === 'move') {
      next = {
        startDay: Math.max(0, source.startDay + deltaDays),
        durationDays: source.durationDays,
      }
    } else if (source.kind === 'start') {
      const start = Math.max(0, Math.min(endDay - 1, source.startDay + deltaDays))
      next = { startDay: start, durationDays: endDay - start }
    } else {
      next = {
        startDay: source.startDay,
        durationDays: Math.max(1, source.durationDays + deltaDays),
      }
    }

    setDraftWindow(next)
  }

  function onWindowPointerUp(event: ReactPointerEvent<HTMLButtonElement>) {
    if (!drag.current || drag.current.pointerId !== event.pointerId) return
    drag.current = null
    save.mutate(draftRef.current)
  }

  const manualWindow = inputWindow(startDay, durationDays)
  const hasWindow = chapter.windowStartDay != null && chapter.windowDurationDays != null
  const busy = save.isPending || clear.isPending
  const left = draft.startDay * WINDOW_DAY_WIDTH
  const width = Math.max(draft.durationDays * WINDOW_DAY_WIDTH, 14)

  return (
    <tr className={save.isError || clear.isError ? 'row-error' : undefined}>
      <td
        className="chapter-name"
        style={{ paddingLeft: 6 + Math.max(chapter.outlineLevel - 1, 0) * 12 }}
        title={chapter.name}
      >
        {chapter.name}
      </td>
      <td className="window-cell">
        <div
          className="window-track"
          style={{
            width: timelineDays * WINDOW_DAY_WIDTH,
            height: WINDOW_ROW_HEIGHT,
          }}
        >
          <button
            type="button"
            className={hasWindow ? 'window-bar' : 'window-bar inferred'}
            style={{ left, width }}
            title={`${chapter.name}: D${draft.startDay} · ${formatDurationDays(draft.durationDays)}`}
            onPointerDown={(event) => onWindowPointerDown(event, 'move')}
            onPointerMove={onWindowPointerMove}
            onPointerUp={onWindowPointerUp}
            onPointerCancel={onWindowPointerUp}
          >
            <span
              className="window-resize start"
              onPointerDown={(event) => onWindowPointerDown(event, 'start')}
            />
            <span className="window-label">
              D{draft.startDay} · {draft.durationDays}d
            </span>
            <span
              className="window-resize end"
              onPointerDown={(event) => onWindowPointerDown(event, 'end')}
            />
          </button>
        </div>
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
        <button
          type="button"
          disabled={!manualWindow || busy}
          onClick={() => manualWindow && save.mutate(manualWindow)}
        >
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

export function WindowsPanel({
  revisionId,
  chapters,
  totalDays,
  onChanged,
}: {
  revisionId: string
  chapters: TaskDto[]
  totalDays: number
  onChanged: () => void
}) {
  const { t } = useTranslation()
  const timelineDays = Math.max(
    totalDays,
    ...chapters.map((chapter) => {
      const window = chapterWindow(chapter)
      return window.startDay + window.durationDays
    }),
    30,
  )
  const ticks = Array.from({ length: Math.ceil(timelineDays / 14) + 1 }, (_, index) => index * 14)

  if (chapters.length === 0) {
    return (
      <div className="panel-body">
        <p className="muted">{t('workspace.windows.empty')}</p>
      </div>
    )
  }

  return (
    <div className="panel-body windows-panel">
      <div className="window-axis" style={{ width: timelineDays * WINDOW_DAY_WIDTH }}>
        {ticks.map((day) => (
          <span key={day} style={{ left: day * WINDOW_DAY_WIDTH }}>
            D{day}
          </span>
        ))}
      </div>
      <div className="windows-scroll">
        <table className="panel-table windows-table">
          <thead>
            <tr>
              <th>{t('workspace.windows.chapter')}</th>
              <th>{t('workspace.windows.timeline')}</th>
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
                timelineDays={timelineDays}
                onChanged={onChanged}
              />
            ))}
          </tbody>
        </table>
      </div>
    </div>
  )
}
