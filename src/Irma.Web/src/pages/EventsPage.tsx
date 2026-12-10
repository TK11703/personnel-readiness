import { Link, useSearchParams } from 'react-router-dom'
import { useEvents } from '../api/events'
import { RequireRole } from '../auth/RequireRole'
import { Agenda } from '../components/Agenda'
import { Calendar } from '../components/Calendar'
import { Loading } from '../components/Loading'
import { useDocumentTitle } from '../useDocumentTitle'

function parseMonth(value: string | null): Date {
  const match = value?.match(/^(\d{4})-(\d{2})$/)
  if (match) return new Date(Number(match[1]), Number(match[2]) - 1, 1)
  const now = new Date()
  return new Date(now.getFullYear(), now.getMonth(), 1)
}

function formatMonth(d: Date) {
  return `${d.getFullYear()}-${String(d.getMonth() + 1).padStart(2, '0')}`
}

export function EventsPage() {
  useDocumentTitle('Events')
  const [params, setParams] = useSearchParams()
  const month = parseMonth(params.get('month'))
  const view = params.get('view') === 'month' ? 'month' : 'agenda'

  const from = new Date(month.getFullYear(), month.getMonth(), 1)
  const to = new Date(month.getFullYear(), month.getMonth() + 1, 0, 23, 59, 59, 999)
  const { data, isLoading, isError } = useEvents(from.toISOString(), to.toISOString())

  const go = (next: Record<string, string>) => {
    const merged = new URLSearchParams(params)
    for (const [key, value] of Object.entries(next)) merged.set(key, value)
    setParams(merged)
  }

  return (
    <section>
      <div className="page-head">
        <h1>Events</h1>
        <div role="group" aria-label="View" className="segmented page-head__push">
          <button
            type="button"
            aria-pressed={view === 'agenda'}
            onClick={() => go({ view: 'agenda' })}
          >
            Agenda
          </button>
          <button
            type="button"
            aria-pressed={view === 'month'}
            onClick={() => go({ view: 'month' })}
          >
            Month
          </button>
        </div>
        <RequireRole role="Administrator">
          <Link to="/events/new" className="button btn--primary">
            New event
          </Link>
        </RequireRole>
      </div>

      {isError && <p role="alert">Could not load events.</p>}
      {isLoading && <Loading />}

      {view === 'month' ? (
        <Calendar
          month={month}
          events={data ?? []}
          onMonthChange={(next) => go({ month: formatMonth(next) })}
        />
      ) : (
        <Agenda
          month={month}
          events={data ?? []}
          loading={isLoading}
          onMonthChange={(next) => go({ month: formatMonth(next) })}
        />
      )}
    </section>
  )
}
