import { screen } from '@testing-library/react'
import { describe, expect, it, vi } from 'vitest'
import { InteractionStatus } from '@azure/msal-browser'
import { mockMe, renderWithProviders } from '../test/utils'
import { RequireRole } from './RequireRole'
import { AuthGate } from './AuthGate'

const msal = vi.hoisted(() => ({
  loginRedirect: vi.fn(),
  isAuthenticated: false,
  inProgress: 'none',
}))

vi.mock('@azure/msal-react', () => ({
  useMsal: () => ({ instance: { loginRedirect: msal.loginRedirect }, inProgress: msal.inProgress }),
  useIsAuthenticated: () => msal.isAuthenticated,
}))

describe('RequireRole', () => {
  it('renders children for an allowed role', async () => {
    mockMe(['Administrator'])
    renderWithProviders(<RequireRole role="Administrator">admin only</RequireRole>)
    expect(await screen.findByText('admin only')).toBeInTheDocument()
  })

  it('hides children from other roles and shows the fallback', async () => {
    mockMe(['User'])
    renderWithProviders(
      <RequireRole role="Administrator" fallback={<p>not allowed</p>}>
        admin only
      </RequireRole>,
    )
    expect(await screen.findByText('not allowed')).toBeInTheDocument()
    expect(screen.queryByText('admin only')).not.toBeInTheDocument()
  })

  it('lets an Administrator see content meant for a User', async () => {
    mockMe(['Administrator'])
    renderWithProviders(<RequireRole role="User">for users</RequireRole>)
    expect(await screen.findByText('for users')).toBeInTheDocument()
  })
})

describe('AuthGate', () => {
  it('sends an unauthenticated visitor to sign in', () => {
    msal.isAuthenticated = false
    msal.inProgress = InteractionStatus.None
    msal.loginRedirect.mockClear()

    renderWithProviders(<AuthGate>secret</AuthGate>)

    expect(msal.loginRedirect).toHaveBeenCalledOnce()
    expect(screen.queryByText('secret')).not.toBeInTheDocument()
  })

  it('renders children once signed in', () => {
    msal.isAuthenticated = true
    msal.loginRedirect.mockClear()

    renderWithProviders(<AuthGate>secret</AuthGate>)

    expect(screen.getByText('secret')).toBeInTheDocument()
    expect(msal.loginRedirect).not.toHaveBeenCalled()
  })
})
