# Research: Stale Status Personnel List

All Technical Context items are resolved; there are no open NEEDS CLARIFICATION items.

## Decisions

### D1. What counts as a "status update"
- **Decision**: A person's last status update is `MAX(StatusChanges.ChangedAt)` for that person, with `People.CreatedAt` as the fallback when no history row exists. Submitting the same status again counts.
- **Rationale**: `StatusChanges` is append-only and every create and every call to the status endpoint writes a row, including same-status resubmissions (`ChangeStatusHandler` does not skip them). It is exactly "the status was updated". `People.UpdatedAt` is rejected because the person update endpoint (name, email, address) and deactivation also set it, which would hide genuinely stale people (spec FR-007). The current dashboard list shows `UpdatedAt`, so it has the same flaw and is replaced.
- **Alternatives considered**: `People.UpdatedAt` (wrong, see above); a new denormalized `LastStatusUpdatedAt` column on `People` (needs a migration and must be kept in sync in two handlers, for no measurable benefit at 5,000 people).

### D2. Where the threshold lives
- **Decision**: ASP.NET Core options: class `StatusFreshnessOptions` bound to section `StatusFreshness` with `StaleAfterMonths` (int, default 3), validated with `[Range(1, 120)]` and `ValidateOnStart()`. Default value also written to `appsettings.json` so it is discoverable. Overridable per environment with `StatusFreshness__StaleAfterMonths`.
- **Rationale**: Matches how `AzureMaps` is configured (options class, `appsettings.json`, double-underscore environment variables in Bicep and the AppHost). Failing at startup on a bad value (0, negative, absurdly large) is cheaper than quietly showing an empty or full list. Plain `IOptions` (read once) is enough; no live reload is required by the spec.
- **Alternatives considered**: `IOptionsMonitor` for live reload (not asked for, adds cases to test); a database-backed setting with an admin screen (a new table and UI; the request was for an application setting); days instead of months (the spec and the request speak in months).

### D3. Month arithmetic
- **Decision**: `cutoff = now.AddMonths(-months)` on `DateTimeOffset` from the injected `TimeProvider`; stale when `lastUpdate < cutoff`. A person updated exactly at the cutoff is not yet stale.
- **Rationale**: Calendar months match how people say "3 months"; `AddMonths` clamps to the end of shorter months. Strict "earlier than" matches the spec edge case. A fake `TimeProvider` makes boundary tests deterministic.
- **Alternatives considered**: 30-day or 90-day months (drifts from calendar expectations); computing the cutoff in SQL (harder to test, no benefit).

### D4. The query
- **Decision**: One method, `StalePersonnelQuery`, returns an `IQueryable` of `(Person, LastStatusUpdateAt)` for active people whose last update is before the cutoff, ordered by `LastStatusUpdateAt` ascending then `DisplayName` then `Id`. The dashboard takes `Count` and `Take(6)`; the list endpoint adds the optional status filter, `Count`, `Skip` and `Take`. `LastStatusUpdateAt` is a correlated `MAX` over `StatusChanges` coalesced with `CreatedAt`.
- **Rationale**: One definition guarantees the dashboard total equals the list total (SC-002). The existing index on `StatusChanges (PersonId, ChangedAt desc)` makes the correlated lookup an index seek per person; at 5,000 people this is well inside the 3 second goal. If measurements ever say otherwise, the denormalized column in D1 is the escape hatch.
- **Alternatives considered**: Loading everyone and filtering in memory (wasteful, breaks paging); a SQL view (schema object to maintain for one query).

### D5. Dashboard contract
- **Decision**: Add `needsAttention` to the `Dashboard` response: `{ thresholdMonths: int, total: int, items: [ { personId, displayName, status, lastStatusUpdateAt } ] }` with at most 6 items. Keep `counts` (the Red tally and the readiness bar still use it).
- **Rationale**: The front end then needs no second request and no copy of the threshold; "Not updated in N months" text comes from the API value (spec FR-002a). Adding a field is a non-breaking change.
- **Alternatives considered**: Keep the front end calling `GET /personnel` with a stale flag (two requests, and the dashboard section would depend on a paging endpoint); return only IDs (extra round trip).

