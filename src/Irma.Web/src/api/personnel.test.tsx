import { renderHook, waitFor } from '@testing-library/react'
import { http, HttpResponse } from 'msw'
import { describe, expect, it } from 'vitest'
import { server } from '../test/server'
import { createWrapper } from '../test/utils'
import { useLookupAddress } from './personnel'

describe('useLookupAddress', () => {
  it('posts the address and returns the matches', async () => {
    let body: unknown
    const match = {
      formattedAddress: '1 Main St, Town, ST 12345',
      location: { latitude: 40.5, longitude: -75.25 },
      confidence: 'High',
    }
    server.use(
      http.post('*/api/v1/personnel/address-lookup', async ({ request }) => {
        body = await request.json()
        return HttpResponse.json({ matches: [match] })
      }),
    )

    const { result } = renderHook(() => useLookupAddress(), { wrapper: createWrapper() })
    result.current.mutate({ address: '1 Main St' })

    await waitFor(() => expect(result.current.isSuccess).toBe(true))
    expect(body).toEqual({ address: '1 Main St' })
    expect(result.current.data).toEqual({ matches: [match] })
  })
})
