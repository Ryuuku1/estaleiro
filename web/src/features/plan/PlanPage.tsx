import { useEffect, useMemo, useState } from 'react'
import { useTranslation } from 'react-i18next'
import { Link } from '@tanstack/react-router'
import { PageHero } from '../../components/PageHero'
import { addDays, formatCurrency, formatDate, formatDurationDays } from '../../lib/format'
import type { TaskPatch } from '../../lib/estaleiro-api'
import { GanttChart } from '../gantt/GanttChart'
import type { GanttModel, GanttTask } from '../gantt/model'
import { usePlan } from './usePlan'
import './plan.css'

function finishDate(model: GanttModel, task: GanttTask): Date {
  return task.dur > 0 ? addDays(model.day0, task.startDay + Math.ceil(task.dur) - 1) : task.start
}

function updateTotalDays(tasks: readonly GanttTask[]): number {
  return Math.ceil(tasks.reduce((max, task) => Math.max(max, task.startDay + task.dur), 0))
}

export function PlanPage() {
  const { t } = useTranslation()
  const plan = usePlan()
  const [model, setModel] = useState<GanttModel | null>(null)

  useEffect(() => {
    if (plan.data) setModel(plan.data)
  }, [plan.data])

  const metrics = useMemo(() => {
    const tasks = model?.tasks ?? []
    const leaves = tasks.filter((task) => !task.summary && !task.milestone)
    return {
      critical: tasks.filter((task) => task.critical).length,
      leaves: leaves.length,
      plannedValue: leaves.reduce((sum, task) => sum + (task.totalPrice ?? 0), 0),
      summaries: tasks.filter((task) => task.summary).length,
      totalDays: model?.totalDays ?? 0,
    }
  }, [model])

  if (plan.isPending) {
    return <p className="page-status">{t('common.loading')}</p>
  }

  if (plan.isError) {
    return <p className="page-status error">{t('plan.loadError')}</p>
  }

  if (model === null) {
    return <p className="page-status">{t('common.loading')}</p>
  }

  function resetPlan() {
    if (plan.data) setModel(plan.data)
  }

  function editTask(taskId: number, patch: TaskPatch) {
    setModel((previous) => {
      if (!previous) return previous
      const tasks = previous.tasks.map((task) => {
        if (task.id !== taskId) return task
        const quantity = patch.quantity ?? task.quantity
        const unitPrice = patch.unitPrice ?? task.unitPrice
        const next: GanttTask = {
          ...task,
          ...(patch.name !== undefined ? { name: patch.name } : {}),
          ...(patch.articleCode !== undefined ? { articleCode: patch.articleCode || null } : {}),
          ...(patch.quantity !== undefined ? { quantity } : {}),
          ...(patch.unit !== undefined ? { unit: patch.unit || null } : {}),
          ...(patch.unitPrice !== undefined ? { unitPrice } : {}),
          ...(patch.durationDays !== undefined ? { dur: patch.durationDays } : {}),
          ...(patch.startDay !== undefined
            ? { startDay: patch.startDay, start: addDays(previous.day0, patch.startDay) }
            : {}),
          ...(quantity != null && unitPrice != null
            ? { totalPrice: Math.round(quantity * unitPrice * 100) / 100 }
            : {}),
        }
        return { ...next, finish: finishDate(previous, next) }
      })
      return { ...previous, tasks, totalDays: updateTotalDays(tasks) }
    })
  }

  return (
    <div className="plan-page">
      <PageHero
        kicker={t('plan.kicker')}
        title={t('plan.title')}
        description={t('plan.description')}
        meta={`${t('plan.day0')}: ${formatDate(model.day0)}`}
        stats={[
          { label: t('plan.metrics.duration'), value: formatDurationDays(metrics.totalDays) },
          { label: t('plan.metrics.tasks'), value: metrics.leaves },
          { label: t('plan.metrics.critical'), value: metrics.critical, tone: metrics.critical > 0 ? 'fair' : 'good' },
          { label: t('plan.metrics.plannedValue'), value: formatCurrency(metrics.plannedValue) },
        ]}
        actions={
          <>
            <button type="button" className="secondary" onClick={resetPlan}>
              {t('plan.reset')}
            </button>
            <Link className="button-link secondary-link" to="/tenders">
              {t('nav.tenders')}
            </Link>
          </>
        }
      />

      <GanttChart model={model} editable onEditTask={editTask} />
    </div>
  )
}
