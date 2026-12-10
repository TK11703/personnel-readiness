import { render, screen } from '@testing-library/react'
import { describe, expect, it } from 'vitest'
import { Loading } from './Loading'

describe('Loading', () => {
  it('announces loading to assistive technology and marks the region busy', () => {
    render(<Loading />)

    const status = screen.getByRole('status')
    expect(status).toHaveTextContent('Loading…')
    expect(status).toHaveAttribute('aria-busy', 'true')
  })

  it('has a board variant with a headline block and bar', () => {
    const { container } = render(<Loading variant="board" />)

    expect(container.querySelector('.skeleton__block')).not.toBeNull()
    expect(container.querySelector('.skeleton__bar')).not.toBeNull()
  })
})
