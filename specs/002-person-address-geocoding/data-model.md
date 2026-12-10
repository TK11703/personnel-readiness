# Data Model: Person Address with Automatic Location

Changes to the data model in [../001-readiness-dashboard-scheduling/data-model.md](../001-readiness-dashboard-scheduling/data-model.md). Database: Microsoft SQL Server. Schema changes are made only through EF Core migrations. Only `Person` changes.

## Person (changed)

| Field | Type | Rules |
|-------|------|-------|
| `Address` | string (500), nullable | **New.** Standardized address returned by Azure Maps for the last successful lookup. Null means no address (legacy or cleared). Set only by the API, only together with `Location` and `LocationResolvedAt` |
| `Location` | `geography` point (SRID 4326), nullable | **Unchanged column, new rule:** derived from `Address` and never accepted from a client. Legacy rows keep their existing value with a null `Address` |
| `LocationResolvedAt` | datetimeoffset, nullable | **New.** When `Location` was last derived from `Address`. Null for legacy coordinates and for people with no location (FR-014) |

All other `Person` fields, indexes, and roles are unchanged. No new index: `Address` is not searched or filtered.

### Consistency rules

- `Address` is null if and only if `LocationResolvedAt` is null.
- If `Address` is not null, `Location` is not null and was derived from it.
- `Location` not null with `Address` null is the legacy state (coordinates only) and stays valid until an administrator supplies an address.

## Address lookup result (not stored)

Returned by the lookup endpoint and used internally during save.

| Field | Type | Notes |
|-------|------|-------|
| `formattedAddress` | string | Standardized address from Azure Maps; becomes `Person.Address` when chosen |
| `location` | GeoPoint | Latitude and longitude of the match; display only on the client |
| `confidence` | `High` / `Medium` / `Low` | From Azure Maps; used by the match rules, not stored |

## State transitions

- **Address set or changed** (Administrator saves a different address): geocode; on one accepted match set `Address`, `Location`, and `LocationResolvedAt` in the same save. On not found, ambiguous, or unavailable: save nothing for the address and leave all three fields as they were.
- **Address unchanged** (compared after trimming, collapsing spaces, ignoring case): no geocode; `Address`, `Location`, `LocationResolvedAt` unchanged even if other fields are edited.
- **Address cleared** (empty or whitespace): set all three to null; the person becomes "location unknown".
- **Legacy to addressed**: a person with coordinates only gets an address; `Location` is replaced by the derived value.

## Validation summary

- Address: optional; trimmed; at most 500 characters; no control characters; blank is treated as cleared.
- Latitude and longitude are not request fields. A `location` property in a create or update body is ignored.
- Derived coordinates are checked to be within latitude -90..90 and longitude -180..180 before saving.

## Migration

One EF Core migration, `AddPersonAddress`: add nullable `Address` nvarchar(500) and nullable `LocationResolvedAt` datetimeoffset to `People`. No data changes and no change to the spatial index on `Location`.
