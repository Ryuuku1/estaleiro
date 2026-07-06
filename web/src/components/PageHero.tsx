import type { CSSProperties, ReactNode } from 'react'

interface HeroStat {
  label: string
  value: ReactNode
  tone?: 'good' | 'fair' | 'poor'
}

export function PageHero({
  kicker,
  title,
  description,
  image = '/theme/plan-command-center.png',
  actions,
  meta,
  stats = [],
}: {
  kicker: string
  title: ReactNode
  description?: ReactNode
  image?: string
  actions?: ReactNode
  meta?: ReactNode
  stats?: HeroStat[]
}) {
  return (
    <section
      className="page-hero"
      style={{ '--hero-image': `url(${image})` } as CSSProperties}
    >
      <div className="page-hero-copy">
        <span className="workspace-kicker">{kicker}</span>
        <h1>{title}</h1>
        {description && <p>{description}</p>}
        {meta && <div className="page-hero-meta">{meta}</div>}
      </div>
      {(stats.length > 0 || actions) && (
        <div className="page-hero-side">
          {stats.length > 0 && (
            <div className="page-hero-stats">
              {stats.map((stat) => (
                <div key={stat.label} className={`hero-stat ${stat.tone ?? ''}`.trim()}>
                  <span>{stat.label}</span>
                  <strong>{stat.value}</strong>
                </div>
              ))}
            </div>
          )}
          {actions && <div className="page-hero-actions">{actions}</div>}
        </div>
      )}
    </section>
  )
}
