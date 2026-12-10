import { useQuery } from '@tanstack/react-query'
import { apiFetch } from './client'
import type { components } from './schema'

export type Dashboard = components['schemas']['Dashboard']
export type UpcomingEvent = components['schemas']['UpcomingEvent']

export function useDashboard() {
  return useQuery({
    queryKey: ['dashboard'],
    queryFn: () => apiFetch<Dashboard>('/dashboard'),
    refetchInterval: 60_000,
  })
}
