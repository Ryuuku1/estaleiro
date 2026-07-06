import {
  useCallback,
  useEffect,
  useImperativeHandle,
  useMemo,
  useRef,
  useState,
  type CSSProperties,
  type PointerEvent as ReactPointerEvent,
  type Ref,
} from 'react'
import { useTranslation } from 'react-i18next'
import { useVirtualizer } from '@tanstack/react-virtual'
import {
  addDays,
  formatCurrency,
  formatDate,
  formatDayMonth,
  formatDurationDays,
  formatNumber,
} from '../../lib/format'
import type { TaskPatch } from '../../lib/estaleiro-api'
import { visibleTasks, type GanttModel, type GanttTask } from './model'
import { moveSelected, moveWithinSiblings, siblingOnPath } from './reorder'
import './gantt.css'

const ROW_HEIGHT = 30
const HEADER_HEIGHT = 50
const ZOOM_DAY_WIDTHS = [14, 18, 24, 32] as const
const TAIL_DAYS = 7
const AUTOSCROLL_EDGE = 44
const AUTOSCROLL_SPEED = 12

type ColumnKey =
  | 'id'
  | 'article'
  | 'name'
  | 'quantity'
  | 'unit'
  | 'unitPrice'
  | 'totalPrice'
  | 'duration'
  | 'start'
  | 'finish'
  | 'predecessors'
type EditableField = 'name' | 'article' | 'quantity' | 'unit' | 'unitPrice' | 'duration'

interface Column {
  key: ColumnKey
  width: number
  editable?: EditableField
}

const columns: readonly Column[] = [
  { key: 'id', width: 46 },
  { key: 'article', width: 86, editable: 'article' },
  { key: 'name', width: 270, editable: 'name' },
  { key: 'quantity', width: 74, editable: 'quantity' },
  { key: 'unit', width: 54, editable: 'unit' },
  { key: 'unitPrice', width: 88, editable: 'unitPrice' },
  { key: 'totalPrice', width: 96 },
  { key: 'duration', width: 66, editable: 'duration' },
  { key: 'start', width: 82 },
  { key: 'finish', width: 82 },
  { key: 'predecessors', width: 132 },
]

const SELECT_WIDTH = 34
const HANDLE_WIDTH = 26
const baseGridWidth = columns.reduce((sum, column) => sum + column.width, 0)

