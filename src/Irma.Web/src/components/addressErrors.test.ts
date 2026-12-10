import { describe, expect, it } from 'vitest'
import { ApiError } from '../api/client'
import { addressErrorMessage } from './addressErrors'

const match = (n: number) => ({
  formattedAddress: `${n} Main St`,
  location: { latitude: 40, longitude: -75 },
  confidence: 'Medium' as const,
})

describe('addressErrorMessage', () => {
  it('explains an address that could not be located', () => {
    const error = new ApiError(422, { status: 422, code: 'address_not_found' })

    expect(addressErrorMessage(error)).toBe(
      'The address could not be located. Check it and try again.',
    )
  })

  it('asks to confirm a single candidate', () => {
    const error = new ApiError(422, {
      status: 422,
      code: 'address_ambiguous',
      candidates: [match(1)],
    })

    expect(addressErrorMessage(error)).toBe('Confirm this address below to save it.')
  })

  it('asks to choose between several candidates', () => {
    const error = new ApiError(422, {
      status: 422,
      code: 'address_ambiguous',
      candidates: [match(1), match(2)],
    })

    expect(addressErrorMessage(error)).toBe(
      'More than one address matches. Choose the correct one below.',
    )
  })

  it('says the lookup is unavailable', () => {
    const error = new ApiError(503, { status: 503, code: 'geocoding_unavailable' })

    expect(addressErrorMessage(error)).toBe(
      'Address lookup is unavailable right now. Nothing was saved; try again later.',
    )
  })

  it('returns null for other errors', () => {
    expect(addressErrorMessage(new ApiError(500))).toBeNull()
    expect(addressErrorMessage(new Error('boom'))).toBeNull()
    expect(addressErrorMessage(undefined)).toBeNull()
  })
})
