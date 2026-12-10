import type { Page, Route } from '@playwright/test'

export type Role = 'User' | 'Administrator'
export type Status = 'Red' | 'Yellow' | 'Green'

export interface FakePerson {
  id: string
  displayName: string
  email: string
  status: Status
  address: string | null
  location: { latitude: number; longitude: number } | null
  locationResolvedAt: string | null
  isActive: boolean
  updatedAt: string
}

export interface FakeAddressMatch {
  formattedAddress: string
  location: { latitude: number; longitude: number }
  confidence: 'High' | 'Medium' | 'Low'
}

type Resolution =
  | { kind: 'ok'; match: FakeAddressMatch }
  | { kind: 'ambiguous'; candidates: FakeAddressMatch[] }
  | { kind: 'not_found' }
  | { kind: 'unavailable' }

interface FakeChange {
  id: string
  personId: string
  previousStatus: Status | null
  newStatus: Status
  note: string | null
  changedByName: string
  changedAt: string
}

interface FakeEvent {
  id: string
  title: string
  startsAt: string
  endsAt: string
  location: { latitude: number; longitude: number }
  locationLabel: string | null
  address: string | null
  radiusMiles: number
  isCancelled: boolean
}

function miles(
  a: { latitude: number; longitude: number },
  b: { latitude: number; longitude: number },
) {
  const rad = (d: number) => (d * Math.PI) / 180
  const h =
    Math.sin(rad(b.latitude - a.latitude) / 2) ** 2 +
    Math.cos(rad(a.latitude)) *
      Math.cos(rad(b.latitude)) *
      Math.sin(rad(b.longitude - a.longitude) / 2) ** 2
  return 3958.8 * 2 * Math.asin(Math.sqrt(h))
}

/**
 * In-memory stand-in for the IRMA API used by browser tests. The real API is covered by the
 * integration tests; this keeps UI flows runnable without Microsoft sign-in.
 */
export class FakeApi {
  people: FakePerson[] = []
  history: FakeChange[] = []
  events: FakeEvent[] = []
  /** Set to simulate the address lookup service being down. */
  geocodingDown = false
  private addressTable = new Map<string, FakeAddressMatch[]>()
  private next = 1

  constructor(
    readonly roles: Role[],
    readonly userName = 'E2E User',
  ) {}

  seedPerson(
    displayName: string,
    status: Status = 'Green',
    email?: string,
    location: FakePerson['location'] = null,
  ): FakePerson {
    const person: FakePerson = {
      id: this.newId(),
      displayName,
      email: email ?? `${displayName.toLowerCase().replace(/\s+/g, '.')}@example.test`,
      status,
      address: null,
      location,
      locationResolvedAt: null,
      isActive: true,
      updatedAt: new Date().toISOString(),
    }
    this.people.push(person)
    this.record(person.id, null, status, null, 'Seed')
    return person
  }

  /** A person whose only status update is `monthsAgo` months old. */
  seedStalePerson(displayName: string, status: Status = 'Green', monthsAgo = 4): FakePerson {
    const person = this.seedPerson(displayName, status)
    const when = new Date()
    when.setMonth(when.getMonth() - monthsAgo)
    for (const change of this.history) {
      if (change.personId === person.id) change.changedAt = when.toISOString()
    }
    return person
  }

  /** Active people whose newest status change is older than 3 months, longest overdue first. */
  private stalePeople(status: string | null) {
    const cutoff = new Date()
    cutoff.setMonth(cutoff.getMonth() - 3)
    return this.people
      .filter((p) => p.isActive && (!status || p.status === status))
      .map((person) => ({
        person,
        last: this.history
          .filter((h) => h.personId === person.id)
          .map((h) => h.changedAt)
          .sort()
          .at(-1)!,
      }))
      .filter(({ last }) => new Date(last) < cutoff)
      .sort(
        (a, b) =>
          a.last.localeCompare(b.last) || a.person.displayName.localeCompare(b.person.displayName),
      )
  }

  private needsAttention() {
    const stale = this.stalePeople(null)
    return {
      thresholdMonths: 3,
      total: stale.length,
      items: stale.slice(0, 6).map(({ person, last }) => ({
        personId: person.id,
        displayName: person.displayName,
        status: person.status,
        lastStatusUpdateAt: last,
      })),
    }
  }