function TimelineBar({
  task,
  dayWidth,
  editable,
  resizeLabel,
  startResizeLabel,
  onAdjustTime,
}: {
  task: GanttTask
  dayWidth: number
  editable: boolean
  resizeLabel: string
  startResizeLabel: string
  onAdjustTime?: (patch: Pick<TaskPatch, 'startDay' | 'durationDays'>) => void
}) {
  const [draftStartDay, setDraftStartDay] = useState<number | null>(null)
  const [draftDuration, setDraftDuration] = useState<number | null>(null)
  const draftStartRef = useRef<number | null>(null)
  const draftDurationRef = useRef<number | null>(null)
  const resize = useRef<{
    pointerId: number
    edge: 'start' | 'finish'
    originX: number
    startDay: number
    durationDays: number
  } | null>(null)
  const startDay = draftStartDay ?? task.startDay
  const left = startDay * dayWidth
  const duration = draftDuration ?? task.dur
  const title = `${task.name} — ${formatDate(task.start)}${
    task.milestone ? '' : ` → ${formatDate(task.finish)}`
  }`

  if (task.milestone) {
    return (
      <div
        className={task.critical ? 'gantt-milestone critical' : 'gantt-milestone'}
        style={{ left: left - 5 }}
        title={title}
      />
    )
  }

  const width = Math.max(duration * dayWidth, 3)
  if (task.summary) {
    return <div className="gantt-bar-summary" style={{ left, width }} title={title} />
  }

  function startResize(event: ReactPointerEvent<HTMLButtonElement>, edge: 'start' | 'finish') {
    if (!editable || !onAdjustTime) return
    event.preventDefault()
    event.stopPropagation()
    event.currentTarget.setPointerCapture(event.pointerId)
    resize.current = {
      pointerId: event.pointerId,
      edge,
      originX: event.clientX,
      startDay: task.startDay,
      durationDays: task.dur,
    }
  }

  function moveResize(event: ReactPointerEvent<HTMLButtonElement>) {
    if (!resize.current || resize.current.pointerId !== event.pointerId) return
    const deltaDays = Math.round((event.clientX - resize.current.originX) / dayWidth)
    const finishDay = resize.current.startDay + resize.current.durationDays
    const nextStart =
      resize.current.edge === 'start'
        ? Math.max(0, Math.min(finishDay - 1, resize.current.startDay + deltaDays))
        : resize.current.startDay
    const nextDuration =
      resize.current.edge === 'start'
        ? finishDay - nextStart
        : Math.max(1, resize.current.durationDays + deltaDays)
    draftStartRef.current = nextStart
    draftDurationRef.current = nextDuration
    setDraftStartDay(nextStart)
    setDraftDuration(nextDuration)
  }

  function finishResize(event: ReactPointerEvent<HTMLButtonElement>) {
    if (!resize.current || resize.current.pointerId !== event.pointerId) return
    const nextStart = draftStartRef.current ?? task.startDay
    const nextDuration = draftDurationRef.current ?? task.dur
    resize.current = null
    draftStartRef.current = null
    draftDurationRef.current = null
    setDraftStartDay(null)
    setDraftDuration(null)
    if (nextStart !== task.startDay || nextDuration !== task.dur) {
      onAdjustTime?.({ startDay: nextStart, durationDays: nextDuration })
    }
  }

  return (
    <div
      className={[
        'gantt-bar',
        task.critical ? 'critical' : '',
        draftDuration !== null ? 'resizing' : '',
      ]
        .filter(Boolean)
        .join(' ')}
      style={{ left, width }}
      title={title}
    >
      {editable && onAdjustTime && (
        <>
          <button
            type="button"
            className="gantt-bar-resize start"
            aria-label={startResizeLabel}
            title={startResizeLabel}
            onPointerDown={(event) => startResize(event, 'start')}
            onPointerMove={moveResize}
            onPointerUp={finishResize}
            onPointerCancel={finishResize}
          />
          <button
            type="button"
            className="gantt-bar-resize finish"
            aria-label={resizeLabel}
            title={resizeLabel}
            onPointerDown={(event) => startResize(event, 'finish')}
            onPointerMove={moveResize}
            onPointerUp={finishResize}
            onPointerCancel={finishResize}
          />
        </>
      )}
    </div>
  )
}

export interface GanttApi {
  scrollToTask(id: number): void
}

function ancestorIds(tasks: readonly GanttTask[], id: number): number[] {
  const index = tasks.findIndex((task) => task.id === id)
  if (index < 0) return []
  const result: number[] = []
  let level = tasks[index].level
  for (let i = index - 1; i >= 0 && level > 1; i -= 1) {
    if (tasks[i].level < level) {
      result.push(tasks[i].id)
      level = tasks[i].level
    }
  }
  return result
}

interface EditState {
  id: number
  field: EditableField
}

interface DropTarget {
  siblingId: number
  before: boolean
}

