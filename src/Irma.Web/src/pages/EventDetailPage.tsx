import { useState } from 'react'
import { Link, useParams } from 'react-router-dom'
import { ApiError } from '../api/client'
import { useCancelEvent, useEvent } from '../api/events'
import type { ReadinessStatus } from '../api/personnel'
import { RequireRole } from '../auth/RequireRole'
import { Empty, RecordNotFound } from '../components/Empty'
import { Loading } from '../components/Loading'
import { RadiusMap } from '../components/RadiusMap'
import { StatusBadge } from '../components/StatusBadge'
import { StatusGlyph } from '../components/StatusGlyph'
import { formatStamp, milesLabel } from '../format'
import { useDocumentTitle } from '../useDocumentTitle'

const RANK: Record<ReadinessStatus, number> = { Red: 0, Yellow: 1, Green: 2 }

export function EventDetailPage() {
  const { id = '' } = useParams()
  const { data, isLoading, isError, error } = useEvent(id)
  const cancel = useCancelEvent(id)
  const [confirmingCancel, setConfirmingCancel] = useState(false)
  const [activeId, setActiveId] = useState<string | null>(null)
  useDocumentTitle(data?.title ?? 'Event')

  if (isLoading) return <Loading />
  if (isError || !data) {
    return error instanceof ApiError && error.status === 404 ? (
      <RecordNotFound what="Event" to="/events" label="Events" />
    ) : (
      <p role="alert">Could not load this event.</p>
    )
  }

  const { linkedPersonnel, locationUnknownPersonnel } = data
  const people = [...linkedPersonnel].sort(
    (a, b) => RANK[a.status] - RANK[b.status] || a.distanceMiles - b.distanceMiles,
  )
  const redCount = people.filter((p) => p.status === 'Red').length
  const place = [data.locationLabel, data.address].filter(Boolean).join(' · ')

  return (
    <section>
      <p className="back-link">
        <Link to="/events">← Events</Link>
      </p>
      <div className="page-head">
        <h1>{data.title}</h1>
        <RequireRole role="Administrator">
          <Link to={`/events/${id}/edit`} className="button page-head__push">
            Edit event
          </Link>
          {!data.isCancelled && !confirmingCancel && (
            <button type="button" className="btn--danger" onClick={() => setConfirmingCancel(true)}>
              Cancel event
            </button>
          )}
        </RequireRole>
      </div>

      {confirmingCancel && !data.isCancelled && (
        <div className="confirm-panel">
          <p>Cancel this event? It will no longer count as upcoming.</p>
          {cancel.isError && <p role="alert">Could not cancel the event. Try again.</p>}
          <button type="button" onClick={() => setConfirmingCancel(false)}>
            Keep event
          </button>
          <button
            type="button"
            className="btn--danger"
            disabled={cancel.isPending}
            onClick={() =>
              cancel.mutate(undefined, { onSuccess: () => setConfirmingCancel(false) })
            }
          >
            Confirm cancel
          </button>
        </div>
      )}

      {data.isCancelled && <p role="status">This event is cancelled.</p>}

      <div className="event-layout">
        <div>
          <div className="event-facts">
            <p className="mono">
              {formatStamp(data.startsAt)} – {formatStamp(data.endsAt)}
            </p>
            {place && <p>{place}</p>}
            <p>
              within {milesLabel(data.radiusMiles)}
              {people.length > 0 && (
                <>
                  {' '}
                  · {people.length} in range
                  {redCount > 0 && (
                    <span className="event-facts__red">
                      <StatusGlyph status="Red" />
                      {redCount} Red
                    </span>
                  )}
                </>
              )}
            </p>
            <p className="mono muted">
              {data.location.latitude}, {data.location.longitude}
            </p>
          </div>
          <RadiusMap
            center={data.location}
            radiusMiles={data.radiusMiles}
            people={people.map((p) => ({
              id: p.personId,
              name: p.displayName,
              status: p.status,
              location: p.location,
            }))}
            activeId={activeId}
            onActiveChange={setActiveId}
          />
        </div>

        <div>
          <h2 className="section-title">Personnel within the radius</h2>
          {people.length === 0 ? (
            <Empty title="Nobody is within the radius.">
              No located personnel fall inside this range. Widen the radius or check the event
              location.
            </Empty>
          ) : (
            <table aria-label="Linked personnel" className="roster">
              <thead>
                <tr>
                  <th>Status</th>
                  <th>Name</th>
                  <th>Distance</th>
                  <th>Notes</th>
                </tr>
              </thead>
              <tbody>
                {people.map((person) => (
                  <tr
                    key={person.personId}
                    className={[
                      person.status === 'Red' ? 'row--Red' : '',
                      activeId === person.personId ? 'is-active' : '',
                    ]
                      .filter(Boolean)
                      .join(' ')}
                    onMouseEnter={() => setActiveId(person.personId)}
                    onMouseLeave={() => setActiveId(null)}
                    onFocus={() => setActiveId(person.personId)}
                    onBlur={() => setActiveId(null)}
                  >
                    <td>
                      <StatusBadge status={person.status} />
                    </td>
                    <td className="roster__name">
                      <Link to={`/personnel/${person.personId}`}>{person.displayName}</Link>
                    </td>
                    <td className="mono">{person.distanceMiles.toFixed(1)} mi</td>
                    <td className="muted">
                      {person.overlapsOtherEvent ? 'Overlaps another event' : ''}
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          )}

          {locationUnknownPersonnel.length > 0 && (
            <section aria-labelledby="unknown-heading" className="unknown">
              <h2 id="unknown-heading" className="section-title">
                Location unknown
              </h2>
              <p className="muted">
                These people have no recorded location, so they could not be linked.
              </p>
              <ul>
                {locationUnknownPersonnel.map((person) => (
                  <li key={person.personId}>
                    <Link to={`/personnel/${person.personId}`}>{person.displayName}</Link>
                  </li>
                ))}
              </ul>
            </section>
          )}
        </div>
      </div>
    </section>
  )
}
