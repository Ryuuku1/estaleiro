/**
 * pt-PT formatting helpers (§6): dates dd/MM/yyyy, decimal comma, € currency,
 * and the MS Project pt-PT link notation used in the Predecessoras column,
 * exports and PDFs (FS plain id, SS "II", FF "CC", SF "IC", lag "+15 d").
 */

export type LinkType = 'FS' | 'SS' | 'FF' | 'SF'

const dateFormatter = new Intl.DateTimeFormat('pt-PT', {
  day: '2-digit',
  month: '2-digit',
  year: 'numeric',
})

const dayMonthFormatter = new Intl.DateTimeFormat('pt-PT', {
  day: '2-digit',
  month: '2-digit',
})

const currencyFormatter = new Intl.NumberFormat('pt-PT', {
  style: 'currency',
  currency: 'EUR',
})

const numberFormatters = new Map<number, Intl.NumberFormat>()

function numberFormatter(decimals: number): Intl.NumberFormat {
  let formatter = numberFormatters.get(decimals)
  if (!formatter) {
    formatter = new Intl.NumberFormat('pt-PT', {
      minimumFractionDigits: decimals,
      maximumFractionDigits: decimals,
    })
    numberFormatters.set(decimals, formatter)
  }
  return formatter
}

/** dd/MM/yyyy */
export function formatDate(date: Date): string {
  return dateFormatter.format(date)
}

/** dd/MM (time-scale headers) */
export function formatDayMonth(date: Date): string {
  return dayMonthFormatter.format(date)
}

/** Decimal comma, thousands separator per pt-PT. */
export function formatNumber(value: number, decimals = 2): string {
  return numberFormatter(decimals).format(value)
}

/** € with pt-PT conventions, e.g. "1 234,56 €". */
export function formatCurrency(value: number): string {
  return currencyFormatter.format(value)
}

/** "90 d" / "1,5 d" — durations in dias corridos. */
export function formatDurationDays(days: number): string {
  return `${formatNumber(days, Number.isInteger(days) ? 0 : 1)} d`
}

/** Parses "yyyy-MM-dd" as a local date (no timezone surprises). */
export function parseIsoDate(iso: string): Date {
  const [year, month, day] = iso.split('-').map(Number)
  return new Date(year, month - 1, day)
}

export function addDays(date: Date, days: number): Date {
  const result = new Date(date)
  result.setDate(result.getDate() + days)
  return result
}

/** MS Project pt-PT link-type notation. FS is implicit (plain id). */
const linkNotation: Record<LinkType, string> = {
  FS: '',
  SS: 'II',
  FF: 'CC',
  SF: 'IC',
}

/** e.g. (5, 'SS', 15) → "5II+15 d"; (7, 'FS', 0) → "7"; (9, 'FF', -3) → "9CC-3 d". */
export function formatLink(predId: number, type: LinkType, lagDays = 0): string {
  const lag = lagDays === 0 ? '' : `${lagDays > 0 ? '+' : ''}${formatNumber(lagDays, 0)} d`
  return `${predId}${linkNotation[type]}${lag}`
}

export interface PredecessorLink {
  predId: number
  type: LinkType
  lagDays: number
}

/** Joins links with ";" — the pt-PT MS Project list separator. */
export function formatPredecessors(links: readonly PredecessorLink[]): string {
  return links.map((link) => formatLink(link.predId, link.type, link.lagDays)).join(';')
}
