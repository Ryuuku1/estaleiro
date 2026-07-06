import { useMemo, useRef, useState, type CSSProperties } from 'react'
import { useTranslation } from 'react-i18next'
import { useVirtualizer } from '@tanstack/react-virtual'
import { addDays, formatDate, formatDayMonth, formatDurationDays } from '../../lib/format'
import { visibleTasks, type GanttModel, type GanttTask } from './model'
import './gantt.css'

const ROW_HEIGHT = 28
const HEADER_HEIGHT = 48
const DAY_WIDTH = 18
/** Empty days appended after the plan end so the last bars breathe. */
const TAIL_DAYS = 7

interface Column {
  key: 'id' | 'name' | 'duration' | 'start' | 'finish' | 'predecessors'
  width: number
}

const columns: readonly Column[] = [
  { key: 'id', width: 48 },
  { key: 'name', width: 340 },
  { key: 'duration', width: 76 },
  { key: 'start', width: 90 },
  { key: 'finish', width: 90 },
  { key: 'predecessors', width: 150 },
]

const gridWidth = columns.reduce((sum, column) => sum + column.width, 0)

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

export function GanttChart({ model }: { model: GanttModel }) {
  const { t } = useTranslation()
  const [collapsed, setCollapsed] = useState<ReadonlySet<number>>(new Set())

  const rows = useMemo(() => visibleTasks(model.tasks, collapsed), [model, collapsed])
  const summaryIds = useMemo(
    () => model.tasks.filter((task) => task.hasChildren).map((task) => task.id),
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
    overscan: 12,
    getItemKey: (index) => rows[index].id,
  })

  function toggle(id: number) {
    setCollapsed((previous) => {
      const next = new Set(previous)
      if (next.has(id)) {
        next.delete(id)
      } else {
        next.add(id)
      }
      return next
    })
  }

  function cellText(task: GanttTask, key: Column['key']): string {
    switch (key) {
      case 'id':
        return String(task.id)
      case 'duration':
        return formatDurationDays(task.dur)
      case 'start':
        return formatDate(task.start)
      case 'finish':
        return formatDate(task.finish)
      case 'predecessors':
        return task.predsLabel
      case 'name':
        return task.name
    }
  }

  return (
    <div className="gantt">
      <div className="gantt-toolbar">
        <button type="button" onClick={() => setCollapsed(new Set())}>
          {t('plan.expandAll')}
        </button>
        <button type="button" onClick={() => setCollapsed(new Set(summaryIds))}>
          {t('plan.collapseAll')}
        </button>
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
              return (
                <div
                  key={virtualRow.key}
                  className="gantt-row"
                  style={{ top: virtualRow.start, height: ROW_HEIGHT }}
                >
                  <div
                    className="gantt-pane-left gantt-grid-cells"
                    style={{ width: gridWidth }}
                  >
                    {columns.map((column) =>
                      column.key === 'name' ? (
                        <div
                          key={column.key}
                          className="gantt-cell gantt-cell-name"
                          style={{
                            width: column.width,
                            paddingLeft: 4 + (task.level - 1) * 14,
                          }}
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
                          <span
                            className={task.summary ? 'gantt-name summary' : 'gantt-name'}
                            title={task.name}
                          >
                            {task.name}
                          </span>
                        </div>
                      ) : (
                        <div
                          key={column.key}
                          className={`gantt-cell gantt-cell-${column.key}`}
                          style={{ width: column.width }}
                          title={column.key === 'predecessors' ? task.predsLabel : undefined}
                        >
                          {cellText(task, column.key)}
                        </div>
                      ),
                    )}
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
