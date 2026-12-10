import { screen, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { http, HttpResponse } from 'msw'
import { Route, Routes } from 'react-router-dom'
import { describe, expect, it } from 'vitest'
import { server } from '../test/server'
import { mockMe, renderWithProviders } from '../test/utils'
import { EventDetailPage } from './EventDetailPage'

const id = '55555555-5555-5555-5555-555555555555'

const detail = {
  id,
  title: 'Field exercise',
  startsAt: new Date(2030, 5, 1, 9).toISOString(),
  endsAt: new Date(2030, 5, 1, 17).toISOString(),
  isCancelled: false,
  location: { latitude: 40, longitude: -75 },
  locationLabel: 'Training ground',
  radiusMiles: 5,
  linkedPersonnel: [
    {
      personId: 'p1',
      displayName: 'Near Green',
      status: 'Green',
      distanceMiles: 0.4,
      overlapsOtherEvent: false,
      location: { latitude: 40.005, longitude: -75 },
    },
    {
      personId: 'p2',
      displayName: 'Far Red',
      status: 'Red',
      distanceMiles: 4.2,
      overlapsOtherEvent: true,
      location: { latitude: 40.06, longitude: -75 },
    },
  ],
  locationUnknownPersonnel: [{ personId: 'p3', displayName: 'Nowhere Person' }],
}

function serve(body: object) {
  server.use(
    http.get(`*/api/v1/events/${id}`, () => HttpResponse.json(body)),
    http.get('*/api/v1/maps/tiles/*', () => new HttpResponse(null, { status: 503 })),
  )
}

function renderPage() {
  return renderWithProviders(
    <Routes>
      <Route path="/events/:id" element={<EventDetailPage />} />
    </Routes>,
    { route: `/events/${id}` },
  )
}

describe('EventDetailPage', () => {
  it('lists linked personnel with their status and distance', async () => {
    mockMe(['User'])
    serve(detail)

    renderPage()

    expect(await screen.findByRole('heading', { name: 'Field exercise' })).toBeInTheDocument()
    expect(screen.getByText(/Training ground/)).toBeInTheDocument()
    expect(screen.getByText(/within 5 miles/)).toBeInTheDocument()
    const table = screen.getByRole('table', { name: 'Linked personnel' })
    const green = within(table).getByRole('row', { name: /Near Green/ })
    expect(green).toHaveTextContent('Green')
    expect(green).toHaveTextContent('0.4 mi')
  })

  it('shows the saved address alongside the place name and coordinates', async () => {
    mockMe(['User'])
    serve({ ...detail, address: '1 Main St, Town, ST 12345' })

    renderPage()

    const location = await screen.findByText(/1 Main St, Town, ST 12345/)
    expect(location).toHaveTextContent('Training ground')
    expect(screen.getByText('40, -75')).toBeInTheDocument()
  })

  it('shows no address text for an event without one', async () => {
    mockMe(['User'])
    serve({ ...detail, address: null })

    renderPage()

    expect(await screen.findByText('Training ground')).toBeInTheDocument()
  })

  it('lists Red people first and draws the range map', async () => {
    const user = userEvent.setup()
    mockMe(['User'])
    serve(detail)

    renderPage()

    const table = await screen.findByRole('table', { name: 'Linked personnel' })
    const rows = within(table).getAllByRole('row').slice(1)
    expect(rows[0]).toHaveTextContent('Far Red')
    expect(rows[1]).toHaveTextContent('Near Green')
    expect(
      screen.getByRole('img', {
        name: 'Map of the event range: 2 personnel within 5 miles, 1 Red',
      }),
    ).toBeInTheDocument()
    expect(screen.getByText(/2 in range/)).toHaveTextContent('1 Red')

    await user.hover(rows[0])
    expect(rows[0]).toHaveClass('is-active')
    expect(
      await screen.findByText('Base map unavailable. Showing range and positions only.'),
    ).toBeInTheDocument()
  })

  it('highlights Red personnel and flags overlaps', async () => {
    mockMe(['User'])
    serve(detail)

    renderPage()

    const red = await screen.findByRole('row', { name: /Far Red/ })
    expect(red).toHaveClass('row--Red')
    expect(red).toHaveTextContent('Overlaps another event')
    expect(screen.getByRole('row', { name: /Near Green/ })).not.toHaveClass('row--Red')
    expect(screen.getByRole('row', { name: /Near Green/ })).not.toHaveTextContent('Overlaps')
  })

  it('lists personnel with no location separately', async () => {
    mockMe(['User'])
    serve(detail)

    renderPage()

    const section = await screen.findByRole('region', { name: 'Location unknown' })
    expect(within(section).getByText('Nowhere Person')).toBeInTheDocument()
  })

  it('shows an empty message when nobody is within the radius', async () => {
    mockMe(['User'])
    serve({ ...detail, linkedPersonnel: [], locationUnknownPersonnel: [] })

    renderPage()

    expect(await screen.findByText('Nobody is within the radius.')).toBeInTheDocument()
  })

  it('shows edit and cancel to Administrators and a cancelled banner', async () => {
    mockMe(['Administrator'])
    serve(detail)
    const { unmount } = renderPage()
    expect(await screen.findByRole('link', { name: 'Edit event' })).toBeInTheDocument()
    expect(screen.getByRole('button', { name: 'Cancel event' })).toBeInTheDocument()
    unmount()

    serve({ ...detail, isCancelled: true })
    renderPage()
    expect(await screen.findByText('This event is cancelled.')).toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'Cancel event' })).not.toBeInTheDocument()
  })

  it('hides edit and cancel from a User', async () => {
    mockMe(['User'])
    serve(detail)

    renderPage()
    await screen.findByRole('heading', { name: 'Field exercise' })

    expect(screen.queryByRole('link', { name: 'Edit event' })).not.toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'Cancel event' })).not.toBeInTheDocument()
  })

  it('cancels only after confirmation', async () => {
    const user = userEvent.setup()
    mockMe(['Administrator'])
    let cancelled = false
    server.use(
      http.get(`*/api/v1/events/${id}`, () =>
        HttpResponse.json({ ...detail, isCancelled: cancelled }),
      ),
      http.post(`*/api/v1/events/${id}/cancel`, () => {
        cancelled = true
        return HttpResponse.json({ ...detail, isCancelled: true })
      }),
    )

    renderPage()
    await user.click(await screen.findByRole('button', { name: 'Cancel event' }))
    expect(cancelled).toBe(false)
    await user.click(screen.getByRole('button', { name: 'Confirm cancel' }))

    await screen.findByText('This event is cancelled.')
    expect(cancelled).toBe(true)
  })

  it('shows a not found message for an unknown event', async () => {
    mockMe(['User'])
    server.use(http.get(`*/api/v1/events/${id}`, () => new HttpResponse(null, { status: 404 })))

    renderPage()

    expect(await screen.findByText('Event not found.')).toBeInTheDocument()
  })
})
