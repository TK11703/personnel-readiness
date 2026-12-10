import { renderHook, waitFor } from '@testing-library/react'
import { describe, expect, it } from 'vitest'
import { createWrapper, mockMe } from '../test/utils'
import { useRole } from './useRole'

async function roleFor(roles: ('User' | 'Administrator')[]) {
  mockMe(roles)
  const { result } = renderHook(() => useRole(), { wrapper: createWrapper() })
  await waitFor(() => expect(result.current.isLoading).toBe(false))
  return result.current
}

describe('useRole', () => {
  it('treats a User as a user but not an administrator', async () => {
    const role = await roleFor(['User'])
    expect(role.isUser).toBe(true)
    expect(role.isAdministrator).toBe(false)
  })

  it('treats an Administrator as both administrator and user', async () => {
    const role = await roleFor(['Administrator'])
    expect(role.isAdministrator).toBe(true)
    expect(role.isUser).toBe(true)
  })

  it('has no abilities without a known role', async () => {
    const role = await roleFor([])
    expect(role.isUser).toBe(false)
    expect(role.isAdministrator).toBe(false)
  })
})
