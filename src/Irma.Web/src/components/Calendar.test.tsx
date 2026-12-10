import { screen, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { describe, expect, it, vi } from 'vitest'
import { renderWithProviders } from '../test/utils'
import { Calendar } from './Calendar'

const june = new Date(2030, 5, 1)

function at(day: number, hour = 10) {
  return new Date(2030, 5, day, hour).toISOString()
}

describe('Calendar', () => {
  it('shows the month and puts each event on its day', () => {
    renderWithProviders(
      <Calendar
        month={june}
        onMonthChange={() => {}}
        events={[
          { id: 'e1', title: 'Exercise', startsAt: at(12), endsAt: at(12, 14), isCancelled: false },
          { id: 'e2', title: 'Briefing', startsAt: at(20), endsAt: at(20, 11), isCancelled: false },
        ]}
      />,
    )

    expect(screen.getByRole('heading', { name: 'June 2030' })).toBeInTheDocument()
    const day12 = screen.getByRole('gridcell', { name: 'June 12, 2030' })
    expect(within(day12).getByRole('link', { name: 'Exercise' })).toHaveAttribute(
      'href',
      '/events/e1',
    )
    expect(within(day12).queryByText('Briefing')).not.toBeInTheDocument()
    expect(
      within(screen.getByRole('gridcell', { name: 'June 20, 2030' })).getByText('Briefing'),
    ).toBeInTheDocument()
  })

  it('shows a multi-day event on every day it spans', () => {
    renderWithProviders(
      <Calendar
        month={june}
        onMonthChange={() => {}}
        events={[
          {
            id: 'e1',
            title: 'Camp',
            startsAt: at(5),
            endsAt: new Date(2030, 5, 7, 12).toISOString(),
            isCancelled: false,
          },
        ]}
      />,
    )

    for (const day of ['June 5, 2030', 'June 6, 2030', 'June 7, 2030']) {
      expect(
        within(screen.getByRole('gridcell', { name: day })).getByText('Camp'),
      ).toBeInTheDocument()
    }
    expect(
      within(screen.getByRole('gridcell', { name: 'June 8, 2030' })).queryByText('Camp'),
    ).not.toBeInTheDocument()
  })

  it('marks cancelled events', () => {
    renderWithProviders(
      <Calendar
        month={june}
        onMonthChange={() => {}}
        events={[
          { id: 'e1', title: 'Called off', startsAt: at(3), endsAt: at(3, 12), isCancelled: true },
        ]}
      />,
    )

    const link = screen.getByRole('link', { name: /Called off/ })
    expect(link).toHaveClass('calendar__event--cancelled')
    expect(link).toHaveTextContent('cancelled')
  })

  it('moves to the previous and next month', async () => {
    const user = userEvent.setup()
    const onMonthChange = vi.fn()
    renderWithProviders(<Calendar month={june} onMonthChange={onMonthChange} events={[]} />)

    await user.click(screen.getByRole('button', { name: 'Previous month' }))
    expect(onMonthChange).toHaveBeenLastCalledWith(new Date(2030, 4, 1))

    await user.click(screen.getByRole('button', { name: 'Next month' }))
    expect(onMonthChange).toHaveBeenLastCalledWith(new Date(2030, 6, 1))
  })
})
