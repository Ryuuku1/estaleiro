import { supabase } from './supabase'

/** Base URL of the Estaleiro API (Render in prod, `dotnet run` locally). */
export const apiBaseUrl = (import.meta.env.VITE_API_URL ?? 'http://localhost:5000').replace(
  /\/+$/,
  '',
)

export class ApiError extends Error {
  readonly status: number

  constructor(status: number, message: string) {
    super(message)
    this.name = 'ApiError'
    this.status = status
  }
}

async function getAccessToken(): Promise<string | null> {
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
    throw new ApiError(response.status, `${response.status} ${response.statusText}`)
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
