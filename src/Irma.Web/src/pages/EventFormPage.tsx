import { Link, useNavigate, useParams } from 'react-router-dom'
import { ApiError } from '../api/client'
import { useEvent } from '../api/events'
import { RequireRole } from '../auth/RequireRole'
import { EventForm } from '../components/EventForm'
import { RecordNotFound } from '../components/Empty'
import { Loading } from '../components/Loading'

const denied = <p role="alert">Only administrators can create or edit events.</p>

export function EventNewPage() {
  const navigate = useNavigate()

  return (
    <RequireRole role="Administrator" fallback={denied}>
      <section className="form-page">
        <p className="back-link">
          <Link to="/events">← Events</Link>
        </p>
        <div className="page-head">
          <h1>New event</h1>
        </div>
        <EventForm
          onClose={() => navigate('/events')}
          onSaved={(saved) => navigate(`/events/${saved.id}`)}
        />
      </section>
    </RequireRole>
  )
}

export function EventEditPage() {
  const { id = '' } = useParams()
  const navigate = useNavigate()
  const event = useEvent(id)

  if (event.isLoading) return <Loading />
  if (event.isError || !event.data) {
    return event.error instanceof ApiError && event.error.status === 404 ? (
      <RecordNotFound what="Event" to="/events" label="Events" />
    ) : (
      <p role="alert">Could not load this event.</p>
    )
  }

  return (
    <RequireRole role="Administrator" fallback={denied}>
      <section className="form-page">
        <p className="back-link">
          <Link to={`/events/${id}`}>← {event.data.title}</Link>
        </p>
        <div className="page-head">
          <h1>Edit event</h1>
        </div>
        <EventForm event={event.data} onClose={() => navigate(`/events/${id}`)} />
      </section>
    </RequireRole>
  )
}
