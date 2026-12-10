import { useState, type FormEvent } from 'react'
import { STATUSES, useChangeStatus, type Person, type ReadinessStatus } from '../api/personnel'
import { Modal } from './Modal'
import { Transition } from './Transition'

const NOTE_LIMIT = 1000

export function ChangeStatusDialog({
  person,
  initialStatus,
  onChanged,
  onClose,
}: {
  person: Person
  initialStatus?: ReadinessStatus
  onChanged?: () => void
  onClose: () => void
}) {
  const [status, setStatus] = useState<ReadinessStatus>(initialStatus ?? person.status)
  const [note, setNote] = useState('')
  const change = useChangeStatus(person.id)

  const submit = (event: FormEvent) => {
    event.preventDefault()
    change.mutate(
      { status, note: note.trim() || null },
      {
        onSuccess: () => {
          onChanged?.()
          onClose()
        },
      },
    )
  }

  return (
    <Modal title={`Change status for ${person.displayName}`} onClose={onClose}>
      <form onSubmit={submit}>
        <p>
          <label htmlFor="change-status">Status</label>
          <select
            id="change-status"
            value={status}
            onChange={(e) => setStatus(e.target.value as ReadinessStatus)}
          >
            {STATUSES.map((s) => (
              <option key={s} value={s}>
                {s}
              </option>
            ))}
          </select>
          {status !== person.status && (
            <span className="dialog-preview">
              <Transition previous={person.status} next={status} />
            </span>
          )}
        </p>
        <p>
          <label htmlFor="change-note">Note</label>
          <textarea
            id="change-note"
            value={note}
            maxLength={NOTE_LIMIT}
            rows={3}
            onChange={(e) => setNote(e.target.value)}
          />
          <small>
            {note.length}/{NOTE_LIMIT}
          </small>
        </p>
        {change.isError && <p role="alert">Could not change the status. Try again.</p>}
        <div className="modal__actions">
          <button type="button" onClick={onClose}>
            Cancel
          </button>
          <button type="submit" disabled={change.isPending}>
            Save
          </button>
        </div>
      </form>
    </Modal>
  )
}
