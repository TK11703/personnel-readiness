import { Link, useSearchParams } from 'react-router-dom'
import { STATUSES, type ReadinessStatus } from '../api/personnel'
import { useStalePersonnel } from '../api/stale'
import { Empty } from '../components/Empty'
import { Loading } from '../components/Loading'
import { StatusBadge } from '../components/StatusBadge'
import { StatusGlyph } from '../components/StatusGlyph'
import { formatStamp } from '../format'
import { useDocumentTitle } from '../useDocumentTitle'

const PAGE_SIZE = 50

function parseStatus(value: string | null): ReadinessStatus | undefined {
  return STATUSES.find((s) => s === value)
}

export function StalePersonnelPage() {
  useDocumentTitle('Not updated')
  const [params, setParams] = useSearchParams()
  const status = parseStatus(params.get('status'))
  const page = Math.max(1, Number(params.get('page')) || 1)

  const { data, isLoading, isError } = useStalePersonnel({ status, page, pageSize: PAGE_SIZE })

  const update = (changes: Record<string, string | null>) => {
    const next = new URLSearchParams(params)
    for (const [key, value] of Object.entries(changes)) {
      if (value) next.set(key, value)
      else next.delete(key)
    }
    setParams(next)
  }

  const months = data?.thresholdMonths
  const totalPages = data ? Math.max(1, Math.ceil(data.total / data.pageSize)) : 1

  return (
    <section>
      <div className="page-head">
        <h1>
          {months === undefined
            ? 'Not updated'
            : `Not updated in ${months} ${months === 1 ? 'month' : 'months'}`}
        </h1>
        {data && (
          <p className="page-head__meta">
            {data.total} {data.total === 1 ? 'person' : 'people'}
          </p>
        )}
        <Link to="/personnel" className="button page-head__push">
          All personnel
        </Link>
      </div>

      <div className="filters">
        <div role="group" aria-label="Status filter" className="segmented">
          <button
            type="button"
            aria-pressed={!status}
            onClick={() => update({ status: null, page: null })}
          >
            All
          </button>
          {STATUSES.map((s) => (
            <button
              key={s}
              type="button"
              aria-pressed={status === s}
              onClick={() => update({ status: s, page: null })}
            >
              <StatusGlyph status={s} />
              {s}
            </button>
          ))}
        </div>
      </div>

      {isLoading && <Loading />}
      {isError && <p role="alert">Could not load the list.</p>}

      {data &&
        (data.items.length === 0 ? (
          status ? (
            <Empty title={`No stale ${status} personnel.`}>
              Nobody with this status is overdue. Choose All to see everyone who is.
            </Empty>
          ) : (
            <Empty title="No one is overdue.">
              Everyone has updated their status within the last {months}{' '}
              {months === 1 ? 'month' : 'months'}.
            </Empty>
          )
        ) : (
          <table className="roster roster--people">
            <thead>
              <tr>
                <th>Status</th>
                <th>Name</th>
                <th>Email</th>
                <th>Last updated</th>
              </tr>
            </thead>
            <tbody>
              {data.items.map((person) => (
                <tr key={person.id} className={`roster__row roster__row--${person.status}`}>
                  <td>
                    <StatusBadge status={person.status} />
                  </td>
                  <td className="roster__name">
                    <Link to={`/personnel/${person.id}`}>{person.displayName}</Link>
                  </td>
                  <td className="muted">{person.email}</td>
                  <td className="mono muted">{formatStamp(person.lastStatusUpdateAt)}</td>
                </tr>
              ))}
            </tbody>
          </table>
        ))}

      {data && totalPages > 1 && (
        <nav aria-label="Pagination" className="toolbar">
          <button
            type="button"
            disabled={page <= 1}
            onClick={() => update({ page: String(page - 1) })}
          >
            Previous
          </button>
          <span>
            Page {page} of {totalPages}
          </span>
          <button
            type="button"
            disabled={page >= totalPages}
            onClick={() => update({ page: String(page + 1) })}
          >
            Next
          </button>
        </nav>
      )}
    </section>
  )
}
