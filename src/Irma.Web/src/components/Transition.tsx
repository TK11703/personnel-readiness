import type { ReadinessStatus } from '../api/personnel'
import { StatusGlyph } from './StatusGlyph'

/** "Green → Red", or "Added as Green" for a first entry, each status with its shape. */
export function Transition({
  previous,
  next,
}: {
  previous?: ReadinessStatus | null
  next: ReadinessStatus
}) {
  return (
    <span className="transition">
      {previous ? (
        <>
          <span className="transition__from">
            <StatusGlyph status={previous} />
            {previous}
          </span>{' '}
          <span className="transition__arrow" aria-hidden="true">
            →
          </span>{' '}
        </>
      ) : (
        'Added as '
      )}
      <span className="transition__to">
        <StatusGlyph status={next} />
        {next}
      </span>
    </span>
  )
}
