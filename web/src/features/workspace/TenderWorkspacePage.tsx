import { useMemo, useRef, useState } from 'react'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { Link, useParams } from '@tanstack/react-router'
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
import { LinksPanel } from './LinksPanel'
import { TemplatePanel } from './TemplatePanel'
import { WindowsPanel } from './WindowsPanel'
import { WorkspaceSummary } from './WorkspaceSummary'
import './workspace.css'

type PanelKey = 'import' | 'templates' | 'windows' | 'links' | 'validation' | 'export'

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
  const [activePanel, setActivePanel] = useState<PanelKey>('import')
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
    onSuccess: (next) => {
      setPlan(next)
      setActivePanel('windows')
    },
  })
  const schedule = useMutation({
    mutationFn: (revision: string) => schedulePlan(revision),
    onSuccess: setPlan,
  })
  const validate = useMutation({
    mutationFn: (revision: string) => validatePlan(revision),
    onSuccess: (result) => {
      setValidation(result)
      setActivePanel('validation')
    },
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
      {
        if (task.id !== taskId) return task
        const quantity = patch.quantity ?? task.quantity
        const unitPrice = patch.unitPrice ?? task.unitPrice
        const durationDays = patch.durationDays ?? task.durationDays
        const startDay = patch.startDay ?? task.startDay ?? 0
        return {
          ...task,
          ...(patch.name !== undefined ? { name: patch.name } : {}),
          ...(patch.durationDays !== undefined ? { durationDays } : {}),
          ...(patch.startDay !== undefined
            ? {
                startDay,
                finishDay: startDay + durationDays,
                isPinned: true,
              }
            : {}),
          ...(patch.articleCode !== undefined ? { articleCode: patch.articleCode || null } : {}),
          ...(patch.unit !== undefined ? { unit: patch.unit || null } : {}),
          ...(patch.quantity !== undefined ? { quantity } : {}),
          ...(patch.unitPrice !== undefined ? { unitPrice } : {}),
          ...(quantity != null && unitPrice != null
            ? { totalPrice: Math.round(quantity * unitPrice * 100) / 100 }
            : {}),
        }
      },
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
  const totalDays = useMemo(() => {
    const planDays =
      planDto?.tasks.reduce((max, task) => {
        const start = task.startDay ?? 0
        return Math.max(max, start + task.durationDays)
      }, 0) ?? 0
    return Math.ceil(Math.max(tender.data?.prazoDays ?? 0, planDays, 30))
  }, [planDto, tender.data?.prazoDays])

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
  const effectivePanel = revisionId === null ? 'import' : activePanel

  function focusTask(taskId: number) {
    ganttRef.current?.scrollToTask(taskId)
  }

  function renderPanel() {
    if (effectivePanel === 'import') {
      return <ImportPanel tenderId={tenderId} onImported={refreshPlan} />
    }
    if (revisionId === null || planDto === null) {
      return <ImportPanel tenderId={tenderId} onImported={refreshPlan} />
    }

    if (effectivePanel === 'templates') {
      return <TemplatePanel revisionId={revisionId} chapters={chapters} onPlan={setPlan} />
    }
    if (effectivePanel === 'windows') {
      return (
        <WindowsPanel
          revisionId={revisionId}
          chapters={chapters}
          totalDays={totalDays}
          onChanged={refreshPlan}
        />
      )
    }
    if (effectivePanel === 'links') {
      return (
        <LinksPanel
          revisionId={revisionId}
          tasks={planDto.tasks}
          links={planDto.links}
          onChanged={refreshPlan}
          onFocusTask={focusTask}
        />
      )
    }
    if (effectivePanel === 'validation') {
      return (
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
      )
    }
    return <ExportPanel revisionId={revisionId} defaultProjectStart={defaultProjectStart} />
  }

  return (
    <div className="workspace">
      <WorkspaceSummary tender={tender.data} plan={planDto} validation={validation} />

      <div className="workspace-actionbar">
        <Link className="button-link secondary-link" to="/tenders">
          {t('workspace.backToTenders')}
        </Link>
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
              <img src="/theme/workplan-studio.png" alt="" />
              <div>
                <p>{t('workspace.noPlan')}</p>
                <p className="muted">{t('workspace.noPlanHint')}</p>
                <button type="button" onClick={() => setActivePanel('import')}>
                  {t('workspace.panels.import')}
                </button>
              </div>
            </div>
          )}
        </div>

        <aside className="workspace-dock">
          <div className="workspace-tabs">
            {(
              [
                'import',
                'templates',
                'windows',
                'links',
                'validation',
                'export',
              ] satisfies PanelKey[]
            ).map((panel) => (
              <button
                key={panel}
                type="button"
                className={effectivePanel === panel ? 'active' : ''}
                disabled={revisionId === null && panel !== 'import'}
                onClick={() => setActivePanel(panel)}
              >
                {t(`workspace.panels.${panel}`)}
              </button>
            ))}
          </div>
          <section className="panel workspace-panel">
            <h2>{t(`workspace.panels.${effectivePanel}`)}</h2>
            {renderPanel()}
          </section>
        </aside>
      </div>
    </div>
  )
}
