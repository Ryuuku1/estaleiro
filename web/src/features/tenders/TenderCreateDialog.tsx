import { useState, type FormEvent } from 'react'
import { useMutation, useQueryClient } from '@tanstack/react-query'
import { useNavigate } from '@tanstack/react-router'
import { useTranslation } from 'react-i18next'
import { createTender, type PrazoKind, type TenderInput } from '../../lib/estaleiro-api'

interface FormState {
  reference: string
  title: string
  donoDaObra: string
  municipality: string
  prazoDays: string
  prazoKind: PrazoKind
  proposalDeadline: string
  adjudicacao: string
  consignacao: string
  pssApproval: string
}

const emptyForm: FormState = {
  reference: '',
  title: '',
  donoDaObra: '',
  municipality: '',
  prazoDays: '',
  prazoKind: 'corridos',
  proposalDeadline: '',
  adjudicacao: '',
  consignacao: '',
  pssApproval: '',
}

function toInput(form: FormState): TenderInput {
  return {
    reference: form.reference.trim(),
    title: form.title.trim(),
    donoDaObra: form.donoDaObra.trim() || null,
    municipality: form.municipality.trim() || null,
    prazoDays: Number(form.prazoDays),
    prazoKind: form.prazoKind,
    proposalDeadline: form.proposalDeadline || null,
    adjudicacao: form.adjudicacao || null,
    consignacao: form.consignacao || null,
    pssApproval: form.pssApproval || null,
  }
}

export function TenderCreateDialog({ onClose }: { onClose: () => void }) {
  const { t } = useTranslation()
  const navigate = useNavigate()
  const queryClient = useQueryClient()
  const [form, setForm] = useState<FormState>(emptyForm)

  const create = useMutation({
    mutationFn: createTender,
    onSuccess: async (tender) => {
      await queryClient.invalidateQueries({ queryKey: ['tenders'] })
      onClose()
      void navigate({ to: '/tenders/$tenderId', params: { tenderId: tender.id } })
    },
  })

  function set<K extends keyof FormState>(key: K, value: FormState[K]) {
    setForm((previous) => ({ ...previous, [key]: value }))
  }

  function handleSubmit(event: FormEvent) {
    event.preventDefault()
    if (create.isPending) return
    create.mutate(toInput(form))
  }

  return (
    <div className="dialog-overlay" onClick={onClose}>
      <div className="dialog" onClick={(event) => event.stopPropagation()}>
        <h2>{t('tenders.create.title')}</h2>
        <form onSubmit={handleSubmit}>
          <div className="form-grid">
            <label>
              {t('tenders.create.reference')}
              <input
                required
                value={form.reference}
                onChange={(event) => set('reference', event.target.value)}
              />
            </label>
            <label>
              {t('tenders.create.municipality')}
              <input
                value={form.municipality}
                onChange={(event) => set('municipality', event.target.value)}
              />
            </label>
            <label className="full">
              {t('tenders.create.tenderTitle')}
              <input
                required
                value={form.title}
                onChange={(event) => set('title', event.target.value)}
              />
            </label>
            <label className="full">
              {t('tenders.create.donoDaObra')}
              <input
                value={form.donoDaObra}
                onChange={(event) => set('donoDaObra', event.target.value)}
              />
            </label>
            <label>
              {t('tenders.create.prazoDays')}
              <input
                required
                type="number"
                min={1}
                value={form.prazoDays}
                onChange={(event) => set('prazoDays', event.target.value)}
              />
            </label>
            <label>
              {t('tenders.create.prazoKind')}
              <select
                value={form.prazoKind}
                onChange={(event) => set('prazoKind', event.target.value as PrazoKind)}
              >
                <option value="corridos">{t('tenders.prazoKind.corridos')}</option>
                <option value="uteis">{t('tenders.prazoKind.uteis')}</option>
              </select>
            </label>
            <label>
              {t('tenders.create.proposalDeadline')}
              <input
                type="date"
                value={form.proposalDeadline}
                onChange={(event) => set('proposalDeadline', event.target.value)}
              />
            </label>
            <label>
              {t('tenders.create.adjudicacao')}
              <input
                type="date"
                value={form.adjudicacao}
                onChange={(event) => set('adjudicacao', event.target.value)}
              />
            </label>
            <label>
              {t('tenders.create.consignacao')}
              <input
                type="date"
                value={form.consignacao}
                onChange={(event) => set('consignacao', event.target.value)}
              />
            </label>
            <label>
              {t('tenders.create.pssApproval')}
              <input
                type="date"
                value={form.pssApproval}
                onChange={(event) => set('pssApproval', event.target.value)}
              />
            </label>
          </div>

          {create.isError && (
            <p className="feedback error">
              {t('tenders.create.error', { message: create.error.message })}
            </p>
          )}

          <div className="dialog-actions">
            <button type="button" className="secondary" onClick={onClose}>
              {t('common.cancel')}
            </button>
            <button type="submit" disabled={create.isPending}>
              {create.isPending ? t('common.loading') : t('tenders.create.submit')}
            </button>
          </div>
        </form>
      </div>
    </div>
  )
}
