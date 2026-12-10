import { screen, within } from '@testing-library/react'
import { describe, expect, it } from 'vitest'
import { mockMe, renderWithProviders } from './test/utils'
import { App } from './App'

describe('App shell', () => {
  it('shows navigation and the signed-in user with roles', async () => {
    mockMe(['Administrator'], { displayName: 'Ada Admin' })
    const { server } = await import('./test/server')
    const { http, HttpResponse } = await import('msw')
    server.use(
      http.get('*/api/v1/dashboard', () =>
        HttpResponse.json({
          counts: { red: 0, yellow: 0, green: 0, total: 0 },
          needsAttention: { thresholdMonths: 3, total: 0, items: [] },
          recentChanges: [],
          upcomingEvents: [],
        }),
      ),
    )

    renderWithProviders(<App />)

    expect(await screen.findByText('Ada Admin')).toBeInTheDocument()
    expect(screen.getByText('Administrator')).toBeInTheDocument()
    expect(screen.getByRole('link', { name: 'Dashboard' })).toBeInTheDocument()
    expect(screen.getByRole('link', { name: 'Personnel' })).toBeInTheDocument()
    expect(screen.getByRole('link', { name: 'Events' })).toBeInTheDocument()
  })

  it('shows the live readiness counts in the header on every page', async () => {
    mockMe(['User'])
    const { server } = await import('./test/server')
    const { http, HttpResponse } = await import('msw')
    server.use(
      http.get('*/api/v1/dashboard', () =>
        HttpResponse.json({
          counts: { red: 2, yellow: 1, green: 4, total: 7 },
          needsAttention: { thresholdMonths: 3, total: 0, items: [] },
          recentChanges: [],
          upcomingEvents: [],
        }),
      ),
    )

    renderWithProviders(<App />, { route: '/events' })

    const strip = await screen.findByRole('group', { name: 'Readiness summary' })
    expect(await within(strip).findByRole('link', { name: '2 Red' })).toHaveAttribute(
      'href',
      '/personnel?status=Red',
    )
    expect(within(strip).getByRole('link', { name: '4 Green' })).toBeInTheDocument()
  })

  it('shows a designed not-found page with a way back', async () => {
    mockMe(['User'])
    const { server } = await import('./test/server')
    const { http, HttpResponse } = await import('msw')
    server.use(
      http.get('*/api/v1/dashboard', () =>
        HttpResponse.json({
          counts: { red: 0, yellow: 0, green: 0, total: 0 },
          needsAttention: { thresholdMonths: 3, total: 0, items: [] },
          recentChanges: [],
          upcomingEvents: [],
        }),
      ),
    )

    renderWithProviders(<App />, { route: '/nowhere' })

    expect(await screen.findByRole('heading', { name: 'Page not found' })).toBeInTheDocument()
    expect(screen.getByRole('link', { name: 'Back to the dashboard' })).toHaveAttribute('href', '/')
  })

  it('tells a user with no access to ask for a role', async () => {
    const { server } = await import('./test/server')
    const { http, HttpResponse } = await import('msw')
    server.use(http.get('*/api/v1/me', () => new HttpResponse(null, { status: 403 })))

    renderWithProviders(<App />)

    expect(await screen.findByRole('alert')).toHaveTextContent('You do not have access')
  })
})
