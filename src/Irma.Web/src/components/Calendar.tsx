import { Link } from 'react-router-dom'
import type { EventSummary } from '../api/events'
import { MonthNav } from './MonthNav'

const WEEKDAYS = ['Sun', 'Mon', 'Tue', 'Wed', 'Thu', 'Fri', 'Sat']

interface Props {
  /** Any date in the month to show. */
  month: Date
  events: EventSummary[]
  onMonthChange: (firstOfMonth: Date) => void
}

const startOfDay = (d: Date) => new Date(d.getFullYear(), d.getMonth(), d.getDate()).getTime()

function label(day: Date) {
  return day.toLocaleDateString('en-US', { month: 'long', day: 'numeric', year: 'numeric' })
}

export function Calendar({ month, events, onMonthChange }: Props) {
  const year = month.getFullYear()
  const m = month.getMonth()
  const first = new Date(year, m, 1)
  const daysInMonth = new Date(year, m + 1, 0).getDate()
  const weekCount = Math.ceil((first.getDay() + daysInMonth) / 7)

  const weeks = Array.from({ length: weekCount }, (_, week) =>
    Array.from({ length: 7 }, (_, day) => new Date(year, m, 1 - first.getDay() + week * 7 + day)),
  )

  const eventsOn = (day: Date) => {
    const t = startOfDay(day)
    return events.filter(
      (e) => startOfDay(new Date(e.startsAt)) <= t && t <= startOfDay(new Date(e.endsAt)),
    )
  }

  const today = startOfDay(new Date())

  return (
    <div className="calendar">
      <MonthNav month={month} onMonthChange={onMonthChange} headingId="calendar-heading" />
      <table role="grid" aria-labelledby="calendar-heading">
        <thead>
          <tr>
            {WEEKDAYS.map((d) => (
              <th key={d} scope="col">
                {d}
              </th>
            ))}
          </tr>
        </thead>
        <tbody>
          {weeks.map((week) => (
            <tr key={week[0].getTime()}>
              {week.map((day) => (
                <td
                  key={day.getTime()}
                  role="gridcell"
                  aria-label={label(day)}
                  className={[
                    'calendar__day',
                    day.getMonth() !== m && 'calendar__day--outside',
                    startOfDay(day) === today && 'calendar__day--today',
                  ]
                    .filter(Boolean)
                    .join(' ')}
                >
                  <span className="calendar__date" aria-hidden="true">
                    {day.getDate()}
                  </span>
                  {eventsOn(day).map((e) => (
                    <Link
                      key={e.id}
                      to={`/events/${e.id}`}
                      className={
                        e.isCancelled
                          ? 'calendar__event calendar__event--cancelled'
                          : 'calendar__event'
                      }
                    >
                      {e.title}
                      {e.isCancelled ? ' (cancelled)' : ''}
                    </Link>
                  ))}
                </td>
              ))}
            </tr>
          ))}
        </tbody>
      </table>
    </div>
  )
}
