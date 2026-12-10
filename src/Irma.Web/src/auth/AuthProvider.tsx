import type { ReactNode } from 'react'
import type { PublicClientApplication } from '@azure/msal-browser'
import { MsalProvider } from '@azure/msal-react'
import { AuthGate } from './AuthGate'

export function AuthProvider({
  instance,
  children,
}: {
  instance: PublicClientApplication
  children: ReactNode
}) {
  return (
    <MsalProvider instance={instance}>
      <AuthGate>{children}</AuthGate>
    </MsalProvider>
  )
}
