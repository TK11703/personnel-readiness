import { screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { http, HttpResponse } from 'msw'
import { describe, expect, it, vi } from 'vitest'
import { server } from '../test/server'
import { renderWithProviders } from '../test/utils'
import { PersonForm } from './PersonForm'

describe('PersonForm required fields', () => {
  it('marks name and email as required and leaves the address optional', () => {
    renderWithProviders(<PersonForm onClose={() => {}} />)

    expect(screen.getByLabelText('Name')).toBeRequired()
    expect(screen.getByLabelText('Email')).toBeRequired()
    expect(screen.getByLabelText('Address')).not.toBeRequired()
    expect(screen.getByLabelText('Name').closest('.field')).toHaveClass('field--required')
    expect(screen.getByLabelText('Address').closest('.field')).not.toHaveClass('field--required')
    expect(screen.getByText('Required')).toBeInTheDocument()
  })
})

const existing = {
  id: '22222222-2222-2222-2222-222222222222',
  displayName: 'Ada Lovelace',
  email: 'ada@example.test',
  status: 'Yellow' as const,
  address: '10 Downing St, London SW1A 2AA',
  location: { latitude: 10, longitude: 20 },
  locationResolvedAt: '2026-01-01T00:00:00Z',
  isActive: true,
  updatedAt: '2026-01-01T00:00:00Z',
}

const match = {
  formattedAddress: '1 Main St, Town, ST 12345',
  location: { latitude: 40.5, longitude: -75.25 },
  confidence: 'High',
}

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

describe('PersonForm', () => {
  it('adds a person with the initial status defaulting to Green and never sends coordinates', async () => {
    const user = userEvent.setup()
    const onClose = vi.fn()
    let body: Record<string, unknown> | undefined
    server.use(
      http.post('*/api/v1/personnel', async ({ request }) => {
        body = (await request.json()) as Record<string, unknown>
        return HttpResponse.json({ ...existing, ...body }, { status: 201 })
      }),
    )

    renderWithProviders(<PersonForm onClose={onClose} />)
    expect(screen.getByLabelText('Initial status')).toHaveValue('Green')
    await user.type(screen.getByLabelText('Name'), 'New Person')
    await user.type(screen.getByLabelText('Email'), 'new@example.test')
    await user.type(screen.getByLabelText('Address'), '1 Main St, Town, ST')
    await user.click(screen.getByRole('button', { name: 'Save' }))

    await waitFor(() => expect(onClose).toHaveBeenCalled())
    expect(body).toMatchObject({
      displayName: 'New Person',
      email: 'new@example.test',
      status: 'Green',
      address: '1 Main St, Town, ST',
    })
    expect(body).not.toHaveProperty('location')
  })

  it('sends no address for a new person when the field is left empty', async () => {
    const user = userEvent.setup()
    const onClose = vi.fn()
    let body: Record<string, unknown> | undefined
    server.use(
      http.post('*/api/v1/personnel', async ({ request }) => {
        body = (await request.json()) as Record<string, unknown>
        return HttpResponse.json({ ...existing, ...body }, { status: 201 })
      }),
    )

    renderWithProviders(<PersonForm onClose={onClose} />)
    await user.type(screen.getByLabelText('Name'), 'No Address')
    await user.type(screen.getByLabelText('Email'), 'none@example.test')
    await user.click(screen.getByRole('button', { name: 'Save' }))

    await waitFor(() => expect(onClose).toHaveBeenCalled())
    expect(body).toMatchObject({ address: null })
    expect(body).not.toHaveProperty('location')
  })

  it('has an address field but no latitude or longitude inputs', () => {
    renderWithProviders(<PersonForm person={existing} onClose={() => {}} />)

    expect(screen.getByLabelText('Address')).toHaveValue('10 Downing St, London SW1A 2AA')
    expect(screen.queryByLabelText('Latitude')).not.toBeInTheDocument()
    expect(screen.queryByLabelText('Longitude')).not.toBeInTheDocument()
    expect(screen.queryAllByRole('spinbutton')).toHaveLength(0)
  })

  it('validates required fields before sending', async () => {
    const user = userEvent.setup()
    renderWithProviders(<PersonForm onClose={() => {}} />)

    await user.click(screen.getByRole('button', { name: 'Save' }))

    expect(await screen.findByText('Name is required')).toBeInTheDocument()
    expect(screen.getByText('Email is required')).toBeInTheDocument()
  })

  it('validates the address against the lookup and shows the match as read-only text', async () => {
    const user = userEvent.setup()
    const lookupBody = serveLookup()

    renderWithProviders(<PersonForm onClose={() => {}} />)
    const validate = screen.getByRole('button', { name: 'Validate address' })
    expect(validate).toBeDisabled()

    await user.type(screen.getByLabelText('Address'), '1 main st town')
    expect(validate).toBeEnabled()
    await user.click(validate)

    const result = await screen.findByRole('status')
    expect(result).toHaveTextContent('1 Main St, Town, ST 12345')
    expect(result).toHaveTextContent('40.5, -75.25')
    expect(lookupBody()).toEqual({ address: '1 main st town' })
    expect(screen.queryAllByRole('spinbutton')).toHaveLength(0)
  })

  it('edits an existing person without offering a status field and keeps the stored address', async () => {
    const user = userEvent.setup()
    const onClose = vi.fn()
    let body: Record<string, unknown> | undefined
    server.use(
      http.put('*/api/v1/personnel/:id', async ({ request }) => {
        body = (await request.json()) as Record<string, unknown>
        return HttpResponse.json({ ...existing, ...body })
      }),
    )

    renderWithProviders(<PersonForm person={existing} onClose={onClose} />)
    expect(screen.queryByLabelText('Initial status')).not.toBeInTheDocument()

    await user.clear(screen.getByLabelText('Name'))
    await user.type(screen.getByLabelText('Name'), 'Ada King')
    await user.click(screen.getByRole('button', { name: 'Save' }))

    await waitFor(() => expect(onClose).toHaveBeenCalled())
    expect(body).toMatchObject({
      displayName: 'Ada King',
      address: '10 Downing St, London SW1A 2AA',
    })
    expect(body).not.toHaveProperty('location')
  })

  it('sends the new address when it is changed', async () => {
    const user = userEvent.setup()
    const onClose = vi.fn()
    let body: Record<string, unknown> | undefined
    server.use(
      http.put('*/api/v1/personnel/:id', async ({ request }) => {
        body = (await request.json()) as Record<string, unknown>
        return HttpResponse.json({ ...existing, ...body })
      }),
    )

    renderWithProviders(<PersonForm person={existing} onClose={onClose} />)
    await user.clear(screen.getByLabelText('Address'))
    await user.type(screen.getByLabelText('Address'), '  1 Main St, Town, ST  ')
    await user.click(screen.getByRole('button', { name: 'Save' }))

    await waitFor(() => expect(onClose).toHaveBeenCalled())
    expect(body).toMatchObject({ address: '1 Main St, Town, ST' })
  })

  it('sends an empty address when an existing address is cleared', async () => {
    const user = userEvent.setup()
    const onClose = vi.fn()
    let body: Record<string, unknown> | undefined
    server.use(
      http.put('*/api/v1/personnel/:id', async ({ request }) => {
        body = (await request.json()) as Record<string, unknown>
        return HttpResponse.json({ ...existing, ...body })
      }),
    )

    renderWithProviders(<PersonForm person={existing} onClose={onClose} />)
    await user.clear(screen.getByLabelText('Address'))
    await user.click(screen.getByRole('button', { name: 'Save' }))

    await waitFor(() => expect(onClose).toHaveBeenCalled())
    expect(body).toMatchObject({ address: '' })
  })

  it('does not clear the coordinates of a person who has no address when other details are edited', async () => {
    const user = userEvent.setup()
    const onClose = vi.fn()
    let body: Record<string, unknown> | undefined
    server.use(
      http.put('*/api/v1/personnel/:id', async ({ request }) => {
        body = (await request.json()) as Record<string, unknown>
        return HttpResponse.json({ ...existing, ...body })
      }),
    )

    renderWithProviders(
      <PersonForm
        person={{ ...existing, address: null, locationResolvedAt: null }}
        onClose={onClose}
      />,
    )
    expect(screen.getByLabelText('Address')).toHaveValue('')
    await user.clear(screen.getByLabelText('Name'))
    await user.type(screen.getByLabelText('Name'), 'Ada King')
    await user.click(screen.getByRole('button', { name: 'Save' }))

    await waitFor(() => expect(onClose).toHaveBeenCalled())
    expect(body).toMatchObject({ displayName: 'Ada King', address: null })
  })

  describe('when the address cannot be resolved', () => {
    const candidates = [
      {
        formattedAddress: '128 N Main St, Springfield, IL',
        location: { latitude: 39.8, longitude: -89.65 },
        confidence: 'Medium',
      },
      {
        formattedAddress: '128 S Main St, Springfield, IL',
        location: { latitude: 39.79, longitude: -89.65 },
        confidence: 'Medium',
      },
    ]

    const problem = (code: string, status: number, extra: object = {}) =>
      HttpResponse.json({ title: code, status, code, ...extra }, { status })

    it('shows that the address could not be located and keeps the typed address', async () => {
      const user = userEvent.setup()
      const onClose = vi.fn()
      server.use(http.put('*/api/v1/personnel/:id', () => problem('address_not_found', 422)))

      renderWithProviders(<PersonForm person={existing} onClose={onClose} />)
      await user.clear(screen.getByLabelText('Address'))
      await user.type(screen.getByLabelText('Address'), '99999 Nowhere Lane')
      await user.click(screen.getByRole('button', { name: 'Save' }))

      expect(await screen.findByRole('alert')).toHaveTextContent('could not be located')
      expect(onClose).not.toHaveBeenCalled()
      expect(screen.getByLabelText('Address')).toHaveValue('99999 Nowhere Lane')
    })

    it('says the lookup is unavailable and nothing was saved', async () => {
      const user = userEvent.setup()
      const onClose = vi.fn()
      server.use(http.put('*/api/v1/personnel/:id', () => problem('geocoding_unavailable', 503)))

      renderWithProviders(<PersonForm person={existing} onClose={onClose} />)
      await user.clear(screen.getByLabelText('Address'))
      await user.type(screen.getByLabelText('Address'), '1 Main St')
      await user.click(screen.getByRole('button', { name: 'Save' }))

      expect(await screen.findByRole('alert')).toHaveTextContent('unavailable')
      expect(onClose).not.toHaveBeenCalled()
    })

    it('offers the candidates from an ambiguous save and re-submits the chosen address', async () => {
      const user = userEvent.setup()
      const onClose = vi.fn()
      const bodies: Record<string, unknown>[] = []
      server.use(
        http.put('*/api/v1/personnel/:id', async ({ request }) => {
          const body = (await request.json()) as Record<string, unknown>
          bodies.push(body)
          return bodies.length === 1
            ? problem('address_ambiguous', 422, { candidates })
            : HttpResponse.json({ ...existing, ...body })
        }),
      )

      renderWithProviders(<PersonForm person={existing} onClose={onClose} />)
      await user.clear(screen.getByLabelText('Address'))
      await user.type(screen.getByLabelText('Address'), '128 Main St')
      await user.click(screen.getByRole('button', { name: 'Save' }))

      await user.click(await screen.findByRole('radio', { name: '128 S Main St, Springfield, IL' }))
      expect(screen.getByLabelText('Address')).toHaveValue('128 S Main St, Springfield, IL')

      await user.click(screen.getByRole('button', { name: 'Save' }))

      await waitFor(() => expect(onClose).toHaveBeenCalled())
      expect(bodies[1]).toMatchObject({ address: '128 S Main St, Springfield, IL' })
    })

    it('shows the picker when validating an ambiguous address', async () => {
      const user = userEvent.setup()
      serveLookup(candidates)

      renderWithProviders(<PersonForm onClose={() => {}} />)
      await user.type(screen.getByLabelText('Address'), '128 Main St')
      await user.click(screen.getByRole('button', { name: 'Validate address' }))

      expect(await screen.findAllByRole('radio')).toHaveLength(2)
      expect(screen.queryByRole('status')).not.toBeInTheDocument()

      await user.click(screen.getByRole('radio', { name: '128 N Main St, Springfield, IL' }))

      expect(screen.getByLabelText('Address')).toHaveValue('128 N Main St, Springfield, IL')
      expect(await screen.findByRole('status')).toHaveTextContent('39.8, -89.65')
    })

    it('reports a failed validation as not located or unavailable', async () => {
      const user = userEvent.setup()
      server.use(
        http.post('*/api/v1/personnel/address-lookup', () => problem('address_not_found', 422)),
      )

      renderWithProviders(<PersonForm onClose={() => {}} />)
      await user.type(screen.getByLabelText('Address'), 'nowhere')
      await user.click(screen.getByRole('button', { name: 'Validate address' }))
      expect(await screen.findByRole('alert')).toHaveTextContent('could not be located')

      server.use(
        http.post('*/api/v1/personnel/address-lookup', () => problem('geocoding_unavailable', 503)),
      )
      await user.click(screen.getByRole('button', { name: 'Validate address' }))
      await waitFor(() => expect(screen.getByRole('alert')).toHaveTextContent('unavailable'))
    })
  })

  it('removes a person only after confirmation', async () => {
    const user = userEvent.setup()
    const onClose = vi.fn()
    let removed = false
    server.use(
      http.delete('*/api/v1/personnel/:id', () => {
        removed = true
        return new HttpResponse(null, { status: 204 })
      }),
    )

    renderWithProviders(<PersonForm person={existing} onClose={onClose} />)
    await user.click(screen.getByRole('button', { name: 'Remove person' }))
    expect(removed).toBe(false)
    expect(screen.getByText(/Status history is kept/)).toBeInTheDocument()

    await user.click(screen.getByRole('button', { name: 'Confirm remove' }))

    await waitFor(() => expect(onClose).toHaveBeenCalled())
    expect(removed).toBe(true)
  })

  it('shows a message when the email is already in use', async () => {
    const user = userEvent.setup()
    server.use(http.post('*/api/v1/personnel', () => HttpResponse.json('exists', { status: 409 })))

    renderWithProviders(<PersonForm onClose={() => {}} />)
    await user.type(screen.getByLabelText('Name'), 'Dup')
    await user.type(screen.getByLabelText('Email'), 'dup@example.test')
    await user.click(screen.getByRole('button', { name: 'Save' }))

    expect(await screen.findByRole('alert')).toHaveTextContent('email already exists')
  })
})
