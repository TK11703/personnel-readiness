import { useState, type FormEvent } from 'react'
import { ApiError } from '../api/client'
import { useCreateEvent, useUpdateEvent, type EventDetail, type EventInput } from '../api/events'
import { useLookupAddress, type AddressMatch } from '../api/personnel'
import { AddressMatchPicker } from './AddressMatchPicker'
import { addressErrorMessage } from './addressErrors'

type Errors = Partial<
  Record<'title' | 'start' | 'end' | 'latitude' | 'longitude' | 'location' | 'radius', string>
>

/** ISO instant -> value for <input type="datetime-local"> in the user's time zone. */
function toLocalInput(iso: string) {
  const d = new Date(iso)
  const pad = (n: number) => String(n).padStart(2, '0')
  return `${d.getFullYear()}-${pad(d.getMonth() + 1)}-${pad(d.getDate())}T${pad(d.getHours())}:${pad(d.getMinutes())}`
}

function validate(
  f: Record<'title' | 'start' | 'end' | 'latitude' | 'longitude' | 'radius', string>,
) {
  const errors: Errors = {}
  if (!f.title.trim()) errors.title = 'Title is required'
  if (!f.start) errors.start = 'Start is required'
  if (!f.end) errors.end = 'End is required'
  else if (f.start && new Date(f.end) <= new Date(f.start)) errors.end = 'End must be after start'

  if (f.latitude === '' || f.longitude === '') {
    errors.location = 'Latitude and longitude are required'
  }
  if (f.latitude !== '' && !(Number(f.latitude) >= -90 && Number(f.latitude) <= 90)) {
    errors.latitude = 'Latitude must be between -90 and 90'
  }
  if (f.longitude !== '' && !(Number(f.longitude) >= -180 && Number(f.longitude) <= 180)) {
    errors.longitude = 'Longitude must be between -180 and 180'
  }
  if (!(Number(f.radius) > 0)) errors.radius = 'Radius must be greater than 0'
  return errors
}

interface Props {
  event?: EventDetail
  onClose: () => void
  /** Called with the saved event; defaults to onClose. */
  onSaved?: (event: EventDetail) => void
}

