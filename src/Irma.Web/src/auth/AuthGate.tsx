import { useEffect, type ReactNode } from 'react'
import { InteractionStatus } from '@azure/msal-browser'
import { useIsAuthenticated, useMsal } from '@azure/msal-react'
import { getConfig } from '../config'

/** Redirects to Microsoft sign-in until the user is authenticated. */
export function AuthGate({ children }: { children: ReactNode }) {
  const { instance, inProgress } = useMsal()
  const isAuthenticated = useIsAuthenticated()

  useEffect(() => {
    if (!isAuthenticated && inProgress === InteractionStatus.None) {
      void instance.loginRedirect({ scopes: [getConfig().apiScope] })
    }
  }, [instance, inProgress, isAuthenticated])

  return isAuthenticated ? <>{children}</> : <p role="status">Signing in…</p>
}
