# Data Model: Readiness Dashboard & Event Scheduling

Database: Microsoft SQL Server. Schema changes are made only through EF Core migrations.

## Entities

### Person

| Field | Type | Rules |
|-------|------|-------|
| `Id` | GUID | Primary key |
| `EntraObjectId` | GUID, nullable | Unique when present; set when a signed-in user is matched |
| `DisplayName` | string (200) | Required |
| `Email` | string (320) | Required, unique |
| `Status` | enum `Red` / `Yellow` / `Green` | Required; defaults to `Green` (FR-002); never changes automatically (FR-003) |
| `Location` | `geography` point (SRID 4326), nullable | Latitude -90..90, longitude -180..180; null means "location unknown". Derived from `Address` by the API and never accepted from a client (feature 002); legacy rows keep their original value |
| `Address` | string (500), nullable | Standardized address from the last successful Azure Maps lookup (feature 002). Null for legacy or cleared addresses |
| `LocationResolvedAt` | datetimeoffset, nullable | When `Location` was derived from `Address` (feature 002); null if and only if `Address` is null |
| `IsActive` | bool | Default true; false hides the person but keeps history |
| `CreatedAt`, `UpdatedAt` | datetimeoffset | Set by the API |

Indexes: `Email` (unique), `Status` (dashboard counts and filtering), spatial index on `Location`.

Roles (`User`, `Administrator`) are not stored; they come from Entra app roles in the access token.

### StatusChange

| Field | Type | Rules |
|-------|------|-------|
| `Id` | GUID | Primary key |
| `PersonId` | GUID | Foreign key to Person, required |
| `PreviousStatus` | enum, nullable | Null for the initial value recorded when a person is added |
| `NewStatus` | enum | Required |
| `Note` | string (1000), nullable | Optional explanation |
| `ChangedByObjectId` | GUID | Entra object ID of the signed-in user |
| `ChangedByName` | string (200) | Display name at the time of the change |
| `ChangedAt` | datetimeoffset | Set by the API |

Append-only: rows are never updated or deleted. Index on (`PersonId`, `ChangedAt` descending) and on `ChangedAt` for the dashboard's recent changes.

### Event

| Field | Type | Rules |
|-------|------|-------|
| `Id` | GUID | Primary key |
| `Title` | string (200) | Required |
| `StartsAt` | datetimeoffset | Required |
| `EndsAt` | datetimeoffset | Required; must be after `StartsAt` |
| `Location` | `geography` point (SRID 4326) | Required |
| `LocationLabel` | string (200), nullable | Free-text place name for display |
| `Address` | string (500), nullable | Validated address saved with the event, for display only; `Location` is still supplied by the client and is required. Added by [003-event-address-geocoding](../003-event-address-geocoding/spec.md) |
| `RadiusMiles` | decimal(8,2) | Required; must be greater than 0 |
| `IsCancelled` | bool | Default false |
| `CreatedByObjectId`, `CreatedAt`, `UpdatedAt` | | Set by the API |

Index on (`StartsAt`, `EndsAt`) for calendar range queries.

### Event Link (not stored)

Computed when an event is read: all active people whose `Location` is within `RadiusMiles` (× 1609.344 meters, inclusive) of the event `Location`. People with a null `Location` are returned separately as "location unknown". Each linked person is flagged as overlapping when another non-cancelled event that links them overlaps in time.

## Relationships

- Person 1 — * StatusChange
- Event and Person are related only through the computed Event Link.

## State transitions

- **Person.Status**: any of Red, Yellow, Green can change to any other, by a User or Administrator, at any time. Each change writes a `StatusChange` in the same transaction.
- **Event**: active → cancelled (Administrator). Cancelled events are shown as cancelled and excluded from upcoming lists and overlap checks. Cancelled events cannot be reactivated in v1 (create a new event instead).
- **Person.IsActive**: true → false (Administrator "remove"). Reactivation is not in scope.

## Validation summary

- Person: name and email required, email unique, coordinates in range, status one of the three values.
- StatusChange: new status required; note at most 1000 characters.
- Event: title required, end after start, radius greater than 0, location required.
