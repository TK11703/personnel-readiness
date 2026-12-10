import react from '@vitejs/plugin-react'
import type { Plugin } from 'vite'
import { defineConfig } from 'vitest/config'

// In dev, serve /config.json from environment variables (set by the Aspire AppHost) so no
// environment-specific value is committed. Containers write the same file at start-up instead.
function devRuntimeConfig(): Plugin {
  return {
    name: 'irma-dev-runtime-config',
    configureServer(server) {
      server.middlewares.use('/config.json', (_req, res) => {
        res.setHeader('Content-Type', 'application/json')
        res.end(
          JSON.stringify({
            apiBaseUrl: '',
            authorityHost: process.env.AUTHORITY_HOST ?? '',
            tenantId: process.env.TENANT_ID ?? '',
            clientId: process.env.CLIENT_ID ?? '',
            apiScope: process.env.API_SCOPE ?? '',
          }),
        )
      })
    },
  }
}

// https://vite.dev/config/
export default defineConfig({
  plugins: [react(), devRuntimeConfig()],
  server: {
    port: Number(process.env.PORT) || 5173,
    // Aspire injects services__api__http__0 for the referenced API; same-origin in dev avoids CORS.
    proxy: {
      '/api': {
        target:
          process.env.services__api__https__0 ??
          process.env.services__api__http__0 ??
          'http://localhost:5080',
        changeOrigin: true,
      },
    },
  },
  test: {
    environment: 'jsdom',
    globals: true,
    setupFiles: ['./src/test/setup.ts'],
    include: ['src/**/*.test.{ts,tsx}'],
    css: false,
  },
})
