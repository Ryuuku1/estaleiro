import { useTranslation } from 'react-i18next'
import { formatDate } from '../../lib/format'
import { GanttChart } from '../gantt/GanttChart'
import { usePlan } from './usePlan'

export function PlanPage() {
  const { t } = useTranslation()
  const plan = usePlan()

  if (plan.isPending) {
    return <p className="page-status">{t('common.loading')}</p>
  }

  if (plan.isError) {
    return <p className="page-status error">{t('plan.loadError')}</p>
  }

  return (
    <div className="plan-page">
      <div className="plan-header">
        <h1>{t('plan.title')}</h1>
        <span className="plan-day0">
          {t('plan.day0')}: {formatDate(plan.data.day0)}
        </span>
      </div>
      <GanttChart model={plan.data} />
    </div>
  )
}
