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
import { addDays, formatDate, formatDayMonth, formatDurationDays } from '../../lib/format'
import type { TaskPatch } from '../../lib/estaleiro-api'
import { visibleTasks, type GanttModel, type GanttTask } from './model'
import { moveSelected, moveWithinSiblings, siblingOnPath } from './reorder'
import './gantt.css'

const ROW_HEIGHT = 30
const HEADER_HEIGHT = 50
const DAY_WIDTH = 18
const TAIL_DAYS = 7
const AUTOSCROLL_EDGE = 44
const AUTOSCROLL_SPEED = 12

type ColumnKey = 'id' | 'article' | 'name' | 'duration' | 'start' | 'finish' | 'predecessors'
type EditableField = 'name' | 'article' | 'duration'

interface Column {
  key: ColumnKey
  width: number
  editable?: EditableField
}

const columns: readonly Column[] = [
  { key: 'id', width: 46 },
  { key: 'article', width: 86, editable: 'article' },
  { key: 'name', width: 300, editable: 'name' },
  { key: 'duration', width: 66, editable: 'duration' },
  { key: 'start', width: 82 },
  { key: 'finish', width: 82 },
  { key: 'predecessors', width: 132 },
]

const SELECT_WIDTH = 34
const HANDLE_WIDTH = 26
const baseGridWidth = columns.reduce((sum, column) => sum + column.width, 0)

function TimelineBar({ task }: { task: GanttTask }) {
  const left = task.startDay * DAY_WIDTH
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

  const width = Math.max(task.dur * DAY_WIDTH, 3)
  if (task.summary) {
    return <div className="gantt-bar-summary" style={{ left, width }} title={title} />
  }
  return (
    <div
      className={task.critical ? 'gantt-bar critical' : 'gantt-bar'}
      style={{ left, width }}
      title={title}
    />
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

  const gridWidth = baseGridWidth + (editable ? SELECT_WIDTH + HANDLE_WIDTH : 0)

  const rows = useMemo(() => visibleTasks(model.tasks, collapsed), [model, collapsed])
  const summaryIds = useMemo(
    () => model.tasks.filter((task) => task.hasChildren).map((task) => task.id),
    [model],
  )
  const orderNodes = useMemo(
    () => model.tasks.map((task) => ({ id: task.id, parentId: task.parentId })),
    [model],
  )

  const chartDays = model.totalDays + TAIL_DAYS
  const chartWidth = chartDays * DAY_WIDTH

  const weekCells = useMemo(() => {
    const cells: Array<{ key: number; width: number; label: string }> = []
    for (let week = 0; week * 7 < chartDays; week += 1) {
      const days = Math.min(7, chartDays - week * 7)
      cells.push({
        key: week,
        width: days * DAY_WIDTH,
        label: formatDayMonth(addDays(model.day0, week * 7)),
      })
    }
    return cells
  }, [model, chartDays])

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
    } else {
      const parsed = Number(value.replace(',', '.'))
      if (Number.isFinite(parsed) && parsed >= 0 && parsed !== task.dur) {
        onEditTask(task.id, { durationDays: parsed })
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
        style={{ '--week-width': `${DAY_WIDTH * 7}px` } as CSSProperties}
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
                  <div key={cell.key} className="gantt-day" style={{ width: DAY_WIDTH }}>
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
                        !(column.editable === 'duration' && (task.summary || task.milestone))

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
                              numeric={column.editable === 'duration'}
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
                    <TimelineBar task={task} />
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
