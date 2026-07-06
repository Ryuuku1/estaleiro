import { useQuery } from '@tanstack/react-query'
import { useTranslation } from 'react-i18next'
import { Link } from '@tanstack/react-router'
import { apiBaseUrl, getHealth } from '../../lib/api'
import { useAuth } from '../auth/auth-context'

export function DashboardPage() {
  const { t } = useTranslation()
  const { user } = useAuth()

  const health = useQuery({
    queryKey: ['health'],
    queryFn: getHealth,
    refetchInterval: 30_000,
    retry: 1,
  })

  return (
    <div className="dashboard">
      <h1>{t('dashboard.title')}</h1>
      {user && <p className="muted">{t('dashboard.signedInAs', { email: user.email })}</p>}
      <p className="muted">{t('dashboard.placeholder')}</p>

      <section className="card">
        <h2>{t('dashboard.apiHealth')}</h2>
        <p>
          {health.isPending && (
            <span className="health checking">{t('dashboard.checking')}</span>
          )}
          {health.isError && <span className="health error">{t('dashboard.unreachable')}</span>}
          {health.isSuccess && (
            <span className="health ok">
              {t('dashboard.healthy', { status: health.data.status })}
            </span>
          )}
        </p>
        <p className="muted">
          {t('dashboard.apiUrl')}: <code>{apiBaseUrl}</code>
        </p>
      </section>

      <p>
        <Link to="/plan">{t('dashboard.openPlan')}</Link>
      </p>
    </div>
  )
}
