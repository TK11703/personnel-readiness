interface Props {
  /** Any date in the month to show. */
  month: Date
  onMonthChange: (firstOfMonth: Date) => void
  headingId?: string
}

function Chevron({ direction }: { direction: 'left' | 'right' }) {
  return (
    <svg viewBox="0 0 16 16" width="16" height="16" aria-hidden="true" focusable="false">
      <path
        d={direction === 'left' ? 'M10 3 5 8l5 5' : 'M6 3l5 5-5 5'}
        fill="none"
        stroke="currentColor"
        strokeWidth="2"
      />
    </svg>
  )
}

export function MonthNav({ month, onMonthChange, headingId }: Props) {
  const year = month.getFullYear()
  const m = month.getMonth()
  const heading = new Date(year, m, 1).toLocaleDateString('en-US', {
    month: 'long',
    year: 'numeric',
  })

  return (
    <div className="month-nav">
      <button
        type="button"
        className="icon-button"
        aria-label="Previous month"
        onClick={() => onMonthChange(new Date(year, m - 1, 1))}
      >
        <Chevron direction="left" />
      </button>
      <h2 id={headingId}>{heading}</h2>
      <button
        type="button"
        className="icon-button"
        aria-label="Next month"
        onClick={() => onMonthChange(new Date(year, m + 1, 1))}
      >
        <Chevron direction="right" />
      </button>
      <button
        type="button"
        onClick={() => {
          const now = new Date()
          onMonthChange(new Date(now.getFullYear(), now.getMonth(), 1))
        }}
      >
        Today
      </button>
    </div>
  )
}
