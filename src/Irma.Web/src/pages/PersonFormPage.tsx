import { Link, useNavigate, useParams } from 'react-router-dom'
import { ApiError } from '../api/client'
import { usePerson } from '../api/personnel'
import { RequireRole } from '../auth/RequireRole'
import { PersonForm } from '../components/PersonForm'
import { RecordNotFound } from '../components/Empty'
import { Loading } from '../components/Loading'

const denied = <p role="alert">Only administrators can add or edit personnel.</p>

export function PersonNewPage() {
  const navigate = useNavigate()

  return (
    <RequireRole role="Administrator" fallback={denied}>
      <section className="form-page">
        <p className="back-link">
          <Link to="/personnel">← Personnel</Link>
        </p>
        <div className="page-head">
          <h1>Add person</h1>
        </div>
        <PersonForm
          onClose={() => navigate('/personnel')}
          onSaved={(saved) => navigate(`/personnel/${saved.id}`)}
        />
      </section>
    </RequireRole>
  )
}

export function PersonEditPage() {
  const { id = '' } = useParams()
  const navigate = useNavigate()
  const person = usePerson(id)

  if (person.isLoading) return <Loading />
  if (person.isError) {
    return person.error instanceof ApiError && person.error.status === 404 ? (
      <RecordNotFound what="Person" to="/personnel" label="Personnel" />
    ) : (
      <p role="alert">Could not load this person.</p>
    )
  }

  return (
    <RequireRole role="Administrator" fallback={denied}>
      <section className="form-page">
        <p className="back-link">
          <Link to={`/personnel/${id}`}>← {person.data!.displayName}</Link>
        </p>
        <div className="page-head">
          <h1>Edit person</h1>
        </div>
        <PersonForm
          person={person.data!}
          onClose={() => navigate(`/personnel/${id}`)}
          onRemoved={() => navigate('/personnel')}
        />
      </section>
    </RequireRole>
  )
}
