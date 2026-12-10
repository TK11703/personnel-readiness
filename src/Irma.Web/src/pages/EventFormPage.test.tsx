import { screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { http, HttpResponse } from 'msw'
import { Route, Routes } from 'react-router-dom'
import { describe, expect, it } from 'vitest'
import { server } from '../test/server'
import { mockMe, renderWithProviders } from '../test/utils'
import { EventEditPage, EventNewPage } from './EventFormPage'

const id = '44444444-4444-4444-4444-444444444444'

const event = {
  id,
  title: 'Field exercise',
  startsAt: new Date(2030, 5, 1, 9).toISOString(),
  endsAt: new Date(2030, 5, 1, 17).toISOString(),
  isCancelled: false,
  location: { latitude: 40, longitude: -75 },
  locationLabel: 'Base',
  address: null,
  radiusMiles: 5,
  linkedPersonnel: [],
  locationUnknownPersonnel: [],
}

function renderAt(route: string) {
  return renderWithProviders(
    <Routes>
      <Route path="/events" element={<h1>Events calendar</h1>} />
      <Route path="/events/new" element={<EventNewPage />} />
      <Route path="/events/:id" element={<h1>Event detail</h1>} />
      <Route path="/events/:id/edit" element={<EventEditPage />} />
    </Routes>,
    { route },
  )
}

describe('event form pages', () => {
  it('shows the new event form to an administrator', async () => {
    mockMe(['Administrator'])

    renderAt('/events/new')

    expect(await screen.findByRole('heading', { name: 'New event' })).toBeInTheDocument()
    expect(screen.getByLabelText('Title')).toBeInTheDocument()
  })

  it('keeps a User out of the new event form', async () => {
    mockMe(['User'])

    renderAt('/events/new')

    expect(await screen.findByRole('alert')).toHaveTextContent('Only administrators')
    expect(screen.queryByLabelText('Title')).not.toBeInTheDocument()
  })

  it('opens the edit form with the event values and returns to the event after saving', async () => {
    const user = userEvent.setup()
    mockMe(['Administrator'])
    server.use(
      http.get(`*/api/v1/events/${id}`, () => HttpResponse.json(event)),
      http.put(`*/api/v1/events/${id}`, () => HttpResponse.json(event)),
    )

    renderAt(`/events/${id}/edit`)

    expect(await screen.findByRole('heading', { name: 'Edit event' })).toBeInTheDocument()
    expect(screen.getByLabelText('Title')).toHaveValue('Field exercise')
    await user.click(screen.getByRole('button', { name: 'Save' }))
    expect(await screen.findByRole('heading', { name: 'Event detail' })).toBeInTheDocument()
  })

  it('shows a not found message for an unknown event', async () => {
    mockMe(['Administrator'])
    server.use(http.get(`*/api/v1/events/${id}`, () => new HttpResponse(null, { status: 404 })))

    renderAt(`/events/${id}/edit`)

    expect(await screen.findByText('Event not found.')).toBeInTheDocument()
  })
})
