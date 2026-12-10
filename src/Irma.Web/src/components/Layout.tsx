import { NavLink, Outlet } from 'react-router-dom'
import { useRole } from '../auth/useRole'
import { Loading } from './Loading'
import { ReadinessStrip } from './ReadinessStrip'
import { BrandMark } from './StatusGlyph'
import { ThemeToggle } from './ThemeToggle'

const navItems = [
  { to: '/', label: 'Dashboard', end: true },
  { to: '/personnel', label: 'Personnel', end: false },
  { to: '/events', label: 'Events', end: false },
]

function initialsOf(name: string) {
  return name
    .split(/\s+/)
    .filter(Boolean)
    .slice(0, 2)
    .map((part) => part[0])
    .join('')
    .toUpperCase()
}

export function Layout() {
  const { me, roles, isLoading, isError } = useRole()

  return (
    <div className="layout">
      <header className="layout__header">
        <div className="layout__brand">
          <BrandMark />
          <span className="layout__wordmark">IRMA</span>
          <span className="layout__tagline">Internal Readiness &amp; Manpower Alerts</span>
        </div>
        <nav aria-label="Main">
          {navItems.map((item) => (
            <NavLink key={item.to} to={item.to} end={item.end}>
              {item.label}
            </NavLink>
          ))}
        </nav>
        <div className="layout__tools">
          {me && <ReadinessStrip />}
          {me && (
            <span className="user-chip">
              <span className="user-chip__initials" aria-hidden="true">
                {initialsOf(me.displayName)}
              </span>
              <span className="user-chip__name">{me.displayName}</span>
              <span className="user-chip__role">{roles.join(', ') || 'no role'}</span>
            </span>
          )}
          <ThemeToggle />
        </div>
      </header>
      <main className="layout__main">
        {isLoading ? (
          <Loading />
        ) : isError ? (
          <p role="alert">You do not have access to IRMA. Ask an administrator to assign a role.</p>
        ) : (
          <Outlet />
        )}
      </main>
    </div>
  )
}
