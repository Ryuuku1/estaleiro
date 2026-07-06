import { apiBaseUrl, apiFetch, getAccessToken } from './api'
import type { LinkType } from './format'

/**
 * Typed client for the Estaleiro REST contract (/api/v1). DTOs mirror the
 * backend contract verbatim: camelCase JSON, ISO dates, durations in DAYS
 * (working minutes / 480).
 */

const base = '/api/v1'

// ---------------------------------------------------------------------------
// DTOs
// ---------------------------------------------------------------------------

export type PrazoKind = 'corridos' | 'uteis'
export type TenderStatus = 'proposta' | 'adjudicada' | 'em_execucao' | 'concluida'

export interface TenderDto {
  id: string
  reference: string
  title: string
  donoDaObra?: string | null
  municipality?: string | null
  prazoDays: number
  prazoKind: PrazoKind
  contractPrice?: number | null
  proposalDeadline?: string | null
  adjudicacao?: string | null
  consignacao?: string | null
  pssApproval?: string | null
  status: TenderStatus
  /** Computed = max(consignacao, pssApproval) per FR-1.2. */
  executionStart?: string | null
  createdAt: string
}

/** Editable tender fields (POST /tenders and PUT /tenders/{id}). */
export interface TenderInput {
  reference: string
  title: string
  donoDaObra?: string | null
  municipality?: string | null
  prazoDays: number
  prazoKind: PrazoKind
  contractPrice?: number | null
  proposalDeadline?: string | null
  adjudicacao?: string | null
  consignacao?: string | null
  pssApproval?: string | null
  status?: TenderStatus
}

export interface TaskDto {
  /** MS Project-style document-order ID. */
  id: number
  uid: string
  parentId?: number | null
  outlineLevel: number
  orderIndex: number
  name: string
  articleCode?: string | null
  quantity?: number | null
  unit?: string | null
  unitPrice?: number | null
  totalPrice?: number | null
  durationDays: number
  isMilestone: boolean
  isSummary: boolean
  pinned: boolean
  startDay?: number | null
  finishDay?: number | null
  totalSlackDays?: number | null
  isCritical: boolean
  windowStartDay?: number | null
  windowDurationDays?: number | null
}

export interface LinkDto {
  predecessorId: number
  successorId: number
  type: LinkType
  lagDays: number
}

export interface PlanDto {
  revisionId: string
  revisionNumber: number
  cause: string
  projectStart?: string | null
  tasks: TaskDto[]
  links: LinkDto[]
}

export type FindingSeverity = 'error' | 'warning' | 'info'

export interface ValidationFinding {
  severity: FindingSeverity
  code: string
  message: string
  taskId?: number | null
}

export interface ValidationResult {
  score: number
  findings: ValidationFinding[]
}

export type JobStatus = 'queued' | 'running' | 'done' | 'failed'

export interface JobArtifact {
  fileName: string
  downloadUrl?: string | null
}

export interface JobDto {
  id: string
  type: string
  status: JobStatus
  progress: number
  error?: string | null
  artifact?: JobArtifact | null
  result?: Record<string, unknown> | null
}

export interface JobAccepted {
  jobId: string
}

export interface TemplateLinkDto {
  predecessorName: string
  type: LinkType
  lagDays: number
}

export interface TemplateChapterDto {
  name: string
  startDay: number
  durationDays: number
  links: TemplateLinkDto[]
}

export interface DurationTemplateDto {
  id: string
  name: string
  totalDays: number
  chapters: TemplateChapterDto[]
}

export interface TemplateMatchDto {
  templateChapter: string
  taskId?: number | null
  taskName?: string | null
  confidence: number
}

export interface TemplateMatchResult {
  matches: TemplateMatchDto[]
}

export interface BoqMapping {
  articleColumn: string
  descriptionColumn: string
  unitColumn?: string
  quantityColumn?: string
  unitPriceColumn?: string
  headerRow: number
}

export type ExportFormat = 'mspdi' | 'pdf'
export type ExportProfile = 'house' | 'tipo'

