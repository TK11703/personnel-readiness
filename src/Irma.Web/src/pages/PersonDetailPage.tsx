import { useState } from 'react'
import { Link, useParams } from 'react-router-dom'
import { ApiError } from '../api/client'
import { usePerson, useStatusHistory } from '../api/personnel'
import { useRole } from '../auth/useRole'
import { ChangeStatusDialog } from '../components/ChangeStatusDialog'
import { RecordNotFound } from '../components/Empty'
import { Loading } from '../components/Loading'
import { StatusBadge } from '../components/StatusBadge'
import { Transition } from '../components/Transition'
import { formatStamp } from '../format'
import { useDocumentTitle } from '../useDocumentTitle'

export function PersonDetailPage() {
  const { id = '' } = useParams()
  const person = usePerson(id)
  const history = useStatusHistory(id)
  const { isAdministrator } = useRole()
  const [changing, setChanging] = useState(false)
  useDocumentTitle(person.data?.displayName ?? 'Person')

  if (person.isLoading) return <Loading />
  if (person.isError) {
    return person.error instanceof ApiError && person.error.status === 404 ? (
      <RecordNotFound what="Person" to="/personnel" label="Personnel" />
    ) : (
      <p role="alert">Could not load this person.</p>
    )
  }

  const data = person.data!

  return (
    <section>
      <p className="back-link">
        <Link to="/personnel">← Personnel</Link>
      </p>
      <div className="page-head">
        <h1>{data.displayName}</h1>
        <StatusBadge status={data.status} />
        <button type="button" className="page-head__push" onClick={() => setChanging(true)}>
          Change status
        </button>
        {isAdministrator && (
          <Link to={`/personnel/${id}/edit`} className="button">
            Edit
          </Link>
        )}
      </div>

      <div className="detail-layout">
        <div>
          <h2 className="section-title">History</h2>
          {history.isError ? (
            <p role="alert">Could not load the status history.</p>
          ) : (
            <table aria-label="Status history" className="roster">
              <thead>
                <tr>
                  <th>When</th>
                  <th>Who</th>
                  <th>Change</th>
                  <th>Note</th>
                </tr>
              </thead>
              <tbody>
                {(history.data ?? []).map((change) => (
                  <tr key={change.id}>
                    <td className="mono muted">{formatStamp(change.changedAt)}</td>
                    <td>{change.changedByName}</td>
                    <td>
                      <Transition previous={change.previousStatus} next={change.newStatus} />
                    </td>
                    <td>{change.note}</td>
                  </tr>
                ))}
              </tbody>
            </table>
          )}
        </div>

        <div>
          <h2 className="section-title">Details</h2>
          <dl className="facts">
            <div>
              <dt>Email</dt>
              <dd>{data.email}</dd>
            </div>
            {data.address ? (
              <div>
                <dt>Address</dt>
                <dd>{data.address}</dd>
              </div>
            ) : (
              data.location && (
                <div>
                  <dt>Address</dt>
                  <dd>No address on file</dd>
                </div>
              )
            )}
            <div>
              <dt>Position</dt>
              {data.location ? (
                <dd className="mono">
                  {data.location.latitude}, {data.location.longitude}
                  <span className="facts__hint">Set from the address; not editable.</span>
                </dd>
              ) : (
                <dd className="muted">Not located, so this person is left out of event ranges.</dd>
              )}
            </div>
            {data.locationResolvedAt && (
              <div>
                <dt>Location resolved</dt>
                <dd className="mono">{formatStamp(data.locationResolvedAt)}</dd>
              </div>
            )}
          </dl>
        </div>
      </div>

      {changing && <ChangeStatusDialog person={data} onClose={() => setChanging(false)} />}
    </section>
  )
}
