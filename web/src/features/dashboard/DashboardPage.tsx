import { useMemo } from 'react'
import { useQuery } from '@tanstack/react-query'
import { useTranslation } from 'react-i18next'
import { Link } from '@tanstack/react-router'
import { apiBaseUrl, getHealth } from '../../lib/api'
import { listTenders, type TenderStatus } from '../../lib/estaleiro-api'
import { useAuth } from '../auth/auth-context'

const statuses: readonly TenderStatus[] = ['proposta', 'adjudicada', 'em_execucao', 'concluida']

export function DashboardPage() {
  const { t } = useTranslation()
  const { user } = useAuth()

  const health = useQuery({
    queryKey: ['health'],
    queryFn: getHealth,
    refetchInterval: 30_000,
    retry: 1,
  })

  const tenders = useQuery({ queryKey: ['tenders'], queryFn: listTenders })

  const counts = useMemo(() => {
    const result = new Map<TenderStatus, number>(statuses.map((status) => [status, 0]))
    for (const tender of tenders.data ?? []) {
      result.set(tender.status, (result.get(tender.status) ?? 0) + 1)
    }
    return result
  }, [tenders.data])

  return (
    <div className="dashboard">
      <h1>{t('dashboard.title')}</h1>
      {user && <p className="muted">{t('dashboard.signedInAs', { email: user.email })}</p>}

      <section className="card">
        <h2>{t('dashboard.tendersByStatus')}</h2>
        {tenders.isPending && <p className="muted">{t('dashboard.checking')}</p>}
        {tenders.isError && <p className="health error">{t('dashboard.tendersError')}</p>}
        {tenders.isSuccess && (
          <div className="status-counts">
            {statuses.map((status) => (
              <div key={status} className="status-count">
                <span className="status-count-value">{counts.get(status) ?? 0}</span>
                <span className={`status-badge ${status}`}>
                  {t(`tenders.status.${status}`)}
                </span>
              </div>
            ))}
            <div className="status-count">
              <span className="status-count-value">{tenders.data.length}</span>
              <span className="muted">{t('dashboard.tendersTotal')}</span>
            </div>
          </div>
        )}
        <p>
          <Link to="/tenders">{t('dashboard.openTenders')}</Link>
        </p>
      </section>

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
