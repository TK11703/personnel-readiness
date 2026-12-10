import type { ReadinessStatus } from '../api/personnel'
import { StatusGlyph } from './StatusGlyph'

/** Status is always shown as a shape and text so it is not conveyed by color alone. */
export function StatusBadge({ status }: { status: ReadinessStatus }) {
  return (
    <span className={`status-badge status-badge--${status}`} aria-label={`Status: ${status}`}>
      <StatusGlyph status={status} />
      {status}
    </span>
  )
}
