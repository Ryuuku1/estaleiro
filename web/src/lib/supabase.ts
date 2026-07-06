import { createClient, type SupabaseClient } from '@supabase/supabase-js'

// AUTH ONLY (§6): the browser never touches the database or storage through
// supabase-js — every data call goes to the Estaleiro API with a bearer token.
const url = import.meta.env.VITE_SUPABASE_URL
const anonKey = import.meta.env.VITE_SUPABASE_ANON_KEY

/**
 * Null when VITE_SUPABASE_URL / VITE_SUPABASE_ANON_KEY are absent (CI builds,
 * previews). Consumers must degrade gracefully instead of crashing.
 */
export const supabase: SupabaseClient | null =
  url && anonKey
    ? createClient(url, anonKey, {
        auth: { persistSession: true, autoRefreshToken: true },
      })
    : null

export const isSupabaseConfigured = supabase !== null
