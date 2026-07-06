import { useTranslation } from 'react-i18next'
import { Link, Outlet, useNavigate } from '@tanstack/react-router'
import { useAuth } from '../features/auth/auth-context'

export function RootLayout() {
  const { t, i18n } = useTranslation()
  const navigate = useNavigate()
  const { configured, user, signOut } = useAuth()

  async function handleSignOut() {
    await signOut()
    void navigate({ to: '/login' })
  }

  function toggleLanguage() {
    void i18n.changeLanguage(i18n.language === 'pt-PT' ? 'en' : 'pt-PT')
  }

  return (
    <div className="app">
      <header className="app-header">
        <span className="brand">{t('app.title')}</span>
        <nav>
          <Link to="/" activeOptions={{ exact: true }} activeProps={{ className: 'active' }}>
            {t('nav.dashboard')}
          </Link>
          <Link to="/tenders" activeProps={{ className: 'active' }}>
            {t('nav.tenders')}
          </Link>
          <Link to="/plan" activeProps={{ className: 'active' }}>
            {t('nav.plan')}
          </Link>
        </nav>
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
            <Link to="/login">{t('auth.signIn')}</Link>
          )}
        </div>
      </header>

      {!configured && <div className="notice banner">{t('auth.notConfigured')}</div>}

      <main className="app-main">
        <Outlet />
      </main>
    </div>
  )
}
