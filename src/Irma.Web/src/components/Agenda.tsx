import { Link } from 'react-router-dom'
import type { EventSummary } from '../api/events'
import { dayOfMonth, formatTime, monthAbbreviation } from '../format'
import { Empty } from './Empty'
import { MonthNav } from './MonthNav'

interface Props {
  month: Date
  events: EventSummary[]
  loading?: boolean
  onMonthChange: (firstOfMonth: Date) => void
}

const dayKey = (d: Date) => `${d.getFullYear()}-${d.getMonth()}-${d.getDate()}`

/** Events for the month grouped by the day they start, in time order. */
export function Agenda({ month, events, loading = false, onMonthChange }: Props) {
  const days = new Map<string, EventSummary[]>()
  for (const event of [...events].sort((a, b) => a.startsAt.localeCompare(b.startsAt))) {
    const key = dayKey(new Date(event.startsAt))
    days.set(key, [...(days.get(key) ?? []), event])
  }

  return (
    <div className="agenda">
      <MonthNav month={month} onMonthChange={onMonthChange} headingId="agenda-heading" />
      {days.size === 0 ? (
        loading ? null : (
          <Empty title="No events this month.">
            Nothing is scheduled. Use the arrows to look at another month.
          </Empty>
        )
      ) : (
        <ol className="agenda__days" aria-labelledby="agenda-heading">
          {[...days.values()].map((dayEvents) => (
            <li key={dayKey(new Date(dayEvents[0].startsAt))} className="agenda__day">
              <div className="datebox" aria-hidden="true">
                <span className="datebox__day">{dayOfMonth(dayEvents[0].startsAt)}</span>
                <span className="datebox__month">{monthAbbreviation(dayEvents[0].startsAt)}</span>
              </div>
              <ul className="agenda__events">
                {dayEvents.map((event) => (
                  <li key={event.id}>
                    <span className="agenda__time">
                      {formatTime(event.startsAt)}–{formatTime(event.endsAt)}
                    </span>
                    <Link
                      to={`/events/${event.id}`}
                      className={
                        event.isCancelled
                          ? 'agenda__event agenda__event--cancelled'
                          : 'agenda__event'
                      }
                    >
                      {event.title}
                      {event.isCancelled ? ' (cancelled)' : ''}
                    </Link>
                  </li>
                ))}
              </ul>
            </li>
          ))}
        </ol>
      )}
    </div>
  )
}
