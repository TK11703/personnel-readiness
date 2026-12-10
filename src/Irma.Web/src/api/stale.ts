import { keepPreviousData, useQuery } from '@tanstack/react-query'
import { apiFetch } from './client'
import type { ReadinessStatus } from './personnel'
import type { components } from './schema'

export type StalePerson = components['schemas']['StalePerson']
export type StalePersonnelPage = components['schemas']['StalePersonnelPage']

export interface StaleQuery {
  status?: ReadinessStatus
  page?: number
  pageSize?: number
}

export function useStalePersonnel(params: StaleQuery) {
  return useQuery({
    queryKey: ['stale-personnel', params],
    queryFn: () => apiFetch<StalePersonnelPage>('/personnel/stale', { query: { ...params } }),
    placeholderData: keepPreviousData,
  })
}
