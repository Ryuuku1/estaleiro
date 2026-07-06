import { createContext, useContext } from 'react'
import type { Session, User } from '@supabase/supabase-js'

export interface AuthResult {
  error: string | null
  /** Sign-up only: true when email confirmation is pending (no session yet). */
  needsConfirmation?: boolean
}

export interface AuthState {
  /** False when VITE_SUPABASE_* env vars are absent — degrade, never crash. */
  configured: boolean
  /** True while the initial session is being restored. */
  loading: boolean
  session: Session | null
  user: User | null
  signIn(email: string, password: string): Promise<AuthResult>
  signUp(email: string, password: string): Promise<AuthResult>
  signOut(): Promise<void>
}

export const AuthContext = createContext<AuthState | null>(null)

export function useAuth(): AuthState {
  const value = useContext(AuthContext)
  if (!value) throw new Error('useAuth must be used within <AuthProvider>')
  return value
}
