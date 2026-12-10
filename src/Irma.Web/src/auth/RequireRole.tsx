import type { ReactNode } from 'react'
import { useRole, type AppRole } from './useRole'

interface Props {
  role: AppRole
  fallback?: ReactNode
  children: ReactNode
}

export function RequireRole({ role, fallback = null, children }: Props) {
  const { isLoading, isAdministrator, isUser } = useRole()
  if (isLoading) return null

  const allowed = role === 'Administrator' ? isAdministrator : isUser
  return <>{allowed ? children : fallback}</>
}
