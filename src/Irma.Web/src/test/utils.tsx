import { render } from '@testing-library/react'
import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { MemoryRouter } from 'react-router-dom'
import { http, HttpResponse } from 'msw'
import type { ReactElement, ReactNode } from 'react'
import { server } from './server'

type Role = 'User' | 'Administrator'

export function createWrapper(route = '/') {
  const client = new QueryClient({ defaultOptions: { queries: { retry: false } } })
  return function Wrapper({ children }: { children: ReactNode }) {
    return (
      <QueryClientProvider client={client}>
        <MemoryRouter initialEntries={[route]}>{children}</MemoryRouter>
      </QueryClientProvider>
    )
  }
}

export function renderWithProviders(ui: ReactElement, options: { route?: string } = {}) {
  return render(ui, { wrapper: createWrapper(options.route) })
}

/** Serves GET /api/v1/me for the given roles. */
export function mockMe(roles: Role[], overrides: Record<string, unknown> = {}) {
  server.use(
    http.get('*/api/v1/me', () =>
      HttpResponse.json({
        displayName: 'Test Person',
        email: 'test@example.test',
        personId: null,
        roles,
        ...overrides,
      }),
    ),
  )
}
