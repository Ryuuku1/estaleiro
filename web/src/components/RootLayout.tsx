import { useTranslation } from 'react-i18next'
import { useQuery } from '@tanstack/react-query'
import { Link, Outlet, useNavigate } from '@tanstack/react-router'
import { useAuth } from '../features/auth/auth-context'
import { apiBaseUrl, getHealth } from '../lib/api'

export function RootLayout() {
  const { t, i18n } = useTranslation()
  const navigate = useNavigate()
  const { configured, user, signOut } = useAuth()
  const health = useQuery({
    queryKey: ['shell-health'],
    queryFn: getHealth,
    refetchInterval: 30_000,
    retry: 1,
  })

  async function handleSignOut() {
    await signOut()
    void navigate({ to: '/login' })
  }

  function toggleLanguage() {
    void i18n.changeLanguage(i18n.language === 'pt-PT' ? 'en' : 'pt-PT')
  }

  const apiState = health.isSuccess ? 'online' : health.isError ? 'offline' : 'checking'

  return (
    <div className="app">
      <aside className="app-sidebar">
        <Link to="/" className="brand-card">
          <span className="brand-mark">E</span>
          <span>
            <strong>{t('app.title')}</strong>
            <small>{t('app.subtitle')}</small>
          </span>
        </Link>

        <nav className="app-nav" aria-label={t('nav.primary')}>
          <Link to="/" activeOptions={{ exact: true }} activeProps={{ className: 'active' }}>
            <span className="nav-glyph">01</span>
            <span>{t('nav.dashboard')}</span>
          </Link>
          <Link to="/tenders" activeProps={{ className: 'active' }}>
            <span className="nav-glyph">02</span>
            <span>{t('nav.tenders')}</span>
          </Link>
          <Link to="/plan" activeProps={{ className: 'active' }}>
            <span className="nav-glyph">03</span>
            <span>{t('nav.plan')}</span>
          </Link>
        </nav>

        <div className="sidebar-health">
          <span className={`api-dot ${apiState}`} />
          <span>
            <strong>{t(`shell.api.${apiState}`)}</strong>
            <small>{apiBaseUrl}</small>
          </span>
        </div>
      </aside>

      <div className="app-body">
        <header className="app-topbar">
          <div>
            <span className="topbar-kicker">{t('shell.kicker')}</span>
            <strong>{t('shell.title')}</strong>
          </div>
          <div className="header-right">
            <button
              type="button"
              className="ghost"
              onClick={toggleLanguage}
              aria-label={t('lang.switch')}
            >
              {i18n.language === 'pt-PT' ? 'EN' : 'PT'}
            </button>
            {user ? (
              <>
                <span className="user-email">{user.email}</span>
                <button type="button" className="ghost" onClick={() => void handleSignOut()}>
                  {t('auth.signOut')}
                </button>
              </>
            ) : (
              <Link className="topbar-link" to="/login">
                {t('auth.signIn')}
              </Link>
            )}
          </div>
        </header>

        {!configured && <div className="notice banner">{t('auth.notConfigured')}</div>}

        <main className="app-main">
          <Outlet />
        </main>
      </div>
    </div>
  )
}
