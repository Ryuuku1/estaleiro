import { supabase } from './supabase'

/** Base URL of the Estaleiro API (Render in prod, `dotnet run` locally). */
export const apiBaseUrl = (import.meta.env.VITE_API_URL ?? 'http://localhost:5000').replace(
  /\/+$/,
  '',
)

/** RFC 9457 problem details body returned by the API on errors. */
export interface ProblemDetails {
  type?: string
  title?: string
  status?: number
  detail?: string
  [extension: string]: unknown
}

export class ApiError extends Error {
  readonly status: number
  /** Parsed ProblemDetails body when the API supplied one. */
  readonly problem: ProblemDetails | null

  constructor(status: number, message: string, problem: ProblemDetails | null = null) {
    super(message)
    this.name = 'ApiError'
    this.status = status
    this.problem = problem
  }
}

export async function getAccessToken(): Promise<string | null> {
  if (!supabase) return null
  const { data } = await supabase.auth.getSession()
  return data.session?.access_token ?? null
}

/**
 * Fetch wrapper for the Estaleiro API: prefixes `VITE_API_URL` and attaches
 * `Authorization: Bearer <supabase access_token>` when a session exists.
 */
export async function apiFetch<T>(path: string, init: RequestInit = {}): Promise<T> {
  const headers = new Headers(init.headers)
  headers.set('Accept', 'application/json')

  const token = await getAccessToken()
  if (token) headers.set('Authorization', `Bearer ${token}`)

  const response = await fetch(`${apiBaseUrl}${path}`, { ...init, headers })
  if (!response.ok) {
    let problem: ProblemDetails | null = null
    const errorType = response.headers.get('content-type') ?? ''
    if (errorType.includes('json')) {
      try {
        problem = (await response.json()) as ProblemDetails
      } catch {
        problem = null
      }
    }
    const message =
      problem?.detail ?? problem?.title ?? `${response.status} ${response.statusText}`
    throw new ApiError(response.status, message, problem)
  }

  const contentType = response.headers.get('content-type') ?? ''
  if (contentType.includes('application/json')) {
    return (await response.json()) as T
  }
  return (await response.text()) as unknown as T
}

export interface HealthResponse {
  status: string
}

/** Typed `/health` check; tolerates plain-text bodies ("Healthy"). */
export async function getHealth(): Promise<HealthResponse> {
  const result = await apiFetch<HealthResponse | string>('/health')
  return typeof result === 'string' ? { status: result || 'ok' } : result
}
