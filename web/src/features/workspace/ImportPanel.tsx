import { useState } from 'react'
import { useTranslation } from 'react-i18next'
import { importBoq, importProjectFile, type BoqMapping } from '../../lib/estaleiro-api'
import { JobProgress, JobResultSummary } from './JobProgress'
import { useJobRunner } from './useJobRunner'

interface MappingForm {
  headerRow: string
  articleColumn: string
  descriptionColumn: string
  unitColumn: string
  quantityColumn: string
  unitPriceColumn: string
}

const defaultMapping: MappingForm = {
  headerRow: '1',
  articleColumn: 'A',
  descriptionColumn: 'B',
  unitColumn: 'C',
  quantityColumn: 'D',
  unitPriceColumn: '',
}

function toBoqMapping(form: MappingForm): BoqMapping {
  return {
    articleColumn: form.articleColumn.trim().toUpperCase(),
    descriptionColumn: form.descriptionColumn.trim().toUpperCase(),
    unitColumn: form.unitColumn.trim() ? form.unitColumn.trim().toUpperCase() : undefined,
    quantityColumn: form.quantityColumn.trim()
      ? form.quantityColumn.trim().toUpperCase()
      : undefined,
    unitPriceColumn: form.unitPriceColumn.trim()
      ? form.unitPriceColumn.trim().toUpperCase()
      : undefined,
    headerRow: Number(form.headerRow) || 1,
  }
}

function isBoqFile(file: File): boolean {
  const name = file.name.toLowerCase()
  return name.endsWith('.xlsx') || name.endsWith('.xls')
}

/**
 * J1 import step: .mpp/.xml → project-file import, .xlsx → BOQ import with a
 * column-mapping form. Launches the 202 job and polls it to completion.
 */
export function ImportPanel({
  tenderId,
  onImported,
}: {
  tenderId: string
  onImported: () => void
}) {
  const { t } = useTranslation()
  const [file, setFile] = useState<File | null>(null)
  const [mapping, setMapping] = useState<MappingForm>(defaultMapping)
  const runner = useJobRunner()

  const boq = file !== null && isBoqFile(file)

  function setMappingField<K extends keyof MappingForm>(key: K, value: string) {
    setMapping((previous) => ({ ...previous, [key]: value }))
  }

  async function handleImport() {
    if (!file) return
    const job = await runner.run(() =>
      boq
        ? importBoq(tenderId, file, toBoqMapping(mapping))
        : importProjectFile(tenderId, file),
    )
    if (job?.status === 'done') onImported()
  }

  return (
    <div className="panel-body">
      <label className="field">
        {t('workspace.import.file')}
        <input
          type="file"
          accept=".mpp,.xml,.xlsx,.xls"
          onChange={(event) => {
            setFile(event.target.files?.[0] ?? null)
            runner.reset()
          }}
        />
      </label>

      {boq && (
        <div className="field-grid">
          <label className="field">
            {t('workspace.import.headerRow')}
            <input
              type="number"
              min={1}
              value={mapping.headerRow}
              onChange={(event) => setMappingField('headerRow', event.target.value)}
            />
          </label>
          <label className="field">
            {t('workspace.import.articleColumn')}
            <input
              value={mapping.articleColumn}
              onChange={(event) => setMappingField('articleColumn', event.target.value)}
            />
          </label>
          <label className="field">
            {t('workspace.import.descriptionColumn')}
            <input
              value={mapping.descriptionColumn}
              onChange={(event) => setMappingField('descriptionColumn', event.target.value)}
            />
          </label>
          <label className="field">
            {t('workspace.import.unitColumn')}
            <input
              value={mapping.unitColumn}
              onChange={(event) => setMappingField('unitColumn', event.target.value)}
            />
          </label>
          <label className="field">
            {t('workspace.import.quantityColumn')}
            <input
              value={mapping.quantityColumn}
              onChange={(event) => setMappingField('quantityColumn', event.target.value)}
            />
          </label>
          <label className="field">
            {t('workspace.import.unitPriceColumn')}
            <input
              value={mapping.unitPriceColumn}
              onChange={(event) => setMappingField('unitPriceColumn', event.target.value)}
            />
          </label>
        </div>
      )}

      <button
        type="button"
        disabled={!file || runner.running}
        onClick={() => void handleImport()}
      >
        {t('workspace.import.submit')}
      </button>

      {runner.running && runner.job && <JobProgress job={runner.job} />}
      {runner.error !== null && (
        <p className="feedback error">
          {t('workspace.import.failed', { message: runner.error })}
        </p>
      )}
      {runner.job?.status === 'done' && (
        <>
          <p className="feedback info">{t('workspace.import.done')}</p>
          {runner.job.result && (
            <>
              <span className="panel-subtitle">{t('workspace.import.summary')}</span>
              <JobResultSummary result={runner.job.result} />
            </>
          )}
        </>
      )}
    </div>
  )
}
