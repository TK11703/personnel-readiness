const WIDTHS = [92, 78, 85, 66, 88, 72]

/** Placeholder shaped like the content that is on its way; announces "Loading…" to screen readers. */
export function Loading({ variant = 'rows' }: { variant?: 'rows' | 'board' }) {
  return (
    <div role="status" aria-busy="true" className={`skeleton skeleton--${variant}`}>
      <span className="visually-hidden">Loading…</span>
      {variant === 'board' && (
        <>
          <span className="skeleton__block" aria-hidden="true" />
          <span className="skeleton__bar" aria-hidden="true" />
        </>
      )}
      {WIDTHS.map((width, index) => (
        <span
          key={index}
          className="skeleton__row"
          style={{ width: `${width}%` }}
          aria-hidden="true"
        />
      ))}
    </div>
  )
}
