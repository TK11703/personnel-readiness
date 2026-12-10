import { useMe } from '../api/me'

export type AppRole = 'User' | 'Administrator'

/** Roles come from the API (`/me`); an Administrator has every User ability. */
export function useRole() {
  const { data, isLoading, isError } = useMe()
  const roles = data?.roles ?? []
  const isAdministrator = roles.includes('Administrator')
  const isUser = isAdministrator || roles.includes('User')

  return { me: data, roles, isLoading, isError, isAdministrator, isUser }
}
