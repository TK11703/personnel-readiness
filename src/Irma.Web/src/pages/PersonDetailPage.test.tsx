import { screen, within } from '@testing-library/react'
import { http, HttpResponse } from 'msw'
import { Route, Routes } from 'react-router-dom'
import { describe, expect, it } from 'vitest'
import { server } from '../test/server'
import { mockMe, renderWithProviders } from '../test/utils'
import { PersonDetailPage } from './PersonDetailPage'

const id = '33333333-3333-3333-3333-333333333333'

function serve(history: unknown[], overrides: Record<string, unknown> = {}) {
  server.use(
    http.get(`*/api/v1/personnel/${id}`, () =>
      HttpResponse.json({
        id,
        displayName: 'Grace Hopper',
        email: 'grace@example.test',
        status: 'Yellow',
        address: null,
        location: null,
        locationResolvedAt: null,
        isActive: true,
        updatedAt: '2026-02-01T00:00:00Z',
        ...overrides,
      }),
    ),
    http.get(`*/api/v1/personnel/${id}/status-history`, () => HttpResponse.json(history)),
  )
}

const addressed = {
  address: '10 Downing St, London SW1A 2AA',
  location: { latitude: 51.5034, longitude: -0.1276 },
  locationResolvedAt: '2026-02-01T10:00:00Z',
}

function renderPage() {
  return renderWithProviders(
    <Routes>
      <Route path="/personnel/:id" element={<PersonDetailPage />} />
    </Routes>,
    { route: `/personnel/${id}` },
  )
}

describe('PersonDetailPage', () => {
  it('shows who changed the status, from and to, the note, and when, including the initial entry', async () => {
    mockMe(['User'])
    serve([
      {
        id: 'h2',
        personId: id,
        previousStatus: 'Green',
        newStatus: 'Yellow',
        note: 'needs paperwork',
        changedByName: 'Una User',
        changedAt: '2026-02-01T10:00:00Z',
      },
      {
        id: 'h1',
        personId: id,
        previousStatus: null,
        newStatus: 'Green',
        note: null,
        changedByName: 'Ada Admin',
        changedAt: '2026-01-01T09:00:00Z',
      },
    ])

    renderPage()

    expect(await screen.findByRole('heading', { name: 'Grace Hopper' })).toBeInTheDocument()
    const rows = within(await screen.findByRole('table', { name: 'Status history' })).getAllByRole(
      'row',
    )
    const [, latest, initial] = rows

    expect(latest).toHaveTextContent('Una User')
    expect(latest).toHaveTextContent('Green → Yellow')
    expect(latest).toHaveTextContent('needs paperwork')
    expect(initial).toHaveTextContent('Ada Admin')
    expect(initial).toHaveTextContent('Added as Green')
  })

  it('lets any signed-in user open the change status dialog', async () => {
    mockMe(['User'])
    serve([])

    renderPage()
    const button = await screen.findByRole('button', { name: 'Change status' })
    button.click()

    expect(await screen.findByRole('dialog', { name: /Grace Hopper/ })).toBeInTheDocument()
  })

  it('shows a not found message for an unknown person', async () => {
    mockMe(['User'])
    server.use(
      http.get(`*/api/v1/personnel/${id}`, () => new HttpResponse(null, { status: 404 })),
      http.get(
        `*/api/v1/personnel/${id}/status-history`,
        () => new HttpResponse(null, { status: 404 }),
      ),
    )

    renderPage()

    expect(await screen.findByText('Person not found.')).toBeInTheDocument()
  })

  it('shows the address, the coordinates as read-only text, and when they were resolved', async () => {
    mockMe(['User'])
    serve([], addressed)

    renderPage()

    expect(await screen.findByText('10 Downing St, London SW1A 2AA')).toBeInTheDocument()
    expect(screen.getByText(/51\.5034, -0\.1276/)).toBeInTheDocument()
    expect(screen.getByText(/Location resolved/)).toBeInTheDocument()
    expect(screen.queryAllByRole('textbox')).toHaveLength(0)
    expect(screen.queryAllByRole('spinbutton')).toHaveLength(0)
  })

  it('shows legacy coordinates read-only with a note that no address is on file', async () => {
    mockMe(['Administrator'])
    serve([], { location: { latitude: 40, longitude: -75 } })

    renderPage()

    expect(await screen.findByText('No address on file')).toBeInTheDocument()
    expect(screen.getByText(/40, -75/)).toBeInTheDocument()
    expect(screen.queryByText(/Location resolved/)).not.toBeInTheDocument()
  })

  it('does not claim an address is missing when the person has no location either', async () => {
    mockMe(['User'])
    serve([])

    renderPage()

    await screen.findByRole('heading', { name: 'Grace Hopper' })
    expect(screen.queryByText('No address on file')).not.toBeInTheDocument()
  })

  it('offers Edit only to administrators', async () => {
    mockMe(['User'])
    serve([], addressed)
    const { unmount } = renderPage()
    await screen.findByRole('heading', { name: 'Grace Hopper' })
    expect(screen.queryByRole('link', { name: 'Edit' })).not.toBeInTheDocument()
    unmount()

    mockMe(['Administrator'])
    serve([], addressed)
    renderPage()
    expect(await screen.findByRole('link', { name: 'Edit' })).toHaveAttribute(
      'href',
      `/personnel/${id}/edit`,
    )
  })
})
