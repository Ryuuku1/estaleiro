import { useState } from 'react'
import { useTranslation } from 'react-i18next'
import {
  downloadJobArtifact,
  exportPlan,
  type ExportFormat,
  type ExportProfile,
  type JobDto,
} from '../../lib/estaleiro-api'
import { JobProgress } from './JobProgress'
import { useJobRunner } from './useJobRunner'

function saveBlob(blob: Blob, fileName: string) {
  const url = URL.createObjectURL(blob)
  const anchor = document.createElement('a')
  anchor.href = url
  anchor.download = fileName
  anchor.click()
  URL.revokeObjectURL(url)
}

async function downloadArtifact(job: JobDto): Promise<void> {
  const artifact = job.artifact
  if (!artifact) return
  if (artifact.downloadUrl) {
    const anchor = document.createElement('a')
    anchor.href = artifact.downloadUrl
    anchor.download = artifact.fileName
    anchor.rel = 'noopener'
    anchor.click()
    return
  }
  // Fallback: stream via the API with the bearer header.
  const blob = await downloadJobArtifact(job.id)
  saveBlob(blob, artifact.fileName)
}

/**
 * Export step (J1 final): MSPDI XML or PDF, house/tipo profile, start date →
 * async job → artifact download. XML shows the PO-decided free-license note
 * (open in MS Project → Save As .mpp).
 */
export function ExportPanel({
  revisionId,
  defaultProjectStart,
}: {
  revisionId: string
  defaultProjectStart: string
}) {
  const { t } = useTranslation()
  const [format, setFormat] = useState<ExportFormat>('mspdi')
  const [profile, setProfile] = useState<ExportProfile>('house')
  const [projectStart, setProjectStart] = useState(defaultProjectStart)
  const [downloadError, setDownloadError] = useState<string | null>(null)
  const runner = useJobRunner()

  async function handleExport() {
    setDownloadError(null)
    const job = await runner.run(() =>
      exportPlan(revisionId, { format, profile, projectStart }),
    )
    if (job?.status === 'done') {
      try {
        await downloadArtifact(job)
      } catch (cause) {
        setDownloadError(cause instanceof Error ? cause.message : String(cause))
      }
    }
  }

  const doneJob = runner.job?.status === 'done' ? runner.job : null

  return (
    <div className="panel-body">
      <div className="field-grid">
        <label className="field">
          {t('workspace.export.format')}
          <select
            value={format}
            onChange={(event) => setFormat(event.target.value as ExportFormat)}
          >
            <option value="mspdi">{t('workspace.export.formats.mspdi')}</option>
            <option value="pdf">{t('workspace.export.formats.pdf')}</option>
          </select>
        </label>
        <label className="field">
          {t('workspace.export.profile')}
          <select
            value={profile}
            onChange={(event) => setProfile(event.target.value as ExportProfile)}
          >
            <option value="house">{t('workspace.export.profiles.house')}</option>
            <option value="tipo">{t('workspace.export.profiles.tipo')}</option>
          </select>
        </label>
        <label className="field">
          {t('workspace.export.projectStart')}
          <input
            type="date"
            value={projectStart}
            onChange={(event) => setProjectStart(event.target.value)}
          />
        </label>
      </div>

      {format === 'mspdi' && <p className="notice">{t('workspace.export.xmlNote')}</p>}

      <button
        type="button"
        disabled={runner.running || projectStart === ''}
        onClick={() => void handleExport()}
      >
        {t('workspace.export.submit')}
      </button>

      {runner.running && runner.job && <JobProgress job={runner.job} />}
      {runner.error !== null && (
        <p className="feedback error">
          {t('workspace.export.failed', { message: runner.error })}
        </p>
      )}
      {downloadError !== null && (
        <p className="feedback error">
          {t('workspace.export.failed', { message: downloadError })}
        </p>
      )}
      {doneJob && (
        <>
          <p className="feedback info">{t('workspace.export.done')}</p>
          {doneJob.artifact && (
            <button
              type="button"
              className="secondary"
              onClick={() => {
                setDownloadError(null)
                downloadArtifact(doneJob).catch((cause: unknown) => {
                  setDownloadError(cause instanceof Error ? cause.message : String(cause))
                })
              }}
            >
              {t('workspace.export.download', { fileName: doneJob.artifact.fileName })}
            </button>
          )}
        </>
      )}
    </div>
  )
}
