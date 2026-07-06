import { redirect } from '@tanstack/react-router'
import { supabase } from '../../lib/supabase'

/**
 * Route guard: redirects unauthenticated users to /login.
 * When Supabase env vars are absent the guard degrades to a no-op — the
 * RootLayout shows a visible "Supabase não configurado" notice instead, so CI
 * builds and previews keep working.
 */
export async function requireAuth(): Promise<void> {
  if (!supabase) return
  const { data } = await supabase.auth.getSession()
  if (!data.session) {
    throw redirect({ to: '/login' })
  }
}
