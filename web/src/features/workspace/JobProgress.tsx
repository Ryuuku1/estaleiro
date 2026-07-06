import { useTranslation } from 'react-i18next'
import type { JobDto } from '../../lib/estaleiro-api'

/** Progress bar + status label for a queued/running job. */
export function JobProgress({ job }: { job: JobDto }) {
  const { t } = useTranslation()
  const percent = Math.max(0, Math.min(100, job.progress))

  return (
    <div className="job-progress">
      <div className="job-progress-track">
        <div className="job-progress-fill" style={{ width: `${percent}%` }} />
      </div>
      <span className="job-progress-label">
        {t(`workspace.job.${job.status}`)} {percent}%
      </span>
    </div>
  )
}

function formatValue(value: unknown): string {
  if (Array.isArray(value)) return value.map((item) => String(item)).join(', ')
  if (value !== null && typeof value === 'object') return JSON.stringify(value)
  return String(value)
}

/**
 * Key/value summary of a job's `result` object (e.g. dropped fields and
 * skipped rows after an import). Known keys get pt-PT labels; the rest are
 * rendered verbatim so nothing the backend reports is silently hidden.
 */
export function JobResultSummary({ result }: { result: Record<string, unknown> }) {
  const { t } = useTranslation()
  const entries = Object.entries(result)
  if (entries.length === 0) return null

  const knownLabels: Record<string, string> = {
    droppedFields: t('workspace.import.droppedFields'),
    skippedRows: t('workspace.import.skippedRows'),
  }

  return (
    <dl className="job-result">
      {entries.map(([key, value]) => (
        <div key={key} className="job-result-row">
          <dt>{knownLabels[key] ?? key}</dt>
          <dd>{formatValue(value)}</dd>
        </div>
      ))}
    </dl>
  )
}
