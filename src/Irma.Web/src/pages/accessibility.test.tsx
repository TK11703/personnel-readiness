import { screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { http, HttpResponse } from 'msw'
import { Route, Routes } from 'react-router-dom'
import { axe } from 'vitest-axe'
import * as axeMatchers from 'vitest-axe/matchers'
import { describe, expect, it } from 'vitest'
import { PersonForm } from '../components/PersonForm'
import { EventForm } from '../components/EventForm'
import { server } from '../test/server'
import { mockMe, renderWithProviders } from '../test/utils'
import { DashboardPage } from './DashboardPage'
import { EventDetailPage } from './EventDetailPage'
import { EventsPage } from './EventsPage'
import { PersonDetailPage } from './PersonDetailPage'
import { PersonnelPage } from './PersonnelPage'

expect.extend(axeMatchers)

declare module 'vitest' {
  interface Assertion {
    toHaveNoViolations(): void
  }
  interface AsymmetricMatchersContaining {
    toHaveNoViolations(): void
  }
}

// Pages render without the Layout here, so landmark-region and colour-contrast (not computable in jsdom)
// rules are not meaningful; everything else is enforced.
const axeOptions = { rules: { region: { enabled: false }, 'color-contrast': { enabled: false } } }

describe('accessibility', () => {
  it('Dashboard has no violations and shows status as text', async () => {
    mockMe(['Administrator'])
    server.use(
      http.get('*/api/v1/dashboard', () =>
        HttpResponse.json({
          counts: { red: 1, yellow: 2, green: 3, total: 6 },
          needsAttention: {
            thresholdMonths: 3,
            total: 9,
            items: [
              {
                personId: 'p7',
                displayName: 'Stale Sam',
                status: 'Green',
                lastStatusUpdateAt: '2026-01-05T10:00:00Z',
              },
            ],
          },
          recentChanges: [
            {
              id: 'c1',
              personId: 'p1',
              personName: 'Grace Hopper',
              previousStatus: 'Green',
              newStatus: 'Red',
              note: 'note',
              changedByName: 'Una User',
              changedAt: '2026-03-01T10:00:00Z',
            },
          ],
          upcomingEvents: [
            {
              id: 'e1',
              title: 'Field exercise',
              startsAt: '2026-04-01T09:00:00Z',
              endsAt: '2026-04-01T17:00:00Z',
              isCancelled: false,
              locationLabel: null,
              radiusMiles: 5,
              linkedCount: 3,
              redCount: 1,
            },
          ],
        }),
      ),
    )

    const { container } = renderWithProviders(<DashboardPage />)
    expect(await screen.findByRole('link', { name: /Red/ })).toHaveTextContent('Red')
    expect(screen.getByRole('link', { name: /Yellow/ })).toHaveTextContent('Yellow')
    expect(screen.getByRole('link', { name: /Green/ })).toHaveTextContent('Green')

    expect(await axe(container, axeOptions)).toHaveNoViolations()
  })

  it('Personnel has no violations and shows status as text', async () => {
    mockMe(['Administrator'])
    server.use(
      http.get('*/api/v1/personnel', () =>
        HttpResponse.json({
          items: [
            {
              id: 'a',
              displayName: 'Alice Anders',
              email: 'alice@example.test',
              status: 'Red',
              location: null,
              isActive: true,
              updatedAt: '2026-01-01T00:00:00Z',
            },
          ],
          total: 1,
          page: 1,
          pageSize: 50,
        }),
      ),
    )

    const { container } = renderWithProviders(<PersonnelPage />, { route: '/personnel' })
    await screen.findByRole('link', { name: 'Alice Anders' })
    expect(screen.getByText('Red', { selector: '.status-badge' })).toBeInTheDocument()

    expect(await axe(container, axeOptions)).toHaveNoViolations()
  })

  it('Person detail with an address and the Edit button has no violations', async () => {
    mockMe(['Administrator'])
    const id = '44444444-4444-4444-4444-444444444444'
    server.use(
      http.get(`*/api/v1/personnel/${id}`, () =>
        HttpResponse.json({
          id,
          displayName: 'Grace Hopper',
          email: 'grace@example.test',
          status: 'Green',
          address: '1 Main St, Town, ST 12345',
          location: { latitude: 40.5, longitude: -75.25 },
          locationResolvedAt: '2026-02-01T10:00:00Z',
          isActive: true,
          updatedAt: '2026-02-01T00:00:00Z',
        }),
      ),
      http.get(`*/api/v1/personnel/${id}/status-history`, () => HttpResponse.json([])),
    )

    const { container } = renderWithProviders(
      <Routes>
        <Route path="/personnel/:id" element={<PersonDetailPage />} />
      </Routes>,
      { route: `/personnel/${id}` },
    )
    await screen.findByRole('link', { name: 'Edit' })

    expect(await axe(container, axeOptions)).toHaveNoViolations()
  })

  it('Person form with address candidates has no violations', async () => {
    const user = userEvent.setup()
    server.use(
      http.post('*/api/v1/personnel/address-lookup', () =>
        HttpResponse.json({
          matches: [
            {
              formattedAddress: '128 N Main St, Springfield, IL',
              location: { latitude: 39.8, longitude: -89.65 },
              confidence: 'Medium',
            },
            {
              formattedAddress: '128 S Main St, Springfield, IL',
              location: { latitude: 39.79, longitude: -89.65 },
              confidence: 'Medium',
            },
          ],
        }),
      ),
    )

    renderWithProviders(<PersonForm onClose={() => {}} />)
    await user.type(screen.getByLabelText('Address'), '128 Main St')
    await user.click(screen.getByRole('button', { name: 'Validate address' }))
    await screen.findByRole('group', { name: 'Choose the matching address' })

    expect(await axe(document.body, axeOptions)).toHaveNoViolations()
  })

  it('Event form with address candidates has no violations', async () => {
    const user = userEvent.setup()
    server.use(
      http.post('*/api/v1/personnel/address-lookup', () =>
        HttpResponse.json({
          matches: [
            {
              formattedAddress: '128 N Main St, Springfield, IL',
              location: { latitude: 39.8, longitude: -89.65 },
              confidence: 'Medium',
            },
            {
              formattedAddress: '128 S Main St, Springfield, IL',
              location: { latitude: 39.79, longitude: -89.65 },
              confidence: 'Medium',
            },
          ],
        }),
      ),
    )

    renderWithProviders(<EventForm onClose={() => {}} />)
    await user.type(screen.getByLabelText('Address'), '128 Main St')
    await user.click(screen.getByRole('button', { name: 'Validate address' }))
    await screen.findByRole('group', { name: 'Choose the matching address' })

    expect(await axe(document.body, axeOptions)).toHaveNoViolations()
  })

  it('Event detail with an address has no violations', async () => {
    mockMe(['Administrator'])
    const id = '55555555-5555-5555-5555-555555555555'
    server.use(
      http.get(`*/api/v1/events/${id}`, () =>
        HttpResponse.json({
          id,
          title: 'Field exercise',
          startsAt: new Date(2030, 5, 1, 9).toISOString(),
          endsAt: new Date(2030, 5, 1, 17).toISOString(),
          isCancelled: false,
          location: { latitude: 40.5, longitude: -75.25 },
          locationLabel: 'Training ground',
          address: '1 Main St, Town, ST 12345',
          radiusMiles: 5,
          linkedPersonnel: [
            {
              personId: 'p1',
              displayName: 'Near Red',
              status: 'Red',
              distanceMiles: 0.4,
              overlapsOtherEvent: false,
              location: { latitude: 40.505, longitude: -75.25 },
            },
          ],
          locationUnknownPersonnel: [],
        }),
      ),
      http.get('*/api/v1/maps/tiles/*', () => new HttpResponse(null, { status: 503 })),
    )

    const { container } = renderWithProviders(
      <Routes>
        <Route path="/events/:id" element={<EventDetailPage />} />
      </Routes>,
      { route: `/events/${id}` },
    )
    await screen.findByText(/1 Main St, Town, ST 12345/)

    expect(await axe(container, axeOptions)).toHaveNoViolations()
  })

  it('Events has no violations', async () => {
    mockMe(['Administrator'])
    server.use(
      http.get('*/api/v1/events', () =>
        HttpResponse.json([
          {
            id: 'e1',
            title: 'Exercise',
            startsAt: new Date(2030, 5, 12, 10).toISOString(),
            endsAt: new Date(2030, 5, 12, 16).toISOString(),
            isCancelled: false,
          },
        ]),
      ),
    )

    const { container } = renderWithProviders(<EventsPage />, { route: '/events?month=2030-06' })
    await screen.findByRole('link', { name: 'Exercise' })

    expect(await axe(container, axeOptions)).toHaveNoViolations()
  })

  it('Events month view has no violations', async () => {
    mockMe(['Administrator'])
    server.use(http.get('*/api/v1/events', () => HttpResponse.json([])))

    const { container } = renderWithProviders(<EventsPage />, {
      route: '/events?month=2030-06&view=month',
    })
    await screen.findByRole('grid', { name: 'June 2030' })

    expect(await axe(container, axeOptions)).toHaveNoViolations()
  })
})
