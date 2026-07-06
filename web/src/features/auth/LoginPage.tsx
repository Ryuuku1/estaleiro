import { useState, type FormEvent } from 'react'
import { useTranslation } from 'react-i18next'
import { Navigate, useNavigate } from '@tanstack/react-router'
import { useAuth } from './auth-context'

interface Feedback {
  kind: 'error' | 'info'
  text: string
}

export function LoginPage() {
  const { t } = useTranslation()
  const navigate = useNavigate()
  const { configured, loading, session, signIn, signUp } = useAuth()

  const [email, setEmail] = useState('')
  const [password, setPassword] = useState('')
  const [busy, setBusy] = useState(false)
  const [feedback, setFeedback] = useState<Feedback | null>(null)

  if (session) return <Navigate to="/" />

  if (!configured) {
    return (
      <section className="card auth-card">
        <h1>{t('auth.title')}</h1>
        <p className="notice">{t('auth.notConfigured')}</p>
      </section>
    )
  }

  if (loading) return <p className="page-status">{t('common.loading')}</p>

  async function handleSignIn(event: FormEvent) {
    event.preventDefault()
    setBusy(true)
    setFeedback(null)
    const { error } = await signIn(email, password)
    setBusy(false)
    if (error) {
      setFeedback({ kind: 'error', text: t('auth.errorPrefix', { message: error }) })
    } else {
      void navigate({ to: '/' })
    }
  }

  async function handleSignUp() {
    setBusy(true)
    setFeedback(null)
    const { error, needsConfirmation } = await signUp(email, password)
    setBusy(false)
    if (error) {
      setFeedback({ kind: 'error', text: t('auth.errorPrefix', { message: error }) })
    } else if (needsConfirmation) {
      setFeedback({ kind: 'info', text: t('auth.signUpPending') })
    } else {
      void navigate({ to: '/' })
    }
  }

  return (
    <section className="card auth-card">
      <h1>{t('auth.title')}</h1>
      <form onSubmit={handleSignIn}>
        <label>
          {t('auth.email')}
          <input
            type="email"
            value={email}
            onChange={(event) => setEmail(event.target.value)}
            autoComplete="email"
            required
          />
        </label>
        <label>
          {t('auth.password')}
          <input
            type="password"
            value={password}
            onChange={(event) => setPassword(event.target.value)}
            autoComplete="current-password"
            required
            minLength={6}
          />
        </label>
        {feedback && <p className={`feedback ${feedback.kind}`}>{feedback.text}</p>}
        <div className="auth-actions">
          <button type="submit" disabled={busy}>
            {busy ? t('auth.busy') : t('auth.signIn')}
          </button>
          <button
            type="button"
            className="secondary"
            disabled={busy || email === '' || password === ''}
            onClick={() => void handleSignUp()}
          >
            {t('auth.signUp')}
          </button>
        </div>
      </form>
    </section>
  )
}
