import { useState } from 'react'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useTranslation } from 'react-i18next'
import {
  applyTemplate,
  extractDurationTemplate,
  listDurationTemplates,
  matchTemplate,
  type PlanDto,
  type TaskDto,
} from '../../lib/estaleiro-api'
import { JobProgress } from './JobProgress'
import { useJobRunner } from './useJobRunner'

interface EditableMatch {
  templateChapter: string
  taskId: number | null
  confidence: number
}

/**
 * PT-tipo duration templates: list, extract from a file (async job), match
 * template chapters against the plan (editable) and apply the windows.
 */
export function TemplatePanel({
  revisionId,
  chapters,
  onPlan,
}: {
  revisionId: string
  chapters: TaskDto[]
  onPlan: (plan: PlanDto) => void
}) {
  const { t } = useTranslation()
  const queryClient = useQueryClient()

  const [templateId, setTemplateId] = useState('')
  const [matches, setMatches] = useState<EditableMatch[] | null>(null)
  const [extractName, setExtractName] = useState('')
  const [extractFile, setExtractFile] = useState<File | null>(null)
  const extractRunner = useJobRunner()

  const templates = useQuery({
    queryKey: ['duration-templates'],
    queryFn: listDurationTemplates,
  })

  const match = useMutation({
    mutationFn: () => matchTemplate(revisionId, templateId),
    onSuccess: (result) => {
      setMatches(
        result.matches.map((item) => ({
          templateChapter: item.templateChapter,
          taskId: item.taskId ?? null,
          confidence: item.confidence,
        })),
      )
    },
  })

  const apply = useMutation({
    mutationFn: () =>
      applyTemplate(
        revisionId,
        templateId,
        (matches ?? []).flatMap((item) =>
          item.taskId === null
            ? []
            : [{ templateChapter: item.templateChapter, taskId: item.taskId }],
        ),
      ),
    onSuccess: (plan) => {
      setMatches(null)
      onPlan(plan)
    },
  })

  async function handleExtract() {
    if (!extractFile || !extractName.trim()) return
    const job = await extractRunner.run(() =>
      extractDurationTemplate(extractFile, extractName.trim()),
    )
    if (job?.status === 'done') {
      setExtractName('')
      setExtractFile(null)
      await queryClient.invalidateQueries({ queryKey: ['duration-templates'] })
    }
  }

  function setMatchTask(templateChapter: string, taskId: number | null) {
    setMatches(
      (previous) =>
        previous?.map((item) =>
          item.templateChapter === templateChapter ? { ...item, taskId } : item,
        ) ?? null,
    )
  }

  const selected = templates.data?.find((template) => template.id === templateId)
  const mutationError = match.error ?? apply.error

  return (
    <div className="panel-body">
      {templates.isPending && <p className="muted">{t('common.loading')}</p>}
      {templates.isError && <p className="feedback error">{t('common.error')}</p>}
      {templates.isSuccess && templates.data.length === 0 && (
        <p className="muted">{t('workspace.templates.empty')}</p>
      )}

      {templates.isSuccess && templates.data.length > 0 && (
        <>
          <label className="field">
            {t('workspace.templates.select')}
            <select
              value={templateId}
              onChange={(event) => {
                setTemplateId(event.target.value)
                setMatches(null)
              }}
            >
              <option value="">{t('workspace.templates.selectPlaceholder')}</option>
              {templates.data.map((template) => (
                <option key={template.id} value={template.id}>
                  {template.name}
                </option>
              ))}
            </select>
          </label>

          {selected && (
            <p className="muted">
              {t('workspace.templates.info', {
                days: selected.totalDays,
                chapters: selected.chapters.length,
              })}
            </p>
          )}

          <button
            type="button"
            disabled={templateId === '' || match.isPending}
            onClick={() => match.mutate()}
          >
            {t('workspace.templates.match')}
          </button>
        </>
      )}

      {matches !== null && (
        <>
          <table className="panel-table">
            <thead>
              <tr>
                <th>{t('workspace.templates.columns.templateChapter')}</th>
                <th>{t('workspace.templates.columns.planChapter')}</th>
                <th>{t('workspace.templates.columns.confidence')}</th>
              </tr>
            </thead>
            <tbody>
              {matches.map((item) => (
                <tr key={item.templateChapter}>
                  <td title={item.templateChapter}>{item.templateChapter}</td>
                  <td>
                    <select
                      value={item.taskId ?? ''}
                      onChange={(event) =>
                        setMatchTask(
                          item.templateChapter,
                          event.target.value === '' ? null : Number(event.target.value),
                        )
                      }
                    >
                      <option value="">{t('workspace.templates.noMatch')}</option>
                      {chapters.map((chapter) => (
                        <option key={chapter.id} value={chapter.id}>
                          {chapter.name}
                        </option>
                      ))}
                    </select>
                  </td>
                  <td className="confidence">{Math.round(item.confidence * 100)}%</td>
                </tr>
              ))}
            </tbody>
          </table>
          <button type="button" disabled={apply.isPending} onClick={() => apply.mutate()}>
            {t('workspace.templates.apply')}
          </button>
        </>
      )}

      {mutationError && (
        <p className="feedback error">
          {t('workspace.actions.error', { message: mutationError.message })}
        </p>
      )}

      <span className="panel-subtitle">{t('workspace.templates.extractTitle')}</span>
      <label className="field">
        {t('workspace.templates.extractName')}
        <input value={extractName} onChange={(event) => setExtractName(event.target.value)} />
      </label>
      <label className="field">
        {t('workspace.templates.extractFile')}
        <input
          type="file"
          accept=".mpp,.xml"
          onChange={(event) => setExtractFile(event.target.files?.[0] ?? null)}
        />
      </label>
      <button
        type="button"
        disabled={!extractFile || !extractName.trim() || extractRunner.running}
        onClick={() => void handleExtract()}
      >
        {t('workspace.templates.extractSubmit')}
      </button>

      {extractRunner.running && extractRunner.job && <JobProgress job={extractRunner.job} />}
      {extractRunner.error !== null && (
        <p className="feedback error">
          {t('workspace.templates.extractFailed', { message: extractRunner.error })}
        </p>
      )}
      {extractRunner.job?.status === 'done' && (
        <p className="feedback info">{t('workspace.templates.extractDone')}</p>
      )}
    </div>
  )
}
