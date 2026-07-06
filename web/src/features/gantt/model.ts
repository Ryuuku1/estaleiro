import {
  addDays,
  formatPredecessors,
  parseIsoDate,
  type LinkType,
  type PredecessorLink,
} from '../../lib/format'

/** Shape of web/public/fixtures/plan-90d.json (see scripts/build-fixture.mjs). */
export interface PlanTaskDto {
  id: number
  level: number
  name: string
  summary: boolean
  milestone: boolean
  start_day: number
  dur: number
  preds: Array<[predId: number, type: string, lagDays: number]>
}

export interface PlanFixtureDto {
  day0: string
  tasks: PlanTaskDto[]
}

export interface GanttTask {
  id: number
  level: number
  name: string
  summary: boolean
  milestone: boolean
  startDay: number
  dur: number
  start: Date
  finish: Date
  critical: boolean
  hasChildren: boolean
  preds: PredecessorLink[]
  predsLabel: string
}

export interface GanttModel {
  day0: Date
  /** Highest start_day + dur across all tasks (plan length in days). */
  totalDays: number
  /** Document order (WBS order). */
  tasks: GanttTask[]
}

const validLinkTypes: ReadonlySet<string> = new Set(['FS', 'SS', 'FF', 'SF'])

function toLinkType(value: string): LinkType {
  return validLinkTypes.has(value) ? (value as LinkType) : 'FS'
}

/**
 * Phase 0: the critical path comes from the API scheduling engine later
 * (§10.2). The only trivially derivable critical tasks are the contractual
 * pinned chain — the start milestone (id 1) and the end milestone whose sole
 * anchor is `1SS+<prazo>d` (§5 end-milestone convention). Everything else is
 * marked non-critical for now.
 */
function isCritical(task: PlanTaskDto, preds: readonly PredecessorLink[]): boolean {
  if (task.id === 1 && task.milestone) return true
  return (
    task.milestone &&
    preds.some((link) => link.predId === 1 && link.type === 'SS' && link.lagDays > 0)
  )
}

export function toGanttModel(dto: PlanFixtureDto): GanttModel {
  const day0 = parseIsoDate(dto.day0)
  let totalDays = 0

  const tasks = dto.tasks.map((task, index): GanttTask => {
    const next = dto.tasks[index + 1]
    const preds: PredecessorLink[] = task.preds.map(([predId, type, lagDays]) => ({
      predId,
      type: toLinkType(type),
      lagDays,
    }))

    totalDays = Math.max(totalDays, task.start_day + task.dur)

    const start = addDays(day0, task.start_day)
    // MS Project display convention: a 1-day task starts and finishes on the
    // same calendar day (finish = 17:00 of start_day + dur − 1).
    const finish = task.dur > 0 ? addDays(day0, task.start_day + task.dur - 1) : start

    return {
      id: task.id,
      level: task.level,
      name: task.name,
      summary: task.summary,
      milestone: task.milestone,
      startDay: task.start_day,
      dur: task.dur,
      start,
      finish,
      critical: isCritical(task, preds),
      hasChildren: task.summary && next !== undefined && next.level > task.level,
      preds,
      predsLabel: formatPredecessors(preds),
    }
  })

  return { day0, totalDays, tasks }
}

/**
 * Rows visible given the collapsed summary set: descendants of a collapsed
 * summary (any task that follows it with a deeper level) are hidden.
 */
export function visibleTasks(
  tasks: readonly GanttTask[],
  collapsed: ReadonlySet<number>,
): GanttTask[] {
  const result: GanttTask[] = []
  let hideDeeperThan: number | null = null

  for (const task of tasks) {
    if (hideDeeperThan !== null) {
      if (task.level > hideDeeperThan) continue
      hideDeeperThan = null
    }
    result.push(task)
    if (task.hasChildren && collapsed.has(task.id)) {
      hideDeeperThan = task.level
    }
  }

  return result
}
