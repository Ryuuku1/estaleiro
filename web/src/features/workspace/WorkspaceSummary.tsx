import { useMemo } from 'react'
import { useTranslation } from 'react-i18next'
import { PageHero } from '../../components/PageHero'
import { formatCurrency, formatDurationDays } from '../../lib/format'
import type { PlanDto, TenderDto, ValidationResult } from '../../lib/estaleiro-api'

interface Metric {
  key: string
  label: string
  value: string
  tone?: 'good' | 'fair' | 'poor'
}

function toneFromDelta(delta: number): Metric['tone'] {
  if (delta <= 0) return 'good'
  if (delta <= 7) return 'fair'
  return 'poor'
}

function planDuration(plan: PlanDto | null): number {
  if (!plan) return 0
  return Math.ceil(
    plan.tasks.reduce((max, task) => {
      const start = task.startDay ?? 0
      return Math.max(max, start + task.durationDays)
    }, 0),
  )
}

function useWorkspaceMetrics(
  tender: TenderDto,
  plan: PlanDto | null,
  validation: ValidationResult | null,
): Metric[] {
  return useMemo(() => {
    const totalDays = planDuration(plan)
    const summaries = plan?.tasks.filter((task) => task.isSummary) ?? []
    const windowed = summaries.filter(
      (task) => task.windowStartDay != null && task.windowDurationDays != null,
    )
    const leaves = plan?.tasks.filter((task) => !task.isSummary && !task.isMilestone) ?? []
    const critical = plan?.tasks.filter((task) => task.isCritical).length ?? 0
    const plannedValue = leaves.reduce((sum, task) => sum + (task.totalPrice ?? 0), 0)
    const delta = totalDays - tender.prazoDays

    const metrics: Metric[] = [
      {
        key: 'deadline',
        label: 'workspace.summary.deadline',
        value: formatDurationDays(tender.prazoDays),
      },
      {
        key: 'duration',
        label: 'workspace.summary.planDuration',
        value: plan ? formatDurationDays(totalDays) : '—',
        tone: plan ? toneFromDelta(delta) : undefined,
      },
      {
        key: 'windows',
        label: 'workspace.summary.windows',
        value: `${windowed.length}/${summaries.length}`,
        tone: summaries.length === 0 ? undefined : windowed.length === summaries.length ? 'good' : 'fair',
      },
      {
        key: 'tasks',
        label: 'workspace.summary.tasks',
        value: leaves.length === 0 ? '—' : String(leaves.length),
      },
      {
        key: 'value',
        label: 'workspace.summary.plannedValue',
        value: plannedValue > 0 ? formatCurrency(plannedValue) : '—',
      },
      {
        key: 'critical',
        label: 'workspace.summary.critical',
        value: plan ? String(critical) : '—',
        tone: critical > 0 ? 'fair' : undefined,
      },
    ]

    if (validation) {
      metrics.push({
        key: 'score',
        label: 'workspace.validation.score',
        value: String(validation.score),
        tone: validation.score >= 80 ? 'good' : validation.score >= 50 ? 'fair' : 'poor',
      })
    }

    return metrics
  }, [plan, tender, validation])
}

export function WorkspaceSummary({
  tender,
  plan,
  validation,
}: {
  tender: TenderDto
  plan: PlanDto | null
  validation: ValidationResult | null
}) {
  const { t } = useTranslation()
  const metrics = useWorkspaceMetrics(tender, plan, validation)

  const hasPlan = plan !== null
  const hasWindows =
    plan?.tasks.some((task) => task.isSummary && task.windowStartDay != null) ?? false
  const hasValidation = validation !== null

  const steps = [
    { key: 'import', done: hasPlan },
    { key: 'windows', done: hasWindows },
    { key: 'schedule', done: hasPlan && plan.tasks.some((task) => task.startDay != null) },
    { key: 'validate', done: hasValidation },
    { key: 'export', done: false },
  ]

  return (
    <>
      <PageHero
        kicker={t('workspace.summary.kicker')}
        title={`${tender.reference} · ${tender.title}`}
        description={t('workspace.summary.description')}
        meta={
          <>
          <span>{t(`tenders.status.${tender.status}`)}</span>
          {tender.donoDaObra && <span>{tender.donoDaObra}</span>}
          {tender.contractPrice != null && <span>{formatCurrency(tender.contractPrice)}</span>}
          </>
        }
        stats={metrics.map((metric) => ({
          label: t(metric.label),
          value: metric.value,
          tone: metric.tone,
        }))}
      />

      <div className="workspace-flow" aria-label={t('workspace.summary.flow')}>
        {steps.map((step, index) => (
          <div key={step.key} className={step.done ? 'flow-step done' : 'flow-step'}>
            <span className="flow-index">{index + 1}</span>
            <span>{t(`workspace.flow.${step.key}`)}</span>
          </div>
        ))}
      </div>
    </>
  )
}
