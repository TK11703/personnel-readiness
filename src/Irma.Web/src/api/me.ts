import { useQuery } from '@tanstack/react-query'
import { apiFetch } from './client'
import type { components } from './schema'

export type Me = components['schemas']['Me']

export function useMe() {
  return useQuery({
    queryKey: ['me'],
    queryFn: () => apiFetch<Me>('/me'),
    staleTime: 5 * 60 * 1000,
  })
}
