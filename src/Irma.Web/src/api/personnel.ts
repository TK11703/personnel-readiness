import { keepPreviousData, useMutation, useQuery } from '@tanstack/react-query'
import { apiFetch } from './client'
import { useInvalidateData } from './invalidate'
import type { components } from './schema'

export type Person = components['schemas']['Person']
export type PersonInput = components['schemas']['PersonInput']
export type PersonnelPage = components['schemas']['PersonnelPage']
export type StatusChange = components['schemas']['StatusChange']
export type ReadinessStatus = components['schemas']['ReadinessStatus']
export type AddressMatch = components['schemas']['AddressMatch']
export type AddressLookupResult = components['schemas']['AddressLookupResult']

export const STATUSES: ReadinessStatus[] = ['Red', 'Yellow', 'Green']

export interface PersonnelQuery {
  status?: ReadinessStatus
  search?: string
  page?: number
  pageSize?: number
}

export function usePersonnel(params: PersonnelQuery) {
  return useQuery({
    queryKey: ['personnel', params],
    queryFn: () => apiFetch<PersonnelPage>('/personnel', { query: { ...params } }),
    placeholderData: keepPreviousData,
  })
}

export function usePerson(id: string) {
  return useQuery({
    queryKey: ['person', id],
    queryFn: () => apiFetch<Person>(`/personnel/${id}`),
    retry: false,
  })
}

export function useStatusHistory(id: string) {
  return useQuery({
    queryKey: ['status-history', id],
    queryFn: () => apiFetch<StatusChange[]>(`/personnel/${id}/status-history`),
    retry: false,
  })
}

export function useChangeStatus(id: string) {
  const invalidate = useInvalidateData()
  return useMutation({
    mutationFn: (input: { status: ReadinessStatus; note?: string | null }) =>
      apiFetch<Person>(`/personnel/${id}/status`, { method: 'PUT', body: input }),
    onSuccess: invalidate,
  })
}

export function useCreatePerson() {
  const invalidate = useInvalidateData()
  return useMutation({
    mutationFn: (input: PersonInput) =>
      apiFetch<Person>('/personnel', { method: 'POST', body: input }),
    onSuccess: invalidate,
  })
}

export function useUpdatePerson(id: string) {
  const invalidate = useInvalidateData()
  return useMutation({
    mutationFn: (input: PersonInput) =>
      apiFetch<Person>(`/personnel/${id}`, { method: 'PUT', body: input }),
    onSuccess: invalidate,
  })
}

export function useLookupAddress() {
  return useMutation({
    mutationFn: (input: { address: string }) =>
      apiFetch<AddressLookupResult>('/personnel/address-lookup', { method: 'POST', body: input }),
  })
}

export function useRemovePerson(id: string) {
  const invalidate = useInvalidateData()
  return useMutation({
    mutationFn: () => apiFetch<void>(`/personnel/${id}`, { method: 'DELETE' }),
    onSuccess: invalidate,
  })
}
