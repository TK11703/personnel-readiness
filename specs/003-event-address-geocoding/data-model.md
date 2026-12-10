# Data Model: Event Address Lookup for Coordinates

Changes to the data model in [../001-readiness-dashboard-scheduling/data-model.md](../001-readiness-dashboard-scheduling/data-model.md). Database: Microsoft SQL Server. Schema changes are made only through EF Core migrations. Only `Event` changes.

## Event (changed)

| Field | Type | Rules |
|-------|------|-------|
| `Address` | string (500), nullable | **New.** The standardized address from a validated lookup, saved only when it still matched at save time. Null means no address (existing events, coordinates typed directly, or address dropped). Informational: never used for linking. At most 500 characters, no control characters other than tab and line breaks, stored trimmed, blank stored as null |
| `Location` | `geography` point (SRID 4326) | **Unchanged**, still required: latitude -90..90 and longitude -180..180, supplied by the client |

All other `Event` fields (`Title`, `StartsAt`, `EndsAt`, `LocationLabel`, `RadiusMiles`, `IsCancelled`, audit fields) and the index on (`StartsAt`, `EndsAt`) are unchanged. No index on `Address`.

## Address lookup result (not stored)

Unchanged from feature 002: `formattedAddress`, `location` (latitude, longitude), and `confidence`. Used only by the form to fill the coordinate fields and the address.

## Rules

- The API requires `location` on every create and update, as today. An address never replaces coordinates.
- On update, the `address` received is the complete new value: null or blank clears it.
- The form guarantees that a non-null address was the last validated match and was not contradicted by hand-edited coordinates (see [research.md](research.md) D4). The server enforces only length and character rules.

## State transitions

- **Create**: coordinates required; address optional.
- **Update**: coordinates required; address replaced by the value received (including null to clear).
- **Cancel**: unchanged; the address is retained.
- **Existing events**: keep their coordinates; address stays null until an administrator validates one.

## Validation summary

- Event: title required, end after start, radius greater than 0, coordinates required and in range (unchanged); address at most 500 characters with no control characters (new).

## Migration

One EF Core migration, `AddEventAddress`: add nullable `Address` nvarchar(500) to `Events`. No data changes, no index changes, safe on a populated database.