export function EventForm({ event, onClose, onSaved = onClose }: Props) {
  const [title, setTitle] = useState(event?.title ?? '')
  const [start, setStart] = useState(event ? toLocalInput(event.startsAt) : '')
  const [end, setEnd] = useState(event ? toLocalInput(event.endsAt) : '')
  const [latitude, setLatitude] = useState(event ? String(event.location.latitude) : '')
  const [longitude, setLongitude] = useState(event ? String(event.location.longitude) : '')
  const [place, setPlace] = useState(event?.locationLabel ?? '')
  const [radius, setRadius] = useState(event ? String(event.radiusMiles) : '')
  const [address, setAddress] = useState(event?.address ?? '')
  // The standardized address the coordinates were last taken from; only this is ever saved.
  const [validated, setValidated] = useState<string | null>(event?.address ?? null)
  const [matches, setMatches] = useState<AddressMatch[] | null>(null)
  const [errors, setErrors] = useState<Errors>({})

  const create = useCreateEvent()
  const update = useUpdateEvent(event?.id ?? '')
  const lookup = useLookupAddress()
  const save = event ? update : create

  const changeAddress = (value: string) => {
    setAddress(value)
    setMatches(null)
    lookup.reset()
  }

  const changeCoordinate = (set: (value: string) => void, value: string) => {
    set(value)
    // Hand-edited coordinates no longer come from the validated address.
    setAddress('')
    setValidated(null)
    setMatches(null)
    lookup.reset()
  }

  const applyMatch = (match: AddressMatch) => {
    setLatitude(String(match.location.latitude))
    setLongitude(String(match.location.longitude))
    setAddress(match.formattedAddress)
    setValidated(match.formattedAddress)
    setMatches([match])
    setErrors((current) => ({
      ...current,
      latitude: undefined,
      longitude: undefined,
      location: undefined,
    }))
    lookup.reset()
  }

  const validateAddress = () => {
    lookup.mutate(
      { address: address.trim() },
      {
        onSuccess: (result) => {
          if (result.matches.length === 1) applyMatch(result.matches[0])
          else setMatches(result.matches)
        },
      },
    )
  }

  const submit = (e: FormEvent) => {
    e.preventDefault()
    const found = validate({ title, start, end, latitude, longitude, radius })
    setErrors(found)
    if (Object.keys(found).length > 0) return

    const input: EventInput = {
      title: title.trim(),
      startsAt: new Date(start).toISOString(),
      endsAt: new Date(end).toISOString(),
      location: { latitude: Number(latitude), longitude: Number(longitude) },
      locationLabel: place.trim() || null,
      radiusMiles: Number(radius),
      // Saved only while it is still the validated address the coordinates came from.
      address: validated !== null && address.trim() === validated ? validated : null,
    }
    save.mutate(input, { onSuccess: onSaved })
  }

  const single =
    matches?.length === 1 && validated === matches[0].formattedAddress ? matches[0] : null
  const candidates =
    matches && matches.length > 1
      ? matches
      : lookup.error instanceof ApiError && lookup.error.problem?.code === 'address_ambiguous'
        ? (lookup.error.problem.candidates ?? null)
        : null

  return (
    <form onSubmit={submit} noValidate className="form-card form-grid">
      <p className="form-note">
        <span aria-hidden="true">*</span> Required
      </p>
      <p className="field field--full field--required">
        <label htmlFor="event-title">Title</label>
        <input id="event-title" required value={title} onChange={(e) => setTitle(e.target.value)} />
        {errors.title && <span className="field-error">{errors.title}</span>}
      </p>
      <p className="field field--required">
        <label htmlFor="event-start">Starts</label>
        <input
          id="event-start"
          type="datetime-local"
          required
          value={start}
          onChange={(e) => setStart(e.target.value)}
        />
        {errors.start && <span className="field-error">{errors.start}</span>}
      </p>
      <p className="field field--required">
        <label htmlFor="event-end">Ends</label>
        <input
          id="event-end"
          type="datetime-local"
          required
          value={end}
          onChange={(e) => setEnd(e.target.value)}
        />
        {errors.end && <span className="field-error">{errors.end}</span>}
      </p>
      <p className="field field--full">
        <label htmlFor="event-place">Place name</label>
        <input id="event-place" value={place} onChange={(e) => setPlace(e.target.value)} />
      </p>
      <p className="field field--full">
        <label htmlFor="event-address">Address</label>
        <span className="input-action">
          <input
            id="event-address"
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
          Matched address: {single.formattedAddress}. Latitude and longitude filled in:{' '}
          {single.location.latitude}, {single.location.longitude}
        </p>
      )}
      {lookup.isError && (
        <p role="alert">
          {addressErrorMessage(lookup.error) ?? 'Could not validate the address. Try again.'}
        </p>
      )}
      {candidates && (
        <AddressMatchPicker matches={candidates} selected={validated} onChoose={applyMatch} />
      )}
      <p className="field field--third field--required">
        <label htmlFor="event-latitude">Latitude</label>
        <input
          id="event-latitude"
          type="number"
          step="any"
          required
          value={latitude}
          onChange={(e) => changeCoordinate(setLatitude, e.target.value)}
        />
        {errors.latitude && <span className="field-error">{errors.latitude}</span>}
      </p>
      <p className="field field--third field--required">
        <label htmlFor="event-longitude">Longitude</label>
        <input
          id="event-longitude"
          type="number"
          step="any"
          required
          value={longitude}
          onChange={(e) => changeCoordinate(setLongitude, e.target.value)}
        />
        {errors.longitude && <span className="field-error">{errors.longitude}</span>}
        {errors.location && <span className="field-error">{errors.location}</span>}
      </p>
      <p className="field field--third field--required">
        <label htmlFor="event-radius">Radius (miles)</label>
        <input
          id="event-radius"
          type="number"
          step="any"
          required
          value={radius}
          onChange={(e) => setRadius(e.target.value)}
        />
        {errors.radius && <span className="field-error">{errors.radius}</span>}
      </p>

      {save.isError && <p role="alert">Could not save the event. Try again.</p>}
      <div className="form-actions">
        <button type="button" onClick={onClose}>
          Cancel
        </button>
        <button type="submit" disabled={save.isPending}>
          Save
        </button>
      </div>
    </form>
  )
}
