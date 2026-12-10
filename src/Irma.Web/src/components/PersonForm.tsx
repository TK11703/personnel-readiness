import { useState, type FormEvent } from 'react'
import { ApiError } from '../api/client'
import {
  STATUSES,
  useCreatePerson,
  useLookupAddress,
  useRemovePerson,
  useUpdatePerson,
  type AddressMatch,
  type Person,
  type PersonInput,
  type ReadinessStatus,
} from '../api/personnel'
import { AddressMatchPicker } from './AddressMatchPicker'
import { addressErrorMessage } from './addressErrors'

interface Props {
  /** Omit to add a new person. */
  person?: Person
  onClose: () => void
  /** Called with the saved person; defaults to onClose. */
  onSaved?: (person: Person) => void
  /** Called after the person is removed; defaults to onClose. */
  onRemoved?: () => void
}

type Errors = Partial<Record<'name' | 'email', string>>

function validate(name: string, email: string): Errors {
  const errors: Errors = {}
  if (!name.trim()) errors.name = 'Name is required'
  if (!email.trim()) errors.email = 'Email is required'
  else if (!/^\S+@\S+\.\S+$/.test(email.trim())) errors.email = 'Enter a valid email'
  return errors
}

/**
 * The API only changes the stored address and coordinates when it receives a different address.
 * null keeps them (including coordinates of people who have no address), '' clears them.
 */
function addressToSend(typed: string, person?: Person): string | null {
  const trimmed = typed.trim()
  if (trimmed === (person?.address ?? '')) return person?.address ?? null
  return trimmed
}

export function PersonForm({ person, onClose, onSaved = onClose, onRemoved = onClose }: Props) {
  const [name, setName] = useState(person?.displayName ?? '')
  const [email, setEmail] = useState(person?.email ?? '')
  const [status, setStatus] = useState<ReadinessStatus>('Green')
  const [address, setAddress] = useState(person?.address ?? '')
  const [matches, setMatches] = useState<AddressMatch[] | null>(null)
  const [errors, setErrors] = useState<Errors>({})
  const [confirmingRemove, setConfirmingRemove] = useState(false)

  const create = useCreatePerson()
  const update = useUpdatePerson(person?.id ?? '')
  const remove = useRemovePerson(person?.id ?? '')
  const lookup = useLookupAddress()
  const save = person ? update : create

  const changeAddress = (value: string) => {
    setAddress(value)
    setMatches(null)
    lookup.reset()
  }

  const validateAddress = () => {
    lookup.mutate(
      { address: address.trim() },
      { onSuccess: (result) => setMatches(result.matches) },
    )
  }

  const chooseMatch = (match: AddressMatch) => {
    setAddress(match.formattedAddress)
    setMatches([match])
    save.reset()
    lookup.reset()
  }

  const submit = (event: FormEvent) => {
    event.preventDefault()
    const found = validate(name, email)
    setErrors(found)
    if (Object.keys(found).length > 0) return

    // Coordinates are never sent: the API derives them from the address.
    const input: PersonInput = {
      displayName: name.trim(),
      email: email.trim(),
      address: addressToSend(address, person),
      ...(person ? {} : { status }),
    }
    save.mutate(input, { onSuccess: onSaved })
  }

  const saveError =
    save.error instanceof ApiError && save.error.status === 409
      ? 'A person with this email already exists.'
      : (addressErrorMessage(save.error) ??
        (save.isError ? 'Could not save the person. Try again.' : null))

  const single = matches?.length === 1 ? matches[0] : null
  const candidates =
    matches && matches.length > 1
      ? matches
      : save.error instanceof ApiError && save.error.problem?.code === 'address_ambiguous'
        ? (save.error.problem.candidates ?? null)
        : null

  return (
    <form onSubmit={submit} noValidate className="form-card form-grid">
      <p className="form-note">
        <span aria-hidden="true">*</span> Required
      </p>
      <p className="field field--full field--required">
        <label htmlFor="person-name">Name</label>
        <input id="person-name" required value={name} onChange={(e) => setName(e.target.value)} />
        {errors.name && <span className="field-error">{errors.name}</span>}
      </p>
      <p className={person ? 'field field--full field--required' : 'field field--required'}>
        <label htmlFor="person-email">Email</label>
        <input
          id="person-email"
          type="email"
          required
          value={email}
          onChange={(e) => setEmail(e.target.value)}
        />
        {errors.email && <span className="field-error">{errors.email}</span>}
      </p>
      {!person && (
        <p className="field">
          <label htmlFor="person-status">Initial status</label>
          <select
            id="person-status"
            value={status}
            onChange={(e) => setStatus(e.target.value as ReadinessStatus)}
          >
            {STATUSES.map((s) => (
              <option key={s} value={s}>
                {s}
              </option>
            ))}
          </select>
        </p>
      )}
      <p className="field field--full">
        <label htmlFor="person-address">Address</label>
        <span className="input-action">
          <input
            id="person-address"
            value={address}
            onChange={(e) => changeAddress(e.target.value)}
          />
          <button
            type="button"
            onClick={validateAddress}
            disabled={!address.trim() || lookup.isPending}
          >
            Validate address
          </button>
        </span>
      </p>
      {single && (
        <p role="status">
          Matched address: {single.formattedAddress}. Coordinates (set from the address, not
          editable): {single.location.latitude}, {single.location.longitude}
        </p>
      )}
      {lookup.isError && (
        <p role="alert">
          {addressErrorMessage(lookup.error) ?? 'Could not validate the address. Try again.'}
        </p>
      )}
      {candidates && <AddressMatchPicker matches={candidates} onChoose={chooseMatch} />}

      {saveError && <p role="alert">{saveError}</p>}

      {confirmingRemove && person ? (
        <div className="confirm-panel">
          <p>Remove {person.displayName}? Status history is kept.</p>
          {remove.isError && <p role="alert">Could not remove the person. Try again.</p>}
          <button type="button" onClick={() => setConfirmingRemove(false)}>
            Keep person
          </button>
          <button
            type="button"
            className="btn--danger"
            disabled={remove.isPending}
            onClick={() => remove.mutate(undefined, { onSuccess: onRemoved })}
          >
            Confirm remove
          </button>
        </div>
      ) : (
        <div className="form-actions">
          {person && (
            <button
              type="button"
              className="btn--danger form-actions__start"
              onClick={() => setConfirmingRemove(true)}
            >
              Remove person
            </button>
          )}
          <button type="button" onClick={onClose}>
            Cancel
          </button>
          <button type="submit" disabled={save.isPending}>
            Save
          </button>
        </div>
      )}
    </form>
  )
}
