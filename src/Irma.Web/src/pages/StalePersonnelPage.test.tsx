import { screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { http, HttpResponse } from 'msw'
import { describe, expect, it } from 'vitest'
import { server } from '../test/server'
import { mockMe, renderWithProviders } from '../test/utils'
import { formatStamp } from '../format'
import { StalePersonnelPage } from './StalePersonnelPage'

const stale = [
  {
    id: 'a',
    displayName: 'Alice Anders',
    email: 'alice@example.test',
    status: 'Green',
    lastStatusUpdateAt: '2026-06-01T10:00:00Z',
  },
  {
    id: 'b',
    displayName: 'Bob Brown',
    email: 'bob@example.test',
    status: 'Red',
    lastStatusUpdateAt: '2026-07-15T10:00:00Z',
  },
]

function serveStale(
  options: { items?: typeof stale; total?: number; thresholdMonths?: number } = {},
  requests: URL[] = [],
) {
  const items = options.items ?? stale
  server.use(
    http.get('*/api/v1/personnel/stale', ({ request }) => {
      const url = new URL(request.url)
      requests.push(url)
      const status = url.searchParams.get('status')
      const shown = status ? items.filter((p) => p.status === status) : items
      return HttpResponse.json({
        thresholdMonths: options.thresholdMonths ?? 3,
        items: shown,
        total: status ? shown.length : (options.total ?? shown.length),
        page: Number(url.searchParams.get('page') ?? 1),
        pageSize: 50,
      })
    }),
  )
}

describe('StalePersonnelPage', () => {
  it('lists stale people with a name link, a status badge and the last update date', async () => {
    mockMe(['User'])
    serveStale()

    renderWithProviders(<StalePersonnelPage />, { route: '/personnel/stale' })

    const link = await screen.findByRole('link', { name: 'Alice Anders' })
    expect(link).toHaveAttribute('href', '/personnel/a')
    expect(screen.getByText('Green', { selector: '.status-badge' })).toHaveClass(
      'status-badge--Green',
    )
    expect(screen.getByText('Red', { selector: '.status-badge' })).toHaveClass('status-badge--Red')
    expect(screen.getByText(formatStamp('2026-06-01T10:00:00Z'))).toBeInTheDocument()
  })

  it('names the configured threshold in the heading', async () => {
    mockMe(['User'])
    serveStale({ thresholdMonths: 3 })

    const { unmount } = renderWithProviders(<StalePersonnelPage />, { route: '/personnel/stale' })
    expect(
      await screen.findByRole('heading', { name: 'Not updated in 3 months' }),
    ).toBeInTheDocument()
    unmount()

    serveStale({ thresholdMonths: 1 })
    renderWithProviders(<StalePersonnelPage />, { route: '/personnel/stale' })
    expect(
      await screen.findByRole('heading', { name: 'Not updated in 1 month' }),
    ).toBeInTheDocument()
  })

  it('shows an empty state when no one is stale', async () => {
    mockMe(['User'])
    serveStale({ items: [] })

    renderWithProviders(<StalePersonnelPage />, { route: '/personnel/stale' })

    expect(await screen.findByText('No one is overdue.')).toBeInTheDocument()
    expect(screen.queryByRole('table')).not.toBeInTheDocument()
  })

  it('shows an error when the request fails', async () => {
    mockMe(['User'])
    server.use(http.get('*/api/v1/personnel/stale', () => HttpResponse.json({}, { status: 500 })))

    renderWithProviders(<StalePersonnelPage />, { route: '/personnel/stale' })

    expect(await screen.findByRole('alert')).toHaveTextContent('Could not load')
  })

  it('pages through the list', async () => {
    const user = userEvent.setup()
    mockMe(['User'])
    const requests: URL[] = []
    serveStale({ total: 120 }, requests)

    renderWithProviders(<StalePersonnelPage />, { route: '/personnel/stale' })

    await screen.findByText('Page 1 of 3')
    await user.click(screen.getByRole('button', { name: 'Next' }))

    await waitFor(() => expect(requests.at(-1)?.searchParams.get('page')).toBe('2'))
    expect(await screen.findByText('Page 2 of 3')).toBeInTheDocument()
  })

  it('filters by status, keeps the filter in the URL, and clears it with All', async () => {
    const user = userEvent.setup()
    mockMe(['User'])
    const requests: URL[] = []
    serveStale({}, requests)

    renderWithProviders(<StalePersonnelPage />, { route: '/personnel/stale?page=2' })
    await screen.findByRole('link', { name: 'Alice Anders' })

    await user.click(screen.getByRole('button', { name: /^Red/ }))

    await waitFor(() => expect(requests.at(-1)?.searchParams.get('status')).toBe('Red'))
    expect(requests.at(-1)?.searchParams.get('page')).toBe('1')
    expect(screen.getByRole('button', { name: /^Red/ })).toHaveAttribute('aria-pressed', 'true')
    expect(await screen.findByRole('link', { name: 'Bob Brown' })).toBeInTheDocument()
    expect(screen.queryByRole('link', { name: 'Alice Anders' })).not.toBeInTheDocument()

    await user.click(screen.getByRole('button', { name: /^All/ }))

    await waitFor(() => expect(requests.at(-1)?.searchParams.has('status')).toBe(false))
    expect(await screen.findByRole('link', { name: 'Alice Anders' })).toBeInTheDocument()
  })

  it('applies the status filter from the URL', async () => {
    mockMe(['User'])
    const requests: URL[] = []
    serveStale({}, requests)

    renderWithProviders(<StalePersonnelPage />, { route: '/personnel/stale?status=Green' })

    expect(await screen.findByRole('link', { name: 'Alice Anders' })).toBeInTheDocument()
    expect(requests.at(-1)?.searchParams.get('status')).toBe('Green')
    expect(screen.getByRole('button', { name: /^Green/ })).toHaveAttribute('aria-pressed', 'true')
  })

  it('names the filter in the empty state', async () => {
    mockMe(['User'])
    serveStale({ items: [] })

    renderWithProviders(<StalePersonnelPage />, { route: '/personnel/stale?status=Red' })

    expect(await screen.findByText('No stale Red personnel.')).toBeInTheDocument()
  })
})
