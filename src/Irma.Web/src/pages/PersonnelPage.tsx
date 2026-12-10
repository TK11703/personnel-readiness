import { useState, type FormEvent } from 'react'
import { Link, useSearchParams } from 'react-router-dom'
import { useDashboard } from '../api/dashboard'
import { STATUSES, usePersonnel, type Person, type ReadinessStatus } from '../api/personnel'
import { RequireRole } from '../auth/RequireRole'
import { ChangeStatusDialog } from '../components/ChangeStatusDialog'
import { Empty } from '../components/Empty'
import { Loading } from '../components/Loading'
import { StatusBadge } from '../components/StatusBadge'
import { StatusGlyph } from '../components/StatusGlyph'
import { StatusPicker } from '../components/StatusPicker'
import { formatStamp } from '../format'
import { useDocumentTitle } from '../useDocumentTitle'

const PAGE_SIZE = 50

function parseStatus(value: string | null): ReadinessStatus | undefined {
  return STATUSES.find((s) => s === value)
}

export function PersonnelPage() {
  useDocumentTitle('Personnel')
  const [params, setParams] = useSearchParams()
  const status = parseStatus(params.get('status'))
  const search = params.get('search') ?? ''
  const page = Math.max(1, Number(params.get('page')) || 1)
  const [searchText, setSearchText] = useState(search)
  const [change, setChange] = useState<{ person: Person; status: ReadinessStatus } | null>(null)
  const [changedId, setChangedId] = useState<string | null>(null)
  const counts = useDashboard().data?.counts

  const { data, isLoading, isError } = usePersonnel({
    status,
    search: search || undefined,
    page,
    pageSize: PAGE_SIZE,
  })

  const update = (changes: Record<string, string | null>) => {
    const next = new URLSearchParams(params)
    for (const [key, value] of Object.entries(changes)) {
      if (value) next.set(key, value)
      else next.delete(key)
    }
    setParams(next)
  }

  const onSearch = (event: FormEvent) => {
    event.preventDefault()
    update({ search: searchText.trim() || null, page: null })
  }

  const totalPages = data ? Math.max(1, Math.ceil(data.total / data.pageSize)) : 1
  const countFor: Record<ReadinessStatus, number | undefined> = {
    Red: counts?.red,
    Yellow: counts?.yellow,
    Green: counts?.green,
  }

  return (
    <section>
      <div className="page-head">
        <h1>Personnel</h1>
        {data && (
          <p className="page-head__meta">
            {data.total} {data.total === 1 ? 'person' : 'people'}
          </p>
        )}
        <Link to="/personnel/stale" className="button page-head__push">
          Not updated
        </Link>
        <RequireRole role="Administrator">
          <Link to="/personnel/new" className="button btn--primary">
            Add person
          </Link>
        </RequireRole>
      </div>

      <div className="filters">
        <div role="group" aria-label="Status filter" className="segmented">
          <button
            type="button"
            aria-pressed={!status}
            onClick={() => update({ status: null, page: null })}
          >
            All
            {counts && <span className="segmented__count">{counts.total}</span>}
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
              {countFor[s] !== undefined && <span className="segmented__count">{countFor[s]}</span>}
            </button>
          ))}
        </div>

        <form onSubmit={onSearch} role="search" className="search">
          <label htmlFor="search" className="visually-hidden">
            Search
          </label>
          <input
            id="search"
            value={searchText}
            onChange={(e) => setSearchText(e.target.value)}
            placeholder="Name or email"
          />
          <button type="submit">Search</button>
        </form>
      </div>

      {isLoading && <Loading />}
      {isError && <p role="alert">Could not load personnel.</p>}

      {data &&
        (data.items.length === 0 ? (
          status || search ? (
            <Empty title="No personnel found.">
              Nobody matches this filter. Clear it or change the search to see everyone.
            </Empty>
          ) : (
            <Empty title="No personnel found.">
              <RequireRole role="Administrator" fallback="Nobody has been added yet.">
                Add the first person to start tracking readiness.
              </RequireRole>
            </Empty>
          )
        ) : (
          <table className="roster roster--people">
            <thead>
              <tr>
                <th>Status</th>
                <th>Name</th>
                <th>Email</th>
                <th>Location</th>
                <th>Updated</th>
                <th>
                  <span className="visually-hidden">Actions</span>
                </th>
              </tr>
            </thead>
            <tbody>
              {data.items.map((person) => (
                <tr
                  key={person.id}
                  className={`roster__row roster__row--${person.status}${person.id === changedId ? ' roster__row--flash' : ''}`}
                >
                  <td>
                    <StatusBadge status={person.status} />
                  </td>
                  <td className="roster__name">
                    <Link to={`/personnel/${person.id}`}>{person.displayName}</Link>
                  </td>
                  <td className="muted">{person.email}</td>
                  <td>
                    <span className={person.location ? 'loc' : 'loc loc--none'}>
                      {person.location ? 'Located' : 'No location'}
                    </span>
                  </td>
                  <td className="mono muted">
                    {person.updatedAt ? formatStamp(person.updatedAt) : ''}
                  </td>
                  <td className="roster__actions">
                    <StatusPicker
                      person={person}
                      onPick={(picked) => setChange({ person, status: picked })}
                    />
                    <RequireRole role="Administrator">
                      <Link
                        to={`/personnel/${person.id}/edit`}
                        className="button button--quiet"
                        aria-label={`Edit ${person.displayName}`}
                      >
                        Edit
                      </Link>
                    </RequireRole>
                  </td>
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

      {change && (
        <ChangeStatusDialog
          person={change.person}
          initialStatus={change.status}
          onChanged={() => setChangedId(change.person.id)}
          onClose={() => setChange(null)}
        />
      )}
    </section>
  )
}
