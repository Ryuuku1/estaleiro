import { useState } from 'react'
import { useQuery } from '@tanstack/react-query'
import { Link } from '@tanstack/react-router'
import { useTranslation } from 'react-i18next'
import { formatDate, parseIsoDate } from '../../lib/format'
import { listTenders, type TenderDto } from '../../lib/estaleiro-api'
import { TenderCreateDialog } from './TenderCreateDialog'
import './tenders.css'

function TenderRow({ tender }: { tender: TenderDto }) {
  const { t } = useTranslation()
  return (
    <tr>
      <td>
        <Link to="/tenders/$tenderId" params={{ tenderId: tender.id }}>
          {tender.reference}
        </Link>
      </td>
      <td>{tender.title}</td>
      <td>{tender.municipality ?? '—'}</td>
      <td>
        {tender.prazoDays} {t(`tenders.prazoKind.${tender.prazoKind}`)}
      </td>
      <td>
        <span className={`status-badge ${tender.status}`}>
          {t(`tenders.status.${tender.status}`)}
        </span>
      </td>
      <td>{formatDate(parseIsoDate(tender.createdAt.slice(0, 10)))}</td>
    </tr>
  )
}

export function TendersPage() {
  const { t } = useTranslation()
  const [createOpen, setCreateOpen] = useState(false)

  const tenders = useQuery({ queryKey: ['tenders'], queryFn: listTenders })

  return (
    <div className="tenders-page">
      <div className="tenders-header">
        <h1>{t('tenders.title')}</h1>
        <button type="button" onClick={() => setCreateOpen(true)}>
          {t('tenders.new')}
        </button>
      </div>

      {tenders.isPending && <p className="page-status">{t('common.loading')}</p>}
      {tenders.isError && <p className="page-status error">{t('tenders.loadError')}</p>}

      {tenders.isSuccess &&
        (tenders.data.length === 0 ? (
          <p className="page-status">{t('tenders.empty')}</p>
        ) : (
          <table className="tenders-table">
            <thead>
              <tr>
                <th>{t('tenders.columns.reference')}</th>
                <th>{t('tenders.columns.title')}</th>
                <th>{t('tenders.columns.municipality')}</th>
                <th>{t('tenders.columns.prazo')}</th>
                <th>{t('tenders.columns.status')}</th>
                <th>{t('tenders.columns.createdAt')}</th>
              </tr>
            </thead>
            <tbody>
              {tenders.data.map((tender) => (
                <TenderRow key={tender.id} tender={tender} />
              ))}
            </tbody>
          </table>
        ))}

      {createOpen && <TenderCreateDialog onClose={() => setCreateOpen(false)} />}
    </div>
  )
}