export interface ExportRequest {
  format: ExportFormat
  profile: ExportProfile
  /** ISO date (yyyy-MM-dd). */
  projectStart: string
}

// ---------------------------------------------------------------------------
// Request helpers
// ---------------------------------------------------------------------------

function jsonInit(method: string, body?: unknown): RequestInit {
  return {
    method,
    headers: body === undefined ? undefined : { 'Content-Type': 'application/json' },
    body: body === undefined ? undefined : JSON.stringify(body),
  }
}

// ---------------------------------------------------------------------------
// Tenders
// ---------------------------------------------------------------------------

export function listTenders(): Promise<TenderDto[]> {
  return apiFetch<TenderDto[]>(`${base}/tenders`)
}

export function createTender(input: TenderInput): Promise<TenderDto> {
  return apiFetch<TenderDto>(`${base}/tenders`, jsonInit('POST', input))
}

export function getTender(tenderId: string): Promise<TenderDto> {
  return apiFetch<TenderDto>(`${base}/tenders/${tenderId}`)
}

export function updateTender(tenderId: string, input: TenderInput): Promise<TenderDto> {
  return apiFetch<TenderDto>(`${base}/tenders/${tenderId}`, jsonInit('PUT', input))
}

export async function deleteTender(tenderId: string): Promise<void> {
  await apiFetch<unknown>(`${base}/tenders/${tenderId}`, { method: 'DELETE' })
}

// ---------------------------------------------------------------------------
// Plan
// ---------------------------------------------------------------------------

export function getPlan(tenderId: string): Promise<PlanDto> {
  return apiFetch<PlanDto>(`${base}/tenders/${tenderId}/plan`)
}

export async function putChapterWindow(
  revisionId: string,
  taskId: number,
  window: { startDay: number; durationDays: number },
): Promise<void> {
  await apiFetch<unknown>(
    `${base}/plan/revisions/${revisionId}/chapters/${taskId}/window`,
    jsonInit('PUT', window),
  )
}

export async function deleteChapterWindow(revisionId: string, taskId: number): Promise<void> {
  await apiFetch<unknown>(`${base}/plan/revisions/${revisionId}/chapters/${taskId}/window`, {
    method: 'DELETE',
  })
}

export function distributePlan(
  revisionId: string,
  weightStrategy: 'leafCount' = 'leafCount',
): Promise<PlanDto> {
  return apiFetch<PlanDto>(
    `${base}/plan/revisions/${revisionId}/distribute`,
    jsonInit('POST', { weightStrategy }),
  )
}

export function schedulePlan(revisionId: string): Promise<PlanDto> {
  return apiFetch<PlanDto>(`${base}/plan/revisions/${revisionId}/schedule`, jsonInit('POST'))
}

export function validatePlan(revisionId: string): Promise<ValidationResult> {
  return apiFetch<ValidationResult>(
    `${base}/plan/revisions/${revisionId}/validate`,
    jsonInit('POST'),
  )
}

export interface TaskPatch {
  name?: string
  durationDays?: number
  startDay?: number
  pinned?: boolean
  articleCode?: string
  quantity?: number
  unit?: string
  unitPrice?: number
}

export function updateTask(
  revisionId: string,
  taskId: number,
  patch: TaskPatch,
): Promise<TaskDto> {
  return apiFetch<TaskDto>(
    `${base}/plan/revisions/${revisionId}/tasks/${taskId}`,
    jsonInit('PUT', patch),
  )
}

/** Persists a new document order (drag / move up-down). orderedIds = full task order. */
export function reorderTasks(revisionId: string, orderedIds: number[]): Promise<PlanDto> {
  return apiFetch<PlanDto>(
    `${base}/plan/revisions/${revisionId}/reorder`,
    jsonInit('POST', { orderedIds }),
  )
}

export function createLink(revisionId: string, link: LinkDto): Promise<LinkDto> {
  return apiFetch<LinkDto>(`${base}/plan/revisions/${revisionId}/links`, jsonInit('POST', link))
}

