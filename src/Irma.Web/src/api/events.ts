import { useMutation, useQuery } from '@tanstack/react-query'
import { apiFetch } from './client'
import { useInvalidateData } from './invalidate'
import type { components } from './schema'

export type EventSummary = components['schemas']['EventSummary']
export type EventDetail = components['schemas']['EventDetail']
export type EventInput = components['schemas']['EventInput']
export type LinkedPerson = components['schemas']['LinkedPerson']

export function useEvents(from: string, to: string) {
  return useQuery({
    queryKey: ['events', from, to],
    queryFn: () => apiFetch<EventSummary[]>('/events', { query: { from, to } }),
  })
}

export function useEvent(id: string) {
  return useQuery({
    queryKey: ['event', id],
    queryFn: () => apiFetch<EventDetail>(`/events/${id}`),
    retry: false,
  })
}

export function useCreateEvent() {
  const invalidate = useInvalidateData()
  return useMutation({
    mutationFn: (input: EventInput) =>
      apiFetch<EventDetail>('/events', { method: 'POST', body: input }),
    onSuccess: invalidate,
  })
}

export function useUpdateEvent(id: string) {
  const invalidate = useInvalidateData()
  return useMutation({
    mutationFn: (input: EventInput) =>
      apiFetch<EventDetail>(`/events/${id}`, { method: 'PUT', body: input }),
    onSuccess: invalidate,
  })
}

export function useCancelEvent(id: string) {
  const invalidate = useInvalidateData()
  return useMutation({
    mutationFn: () => apiFetch<EventDetail>(`/events/${id}/cancel`, { method: 'POST' }),
    onSuccess: invalidate,
  })
}
