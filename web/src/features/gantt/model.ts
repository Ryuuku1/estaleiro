import {
  addDays,
  formatPredecessors,
  parseIsoDate,
  type LinkType,
  type PredecessorLink,
} from '../../lib/format'
import type { PlanDto } from '../../lib/estaleiro-api'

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
  parentId: number | null
  level: number
  name: string
  articleCode: string | null
  quantity: number | null
  unit: string | null
  unitPrice: number | null
  totalPrice: number | null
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
      parentId: null,
      level: task.level,
      name: task.name,
      articleCode: null,
      quantity: null,
      unit: null,
      unitPrice: null,
      totalPrice: null,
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
 * Maps the API PlanDto (§ REST contract) onto the Gantt model. day0 comes
 * from plan.projectStart when scheduled, otherwise `fallbackDay0` (today).
 * Criticality comes straight from the CPM engine (isCritical).
 */
export function planToGanttModel(plan: PlanDto, fallbackDay0: Date): GanttModel {
  const day0 = plan.projectStart ? parseIsoDate(plan.projectStart) : fallbackDay0

  // The fixture model levels start at 1; MSPDI outline levels may start at 0
  // (project summary task). Shift uniformly so the shallowest level is 1 and
  // collapse/indent logic keeps working.
  const minLevel = plan.tasks.reduce(
    (min, task) => Math.min(min, task.outlineLevel),
    Number.POSITIVE_INFINITY,
  )
  const levelShift = Number.isFinite(minLevel) ? 1 - minLevel : 0

  const predsByTask = new Map<number, PredecessorLink[]>()
  for (const link of plan.links) {
    let preds = predsByTask.get(link.successorId)
    if (!preds) {
      preds = []
      predsByTask.set(link.successorId, preds)
    }
    preds.push({ predId: link.predecessorId, type: link.type, lagDays: link.lagDays })
  }

  let totalDays = 0
  const tasks = plan.tasks.map((task, index): GanttTask => {
    const next = plan.tasks[index + 1]
    const preds = predsByTask.get(task.id) ?? []
    const startDay = task.startDay ?? 0
    const dur = task.durationDays

    totalDays = Math.max(totalDays, startDay + dur)

    const start = addDays(day0, startDay)
    const finish = dur > 0 ? addDays(day0, startDay + Math.ceil(dur) - 1) : start

    return {
      id: task.id,
      parentId: task.parentId ?? null,
      level: task.outlineLevel + levelShift,
      name: task.name,
      articleCode: task.articleCode ?? null,
      quantity: task.quantity ?? null,
      unit: task.unit ?? null,
      unitPrice: task.unitPrice ?? null,
      totalPrice: task.totalPrice ?? null,
      summary: task.isSummary,
      milestone: task.isMilestone,
      startDay,
      dur,
      start,
      finish,
      critical: task.isCritical,
      hasChildren:
        task.isSummary && next !== undefined && next.outlineLevel > task.outlineLevel,
      preds,
      predsLabel: formatPredecessors(preds),
    }
  })

  return { day0, totalDays: Math.ceil(totalDays), tasks }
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
