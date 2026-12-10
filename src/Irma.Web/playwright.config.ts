import { defineConfig, devices } from '@playwright/test'

const port = 5174

export default defineConfig({
  testDir: './e2e',
  fullyParallel: true,
  forbidOnly: !!process.env.CI,
  retries: process.env.CI ? 2 : 0,
  reporter: 'list',
  use: {
    baseURL: process.env.E2E_BASE_URL ?? `http://localhost:${port}`,
    trace: 'on-first-retry',
  },
  // Browser tests run against a dev server with sign-in stubbed (VITE_E2E) and the API faked.
  webServer: process.env.E2E_BASE_URL
    ? undefined
    : {
        command: 'npm run dev:e2e',
        url: `http://localhost:${port}`,
        reuseExistingServer: !process.env.CI,
        timeout: 60_000,
      },
  projects: [{ name: 'chromium', use: { ...devices['Desktop Chrome'] } }],
})
