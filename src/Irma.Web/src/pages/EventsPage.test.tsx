import { screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { http, HttpResponse } from 'msw'
import { describe, expect, it } from 'vitest'
import { server } from '../test/server'
import { mockMe, renderWithProviders } from '../test/utils'
import { EventsPage } from './EventsPage'

function at(day: number, month = 5, hour = 10) {
  return new Date(2030, month, day, hour).toISOString()
}

function serveEvents(requests: URL[] = []) {
  server.use(
    http.get('*/api/v1/events', ({ request }) => {
      const url = new URL(request.url)
      requests.push(url)
      const month = new Date(url.searchParams.get('from')!).getMonth()
      return HttpResponse.json(
        month === 5
          ? [
              {
                id: 'e1',
                title: 'Exercise',
                startsAt: at(12),
                endsAt: at(12, 5, 16),
                isCancelled: false,
              },
              {
                id: 'e2',
                title: 'Called off',
                startsAt: at(15),
                endsAt: at(15, 5, 16),
                isCancelled: true,
              },
            ]
          : [],
      )
    }),
  )
}

describe('EventsPage', () => {
  it('loads the events for the visible month onto the calendar', async () => {
    mockMe(['User'])
    const requests: URL[] = []
    serveEvents(requests)

    renderWithProviders(<EventsPage />, { route: '/events?month=2030-06' })

    expect(await screen.findByRole('link', { name: 'Exercise' })).toBeInTheDocument()
    const from = new Date(requests.at(-1)!.searchParams.get('from')!)
    const to = new Date(requests.at(-1)!.searchParams.get('to')!)
    expect(from.getMonth()).toBe(5)
    expect(from.getDate()).toBe(1)
    expect(to.getMonth()).toBe(5)
    expect(to.getDate()).toBe(30)
  })

  it('refetches when the visible range changes', async () => {
    const user = userEvent.setup()
    mockMe(['User'])
    const requests: URL[] = []
    serveEvents(requests)

    renderWithProviders(<EventsPage />, { route: '/events?month=2030-06' })
    await screen.findByRole('link', { name: 'Exercise' })
    await user.click(screen.getByRole('button', { name: 'Next month' }))

    await waitFor(() =>
      expect(new Date(requests.at(-1)!.searchParams.get('from')!).getMonth()).toBe(6),
    )
    expect(await screen.findByRole('heading', { name: 'July 2030' })).toBeInTheDocument()
    await waitFor(() =>
      expect(screen.queryByRole('link', { name: 'Exercise' })).not.toBeInTheDocument(),
    )
  })

  it('styles cancelled events as cancelled in the agenda and the month grid', async () => {
    mockMe(['User'])
    serveEvents()
    const { unmount } = renderWithProviders(<EventsPage />, { route: '/events?month=2030-06' })
    expect(await screen.findByRole('link', { name: /Called off/ })).toHaveClass(
      'agenda__event--cancelled',
    )
    unmount()

    renderWithProviders(<EventsPage />, { route: '/events?month=2030-06&view=month' })
    expect(await screen.findByRole('link', { name: /Called off/ })).toHaveClass(
      'calendar__event--cancelled',
    )
  })

  it('shows the agenda by default and switches to the month grid', async () => {
    const user = userEvent.setup()
    mockMe(['User'])
    serveEvents()

    renderWithProviders(<EventsPage />, { route: '/events?month=2030-06' })
    await screen.findByRole('link', { name: 'Exercise' })
    expect(screen.queryByRole('grid')).not.toBeInTheDocument()
    expect(screen.getByRole('button', { name: 'Agenda' })).toHaveAttribute('aria-pressed', 'true')

    await user.click(screen.getByRole('button', { name: 'Month' }))

    expect(await screen.findByRole('grid', { name: 'June 2030' })).toBeInTheDocument()
    expect(screen.getByRole('link', { name: 'Exercise' })).toBeInTheDocument()
  })

  it('says so when the month has no events', async () => {
    mockMe(['User'])
    serveEvents()

    renderWithProviders(<EventsPage />, { route: '/events?month=2030-07' })

    expect(await screen.findByText('No events this month.')).toBeInTheDocument()
  })

  it('shows the new event link to Administrators only', async () => {
    mockMe(['Administrator'])
    serveEvents()
    const { unmount } = renderWithProviders(<EventsPage />, { route: '/events?month=2030-06' })
    expect(await screen.findByRole('link', { name: 'New event' })).toHaveAttribute(
      'href',
      '/events/new',
    )
    unmount()

    mockMe(['User'])
    renderWithProviders(<EventsPage />, { route: '/events?month=2030-06' })
    await screen.findByRole('link', { name: 'Exercise' })
    expect(screen.queryByRole('link', { name: 'New event' })).not.toBeInTheDocument()
  })
})
