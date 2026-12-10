import { screen, within } from '@testing-library/react'
import { http, HttpResponse } from 'msw'
import { describe, expect, it } from 'vitest'
import { server } from '../test/server'
import { formatStamp } from '../format'
import { mockMe, renderWithProviders } from '../test/utils'
import { DashboardPage } from './DashboardPage'

const populated = {
  counts: { red: 1, yellow: 2, green: 3, total: 6 },
  needsAttention: {
    thresholdMonths: 3,
    total: 2,
    items: [
      {
        personId: 'p7',
        displayName: 'Stale Sam',
        status: 'Green',
        lastStatusUpdateAt: '2026-01-05T10:00:00Z',
      },
      {
        personId: 'p8',
        displayName: 'Overdue Olive',
        status: 'Yellow',
        lastStatusUpdateAt: '2026-02-10T10:00:00Z',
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
      note: 'missing paperwork',
      changedByName: 'Una User',
      changedAt: '2026-03-01T10:00:00Z',
    },
    {
      id: 'c0',
      personId: 'p2',
      personName: 'Ada Lovelace',
      previousStatus: null,
      newStatus: 'Green',
      note: null,
      changedByName: 'Ada Admin',
      changedAt: '2026-02-01T10:00:00Z',
    },
  ],
  upcomingEvents: [
    {
      id: 'e1',
      title: 'Field exercise',
      startsAt: '2026-04-01T09:00:00Z',
      endsAt: '2026-04-01T17:00:00Z',
      isCancelled: false,
      locationLabel: 'Training ground',
      radiusMiles: 5,
      linkedCount: 12,
      redCount: 2,
    },
  ],
}

function serve(body: Parameters<typeof HttpResponse.json>[0]) {
  server.use(http.get('*/api/v1/dashboard', () => HttpResponse.json(body)))
}

describe('DashboardPage', () => {
  it('shows Red, Yellow and Green counts and the total', async () => {
    mockMe(['User'])
    serve(populated)

    renderWithProviders(<DashboardPage />)

    expect(await screen.findByRole('link', { name: /Red/ })).toHaveTextContent('1')
    expect(screen.getByRole('link', { name: /Yellow/ })).toHaveTextContent('2')
    expect(screen.getByRole('link', { name: /Green/ })).toHaveTextContent('3')
    expect(screen.getByText('6 personnel')).toBeInTheDocument()
    expect(screen.getByText('3 of 6 Green')).toBeInTheDocument()
  })

  it('lists the people who have not updated their status, whatever their status', async () => {
    mockMe(['User'])
    serve(populated)

    renderWithProviders(<DashboardPage />)

    const attention = await screen.findByRole('region', { name: 'Needs attention' })
    expect(within(attention).getByRole('link', { name: 'Stale Sam' })).toHaveAttribute(
      'href',
      '/personnel/p7',
    )
    expect(within(attention).getByRole('link', { name: 'Overdue Olive' })).toBeInTheDocument()
    expect(within(attention).getByText('Green')).toHaveClass('status-badge--Green')
    expect(within(attention).getByText('Yellow')).toHaveClass('status-badge--Yellow')
    expect(attention).toHaveTextContent(formatStamp('2026-01-05T10:00:00Z'))
  })

  it('does not list a Red person only because they are Red', async () => {
    mockMe(['User'])
    serve(populated)

    renderWithProviders(<DashboardPage />)

    const attention = await screen.findByRole('region', { name: 'Needs attention' })
    expect(within(attention).queryByText('Red')).not.toBeInTheDocument()
    expect(within(attention).queryByRole('link', { name: 'Grace Hopper' })).not.toBeInTheDocument()
  })

  it('hides the needs-attention section when nobody is stale, even if some are Red', async () => {
    mockMe(['User'])
    serve({ ...populated, needsAttention: { thresholdMonths: 3, total: 0, items: [] } })

    renderWithProviders(<DashboardPage />)

    await screen.findByText('3 of 6 Green')
    expect(screen.queryByRole('region', { name: 'Needs attention' })).not.toBeInTheDocument()
  })

  it('links to the full stale list only when more people are stale than shown', async () => {
    mockMe(['User'])
    serve({ ...populated, needsAttention: { ...populated.needsAttention, total: 9 } })

    const { unmount } = renderWithProviders(<DashboardPage />)
    const more = await screen.findByRole('link', { name: 'All 9 not updated in 3 months' })
    expect(more).toHaveAttribute('href', '/personnel/stale')
    unmount()

    serve(populated)
    renderWithProviders(<DashboardPage />)
    await screen.findByRole('region', { name: 'Needs attention' })
    expect(screen.queryByRole('link', { name: /^All \d+ not updated/ })).not.toBeInTheDocument()
  })

  it('uses the threshold from the API in its wording', async () => {
    mockMe(['User'])
    serve({
      ...populated,
      needsAttention: { ...populated.needsAttention, thresholdMonths: 1, total: 9 },
    })

    renderWithProviders(<DashboardPage />)

    expect(
      await screen.findByRole('link', { name: 'All 9 not updated in 1 month' }),
    ).toBeInTheDocument()
  })

  it('drills down from each count to the filtered personnel list', async () => {
    mockMe(['User'])
    serve(populated)

    renderWithProviders(<DashboardPage />)

    expect(await screen.findByRole('link', { name: /Red/ })).toHaveAttribute(
      'href',
      '/personnel?status=Red',
    )
    expect(screen.getByRole('link', { name: /Yellow/ })).toHaveAttribute(
      'href',
      '/personnel?status=Yellow',
    )
    expect(screen.getByRole('link', { name: /Green/ })).toHaveAttribute(
      'href',
      '/personnel?status=Green',
    )
  })

  it('lists recent status changes and upcoming events', async () => {
    mockMe(['User'])
    serve(populated)

    renderWithProviders(<DashboardPage />)

    const recent = await screen.findByRole('region', { name: 'Recent status changes' })
    expect(within(recent).getByText('Grace Hopper')).toBeInTheDocument()
    expect(recent).toHaveTextContent('Green → Red')
    expect(recent).toHaveTextContent('missing paperwork')
    expect(recent).toHaveTextContent('Una User')
    expect(recent).toHaveTextContent('Added as Green')

    const upcoming = screen.getByRole('region', { name: 'Upcoming events' })
    expect(within(upcoming).getByRole('link', { name: 'Field exercise' })).toHaveAttribute(
      'href',
      '/events/e1',
    )
    expect(upcoming).toHaveTextContent('Training ground')
    expect(upcoming).toHaveTextContent('5 mi radius')
    expect(upcoming).toHaveTextContent('12 in radius')
    expect(upcoming).toHaveTextContent('2 Red')
  })

  it('explains how to get started when there is no data', async () => {
    mockMe(['User'])
    serve({
      counts: { red: 0, yellow: 0, green: 0, total: 0 },
      needsAttention: { thresholdMonths: 3, total: 0, items: [] },
      recentChanges: [],
      upcomingEvents: [],
    })

    renderWithProviders(<DashboardPage />)

    expect(await screen.findByText(/An administrator can add personnel/)).toBeInTheDocument()
    expect(screen.getByText('No recent changes.')).toBeInTheDocument()
    expect(screen.getByText('No upcoming events.')).toBeInTheDocument()
  })

  it('shows an error when the dashboard cannot be loaded', async () => {
    mockMe(['User'])
    server.use(http.get('*/api/v1/dashboard', () => new HttpResponse(null, { status: 500 })))

    renderWithProviders(<DashboardPage />)

    expect(await screen.findByRole('alert')).toHaveTextContent('Could not load the dashboard')
  })
})
