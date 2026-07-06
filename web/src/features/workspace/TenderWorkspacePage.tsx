import { useMemo, useRef, useState } from 'react'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useParams } from '@tanstack/react-router'
import { useTranslation } from 'react-i18next'
import { ApiError } from '../../lib/api'
import {
  distributePlan,
  getPlan,
  getTender,
  reorderTasks,
  schedulePlan,
  updateTask,
  validatePlan,
  type PlanDto,
  type TaskPatch,
  type ValidationFinding,
  type ValidationResult,
} from '../../lib/estaleiro-api'
import { GanttChart, type GanttApi } from '../gantt/GanttChart'
import { planToGanttModel } from '../gantt/model'
import { ExportPanel } from './ExportPanel'
import { ImportPanel } from './ImportPanel'
import { TemplatePanel } from './TemplatePanel'
import { WindowsPanel } from './WindowsPanel'
import './workspace.css'

/** yyyy-MM-dd of a local date (no UTC shift from toISOString). */
function localIsoDate(date: Date): string {
  const month = String(date.getMonth() + 1).padStart(2, '0')
  const day = String(date.getDate()).padStart(2, '0')
  return `${date.getFullYear()}-${month}-${day}`
}

function FindingRow({
  finding,
  onFocusTask,
}: {
  finding: ValidationFinding
  onFocusTask: (taskId: number) => void
}) {
  const { t } = useTranslation()
  const taskId = finding.taskId ?? null

  return (
    <li className={`finding ${finding.severity}`}>
      <span
        className="finding-icon"
        title={t(`workspace.validation.severity.${finding.severity}`)}
      >
        {finding.severity === 'error' ? '✕' : finding.severity === 'warning' ? '⚠' : 'ℹ'}
      </span>
      {taskId !== null ? (
        <button type="button" className="finding-link" onClick={() => onFocusTask(taskId)}>
          {finding.message}
        </button>
      ) : (
        <span>{finding.message}</span>
      )}
      <code className="finding-code">{finding.code}</code>
    </li>
  )
}