export async function deleteLink(
  revisionId: string,
  key: { predecessorId: number; successorId: number; type: LinkType },
): Promise<void> {
  const query = new URLSearchParams({
    predecessorId: String(key.predecessorId),
    successorId: String(key.successorId),
    type: key.type,
  })
  await apiFetch<unknown>(`${base}/plan/revisions/${revisionId}/links?${query.toString()}`, {
    method: 'DELETE',
  })
}

// ---------------------------------------------------------------------------
// Imports / templates / export (multipart + jobs)
// ---------------------------------------------------------------------------

export function importProjectFile(tenderId: string, file: File): Promise<JobAccepted> {
  const form = new FormData()
  form.append('file', file)
  return apiFetch<JobAccepted>(`${base}/tenders/${tenderId}/imports/project-file`, {
    method: 'POST',
    body: form,
  })
}

export function importBoq(
  tenderId: string,
  file: File,
  mapping: BoqMapping,
): Promise<JobAccepted> {
  const form = new FormData()
  form.append('file', file)
  form.append('mapping', JSON.stringify(mapping))
  return apiFetch<JobAccepted>(`${base}/tenders/${tenderId}/imports/boq`, {
    method: 'POST',
    body: form,
  })
}

export function extractDurationTemplate(file: File, name: string): Promise<JobAccepted> {
  const form = new FormData()
  form.append('file', file)
  form.append('name', name)
  return apiFetch<JobAccepted>(`${base}/duration-templates/extract`, {
    method: 'POST',
    body: form,
  })
}

export function listDurationTemplates(): Promise<DurationTemplateDto[]> {
  return apiFetch<DurationTemplateDto[]>(`${base}/duration-templates`)
}

export function matchTemplate(
  revisionId: string,
  templateId: string,
): Promise<TemplateMatchResult> {
  return apiFetch<TemplateMatchResult>(
    `${base}/plan/revisions/${revisionId}/template-match`,
    jsonInit('POST', { templateId }),
  )
}

export function applyTemplate(
  revisionId: string,
  templateId: string,
  matches: Array<{ templateChapter: string; taskId: number }>,
): Promise<PlanDto> {
  return apiFetch<PlanDto>(
    `${base}/plan/revisions/${revisionId}/apply-template`,
    jsonInit('POST', { templateId, matches }),
  )
}

export function exportPlan(revisionId: string, request: ExportRequest): Promise<JobAccepted> {
  return apiFetch<JobAccepted>(
    `${base}/plan/revisions/${revisionId}/export`,
    jsonInit('POST', request),
  )
}

// ---------------------------------------------------------------------------
// Jobs
// ---------------------------------------------------------------------------

export function getJob(jobId: string): Promise<JobDto> {
  return apiFetch<JobDto>(`${base}/jobs/${jobId}`)
}

const JOB_POLL_INTERVAL_MS = 1000

function delay(ms: number): Promise<void> {
  return new Promise((resolve) => setTimeout(resolve, ms))
}

/**
 * Polls GET /jobs/{id} every second until the job reaches a terminal status
 * ('done' or 'failed') and resolves with the final JobDto. Callers decide how
 * to surface failures (job.status === 'failed', job.error).
 */
export async function pollJob(
  jobId: string,
  onProgress?: (job: JobDto) => void,
): Promise<JobDto> {
  for (;;) {
    const job = await getJob(jobId)
    onProgress?.(job)
    if (job.status === 'done' || job.status === 'failed') {
      return job
    }
    await delay(JOB_POLL_INTERVAL_MS)
  }
}

/**
 * Downloads a job artifact as a Blob via GET /jobs/{id}/artifact with the
 * bearer header (fallback when artifact.downloadUrl is absent).
 */
export async function downloadJobArtifact(jobId: string): Promise<Blob> {
  const headers = new Headers()
  const token = await getAccessToken()
  if (token) headers.set('Authorization', `Bearer ${token}`)

  const response = await fetch(`${apiBaseUrl}${base}/jobs/${jobId}/artifact`, { headers })
  if (!response.ok) {
    throw new Error(`${response.status} ${response.statusText}`)
  }
  return response.blob()
}