  /**
   * Registers what the fake lookup returns for an address text. One match resolves it; several make
   * it ambiguous. Each match's standardized address also resolves to that single match.
   */
  addAddress(text: string, ...matches: FakeAddressMatch[]) {
    this.addressTable.set(this.key(text), matches)
    for (const match of matches) {
      if (!this.addressTable.has(this.key(match.formattedAddress))) {
        this.addressTable.set(this.key(match.formattedAddress), [match])
      }
    }
  }

  private key(text: string) {
    return text.trim().replace(/\s+/g, ' ').toLowerCase()
  }

  private resolve(text: string): Resolution {
    if (this.geocodingDown) return { kind: 'unavailable' }
    const matches = this.addressTable.get(this.key(text)) ?? []
    if (matches.length === 0) return { kind: 'not_found' }
    if (matches.length === 1) return { kind: 'ok', match: matches[0] }
    return { kind: 'ambiguous', candidates: matches }
  }

  private problem(route: Route, resolution: Exclude<Resolution, { kind: 'ok' }>) {
    const base = { type: 'about:blank' }
    if (resolution.kind === 'unavailable') {
      return route.fulfill({
        status: 503,
        json: {
          ...base,
          title: 'Address lookup is unavailable',
          status: 503,
          code: 'geocoding_unavailable',
        },
      })
    }
    return route.fulfill({
      status: 422,
      json:
        resolution.kind === 'ambiguous'
          ? {
              ...base,
              title: 'Address is ambiguous',
              status: 422,
              code: 'address_ambiguous',
              candidates: resolution.candidates,
            }
          : { ...base, title: 'Address not found', status: 422, code: 'address_not_found' },
    })
  }

  seedEvent(
    title: string,
    startsAt: Date,
    endsAt: Date,
    location = { latitude: 40, longitude: -75 },
    radiusMiles = 5,
  ): FakeEvent {
    const event: FakeEvent = {
      id: this.newId(),
      title,
      startsAt: startsAt.toISOString(),
      endsAt: endsAt.toISOString(),
      location,
      locationLabel: null,
      address: null,
      radiusMiles,
      isCancelled: false,
    }
    this.events.push(event)
    return event
  }

  async install(page: Page) {
    await page.route('**/api/v1/**', (route) => this.handle(route))
  }

  private newId() {
    return `00000000-0000-0000-0000-${String(this.next++).padStart(12, '0')}`
  }

  private record(
    personId: string,
    previous: Status | null,
    status: Status,
    note: string | null,
    who = this.userName,
  ) {
    this.history.push({
      id: this.newId(),
      personId,
      previousStatus: previous,
      newStatus: status,
      note,
      changedByName: who,
      changedAt: new Date().toISOString(),
    })
  }

  private peopleInside(event: FakeEvent) {
    return this.people
      .filter(
        (p) => p.isActive && p.location && miles(p.location, event.location) <= event.radiusMiles,
      )
      .map((p) => ({ person: p, distance: miles(p.location!, event.location) }))
  }

  private upcomingEvents() {
    const now = Date.now()
    return this.events
      .filter((e) => !e.isCancelled && new Date(e.startsAt).getTime() >= now)
      .sort((a, b) => a.startsAt.localeCompare(b.startsAt))
      .slice(0, 10)
      .map((e) => {
        const inside = this.peopleInside(e)
        return {
          id: e.id,
          title: e.title,
          startsAt: e.startsAt,
          endsAt: e.endsAt,
          isCancelled: e.isCancelled,
          locationLabel: e.locationLabel,
          radiusMiles: e.radiusMiles,
          linkedCount: inside.length,
          redCount: inside.filter((x) => x.person.status === 'Red').length,
        }
      })
  }

