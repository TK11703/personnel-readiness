import { StrictMode } from 'react'
import { createRoot } from 'react-dom/client'
import { BrowserRouter } from 'react-router-dom'
import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { loadConfig } from './config'
import { createMsal } from './auth/msalConfig'
import { AuthProvider } from './auth/AuthProvider'
import { App } from './App'
import { applyStoredTheme } from './theme'
import '@fontsource/ibm-plex-sans/latin-400.css'
import '@fontsource/ibm-plex-sans/latin-500.css'
import '@fontsource/ibm-plex-sans/latin-600.css'
import '@fontsource/ibm-plex-sans-condensed/latin-500.css'
import '@fontsource/ibm-plex-sans-condensed/latin-600.css'
import '@fontsource/ibm-plex-sans-condensed/latin-700.css'
import '@fontsource/ibm-plex-mono/latin-400.css'
import '@fontsource/ibm-plex-mono/latin-500.css'
import './index.css'

applyStoredTheme()

const queryClient = new QueryClient({
  defaultOptions: { queries: { refetchOnWindowFocus: false } },
})

async function start() {
  if (import.meta.env.VITE_E2E === 'true') {
    const { startE2E } = await import('./e2e/startE2E')
    startE2E(document.getElementById('root')!)
    return
  }

  const root = createRoot(document.getElementById('root')!)
  try {
    const config = await loadConfig()
    const msal = await createMsal(config)
    root.render(
      <StrictMode>
        <AuthProvider instance={msal}>
          <QueryClientProvider client={queryClient}>
            <BrowserRouter>
              <App />
            </BrowserRouter>
          </QueryClientProvider>
        </AuthProvider>
      </StrictMode>,
    )
  } catch (error) {
    console.error(error)
    root.render(<p role="alert">IRMA could not start. Check the application configuration.</p>)
  }
}

void start()
