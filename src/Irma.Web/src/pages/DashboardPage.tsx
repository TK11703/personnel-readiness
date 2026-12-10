import { Link } from 'react-router-dom'
import { useDashboard, type Dashboard, type UpcomingEvent } from '../api/dashboard'
import type { ReadinessStatus } from '../api/personnel'
import { Empty } from '../components/Empty'
import { Loading } from '../components/Loading'
import { StatusBadge } from '../components/StatusBadge'
import { StatusGlyph } from '../components/StatusGlyph'
import { Transition } from '../components/Transition'
import { dayOfMonth, formatStamp, formatTime, monthAbbreviation } from '../format'
import { useDocumentTitle } from '../useDocumentTitle'

const ORDER: ReadinessStatus[] = ['Red', 'Yellow', 'Green']

/** People who have gone longer than the configured period without a status update. */
function NeedsAttention({ data }: { data: Dashboard['needsAttention'] }) {
  if (data.total === 0) return null
  const months = `${data.thresholdMonths} ${data.thresholdMonths === 1 ? 'month' : 'months'}`

  return (
    <section aria-labelledby="attention-heading" className="attention">
      <h2 id="attention-heading" className="section-title section-title--alert">
        <svg className="glyph" viewBox="0 0 12 12" aria-hidden="true" focusable="false">
          <circle cx="6" cy="6" r="5" fill="none" stroke="currentColor" strokeWidth="1.4" />
          <path d="M6 3v3.2l2 1.3" fill="none" stroke="currentColor" strokeWidth="1.4" />
        </svg>
        Needs attention
      </h2>
      <ul className="attention__list">
        {data.items.map((person) => (
          <li key={person.personId}>
            <span className="attention__who">
              <StatusBadge status={person.status} />
              <Link to={`/personnel/${person.personId}`}>{person.displayName}</Link>
            </span>
            <span className="mono muted">{formatStamp(person.lastStatusUpdateAt)}</span>
          </li>
        ))}
      </ul>
      {data.total > data.items.length && (
        <Link to="/personnel/stale" className="attention__more">
          All {data.total} not updated in {months}
        </Link>
      )}
    </section>
  )
}

function EventMeta({ event }: { event: UpcomingEvent }) {
  return (
    <p className="next-event__meta">
      <span>{formatTime(event.startsAt)}</span>
      {event.locationLabel && <span>{event.locationLabel}</span>}
      <span>{event.radiusMiles} mi radius</span>
      <span>{event.linkedCount} in radius</span>
      {event.redCount > 0 && (
        <span className="next-event__red">
          <StatusGlyph status="Red" />
          {event.redCount} Red
        </span>
      )}
    </p>
  )
}

export function DashboardPage() {
  useDocumentTitle('Readiness')
  const { data, isLoading, isError } = useDashboard()

  if (isLoading) return <Loading variant="board" />
  if (isError || !data) return <p role="alert">Could not load the dashboard.</p>

  const { counts, needsAttention, recentChanges, upcomingEvents } = data
  const values: Record<ReadinessStatus, number> = {
    Red: counts.red,
    Yellow: counts.yellow,
    Green: counts.green,
  }
  const percent = counts.total === 0 ? null : Math.round((counts.green / counts.total) * 100)

  return (
    <section>
      <div className="page-head">
        <h1>Readiness board</h1>
        <p className="page-head__meta">{counts.total} personnel</p>
      </div>

      <section aria-labelledby="readiness-heading" className="board">
        <h2 id="readiness-heading" className="section-title">
          Current status
        </h2>
        <div className="board__headline">
          <span className="board__figure">
            {percent ?? '—'}
            {percent !== null && <span className="board__unit">%</span>}
          </span>
          <span className="board__caption">
            {counts.total === 0 ? 'No personnel' : `${counts.green} of ${counts.total} Green`}
          </span>
        </div>
        <div
          className={`board__bar${counts.total === 0 ? ' board__bar--empty' : ''}`}
          aria-hidden="true"
        >
          {ORDER.filter((status) => values[status] > 0).map((status) => (
            <span
              key={status}
              className={`board__seg board__seg--${status}`}
              style={{ flexGrow: values[status] }}
            />
          ))}
        </div>
        <div className="tallies">
          {ORDER.map((status) => (
            <Link
              key={status}
              to={`/personnel?status=${status}`}
              className={`tally tally--${status}${values[status] === 0 ? ' tally--zero' : ''}`}
            >
              <span className="tally__label">
                <StatusGlyph status={status} />
                {status}
              </span>
              <span className="tally__value">{values[status]}</span>
            </Link>
          ))}
        </div>
        {counts.total === 0 && (
          <p className="empty">
            No personnel yet. An administrator can add personnel on the{' '}
            <Link to="/personnel">Personnel</Link> page.
          </p>
        )}
      </section>

      <NeedsAttention data={needsAttention} />

      <div className="board-grid">
        <section aria-labelledby="recent-heading">
          <h2 id="recent-heading" className="section-title">
            Recent status changes
          </h2>
          {recentChanges.length === 0 ? (
            <Empty title="No recent changes.">
              Status changes appear here as soon as someone makes one.
            </Empty>
          ) : (
            <ol className="ledger">
              {recentChanges.map((change) => (
                <li key={change.id} className="ledger__row">
                  <time className="ledger__time mono" dateTime={change.changedAt}>
                    {formatStamp(change.changedAt)}
                  </time>
                  <div className="ledger__body">
                    <p>
                      <Link to={`/personnel/${change.personId}`}>{change.personName}</Link>{' '}
                      <Transition previous={change.previousStatus} next={change.newStatus} />
                    </p>
                    <p className="ledger__meta">
                      {change.note && <span className="ledger__note">{change.note}</span>}
                      <span>by {change.changedByName}</span>
                    </p>
                  </div>
                </li>
              ))}
            </ol>
          )}
        </section>

        <section aria-labelledby="upcoming-heading">
          <h2 id="upcoming-heading" className="section-title">
            Upcoming events
          </h2>
          {upcomingEvents.length === 0 ? (
            <Empty title="No upcoming events.">
              Scheduled events, with who is in range, show up here.
            </Empty>
          ) : (
            <ul className="next-events">
              {upcomingEvents.map((event) => (
                <li key={event.id} className="next-event">
                  <div className="datebox" aria-hidden="true">
                    <span className="datebox__day">{dayOfMonth(event.startsAt)}</span>
                    <span className="datebox__month">{monthAbbreviation(event.startsAt)}</span>
                  </div>
                  <div>
                    <Link to={`/events/${event.id}`} className="next-event__title">
                      {event.title}
                    </Link>
                    <EventMeta event={event} />
                  </div>
                </li>
              ))}
            </ul>
          )}
        </section>
      </div>
    </section>
  )
}