export function TenderWorkspacePage() {
  const { t } = useTranslation()
  const { tenderId } = useParams({ from: '/tenders/$tenderId' })
  const queryClient = useQueryClient()
  const ganttRef = useRef<GanttApi>(null)
  const [validation, setValidation] = useState<ValidationResult | null>(null)
  const [today] = useState(() => new Date())

  const tender = useQuery({
    queryKey: ['tenders', tenderId],
    queryFn: () => getTender(tenderId),
  })

  const planKey = ['tenders', tenderId, 'plan'] as const
  const plan = useQuery({
    queryKey: planKey,
    queryFn: async (): Promise<PlanDto | null> => {
      try {
        return await getPlan(tenderId)
      } catch (cause) {
        if (cause instanceof ApiError && cause.status === 404) return null
        throw cause
      }
    },
  })

  const planDto = plan.data ?? null
  const revisionId = planDto?.revisionId ?? null

  function setPlan(next: PlanDto) {
    queryClient.setQueryData(planKey, next)
  }

  function refreshPlan() {
    void queryClient.invalidateQueries({ queryKey: planKey })
  }

  const distribute = useMutation({
    mutationFn: (revision: string) => distributePlan(revision, 'leafCount'),
    onSuccess: setPlan,
  })
  const schedule = useMutation({
    mutationFn: (revision: string) => schedulePlan(revision),
    onSuccess: setPlan,
  })
  const validate = useMutation({
    mutationFn: (revision: string) => validatePlan(revision),
    onSuccess: setValidation,
  })
  const reorder = useMutation({
    mutationFn: (orderedIds: number[]) => reorderTasks(revisionId!, orderedIds),
    onSuccess: setPlan,
    onError: refreshPlan,
  })
  const editTask = useMutation({
    mutationFn: (input: { taskId: number; patch: TaskPatch }) =>
      updateTask(revisionId!, input.taskId, input.patch),
    onSettled: refreshPlan,
  })

  function handleReorder(orderedIds: number[]) {
    if (!planDto) return
    const byId = new Map(planDto.tasks.map((task) => [task.id, task]))
    const tasks = orderedIds
      .map((id, index) => {
        const task = byId.get(id)
        return task ? { ...task, orderIndex: index } : null
      })
      .filter((task): task is NonNullable<typeof task> => task !== null)
    setPlan({ ...planDto, tasks }) // optimistic; server response reconciles
    reorder.mutate(orderedIds)
  }

  function handleEditTask(taskId: number, patch: TaskPatch) {
    if (!planDto) return
    const tasks = planDto.tasks.map((task) =>
      task.id === taskId
        ? {
            ...task,
            ...(patch.name !== undefined ? { name: patch.name } : {}),
            ...(patch.durationDays !== undefined ? { durationDays: patch.durationDays } : {}),
            ...(patch.articleCode !== undefined ? { articleCode: patch.articleCode || null } : {}),
            ...(patch.unit !== undefined ? { unit: patch.unit || null } : {}),
            ...(patch.quantity !== undefined ? { quantity: patch.quantity } : {}),
          }
        : task,
    )
    setPlan({ ...planDto, tasks }) // optimistic; refetch reconciles dates/slack
    editTask.mutate({ taskId, patch })
  }

  const ganttModel = useMemo(
    () => (planDto ? planToGanttModel(planDto, today) : null),
    [planDto, today],
  )
  const chapters = useMemo(
    () => planDto?.tasks.filter((task) => task.isSummary) ?? [],
    [planDto],
  )

  if (tender.isPending || plan.isPending) {
    return <p className="page-status">{t('common.loading')}</p>
  }
  if (tender.isError) {
    return <p className="page-status error">{t('workspace.loadError')}</p>
  }
  if (plan.isError) {
    return <p className="page-status error">{t('workspace.planLoadError')}</p>
  }

  const actionError = distribute.error ?? schedule.error ?? validate.error
  const actionPending = distribute.isPending || schedule.isPending || validate.isPending
  const defaultProjectStart = planDto?.projectStart?.slice(0, 10) ?? localIsoDate(today)

  function focusTask(taskId: number) {
    ganttRef.current?.scrollToTask(taskId)
  }

  return (
    <div className="workspace">
      <div className="workspace-header">
        <h1>
          {tender.data.reference} — {tender.data.title}
        </h1>
        {planDto && (
          <span className="revision-badge">
            {t('workspace.revision', { number: planDto.revisionNumber })}
          </span>
        )}
        <span className={`status-badge ${tender.data.status}`}>
          {t(`tenders.status.${tender.data.status}`)}
        </span>
        {revisionId !== null && (
          <div className="workspace-actions">
            <button
              type="button"
              disabled={actionPending}
              onClick={() => distribute.mutate(revisionId)}
            >
              {t('workspace.actions.distribute')}
            </button>
            <button
              type="button"
              className="secondary"
              disabled={actionPending}
              onClick={() => schedule.mutate(revisionId)}
            >
              {t('workspace.actions.schedule')}
            </button>
            <button
              type="button"
              className="secondary"
              disabled={actionPending}
              onClick={() => validate.mutate(revisionId)}
            >
              {t('workspace.actions.validate')}
            </button>
            {validation && (
              <span
                className={`score-badge ${
                  validation.score >= 80 ? 'good' : validation.score >= 50 ? 'fair' : 'poor'
                }`}
              >
                {t('workspace.validation.score')}: {validation.score}
              </span>
            )}
          </div>
        )}
      </div>

      {actionError && (
        <p className="feedback error">
          {t('workspace.actions.error', { message: actionError.message })}
        </p>
      )}

      <div className="workspace-content">
        <aside className="workspace-sidebar">
          <details className="panel" open={planDto === null}>
            <summary>{t('workspace.panels.import')}</summary>
            <ImportPanel tenderId={tenderId} onImported={refreshPlan} />
          </details>

          {revisionId !== null && (
            <>
              <details className="panel">
                <summary>{t('workspace.panels.templates')}</summary>
                <TemplatePanel revisionId={revisionId} chapters={chapters} onPlan={setPlan} />
              </details>

              <details className="panel">
                <summary>{t('workspace.panels.windows')}</summary>
                <WindowsPanel
                  revisionId={revisionId}
                  chapters={chapters}
                  onChanged={refreshPlan}
                />
              </details>

              <details className="panel" open={validation !== null}>
                <summary>{t('workspace.panels.validation')}</summary>
                <div className="panel-body">
                  {validation === null ? (
                    <p className="muted">{t('workspace.validation.empty')}</p>
                  ) : validation.findings.length === 0 ? (
                    <p className="muted">{t('workspace.validation.noFindings')}</p>
                  ) : (
                    <ul className="findings">
                      {validation.findings.map((finding, index) => (
                        <FindingRow
                          key={`${finding.code}:${finding.taskId ?? 'plan'}:${index}`}
                          finding={finding}
                          onFocusTask={focusTask}
                        />
                      ))}
                    </ul>
                  )}
                </div>
              </details>

              <details className="panel">
                <summary>{t('workspace.panels.export')}</summary>
                <ExportPanel
                  revisionId={revisionId}
                  defaultProjectStart={defaultProjectStart}
                />
              </details>
            </>
          )}
        </aside>

        <div className="workspace-main">
          {ganttModel ? (
            <GanttChart
              model={ganttModel}
              apiRef={ganttRef}
              editable
              onReorder={handleReorder}
              onEditTask={handleEditTask}
            />
          ) : (
            <div className="workspace-empty">
              <p>{t('workspace.noPlan')}</p>
              <p className="muted">{t('workspace.noPlanHint')}</p>
            </div>
          )}
        </div>
      </div>
    </div>
  )
}
