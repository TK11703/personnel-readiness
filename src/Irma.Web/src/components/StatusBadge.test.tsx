import { render, screen } from '@testing-library/react'
import { describe, expect, it } from 'vitest'
import { StatusBadge } from './StatusBadge'

describe('StatusBadge', () => {
  it.each(['Red', 'Yellow', 'Green'] as const)('shows %s as text, not by color alone', (status) => {
    render(<StatusBadge status={status} />)

    const badge = screen.getByText(status)
    expect(badge).toBeInTheDocument()
    expect(badge).toHaveClass(`status-badge--${status}`)
    expect(badge).toHaveAccessibleName(`Status: ${status}`)
  })
})
