# Data Model: Stale Status Personnel List

Database: Microsoft SQL Server. **No schema change and no migration** for this feature.

## Existing entities used (unchanged)

### Person
Source of `Id`, `DisplayName`, `Email`, `Status`, `IsActive`, and `CreatedAt`. `UpdatedAt` is **not** used to decide staleness because name, email, address, and deactivation edits also set it.

### StatusChange
Append-only history. The latest `ChangedAt` per person is the person's last status update. Each person has an initial row from creation, and each call to the status endpoint adds a row, including a same-status resubmission. The existing index on (`PersonId`, `ChangedAt` descending) serves the lookup.

## Computed values (not stored)

### LastStatusUpdateAt
`COALESCE(MAX(StatusChange.ChangedAt WHERE PersonId = Person.Id), Person.CreatedAt)`

### Stale
`Person.IsActive AND LastStatusUpdateAt < cutoff`, where `cutoff = now.AddMonths(-StaleAfterMonths)` and `now` is the API's `TimeProvider` time.

Ordering of stale results: `LastStatusUpdateAt` ascending (longest overdue first), then `DisplayName`, then `Id`.

## Configuration

| Setting | Type | Default | Rules |
|---------|------|---------|-------|
| `StatusFreshness:StaleAfterMonths` (environment variable `StatusFreshness__StaleAfterMonths`) | integer | 3 | Whole number from 1 to 120. An invalid value stops the API at startup with a clear error. Read at startup; a change needs a restart. |

## Response shapes (see [contracts/openapi.yaml](contracts/openapi.yaml))

- **StalePerson**: `id`, `displayName`, `email`, `status`, `lastStatusUpdateAt`
- **NeedsAttention** (in the dashboard): `thresholdMonths`, `total`, and up to 6 items of `personId`, `displayName`, `status`, `lastStatusUpdateAt`
- **StalePersonnelPage**: `thresholdMonths`, `items` (StalePerson), `total`, `page`, `pageSize`

## State transitions

Staleness is derived, so there is no state to store. A person leaves the stale set when a status change is recorded, and enters it when the cutoff passes their last update. Deactivation removes them from the set.

## Validation summary

- `StaleAfterMonths`: integer 1 to 120.
- `status` filter: one of Red, Yellow, Green, or omitted.
- `page` at least 1; `pageSize` clamped to 1-200 (default 50).
