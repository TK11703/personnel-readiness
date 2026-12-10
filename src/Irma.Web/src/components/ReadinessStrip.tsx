import { Link } from 'react-router-dom'
import { useDashboard } from '../api/dashboard'
import type { ReadinessStatus } from '../api/personnel'
import { formatTime } from '../format'
import { StatusGlyph } from './StatusGlyph'

/** Always-visible R/Y/G counts so the one number that matters is on every page. */
export function ReadinessStrip() {
  const { data, dataUpdatedAt } = useDashboard()
  if (!data) return null

  const items: [ReadinessStatus, number][] = [
    ['Red', data.counts.red],
    ['Yellow', data.counts.yellow],
    ['Green', data.counts.green],
  ]

  return (
    <div className="readiness-strip" role="group" aria-label="Readiness summary">
      {items.map(([status, count]) => (
        <Link
          key={status}
          to={`/personnel?status=${status}`}
          className={`readiness-strip__item${count > 0 && status === 'Red' ? ' readiness-strip__item--alert' : ''}`}
          aria-label={`${count} ${status}`}
        >
          <StatusGlyph status={status} />
          <span>{count}</span>
        </Link>
      ))}
      <span className="readiness-strip__asof">as of {formatTime(dataUpdatedAt)}</span>
    </div>
  )
}
