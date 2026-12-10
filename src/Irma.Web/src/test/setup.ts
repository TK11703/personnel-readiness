import '@testing-library/jest-dom/vitest'
import { cleanup } from '@testing-library/react'
import { afterAll, afterEach, beforeAll, beforeEach } from 'vitest'
import { setTokenProvider } from '../auth/tokenProvider'
import { server } from './server'

beforeAll(() => server.listen({ onUnhandledFrame: 'error' }))
beforeEach(() => setTokenProvider(async () => 'test-token'))
afterEach(() => {
  cleanup()
  server.resetHandlers()
})
afterAll(() => server.close())
