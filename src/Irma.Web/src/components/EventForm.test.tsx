import { fireEvent, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { http, HttpResponse } from 'msw'
import { describe, expect, it, vi } from 'vitest'
import { server } from '../test/server'
import { renderWithProviders } from '../test/utils'
import { EventForm } from './EventForm'

describe('EventForm required fields', () => {
  it('marks title, times, coordinates and radius as required but not the place name or address', () => {
    renderWithProviders(<EventForm onClose={() => {}} />)

    for (const label of ['Title', 'Starts', 'Ends', 'Latitude', 'Longitude', 'Radius (miles)']) {
      expect(screen.getByLabelText(label)).toBeRequired()
    }
    expect(screen.getByLabelText('Place name')).not.toBeRequired()
    expect(screen.getByLabelText('Address')).not.toBeRequired()
  })
})

const existing = {
  id: '44444444-4444-4444-4444-444444444444',
  title: 'Field exercise',
  startsAt: new Date(2030, 5, 1, 9).toISOString(),
  endsAt: new Date(2030, 5, 1, 17).toISOString(),
  isCancelled: false,
  location: { latitude: 40, longitude: -75 },
  locationLabel: 'Base',
  address: null as string | null,
  radiusMiles: 5,
  linkedPersonnel: [],
  locationUnknownPersonnel: [],
}

const match = {
  formattedAddress: '1 Main St, Town, ST 12345',
  location: { latitude: 40.5, longitude: -75.25 },
  confidence: 'High',
}

const candidates = [
  {
    formattedAddress: '128 N Main St, Springfield, IL',
    location: { latitude: 39.8, longitude: -89.65 },
    confidence: 'Medium',
  },
  {
    formattedAddress: '128 S Main St, Springfield, IL',
    location: { latitude: 39.79, longitude: -89.66 },
    confidence: 'Medium',
  },
]

const problem = (code: string, status: number, extra: object = {}) =>
  HttpResponse.json({ title: code, status, code, ...extra }, { status })

function serveLookup(matches: unknown[] = [match]) {
  let body: Record<string, unknown> | undefined
  server.use(
    http.post('*/api/v1/personnel/address-lookup', async ({ request }) => {
      body = (await request.json()) as Record<string, unknown>
      return HttpResponse.json({ matches })
    }),
  )
  return () => body
}

function captureSave(method: 'post' | 'put') {
  const sent: Record<string, unknown>[] = []
  const handler = async ({ request }: { request: Request }) => {
    sent.push((await request.json()) as Record<string, unknown>)
    return HttpResponse.json(existing, { status: method === 'post' ? 201 : 200 })
  }
  server.use(
    method === 'post'
      ? http.post('*/api/v1/events', handler)
      : http.put('*/api/v1/events/:id', handler),
  )
  return sent
}

function fill(label: string, value: string) {
  fireEvent.change(screen.getByLabelText(label), { target: { value } })
}

async function fillValid() {
  fill('Title', 'Exercise')
  fill('Starts', '2030-06-01T09:00')
  fill('Ends', '2030-06-01T17:00')
  fill('Latitude', '40.5')
  fill('Longitude', '-75.25')
  fill('Radius (miles)', '5')
}

describe('EventForm', () => {
  it('shows a message for each invalid field and does not send', async () => {
    const user = userEvent.setup()
    let sent = false
    server.use(
      http.post('*/api/v1/events', () => {
        sent = true
        return HttpResponse.json(existing, { status: 201 })
      }),
    )

    renderWithProviders(<EventForm onClose={() => {}} />)
    await user.click(screen.getByRole('button', { name: 'Save' }))

    expect(await screen.findByText('Title is required')).toBeInTheDocument()
    expect(screen.getByText('Start is required')).toBeInTheDocument()
    expect(screen.getByText('End is required')).toBeInTheDocument()
    expect(screen.getByText('Latitude and longitude are required')).toBeInTheDocument()
    expect(screen.getByText('Radius must be greater than 0')).toBeInTheDocument()
    expect(sent).toBe(false)
  })

  it.each(['0', '-3'])('rejects a radius of %s', async (radius) => {
    const user = userEvent.setup()
    renderWithProviders(<EventForm onClose={() => {}} />)
    await fillValid()
    fill('Radius (miles)', radius)

    await user.click(screen.getByRole('button', { name: 'Save' }))

    expect(await screen.findByText('Radius must be greater than 0')).toBeInTheDocument()
  })

  it('rejects an end before the start and out-of-range coordinates', async () => {
    const user = userEvent.setup()
    renderWithProviders(<EventForm onClose={() => {}} />)
    await fillValid()
    fill('Ends', '2030-06-01T08:00')
    fill('Latitude', '91')
    fill('Longitude', '-181')

    await user.click(screen.getByRole('button', { name: 'Save' }))

    expect(await screen.findByText('End must be after start')).toBeInTheDocument()
    expect(screen.getByText('Latitude must be between -90 and 90')).toBeInTheDocument()
    expect(screen.getByText('Longitude must be between -180 and 180')).toBeInTheDocument()
  })

  it('creates an event with the entered values', async () => {
    const user = userEvent.setup()
    const onClose = vi.fn()
    let body: Record<string, unknown> | undefined
    server.use(
      http.post('*/api/v1/events', async ({ request }) => {
        body = (await request.json()) as Record<string, unknown>
        return HttpResponse.json(existing, { status: 201 })
      }),
    )

    renderWithProviders(<EventForm onClose={onClose} />)
    await fillValid()
    fill('Place name', 'HQ')
    await user.click(screen.getByRole('button', { name: 'Save' }))

    await waitFor(() => expect(onClose).toHaveBeenCalled())
    expect(body).toEqual({
      title: 'Exercise',
      startsAt: new Date('2030-06-01T09:00').toISOString(),
      endsAt: new Date('2030-06-01T17:00').toISOString(),
      location: { latitude: 40.5, longitude: -75.25 },
      locationLabel: 'HQ',
      radiusMiles: 5,
      address: null,
    })
  })

  it('edits an existing event', async () => {
    const user = userEvent.setup()
    const onClose = vi.fn()
    let body: Record<string, unknown> | undefined
    server.use(
      http.put('*/api/v1/events/:id', async ({ request }) => {
        body = (await request.json()) as Record<string, unknown>
        return HttpResponse.json(existing)
      }),
    )

    renderWithProviders(<EventForm event={existing} onClose={onClose} />)
    expect(screen.getByLabelText('Title')).toHaveValue('Field exercise')
    expect(screen.getByLabelText('Radius (miles)')).toHaveValue(5)
    fill('Radius (miles)', '12')
    await user.click(screen.getByRole('button', { name: 'Save' }))

    await waitFor(() => expect(onClose).toHaveBeenCalled())
    expect(body).toMatchObject({ title: 'Field exercise', radiusMiles: 12 })
  })

  it('shows an error when saving fails', async () => {
    const user = userEvent.setup()
    server.use(http.post('*/api/v1/events', () => new HttpResponse(null, { status: 500 })))

    renderWithProviders(<EventForm onClose={() => {}} />)
    await fillValid()
    await user.click(screen.getByRole('button', { name: 'Save' }))

    expect(await screen.findByRole('alert')).toHaveTextContent('Could not save the event')
  })

  describe('address lookup', () => {
    async function fillEverythingButCoordinates() {
      fill('Title', 'Exercise')
      fill('Starts', '2030-06-01T09:00')
      fill('Ends', '2030-06-01T17:00')
      fill('Radius (miles)', '5')
    }

    it('disables Validate address while the address is empty', async () => {
      const user = userEvent.setup()
      renderWithProviders(<EventForm onClose={() => {}} />)
      const button = screen.getByRole('button', { name: 'Validate address' })
      expect(button).toBeDisabled()

      await user.type(screen.getByLabelText('Address'), '1 Main St')
      expect(button).toBeEnabled()
    })

    it('fills the coordinates from a single match without submitting the event', async () => {
      const user = userEvent.setup()
      const lookupBody = serveLookup()
      const sent = captureSave('post')

      renderWithProviders(<EventForm onClose={() => {}} />)
      await user.type(screen.getByLabelText('Address'), '1 Main St')
      await user.click(screen.getByRole('button', { name: 'Validate address' }))

      expect(await screen.findByRole('status')).toHaveTextContent(match.formattedAddress)
      expect(lookupBody()).toEqual({ address: '1 Main St' })
      expect(screen.getByLabelText('Latitude')).toHaveValue(40.5)
      expect(screen.getByLabelText('Longitude')).toHaveValue(-75.25)
      expect(screen.getByLabelText('Address')).toHaveValue(match.formattedAddress)
      expect(sent).toHaveLength(0)
    })

    it('saves the validated address with the filled coordinates', async () => {
      const user = userEvent.setup()
      const onClose = vi.fn()
      serveLookup()
      const sent = captureSave('post')

      renderWithProviders(<EventForm onClose={onClose} />)
      await fillEverythingButCoordinates()
      await user.type(screen.getByLabelText('Address'), '1 Main St')
      await user.click(screen.getByRole('button', { name: 'Validate address' }))
      await screen.findByRole('status')
      await user.click(screen.getByRole('button', { name: 'Save' }))

      await waitFor(() => expect(onClose).toHaveBeenCalled())
      expect(sent[0]).toMatchObject({
        location: { latitude: 40.5, longitude: -75.25 },
        address: match.formattedAddress,
      })
    })

    it('saves typed coordinates with no address', async () => {
      const user = userEvent.setup()
      const onClose = vi.fn()
      const sent = captureSave('post')

      renderWithProviders(<EventForm onClose={onClose} />)
      await fillValid()
      await user.click(screen.getByRole('button', { name: 'Save' }))

      await waitFor(() => expect(onClose).toHaveBeenCalled())
      expect(sent[0]).toMatchObject({
        location: { latitude: 40.5, longitude: -75.25 },
        address: null,
      })
    })

    it('still requires coordinates when only an address was typed', async () => {
      const user = userEvent.setup()
      const sent = captureSave('post')

      renderWithProviders(<EventForm onClose={() => {}} />)
      await fillEverythingButCoordinates()
      await user.type(screen.getByLabelText('Address'), '1 Main St')
      await user.click(screen.getByRole('button', { name: 'Save' }))

      expect(await screen.findByText('Latitude and longitude are required')).toBeInTheDocument()
      expect(sent).toHaveLength(0)
    })

    it('shows a not-located message and keeps the typed coordinates', async () => {
      const user = userEvent.setup()
      server.use(
        http.post('*/api/v1/personnel/address-lookup', () => problem('address_not_found', 422)),
      )

      renderWithProviders(<EventForm onClose={() => {}} />)
      fill('Latitude', '12.5')
      fill('Longitude', '-70')
      await user.type(screen.getByLabelText('Address'), 'nowhere')
      await user.click(screen.getByRole('button', { name: 'Validate address' }))

      expect(await screen.findByRole('alert')).toHaveTextContent('could not be located')
      expect(screen.getByLabelText('Latitude')).toHaveValue(12.5)
      expect(screen.getByLabelText('Longitude')).toHaveValue(-70)
    })

    it('reports an unavailable lookup and still saves with typed coordinates', async () => {
      const user = userEvent.setup()
      const onClose = vi.fn()
      server.use(
        http.post('*/api/v1/personnel/address-lookup', () => problem('geocoding_unavailable', 503)),
      )
      const sent = captureSave('post')

      renderWithProviders(<EventForm onClose={onClose} />)
      await user.type(screen.getByLabelText('Address'), '1 Main St')
      await user.click(screen.getByRole('button', { name: 'Validate address' }))
      expect(await screen.findByRole('alert')).toHaveTextContent('unavailable')
      expect(screen.getByLabelText('Latitude')).toHaveValue(null)

      await fillValid()
      await user.click(screen.getByRole('button', { name: 'Save' }))

      await waitFor(() => expect(onClose).toHaveBeenCalled())
      expect(sent[0]).toMatchObject({
        location: { latitude: 40.5, longitude: -75.25 },
        address: null,
      })
    })

    it('offers several matches and fills coordinates only when one is chosen', async () => {
      const user = userEvent.setup()
      serveLookup(candidates)

      renderWithProviders(<EventForm onClose={() => {}} />)
      await user.type(screen.getByLabelText('Address'), '128 Main St')
      await user.click(screen.getByRole('button', { name: 'Validate address' }))

      expect(
        await screen.findByRole('group', { name: 'Choose the matching address' }),
      ).toBeVisible()
      expect(screen.getByLabelText('Latitude')).toHaveValue(null)
      expect(screen.queryByRole('status')).not.toBeInTheDocument()

      await user.click(screen.getByRole('radio', { name: '128 S Main St, Springfield, IL' }))

      expect(screen.getByLabelText('Address')).toHaveValue('128 S Main St, Springfield, IL')
      expect(screen.getByLabelText('Latitude')).toHaveValue(39.79)
      expect(screen.getByLabelText('Longitude')).toHaveValue(-89.66)
    })

    it('asks to confirm a single unclear match returned as ambiguous', async () => {
      const user = userEvent.setup()
      server.use(
        http.post('*/api/v1/personnel/address-lookup', () =>
          problem('address_ambiguous', 422, { candidates: [candidates[0]] }),
        ),
      )

      renderWithProviders(<EventForm onClose={() => {}} />)
      await user.type(screen.getByLabelText('Address'), '128 Main St')
      await user.click(screen.getByRole('button', { name: 'Validate address' }))

      expect(await screen.findByRole('alert')).toHaveTextContent(
        'Confirm this address below to save it.',
      )
      expect(screen.getAllByRole('radio')).toHaveLength(1)
      expect(screen.getByLabelText('Latitude')).toHaveValue(null)
    })

    it('keeps the address of an edited event when only the title changes', async () => {
      const user = userEvent.setup()
      const onClose = vi.fn()
      const sent = captureSave('put')
      const withAddress = { ...existing, address: '9 Base Rd, Town, ST 12345' }

      renderWithProviders(<EventForm event={withAddress} onClose={onClose} />)
      expect(screen.getByLabelText('Address')).toHaveValue('9 Base Rd, Town, ST 12345')
      fill('Title', 'Renamed')
      await user.click(screen.getByRole('button', { name: 'Save' }))

      await waitFor(() => expect(onClose).toHaveBeenCalled())
      expect(sent[0]).toMatchObject({
        title: 'Renamed',
        location: { latitude: 40, longitude: -75 },
        address: '9 Base Rd, Town, ST 12345',
      })
    })

    it('keeps the coordinates of an edited event that has no address', async () => {
      const user = userEvent.setup()
      const onClose = vi.fn()
      const sent = captureSave('put')

      renderWithProviders(<EventForm event={existing} onClose={onClose} />)
      expect(screen.getByLabelText('Address')).toHaveValue('')
      fill('Title', 'Renamed')
      await user.click(screen.getByRole('button', { name: 'Save' }))

      await waitFor(() => expect(onClose).toHaveBeenCalled())
      expect(sent[0]).toMatchObject({
        location: { latitude: 40, longitude: -75 },
        address: null,
      })
    })

    it('drops the address when the coordinates are edited by hand', async () => {
      const user = userEvent.setup()
      const onClose = vi.fn()
      serveLookup()
      const sent = captureSave('post')

      renderWithProviders(<EventForm onClose={onClose} />)
      await fillEverythingButCoordinates()
      await user.type(screen.getByLabelText('Address'), '1 Main St')
      await user.click(screen.getByRole('button', { name: 'Validate address' }))
      await screen.findByRole('status')

      fill('Latitude', '41')

      expect(screen.getByLabelText('Address')).toHaveValue('')
      expect(screen.queryByRole('status')).not.toBeInTheDocument()
      await user.click(screen.getByRole('button', { name: 'Save' }))

      await waitFor(() => expect(onClose).toHaveBeenCalled())
      expect(sent[0]).toMatchObject({
        location: { latitude: 41, longitude: -75.25 },
        address: null,
      })
    })

    it('does not save an address that was changed after validating', async () => {
      const user = userEvent.setup()
      const onClose = vi.fn()
      serveLookup()
      const sent = captureSave('post')

      renderWithProviders(<EventForm onClose={onClose} />)
      await fillEverythingButCoordinates()
      await user.type(screen.getByLabelText('Address'), '1 Main St')
      await user.click(screen.getByRole('button', { name: 'Validate address' }))
      await screen.findByRole('status')

      await user.type(screen.getByLabelText('Address'), ' Apt 2')
      await user.click(screen.getByRole('button', { name: 'Save' }))

      await waitFor(() => expect(onClose).toHaveBeenCalled())
      expect(sent[0]).toMatchObject({
        location: { latitude: 40.5, longitude: -75.25 },
        address: null,
      })
    })
  })
})
