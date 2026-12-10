import { render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { describe, expect, it, vi } from 'vitest'
import { AddressMatchPicker } from './AddressMatchPicker'

const matches = [
  {
    formattedAddress: '128 N Main St, Springfield, IL',
    location: { latitude: 39.8, longitude: -89.65 },
    confidence: 'Medium' as const,
  },
  {
    formattedAddress: '128 S Main St, Springfield, IL',
    location: { latitude: 39.79, longitude: -89.65 },
    confidence: 'Medium' as const,
  },
]

describe('AddressMatchPicker', () => {
  it('lists every candidate as a radio option in a labelled group', () => {
    render(<AddressMatchPicker matches={matches} onChoose={() => {}} />)

    const group = screen.getByRole('group', { name: 'Choose the matching address' })
    expect(group).toBeInTheDocument()
    expect(screen.getAllByRole('radio')).toHaveLength(2)
    expect(
      screen.getByRole('radio', { name: '128 N Main St, Springfield, IL' }),
    ).toBeInTheDocument()
    expect(
      screen.getByRole('radio', { name: '128 S Main St, Springfield, IL' }),
    ).toBeInTheDocument()
  })

  it('reports the chosen candidate', async () => {
    const user = userEvent.setup()
    const onChoose = vi.fn()
    render(<AddressMatchPicker matches={matches} onChoose={onChoose} />)

    await user.click(screen.getByRole('radio', { name: '128 S Main St, Springfield, IL' }))

    expect(onChoose).toHaveBeenCalledWith(matches[1])
  })

  it('can be operated with the keyboard', async () => {
    const user = userEvent.setup()
    const onChoose = vi.fn()
    render(<AddressMatchPicker matches={matches} onChoose={onChoose} />)

    await user.tab()
    await user.keyboard(' ')

    expect(onChoose).toHaveBeenCalledWith(matches[0])
  })
})
