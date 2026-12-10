import { getConfig } from '../config'
import { getAccessToken } from '../auth/tokenProvider'
import type { components } from './schema'

export interface ProblemDetails {
  title?: string
  status?: number
  errors?: Record<string, string[]>
  /** Machine-readable reason, for example `address_not_found`. */
  code?: string
  /** Present for `address_ambiguous`. */
  candidates?: components['schemas']['AddressMatch'][]
}

export class ApiError extends Error {
  readonly status: number
  readonly problem?: ProblemDetails

  constructor(status: number, problem?: ProblemDetails) {
    super(problem?.title ?? `Request failed (${status})`)
    this.status = status
    this.problem = problem
  }
}

function buildUrl(path: string, query?: Record<string, string | number | undefined>): string {
  const base = getConfig().apiBaseUrl || window.location.origin
  const url = new URL(`/api/v1${path}`, base)
  for (const [key, value] of Object.entries(query ?? {})) {
    if (value !== undefined && value !== '') url.searchParams.set(key, String(value))
  }
  return url.toString()
}

/** Calls the IRMA API with the signed-in user's access token and parses problem+json errors. */
export async function apiFetch<T>(
  path: string,
  init: Omit<RequestInit, 'body'> & {
    body?: unknown
    query?: Record<string, string | number | undefined>
  } = {},
): Promise<T> {
  const { body, query, headers, ...rest } = init
  const token = await getAccessToken()

  const response = await fetch(buildUrl(path, query), {
    ...rest,
    headers: {
      Accept: 'application/json',
      Authorization: `Bearer ${token}`,
      ...(body === undefined ? {} : { 'Content-Type': 'application/json' }),
      ...headers,
    },
    body: body === undefined ? undefined : JSON.stringify(body),
  })

  if (!response.ok) {
    const problem = (await response.json().catch(() => undefined)) as ProblemDetails | undefined
    throw new ApiError(response.status, problem)
  }

  return response.status === 204 ? (undefined as T) : ((await response.json()) as T)
}