export function GanttChart({
  model,
  apiRef,
  editable = false,
  onReorder,
  onEditTask,
}: {
  model: GanttModel
  apiRef?: Ref<GanttApi>
  editable?: boolean
  onReorder?: (orderedIds: number[]) => void
  onEditTask?: (taskId: number, patch: TaskPatch) => void
}) {
  const { t } = useTranslation()
  const [collapsed, setCollapsed] = useState<ReadonlySet<number>>(new Set())
  const [selected, setSelected] = useState<ReadonlySet<number>>(new Set())
  const [pendingScrollId, setPendingScrollId] = useState<number | null>(null)
  const [highlightId, setHighlightId] = useState<number | null>(null)
  const [edit, setEdit] = useState<EditState | null>(null)
  const [draggingId, setDraggingId] = useState<number | null>(null)
  const [dropTarget, setDropTarget] = useState<DropTarget | null>(null)
  const [search, setSearch] = useState('')
  const [criticalOnly, setCriticalOnly] = useState(false)
  const [zoomIndex, setZoomIndex] = useState(1)

  const dayWidth = ZOOM_DAY_WIDTHS[zoomIndex]
  const gridWidth = baseGridWidth + (editable ? SELECT_WIDTH + HANDLE_WIDTH : 0)

  const visibleRows = useMemo(() => visibleTasks(model.tasks, collapsed), [model, collapsed])
  const rows = useMemo(() => {
    const query = search.trim().toLocaleLowerCase()
    return visibleRows.filter((row) => {
      if (criticalOnly && !row.critical) return false
      if (!query) return true
      return (
        row.name.toLocaleLowerCase().includes(query) ||
        String(row.id).includes(query) ||
        (row.articleCode?.toLocaleLowerCase().includes(query) ?? false)
      )
    })
  }, [criticalOnly, search, visibleRows])
  const summaryIds = useMemo(
    () => model.tasks.filter((task) => task.hasChildren).map((task) => task.id),
    [model],
  )
  const orderNodes = useMemo(
    () => model.tasks.map((task) => ({ id: task.id, parentId: task.parentId })),
    [model],
  )

  const chartDays = Math.max(1, model.totalDays + TAIL_DAYS)
  const chartWidth = chartDays * dayWidth

  const weekCells = useMemo(() => {
    const cells: Array<{ key: number; width: number; label: string }> = []
    for (let week = 0; week * 7 < chartDays; week += 1) {
      const days = Math.min(7, chartDays - week * 7)
      cells.push({
        key: week,
        width: days * dayWidth,
        label: formatDayMonth(addDays(model.day0, week * 7)),
      })
    }
    return cells
  }, [model, chartDays, dayWidth])

  const dayCells = useMemo(
    () =>
      Array.from({ length: chartDays }, (_, index) => ({
        key: index,
        label: addDays(model.day0, index).getDate(),
      })),
    [model, chartDays],
  )

  const scrollRef = useRef<HTMLDivElement>(null)
  const virtualizer = useVirtualizer({
    count: rows.length,
    getScrollElement: () => scrollRef.current,
    estimateSize: () => ROW_HEIGHT,
    overscan: 14,
    getItemKey: (index) => rows[index].id,
  })

  useImperativeHandle(
    apiRef,
    () => ({
      scrollToTask(id: number) {
        const ancestors = ancestorIds(model.tasks, id)
        setCollapsed((previous) => {
          if (!ancestors.some((ancestor) => previous.has(ancestor))) return previous
          const next = new Set(previous)
          for (const ancestor of ancestors) next.delete(ancestor)
          return next
        })
        setPendingScrollId(id)
      },
    }),
    [model],
  )

  useEffect(() => {
    if (pendingScrollId === null) return
    const index = rows.findIndex((row) => row.id === pendingScrollId)
    setPendingScrollId(null)
    if (index < 0) return
    virtualizer.scrollToIndex(index, { align: 'center' })
    setHighlightId(pendingScrollId)
  }, [pendingScrollId, rows, virtualizer])

  useEffect(() => {
    if (highlightId === null) return
    const timer = setTimeout(() => setHighlightId(null), 2000)
    return () => clearTimeout(timer)
  }, [highlightId])

  function toggle(id: number) {
    setCollapsed((previous) => {
      const next = new Set(previous)
      if (next.has(id)) next.delete(id)
      else next.add(id)
      return next
    })
  }

  function toggleSelect(id: number) {
    setSelected((previous) => {
      const next = new Set(previous)
      if (next.has(id)) next.delete(id)
      else next.add(id)
      return next
    })
  }

  const allVisibleSelected = rows.length > 0 && rows.every((row) => selected.has(row.id))
  function toggleSelectAll() {
    setSelected(allVisibleSelected ? new Set() : new Set(rows.map((row) => row.id)))
  }

  function doMove(direction: 'up' | 'down') {
    const next = moveSelected(orderNodes, selected, direction)
    if (next && onReorder) onReorder(next)
  }

  function commitEdit(task: GanttTask, field: EditableField, raw: string) {
    setEdit(null)
    if (!onEditTask) return
    const value = raw.trim()
    if (field === 'name') {
      if (value && value !== task.name) onEditTask(task.id, { name: value })
    } else if (field === 'article') {
      if (value !== (task.articleCode ?? '')) onEditTask(task.id, { articleCode: value })
    } else if (field === 'unit') {
      if (value !== (task.unit ?? '')) onEditTask(task.id, { unit: value })
    } else {
      const parsed = Number(value.replace(',', '.'))
      if (!Number.isFinite(parsed) || parsed < 0) return
      if (field === 'duration' && parsed !== task.dur) {
        onEditTask(task.id, { durationDays: parsed })
      } else if (field === 'quantity' && parsed !== (task.quantity ?? 0)) {
        onEditTask(task.id, { quantity: parsed })
      } else if (field === 'unitPrice' && parsed !== (task.unitPrice ?? 0)) {
        onEditTask(task.id, { unitPrice: parsed })
      }
    }
  }

  // ---- drag reorder (pointer-based, constrained to siblings) --------------------
  const autoscroll = useRef<{ dir: number; raf: number }>({ dir: 0, raf: 0 })

  const stopAutoscroll = useCallback(() => {
    if (autoscroll.current.raf) cancelAnimationFrame(autoscroll.current.raf)
    autoscroll.current = { dir: 0, raf: 0 }
  }, [])

  const runAutoscroll = useCallback(() => {
    const step = () => {
      const el = scrollRef.current
      if (el && autoscroll.current.dir !== 0) {
        el.scrollTop += autoscroll.current.dir * AUTOSCROLL_SPEED
        autoscroll.current.raf = requestAnimationFrame(step)
      } else {
        autoscroll.current.raf = 0
      }
    }
    if (!autoscroll.current.raf) autoscroll.current.raf = requestAnimationFrame(step)
  }, [])

  function onHandlePointerDown(event: ReactPointerEvent<HTMLButtonElement>, id: number) {
    if (!editable || !onReorder) return
    event.preventDefault()
    event.currentTarget.setPointerCapture(event.pointerId)
    setDraggingId(id)
    setDropTarget(null)
  }

  function onHandlePointerMove(event: ReactPointerEvent<HTMLButtonElement>) {
    if (draggingId === null) return
    const container = scrollRef.current
    if (!container) return
    const rect = container.getBoundingClientRect()

    // Auto-scroll near the vertical edges.
    if (event.clientY < rect.top + AUTOSCROLL_EDGE) autoscroll.current.dir = -1
    else if (event.clientY > rect.bottom - AUTOSCROLL_EDGE) autoscroll.current.dir = 1
    else autoscroll.current.dir = 0
    if (autoscroll.current.dir !== 0) runAutoscroll()

    const under = document.elementFromPoint(event.clientX, event.clientY)
    const rowEl = under?.closest('[data-task-id]') as HTMLElement | null
    if (!rowEl) {
      setDropTarget(null)
      return
    }
    const hoverId = Number(rowEl.dataset.taskId)
    const sibling = siblingOnPath(orderNodes, draggingId, hoverId)
    if (sibling === null || sibling === draggingId) {
      setDropTarget(null)
      return
    }
    const sibEl =
      hoverId === sibling
        ? rowEl
        : (container.querySelector(`[data-task-id="${sibling}"]`) as HTMLElement | null)
    const sibRect = (sibEl ?? rowEl).getBoundingClientRect()
    const before = event.clientY < sibRect.top + sibRect.height / 2
    setDropTarget({ siblingId: sibling, before })
  }

  function onHandlePointerUp() {
    stopAutoscroll()
    if (draggingId !== null && dropTarget && onReorder) {
      const next = moveWithinSiblings(
        orderNodes,
        draggingId,
        dropTarget.siblingId,
        dropTarget.before,
      )
      if (next) onReorder(next)
    }
    setDraggingId(null)
    setDropTarget(null)
  }

  useEffect(() => stopAutoscroll, [stopAutoscroll])

  function cellText(task: GanttTask, key: ColumnKey): string {
    switch (key) {
      case 'id':
        return String(task.id)
      case 'article':
        return task.articleCode ?? ''
      case 'quantity':
        return task.quantity == null
          ? ''
          : formatNumber(task.quantity, Number.isInteger(task.quantity) ? 0 : 2)
      case 'unit':
        return task.unit ?? ''
      case 'unitPrice':
        return task.unitPrice == null ? '' : formatCurrency(task.unitPrice)
      case 'totalPrice':
        return task.totalPrice == null ? '' : formatCurrency(task.totalPrice)
      case 'duration':
        return task.milestone ? '' : formatDurationDays(task.dur)
      case 'start':
        return formatDate(task.start)
      case 'finish':
        return task.milestone ? '' : formatDate(task.finish)
      case 'predecessors':
        return task.predsLabel
      case 'name':
        return task.name
    }
  }

  function editableValue(task: GanttTask, field: EditableField): string {
    if (field === 'name') return task.name
    if (field === 'article') return task.articleCode ?? ''
    if (field === 'unit') return task.unit ?? ''
    if (field === 'quantity') return task.quantity == null ? '' : String(task.quantity)
    if (field === 'unitPrice') return task.unitPrice == null ? '' : String(task.unitPrice)
    return task.dur ? String(task.dur) : ''
  }

  const selectionCount = selected.size

  return (
    <div className={draggingId !== null ? 'gantt dragging' : 'gantt'}>
      <div className="gantt-toolbar">
        <div className="gantt-toolbar-group">
          <button type="button" className="secondary tiny" onClick={() => setCollapsed(new Set())}>
            {t('plan.expandAll')}
          </button>
          <button
            type="button"
            className="secondary tiny"
            onClick={() => setCollapsed(new Set(summaryIds))}
          >
            {t('plan.collapseAll')}
          </button>
        </div>

        {editable && (
          <div className="gantt-toolbar-group">
            <button
              type="button"
              className="secondary tiny"
              disabled={selectionCount === 0 || !onReorder}
              onClick={() => doMove('up')}
              title={t('plan.move.up')}
            >
              ↑ {t('plan.move.up')}
            </button>
            <button
              type="button"
              className="secondary tiny"
              disabled={selectionCount === 0 || !onReorder}
              onClick={() => doMove('down')}
              title={t('plan.move.down')}
            >
              ↓ {t('plan.move.down')}
            </button>
            {selectionCount > 0 && (
              <span className="gantt-selcount">
                {t('plan.selected', { count: selectionCount })}
                <button type="button" className="linklike" onClick={() => setSelected(new Set())}>
                  {t('plan.clearSelection')}
                </button>
              </span>
            )}
          </div>
        )}

        <div className="gantt-toolbar-group gantt-toolbar-search">
          <input
            value={search}
            onChange={(event) => setSearch(event.target.value)}
            placeholder={t('plan.search')}
            aria-label={t('plan.search')}
          />
          <label className="gantt-toggle">
            <input
              type="checkbox"
              checked={criticalOnly}
              onChange={(event) => setCriticalOnly(event.target.checked)}
            />
            {t('plan.filterCritical')}
          </label>
        </div>

        <div className="gantt-toolbar-group" aria-label={t('plan.zoom')}>
          <button
            type="button"
            className="secondary tiny"
            disabled={zoomIndex === 0}
            onClick={() => setZoomIndex((index) => Math.max(0, index - 1))}
            title={t('plan.zoomOut')}
          >
            −
          </button>
          <button
            type="button"
            className="secondary tiny"
            disabled={zoomIndex === ZOOM_DAY_WIDTHS.length - 1}
            onClick={() =>
              setZoomIndex((index) => Math.min(ZOOM_DAY_WIDTHS.length - 1, index + 1))
            }
            title={t('plan.zoomIn')}
          >
            +
          </button>
        </div>

        <span className="gantt-count">
          {t('plan.taskCount', { visible: rows.length, total: model.tasks.length })}
        </span>
        <span className="gantt-legend">
          <span className="legend-swatch legend-task" /> {t('plan.legend.task')}
          <span className="legend-swatch legend-critical" /> {t('plan.legend.critical')}
          <span className="legend-swatch legend-summary" /> {t('plan.legend.summary')}
          <span className="legend-swatch legend-milestone" /> {t('plan.legend.milestone')}
        </span>
      </div>

      <div
        className="gantt-scroll"
        ref={scrollRef}
        style={{ '--week-width': `${dayWidth * 7}px` } as CSSProperties}
      >
        <div style={{ width: gridWidth + chartWidth, position: 'relative' }}>
          <div className="gantt-header" style={{ height: HEADER_HEIGHT }}>
            <div className="gantt-pane-left gantt-grid-header" style={{ width: gridWidth }}>
              {editable && (
                <>
                  <div className="gantt-cell gantt-cell-select" style={{ width: SELECT_WIDTH }}>
                    <input
                      type="checkbox"
                      aria-label={t('plan.selectAll')}
                      checked={allVisibleSelected}
                      onChange={toggleSelectAll}
                    />
                  </div>
                  <div className="gantt-cell gantt-cell-handle" style={{ width: HANDLE_WIDTH }} />
                </>
              )}
              {columns.map((column) => (
                <div key={column.key} className="gantt-cell" style={{ width: column.width }}>
                  {t(`plan.columns.${column.key}`)}
                </div>
              ))}
            </div>
            <div className="gantt-timescale" style={{ width: chartWidth }}>
              <div className="gantt-weeks">
                {weekCells.map((cell) => (
                  <div key={cell.key} className="gantt-week" style={{ width: cell.width }}>
                    {cell.label}
                  </div>
                ))}
              </div>
              <div className="gantt-days">
                {dayCells.map((cell) => (
                  <div key={cell.key} className="gantt-day" style={{ width: dayWidth }}>
                    {cell.label}
                  </div>
                ))}
              </div>
            </div>
          </div>

          <div style={{ height: virtualizer.getTotalSize(), position: 'relative' }}>
            {virtualizer.getVirtualItems().map((virtualRow) => {
              const task = rows[virtualRow.index]
              const isSelected = selected.has(task.id)
              const rowClass = [
                'gantt-row',
                task.id === highlightId ? 'highlight' : '',
                isSelected ? 'selected' : '',
                task.id === draggingId ? 'dragging' : '',
                dropTarget?.siblingId === task.id
                  ? dropTarget.before
                    ? 'drop-before'
                    : 'drop-after'
                  : '',
              ]
                .filter(Boolean)
                .join(' ')

              return (
                <div
                  key={virtualRow.key}
                  data-task-id={task.id}
                  className={rowClass}
                  style={{ top: virtualRow.start, height: ROW_HEIGHT }}
                >
                  <div className="gantt-pane-left gantt-grid-cells" style={{ width: gridWidth }}>
                    {editable && (
                      <>
                        <div
                          className="gantt-cell gantt-cell-select"
                          style={{ width: SELECT_WIDTH }}
                        >
                          <input
                            type="checkbox"
                            aria-label={t('plan.selectRow')}
                            checked={isSelected}
                            onChange={() => toggleSelect(task.id)}
                          />
                        </div>
                        <div className="gantt-cell gantt-cell-handle" style={{ width: HANDLE_WIDTH }}>
                          {onReorder && (
                            <button
                              type="button"
                              className="gantt-drag-handle"
                              aria-label={t('plan.dragHandle')}
                              title={t('plan.dragHandle')}
                              onPointerDown={(event) => onHandlePointerDown(event, task.id)}
                              onPointerMove={onHandlePointerMove}
                              onPointerUp={onHandlePointerUp}
                              onPointerCancel={onHandlePointerUp}
                            >
                              ⠿
                            </button>
                          )}
                        </div>
                      </>
                    )}

                    {columns.map((column) => {
                      const isEditing =
                        editable &&
                        column.editable &&
                        edit?.id === task.id &&
                        edit.field === column.editable &&
                        !(column.editable === 'duration' && (task.summary || task.milestone))

                      if (column.key === 'name') {
                        return (
                          <div
                            key={column.key}
                            className="gantt-cell gantt-cell-name"
                            style={{ width: column.width, paddingLeft: 4 + (task.level - 1) * 14 }}
                          >
                            {task.hasChildren ? (
                              <button
                                type="button"
                                className="gantt-tree-toggle"
                                aria-label={
                                  collapsed.has(task.id)
                                    ? t('plan.tree.expand')
                                    : t('plan.tree.collapse')
                                }
                                onClick={() => toggle(task.id)}
                              >
                                {collapsed.has(task.id) ? '▸' : '▾'}
                              </button>
                            ) : (
                              <span className="gantt-tree-spacer" />
                            )}
                            {isEditing ? (
                              <InlineInput
                                initial={editableValue(task, 'name')}
                                onCommit={(value) => commitEdit(task, 'name', value)}
                                onCancel={() => setEdit(null)}
                              />
                            ) : (
                              <span
                                className={task.summary ? 'gantt-name summary' : 'gantt-name'}
                                title={task.name}
                                onDoubleClick={() =>
                                  editable &&
                                  onEditTask &&
                                  setEdit({ id: task.id, field: 'name' })
                                }
                              >
                                {task.name}
                              </span>
                            )}
                          </div>
                        )
                      }

                      const canEdit =
                        editable &&
                        column.editable &&
                        onEditTask &&
                        !(
                          (column.editable === 'duration' && (task.summary || task.milestone)) ||
                          ((column.editable === 'quantity' ||
                            column.editable === 'unit' ||
                            column.editable === 'unitPrice') &&
                            task.summary)
                        )

                      return (
                        <div
                          key={column.key}
                          className={`gantt-cell gantt-cell-${column.key}${
                            canEdit ? ' editable' : ''
                          }`}
                          style={{ width: column.width }}
                          title={column.key === 'predecessors' ? task.predsLabel : undefined}
                          onDoubleClick={() =>
                            canEdit && setEdit({ id: task.id, field: column.editable! })
                          }
                        >
                          {isEditing ? (
                            <InlineInput
                              initial={editableValue(task, column.editable!)}
                              numeric={
                                column.editable === 'duration' ||
                                column.editable === 'quantity' ||
                                column.editable === 'unitPrice'
                              }
                              onCommit={(value) => commitEdit(task, column.editable!, value)}
                              onCancel={() => setEdit(null)}
                            />
                          ) : (
                            cellText(task, column.key)
                          )}
                        </div>
                      )
                    })}
                  </div>
                  <div className="gantt-timeline-cell" style={{ width: chartWidth }}>
                    <TimelineBar
                      task={task}
                      dayWidth={dayWidth}
                      editable={editable && !!onEditTask && !task.milestone}
                      resizeLabel={t('plan.resizeDuration')}
                      startResizeLabel={t('plan.resizeStart')}
                      onAdjustTime={
                        editable && onEditTask && !task.summary && !task.milestone
                          ? (patch) => onEditTask(task.id, patch)
                          : undefined
                      }
                    />
                  </div>
                </div>
              )
            })}
          </div>
        </div>
      </div>
    </div>
  )
}

function InlineInput({
  initial,
  numeric = false,
  onCommit,
  onCancel,
}: {
  initial: string
  numeric?: boolean
  onCommit: (value: string) => void
  onCancel: () => void
}) {
  const [value, setValue] = useState(initial)
  const ref = useRef<HTMLInputElement>(null)

  useEffect(() => {
    ref.current?.focus()
    ref.current?.select()
  }, [])

  return (
    <input
      ref={ref}
      className="gantt-edit-input"
      inputMode={numeric ? 'decimal' : undefined}
      value={value}
      onChange={(event) => setValue(event.target.value)}
      onBlur={() => onCommit(value)}
      onKeyDown={(event) => {
        if (event.key === 'Enter') {
          event.preventDefault()
          onCommit(value)
        } else if (event.key === 'Escape') {
          event.preventDefault()
          onCancel()
        }
      }}
    />
  )
}
