import { StatusGlyph } from './StatusGlyph'
import { STATUSES, type Person, type ReadinessStatus } from '../api/personnel'

/** One-click choice of the new status; the change is confirmed (with an optional note) in the dialog. */
export function StatusPicker({
  person,
  onPick,
}: {
  person: Person
  onPick: (status: ReadinessStatus) => void
}) {
  return (
    <div
      role="group"
      aria-label={`Change status for ${person.displayName}`}
      className="status-picker"
    >
      {STATUSES.map((status) => (
        <button
          key={status}
          type="button"
          className="status-picker__button"
          aria-pressed={person.status === status}
          aria-label={`Set ${person.displayName} to ${status}`}
          title={`Set to ${status}`}
          onClick={() => {
            if (person.status !== status) onPick(status)
          }}
        >
          <StatusGlyph status={status} />
        </button>
      ))}
    </div>
  )
}
