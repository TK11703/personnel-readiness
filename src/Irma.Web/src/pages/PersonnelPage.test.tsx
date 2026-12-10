import { screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { http, HttpResponse } from 'msw'
import { describe, expect, it } from 'vitest'
import { server } from '../test/server'
import { mockMe, renderWithProviders } from '../test/utils'
import { PersonnelPage } from './PersonnelPage'

const people = [
  { id: 'a', displayName: 'Alice Anders', email: 'alice@example.test', status: 'Green' },
  { id: 'b', displayName: 'Bob Brown', email: 'bob@example.test', status: 'Red' },
].map((p) => ({ ...p, location: null, isActive: true, updatedAt: '2026-01-01T00:00:00Z' }))

function servePersonnel(requests: URL[] = []) {
  server.use(
    http.get('*/api/v1/dashboard', () =>
      HttpResponse.json({
        counts: { red: 1, yellow: 0, green: 1, total: 2 },
        recentChanges: [],
        upcomingEvents: [],
      }),
    ),
    http.get('*/api/v1/personnel', ({ request }) => {
      const url = new URL(request.url)
      requests.push(url)
      const status = url.searchParams.get('status')
      const items = status ? people.filter((p) => p.status === status) : people
      return HttpResponse.json({ items, total: items.length, page: 1, pageSize: 50 })
    }),
  )
}

describe('PersonnelPage', () => {
  it('lists personnel with their status', async () => {
    mockMe(['User'])
    servePersonnel()

    renderWithProviders(<PersonnelPage />, { route: '/personnel' })

    expect(await screen.findByRole('link', { name: 'Alice Anders' })).toBeInTheDocument()
    expect(screen.getByText('Bob Brown')).toBeInTheDocument()
    expect(screen.getByText('Green', { selector: '.status-badge' })).toHaveClass(
      'status-badge--Green',
    )
    expect(screen.getByText('Red', { selector: '.status-badge' })).toHaveClass('status-badge--Red')
  })

  it('applies the status filter from the URL', async () => {
    mockMe(['User'])
    const requests: URL[] = []
    servePersonnel(requests)

    renderWithProviders(<PersonnelPage />, { route: '/personnel?status=Red' })

    expect(await screen.findByRole('link', { name: 'Bob Brown' })).toBeInTheDocument()
    expect(screen.queryByText('Alice Anders')).not.toBeInTheDocument()
    expect(requests.at(-1)?.searchParams.get('status')).toBe('Red')
    expect(screen.getByRole('button', { name: /^Red/ })).toHaveAttribute('aria-pressed', 'true')
    expect(screen.getByRole('button', { name: /^All/ })).toHaveAttribute('aria-pressed', 'false')
  })

  it('filters by status from the segmented control and shows the counts', async () => {
    const user = userEvent.setup()
    mockMe(['User'])
    const requests: URL[] = []
    servePersonnel(requests)

    renderWithProviders(<PersonnelPage />, { route: '/personnel' })
    await screen.findByText('Alice Anders')
    expect(await screen.findByRole('button', { name: /^Green/ })).toHaveTextContent('1')
    await user.click(screen.getByRole('button', { name: /^Red/ }))

    await waitFor(() => expect(requests.at(-1)?.searchParams.get('status')).toBe('Red'))
    expect(screen.getByRole('button', { name: /^Red/ })).toHaveAttribute('aria-pressed', 'true')
  })

  it('searches by name or email', async () => {
    const user = userEvent.setup()
    mockMe(['User'])
    const requests: URL[] = []
    servePersonnel(requests)

    renderWithProviders(<PersonnelPage />, { route: '/personnel' })
    await screen.findByText('Alice Anders')
    await user.type(screen.getByLabelText('Search'), 'ali')
    await user.click(screen.getByRole('button', { name: 'Search' }))

    await screen.findByText('Alice Anders')
    expect(requests.at(-1)?.searchParams.get('search')).toBe('ali')
  })

  it('lets a User change status but hides add, edit and remove', async () => {
    mockMe(['User'])
    servePersonnel()

    renderWithProviders(<PersonnelPage />, { route: '/personnel' })
    await screen.findByText('Alice Anders')

    expect(screen.getAllByRole('group', { name: /Change status for/ })).toHaveLength(2)
    expect(screen.queryByRole('link', { name: 'Add person' })).not.toBeInTheDocument()
    expect(screen.queryByRole('link', { name: /Edit/ })).not.toBeInTheDocument()
  })

  it('opens the status dialog with the picked status selected', async () => {
    const user = userEvent.setup()
    mockMe(['User'])
    servePersonnel()

    renderWithProviders(<PersonnelPage />, { route: '/personnel' })
    await screen.findByText('Alice Anders')
    await user.click(screen.getByRole('button', { name: 'Set Alice Anders to Red' }))

    expect(
      await screen.findByRole('dialog', { name: 'Change status for Alice Anders' }),
    ).toBeVisible()
    expect(screen.getByLabelText('Status')).toHaveValue('Red')
  })

  it('marks the current status as pressed and ignores picking it again', async () => {
    const user = userEvent.setup()
    mockMe(['User'])
    servePersonnel()

    renderWithProviders(<PersonnelPage />, { route: '/personnel' })
    await screen.findByText('Alice Anders')
    const current = screen.getByRole('button', { name: 'Set Alice Anders to Green' })
    expect(current).toHaveAttribute('aria-pressed', 'true')
    await user.click(current)

    expect(screen.queryByRole('dialog')).not.toBeInTheDocument()
  })

  it('links an Administrator to the add and edit pages', async () => {
    mockMe(['Administrator'])
    servePersonnel()

    renderWithProviders(<PersonnelPage />, { route: '/personnel' })
    await screen.findByText('Alice Anders')

    expect(screen.getByRole('link', { name: 'Add person' })).toHaveAttribute(
      'href',
      '/personnel/new',
    )
    expect(screen.getByRole('link', { name: 'Edit Alice Anders' })).toHaveAttribute(
      'href',
      '/personnel/a/edit',
    )
  })

  it('shows an empty state when there is nobody to list', async () => {
    mockMe(['User'])
    server.use(
      http.get('*/api/v1/personnel', () =>
        HttpResponse.json({ items: [], total: 0, page: 1, pageSize: 50 }),
      ),
    )

    renderWithProviders(<PersonnelPage />, { route: '/personnel' })

    expect(await screen.findByText('No personnel found.')).toBeInTheDocument()
    expect(screen.getByText('Nobody has been added yet.')).toBeInTheDocument()
  })

  it('tells an administrator to add the first person, and explains an empty filter', async () => {
    mockMe(['Administrator'])
    server.use(
      http.get('*/api/v1/personnel', () =>
        HttpResponse.json({ items: [], total: 0, page: 1, pageSize: 50 }),
      ),
    )
    const { unmount } = renderWithProviders(<PersonnelPage />, { route: '/personnel' })
    expect(await screen.findByText(/Add the first person/)).toBeInTheDocument()
    unmount()

    renderWithProviders(<PersonnelPage />, { route: '/personnel?status=Red' })
    expect(await screen.findByText(/Nobody matches this filter/)).toBeInTheDocument()
  })
})
