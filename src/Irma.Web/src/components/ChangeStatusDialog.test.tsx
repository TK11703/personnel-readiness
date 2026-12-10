import { screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { http, HttpResponse } from 'msw'
import { describe, expect, it, vi } from 'vitest'
import { server } from '../test/server'
import { renderWithProviders } from '../test/utils'
import { ChangeStatusDialog } from './ChangeStatusDialog'

const person = {
  id: '11111111-1111-1111-1111-111111111111',
  displayName: 'Grace Hopper',
  email: 'grace@example.test',
  status: 'Green' as const,
  location: null,
  isActive: true,
  updatedAt: '2026-01-01T00:00:00Z',
}

describe('ChangeStatusDialog', () => {
  it('previews the change only once a different status is chosen', async () => {
    const user = userEvent.setup()
    renderWithProviders(<ChangeStatusDialog person={person} onClose={() => {}} />)
    const dialog = screen.getByRole('dialog')
    expect(dialog).not.toHaveTextContent('Green → Red')

    await user.selectOptions(screen.getByLabelText('Status'), 'Red')

    expect(dialog).toHaveTextContent('Green → Red')
  })

  it('opens with a requested status already chosen', () => {
    renderWithProviders(
      <ChangeStatusDialog person={person} initialStatus="Yellow" onClose={() => {}} />,
    )

    expect(screen.getByLabelText('Status')).toHaveValue('Yellow')
    expect(screen.getByRole('dialog')).toHaveTextContent('Green → Yellow')
  })

  it('submits the chosen status and note, then closes', async () => {
    const user = userEvent.setup()
    const onClose = vi.fn()
    let body: unknown
    server.use(
      http.put('*/api/v1/personnel/:id/status', async ({ request }) => {
        body = await request.json()
        return HttpResponse.json({ ...person, status: 'Red' })
      }),
    )

    renderWithProviders(<ChangeStatusDialog person={person} onClose={onClose} />)
    await user.selectOptions(screen.getByLabelText('Status'), 'Red')
    await user.type(screen.getByLabelText('Note'), 'needs paperwork')
    await user.click(screen.getByRole('button', { name: 'Save' }))

    await waitFor(() => expect(onClose).toHaveBeenCalled())
    expect(body).toEqual({ status: 'Red', note: 'needs paperwork' })
  })

  it('starts on the current status and limits the note to 1000 characters', () => {
    renderWithProviders(<ChangeStatusDialog person={person} onClose={() => {}} />)

    expect(screen.getByLabelText('Status')).toHaveValue('Green')
    expect(screen.getByLabelText('Note')).toHaveAttribute('maxlength', '1000')
    expect(screen.getByRole('dialog', { name: /Grace Hopper/ })).toBeInTheDocument()
  })

  it('shows an error and stays open when the request fails', async () => {
    const user = userEvent.setup()
    const onClose = vi.fn()
    server.use(
      http.put('*/api/v1/personnel/:id/status', () => new HttpResponse(null, { status: 500 })),
    )

    renderWithProviders(<ChangeStatusDialog person={person} onClose={onClose} />)
    await user.click(screen.getByRole('button', { name: 'Save' }))

    expect(await screen.findByRole('alert')).toHaveTextContent('Could not change the status')
    expect(onClose).not.toHaveBeenCalled()
  })

  it('closes without saving on Cancel', async () => {
    const user = userEvent.setup()
    const onClose = vi.fn()

    renderWithProviders(<ChangeStatusDialog person={person} onClose={onClose} />)
    await user.click(screen.getByRole('button', { name: 'Cancel' }))

    expect(onClose).toHaveBeenCalled()
  })
})
