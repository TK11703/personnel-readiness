import type { ReactNode } from 'react'
import { Link } from 'react-router-dom'

/** A short plain statement and, optionally, what to do about it. */
export function Empty({ title, children }: { title: string; children?: ReactNode }) {
  return (
    <div className="empty-state">
      <p className="empty-state__title">{title}</p>
      {children && <p className="empty-state__hint">{children}</p>}
    </div>
  )
}

/** A record that does not exist (removed, or a mistyped link). */
export function RecordNotFound({ what, to, label }: { what: string; to: string; label: string }) {
  return (
    <div className="empty-state empty-state--missing">
      <p className="empty-state__title">{what} not found.</p>
      <p className="empty-state__hint">
        It may have been removed, or the link is wrong. <Link to={to}>Back to {label}</Link>
      </p>
    </div>
  )
}

export function PageNotFound() {
  return (
    <section className="page-missing">
      <p className="page-missing__code" aria-hidden="true">
        404
      </p>
      <h1>Page not found</h1>
      <p>Nothing in IRMA lives at this address.</p>
      <p>
        <Link to="/" className="button btn--primary">
          Back to the dashboard
        </Link>
      </p>
    </section>
  )
}