### D6. Full-list endpoint
- **Decision**: `GET /api/v1/personnel/stale?status=&page=&pageSize=` returns `{ thresholdMonths, items: [{ id, displayName, email, status, lastStatusUpdateAt }], total, page, pageSize }`, authorized like the other reads (any signed-in User or Administrator). Page size defaults to 50, clamped to 1-200, as the personnel list does.
- **Rationale**: A different item shape and sort from `GET /personnel`; a separate route keeps both simple and the OpenAPI document explicit. The route `/personnel/stale` cannot collide with `/personnel/{id:guid}` because the id route is constrained to GUIDs.
- **Alternatives considered**: `GET /personnel?stale=true` (overloads the list with a second shape and sort); returning all rows unpaged (grows with the roster).

### D7. Front end
- **Decision**: `NeedsAttention` in `DashboardPage.tsx` reads `data.needsAttention`, renders each person with a `StatusBadge`, name link, and the last-update date (`formatStamp`), and shows "No update in N months" from `thresholdMonths`. The section hides when `total` is 0 (replacing the `counts.red > 0` guard). Its footer link, "All {total} not updated in N months", goes to `/personnel/stale`. A new `StalePersonnelPage` shows the table with a status filter (All, Red, Yellow, Green) and paging, and a navigation entry is added under Personnel. The glyph on the heading changes from the Red diamond to a neutral clock or alert style already available in the design system, since the list is no longer all-Red.
- **Rationale**: Heading and layout stay as requested; the only change a user sees is who appears and why. Status is shown as text plus glyph as elsewhere, so it never relies on color alone.
- **Alternatives considered**: Putting the status filter into the Personnel page (mixes two item shapes); no separate page and only the dashboard preview (fails the "get a list" request).

### D8. Deployment configuration
- **Decision**: Add a `statusStaleAfterMonths` Bicep parameter (default 3) to `main.bicep` and `resources.bicep`, surfaced via `main.parameters.json` as `${STATUS_STALE_AFTER_MONTHS=3}` and emitted as `StatusFreshness__StaleAfterMonths` on the API container app. The AppHost needs no change (the `appsettings.json` default applies locally); a developer can override it with an environment variable or user secret.
- **Rationale**: Matches the Azure Maps settings pattern, so changing the threshold in a deployed environment is `azd env set STATUS_STALE_AFTER_MONTHS 2` then deploy, with no code change.
- **Alternatives considered**: Leaving it only in `appsettings.json` (changing it would need a new image); an Azure App Configuration resource (new Azure resource for one integer).

### D9. Testing approach
- **Decision**: Test-first. Unit: options validation (0, -1, 121 rejected; 1, 3, 120 accepted) and the cutoff rule at, just before, and just after the boundary with month-end clamping. Integration (real SQL Server, fake `TimeProvider`): person with an old change is stale; recent change is not; same-status resubmission resets; name/email/address edit does not reset (FR-007); never-changed person measured from `CreatedAt`; inactive excluded; Red-but-recent excluded; Green-but-old included; ordering; status filter; paging and total; the dashboard `needsAttention.total` equals the list `total`; threshold override changes the result; unauthenticated gets 401. Contract tests for the additive schema. Front end: dashboard section (shows stale people, hides when none, uses the API's threshold in its text, link target); stale page (filter, paging, empty state); Playwright flow with the fake API.
- **Rationale**: Constitution I and V.
- **Alternatives considered**: Mocking the database in unit tests (does not exercise the real SQL translation of the correlated `MAX`).

## Open items to confirm

1. **Dashboard preview size**: kept at 6, as today. Say so if a different number is wanted.
2. **Deactivated then reactivated people**: reactivation is out of scope in v1 (see 001 data model), so no rule is needed.
