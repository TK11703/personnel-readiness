import { StrictMode } from 'react'
import { createRoot } from 'react-dom/client'
import { BrowserRouter } from 'react-router-dom'
import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { setTokenProvider } from '../auth/tokenProvider'
import { App } from '../App'

/**
 * Browser test entry point: skips Microsoft sign-in. It is only reachable when the app is built or
 * served with VITE_E2E=true (see main.tsx), so it never ships in production bundles.
 */
export function startE2E(rootElement: HTMLElement) {
  setTokenProvider(async () => 'e2e-token')
  createRoot(rootElement).render(
    <StrictMode>
      <QueryClientProvider client={new QueryClient()}>
        <BrowserRouter>
          <App />
        </BrowserRouter>
      </QueryClientProvider>
    </StrictMode>,
  )
}