  private eventDetail(event: FakeEvent) {
    const active = this.people.filter((p) => p.isActive)
    const inside = (e: FakeEvent) => this.peopleInside(e)
    const overlapping = this.events.filter(
      (o) =>
        o.id !== event.id &&
        !o.isCancelled &&
        o.startsAt < event.endsAt &&
        o.endsAt > event.startsAt,
    )
    const overlapIds = new Set(
      event.isCancelled ? [] : overlapping.flatMap((o) => inside(o).map((x) => x.person.id)),
    )
    return {
      ...event,
      linkedPersonnel: inside(event)
        .sort((a, b) => a.distance - b.distance)
        .map(({ person, distance }) => ({
          personId: person.id,
          displayName: person.displayName,
          status: person.status,
          distanceMiles: distance,
          overlapsOtherEvent: overlapIds.has(person.id),
          location: person.location,
        })),
      locationUnknownPersonnel: active
        .filter((p) => !p.location)
        .map((p) => ({ personId: p.id, displayName: p.displayName })),
    }
  }

  private forbidden(route: Route) {
    return route.fulfill({ status: 403 })
  }

  protected async handle(route: Route) {
    const request = route.request()
    const url = new URL(request.url())
    const path = url.pathname.replace(/^\/api\/v1/, '')
    const method = request.method()
    const body = request.postData() ? JSON.parse(request.postData()!) : undefined
    const isAdmin = this.roles.includes('Administrator')
    const json = (data: unknown, status = 200) => route.fulfill({ status, json: data })

    if (path === '/me') {
      return json({
        displayName: this.userName,
        email: 'e2e@example.test',
        personId: null,
        roles: this.roles,
      })
    }

    if (path.startsWith('/maps/tiles/')) return route.fulfill({ status: 503 })

    if (path === '/events' && method === 'GET') {
      const from = new Date(url.searchParams.get('from')!).getTime()
      const to = new Date(url.searchParams.get('to')!).getTime()
      return json(
        this.events
          .filter(
            (e) => new Date(e.startsAt).getTime() <= to && new Date(e.endsAt).getTime() >= from,
          )
          .sort((a, b) => a.startsAt.localeCompare(b.startsAt))
          .map(({ id, title, startsAt, endsAt, isCancelled }) => ({
            id,
            title,
            startsAt,
            endsAt,
            isCancelled,
          })),
      )
    }

    if (path === '/events' && method === 'POST') {
      if (!isAdmin) return this.forbidden(route)
      const event = this.seedEvent(
        body.title,
        new Date(body.startsAt),
        new Date(body.endsAt),
        body.location,
        body.radiusMiles,
      )
      event.locationLabel = body.locationLabel ?? null
      event.address = typeof body.address === 'string' && body.address.trim() ? body.address : null
      return json(this.eventDetail(event), 201)
    }

    const eventRoute = path.match(/^\/events\/([^/]+)(\/cancel)?$/)
    if (eventRoute) {
      const event = this.events.find((e) => e.id === eventRoute[1])
      if (!event) return route.fulfill({ status: 404 })

      if (!eventRoute[2] && method === 'GET') return json(this.eventDetail(event))
      if (!eventRoute[2] && method === 'PUT') {
        if (!isAdmin) return this.forbidden(route)
        Object.assign(event, {
          title: body.title,
          startsAt: body.startsAt,
          endsAt: body.endsAt,
          location: body.location,
          locationLabel: body.locationLabel ?? null,
          address: typeof body.address === 'string' && body.address.trim() ? body.address : null,
          radiusMiles: body.radiusMiles,
        })
        return json(this.eventDetail(event))
      }
      if (eventRoute[2] && method === 'POST') {
        if (!isAdmin) return this.forbidden(route)
        event.isCancelled = true
        return json(this.eventDetail(event))
      }
    }

    if (path === '/personnel/stale' && method === 'GET') {
      const page = Math.max(1, Number(url.searchParams.get('page')) || 1)
      const pageSize = Math.min(200, Math.max(1, Number(url.searchParams.get('pageSize')) || 50))
      const stale = this.stalePeople(url.searchParams.get('status'))
      return json({
        thresholdMonths: 3,
        items: stale.slice((page - 1) * pageSize, page * pageSize).map(({ person, last }) => ({
          id: person.id,
          displayName: person.displayName,
          email: person.email,
          status: person.status,
          lastStatusUpdateAt: last,
        })),
        total: stale.length,
        page,
        pageSize,
      })
    }

    const personRoute = path.match(/^\/personnel\/([^/]+)(\/status|\/status-history)?$/)

    if (path === '/dashboard') {
      const active = this.people.filter((p) => p.isActive)
      const count = (status: Status) => active.filter((p) => p.status === status).length
      const recentChanges = [...this.history]
        .reverse()
        .flatMap((h) => {
          const person = active.find((p) => p.id === h.personId)
          return person ? [{ ...h, personName: person.displayName }] : []
        })
        .slice(0, 10)
      return json({
        counts: {
          red: count('Red'),
          yellow: count('Yellow'),
          green: count('Green'),
          total: active.length,
        },
        needsAttention: this.needsAttention(),
        recentChanges,
        upcomingEvents: this.upcomingEvents(),
      })
    }

    if (path === '/personnel' && method === 'GET') {
      const status = url.searchParams.get('status')
      const search = url.searchParams.get('search')?.toLowerCase()
      const items = this.people
        .filter((p) => p.isActive)
        .filter((p) => !status || p.status === status)
        .filter(
          (p) =>
            !search ||
            p.displayName.toLowerCase().includes(search) ||
            p.email.toLowerCase().includes(search),
        )
        .sort((a, b) => a.displayName.localeCompare(b.displayName))
      return json({ items, total: items.length, page: 1, pageSize: 50 })
    }

    if (path === '/personnel' && method === 'POST') {
      if (!isAdmin) return this.forbidden(route)
      let resolved: FakeAddressMatch | null = null
      if (typeof body.address === 'string' && body.address.trim() !== '') {
        const resolution = this.resolve(body.address)
        if (resolution.kind !== 'ok') return this.problem(route, resolution)
        resolved = resolution.match
      }
      const person = this.seedPerson(body.displayName, body.status ?? 'Green', body.email)
      if (resolved) {
        person.address = resolved.formattedAddress
        person.location = resolved.location
        person.locationResolvedAt = new Date().toISOString()
      }
      this.history = this.history.filter((h) => !(h.personId === person.id && h.note === 'Seed'))
      this.record(person.id, null, person.status, null)
      return json(person, 201)
    }

    if (path === '/personnel/address-lookup' && method === 'POST') {
      if (!isAdmin) return this.forbidden(route)
      const resolution = this.resolve(body.address ?? '')
      if (resolution.kind === 'ok') return json({ matches: [resolution.match] })
      if (resolution.kind === 'ambiguous') return json({ matches: resolution.candidates })
      return this.problem(route, resolution)
    }

    if (personRoute) {
      const person = this.people.find((p) => p.id === personRoute[1] && p.isActive)
      if (!person) return route.fulfill({ status: 404 })

      if (personRoute[2] === '/status' && method === 'PUT') {
        this.record(person.id, person.status, body.status, body.note ?? null)
        person.status = body.status
        person.updatedAt = new Date().toISOString()
        return json(person)
      }
      if (personRoute[2] === '/status-history' && method === 'GET') {
        return json(this.history.filter((h) => h.personId === person.id).reverse())
      }
      if (!personRoute[2] && method === 'GET') return json(person)
      if (!personRoute[2] && method === 'PUT') {
        if (!isAdmin) return this.forbidden(route)
        // Like the real API: null keeps the address, blank clears it, a different address is looked up.
        let resolved: FakeAddressMatch | null = null
        let clear = false
        if (typeof body.address === 'string') {
          if (body.address.trim() === '') clear = true
          else if (this.key(body.address) !== this.key(person.address ?? '')) {
            const resolution = this.resolve(body.address)
            if (resolution.kind !== 'ok') return this.problem(route, resolution)
            resolved = resolution.match
          }
        }
        Object.assign(person, { displayName: body.displayName, email: body.email })
        if (resolved) {
          person.address = resolved.formattedAddress
          person.location = resolved.location
          person.locationResolvedAt = new Date().toISOString()
        } else if (clear) {
          person.address = null
          person.location = null
          person.locationResolvedAt = null
        }
        return json(person)
      }
      if (!personRoute[2] && method === 'DELETE') {
        if (!isAdmin) return this.forbidden(route)
        person.isActive = false
        return route.fulfill({ status: 204 })
      }
    }

    return route.fulfill({ status: 404 })
  }
}
