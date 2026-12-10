import { useQueryClient } from '@tanstack/react-query'

const DATA_KEYS = [
  'personnel',
  'stale-personnel',
  'person',
  'status-history',
  'dashboard',
  'event',
  'events',
]

/** Personnel, events and the dashboard depend on each other, so a change refreshes all of them. */
export function useInvalidateData() {
  const client = useQueryClient()
  return () =>
    client.invalidateQueries({
      predicate: (query) => DATA_KEYS.includes(String(query.queryKey[0])),
    })
}
