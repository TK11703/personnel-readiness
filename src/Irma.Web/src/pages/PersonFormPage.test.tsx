import { screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { http, HttpResponse } from 'msw'
import { Route, Routes } from 'react-router-dom'
import { describe, expect, it } from 'vitest'
import { server } from '../test/server'
import { mockMe, renderWithProviders } from '../test/utils'
import { PersonEditPage, PersonNewPage } from './PersonFormPage'

const id = '33333333-3333-3333-3333-333333333333'

const person = {
  id,
  displayName: 'Grace Hopper',
  email: 'grace@example.test',
  status: 'Yellow',
  address: '10 Downing St, London SW1A 2AA',
  location: { latitude: 51.5034, longitude: -0.1276 },
  locationResolvedAt: '2026-02-01T10:00:00Z',
  isActive: true,
  updatedAt: '2026-02-01T00:00:00Z',
}

function servePerson(overrides: Record<string, unknown> = {}) {
  server.use(
    http.get(`*/api/v1/personnel/${id}`, () => HttpResponse.json({ ...person, ...overrides })),
  )
}

function renderAt(route: string) {
  return renderWithProviders(
    <Routes>
      <Route path="/personnel" element={<h1>Personnel list</h1>} />
      <Route path="/personnel/new" element={<PersonNewPage />} />
      <Route path="/personnel/:id" element={<h1>Person detail</h1>} />
      <Route path="/personnel/:id/edit" element={<PersonEditPage />} />
    </Routes>,
    { route },
  )
}

describe('person form pages', () => {
  it('shows the add form to an administrator and opens the new person after saving', async () => {
    const user = userEvent.setup()
    mockMe(['Administrator'])
    server.use(
      http.post('*/api/v1/personnel', async ({ request }) =>
        HttpResponse.json(
          { ...person, ...((await request.json()) as Record<string, unknown>) },
          { status: 201 },
        ),
      ),
    )

    renderAt('/personnel/new')
    expect(await screen.findByRole('heading', { name: 'Add person' })).toBeInTheDocument()
    await user.type(screen.getByLabelText('Name'), 'New Person')
    await user.type(screen.getByLabelText('Email'), 'new@example.test')
    await user.click(screen.getByRole('button', { name: 'Save' }))

    expect(await screen.findByRole('heading', { name: 'Person detail' })).toBeInTheDocument()
  })

  it('keeps a User out of the add form', async () => {
    mockMe(['User'])

    renderAt('/personnel/new')

    expect(await screen.findByRole('alert')).toHaveTextContent('Only administrators')
    expect(screen.queryByLabelText('Name')).not.toBeInTheDocument()
  })

  it('opens the edit form with the current address', async () => {
    mockMe(['Administrator'])
    servePerson()

    renderAt(`/personnel/${id}/edit`)

    expect(await screen.findByRole('heading', { name: 'Edit person' })).toBeInTheDocument()
    expect(screen.getByLabelText('Address')).toHaveValue('10 Downing St, London SW1A 2AA')
  })

  it('shows an empty address for a person who only has legacy coordinates', async () => {
    mockMe(['Administrator'])
    servePerson({ address: null, locationResolvedAt: null })

    renderAt(`/personnel/${id}/edit`)

    await screen.findByRole('heading', { name: 'Edit person' })
    expect(screen.getByLabelText('Address')).toHaveValue('')
  })

  it('returns to the person after saving and to the list after removing', async () => {
    const user = userEvent.setup()
    mockMe(['Administrator'])
    servePerson()
    server.use(
      http.put(`*/api/v1/personnel/${id}`, () => HttpResponse.json(person)),
      http.delete(`*/api/v1/personnel/${id}`, () => new HttpResponse(null, { status: 204 })),
    )

    const { unmount } = renderAt(`/personnel/${id}/edit`)
    await screen.findByRole('heading', { name: 'Edit person' })
    await user.click(screen.getByRole('button', { name: 'Save' }))
    expect(await screen.findByRole('heading', { name: 'Person detail' })).toBeInTheDocument()
    unmount()

    renderAt(`/personnel/${id}/edit`)
    await screen.findByRole('heading', { name: 'Edit person' })
    await user.click(screen.getByRole('button', { name: 'Remove person' }))
    await user.click(screen.getByRole('button', { name: 'Confirm remove' }))
    await waitFor(() =>
      expect(screen.getByRole('heading', { name: 'Personnel list' })).toBeInTheDocument(),
    )
  })

  it('shows a not found message for an unknown person', async () => {
    mockMe(['Administrator'])
    server.use(http.get(`*/api/v1/personnel/${id}`, () => new HttpResponse(null, { status: 404 })))

    renderAt(`/personnel/${id}/edit`)

    expect(await screen.findByText('Person not found.')).toBeInTheDocument()
  })
})
