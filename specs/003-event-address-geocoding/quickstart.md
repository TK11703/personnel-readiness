# Quickstart: Event Address Lookup for Coordinates

Run and validation guide. Contract changes are in [contracts/openapi.yaml](contracts/openapi.yaml); entity changes are in [data-model.md](data-model.md). Everything in the [001 quickstart](../001-readiness-dashboard-scheduling/quickstart.md) and the [002 quickstart](../002-person-address-geocoding/quickstart.md) (Entra registrations, Azure Maps account and role, local secrets, running with Aspire) still applies. This feature adds no new infrastructure or configuration.

## Prerequisites

- Feature 002 working locally: the Azure Maps client ID in the AppHost user secrets, and a signed-in credential the API can use (see the 002 quickstart; for Azure Government the dev service principal and `https://atlas.azure.us` endpoint)
- Your account assigned the `Administrator` role

## Validation scenarios

Sign in as an `Administrator` unless noted. Open Events and choose New event.

| # | Scenario | Expected outcome | Spec reference |
|---|----------|------------------|----------------|
| 1 | Enter a title, times, a radius, and a full street address, then choose Validate address | The matched address is shown and Latitude and Longitude are filled; nothing is saved yet | FR-002, FR-003, FR-004 |
| 2 | Save the event from scenario 1 | The event is saved; its page shows the address and the coordinates; people within the radius are linked | FR-009, FR-011, FR-013, SC-006 |
| 3 | Create an event by typing only Latitude and Longitude (leave Address empty) | Saves as before; the event page shows no address | FR-001, FR-012 |
| 4 | Type an address but do not validate it, leave coordinates empty, and Save | Rejected with "Latitude and longitude are required"; the unvalidated address is not saved | FR-001, FR-009 |
| 5 | Validate an address, then change Latitude by hand | The Address field is cleared; saving stores the typed coordinates and no address | FR-010 |
| 6 | Validate an address, then change the address text without validating again, and Save | The coordinates are kept and the changed address is not saved | FR-009 |
| 7 | Validate `99999 Nowhere Lane Zz` | "Could not be located" message; Latitude and Longitude are unchanged | FR-005 |
| 8 | Validate `128 Main St` | One candidate (or several) is listed to confirm; coordinates are filled only after choosing | FR-006 |
| 9 | Make the lookup unavailable (wrong Maps client ID or no network) and Validate | "Unavailable" message; coordinates unchanged; typing coordinates and saving still works | FR-007 |
| 10 | Open an event created before this feature, change only its title, and Save | Coordinates are kept; no address is shown | FR-012, SC-005 |
| 11 | Edit an event that has an address and change only its radius | The address is kept | FR-009 |
| 12 | As `User`, open Events | No New event or edit controls; `POST /api/v1/events` and `POST /api/v1/personnel/address-lookup` return 403 | FR-015 |
| 13 | Send an event with an address longer than 500 characters | 400 with a clear message | FR-016 |
| 14 | Send an event with no `location` | 400, as before | FR-001, FR-008 |

Scenarios 1-6 and 10-14 are covered by automated tests (API integration and contract tests, component tests, and Playwright flows with the fake API); 7-9 use the same lookup failure paths already tested for people. Run 1, 2, 7, and 8 by hand against the real Azure Maps account before release.

## Run the tests

From `irma/` unless noted:

- API (unit, integration with a SQL Server container, contract): `dotnet test tests/Irma.Api.Tests`
- Front end in `src/Irma.Web`: `npm test`, `npm run lint`, `npm run format:check`, `npx tsc -b`, `npm run e2e`
- After merging the contract changes into `specs/001-readiness-dashboard-scheduling/contracts/openapi.yaml`, regenerate API types with `npm run gen:api` in `src/Irma.Web` (CI fails if `src/api/schema.d.ts` is stale)

Tests are written first and must fail before the implementation that satisfies them (constitution principle I).

## Database migration

The migration `AddEventAddress` adds one nullable column to `Events`. It is applied like every other migration: automatically on the local container in Development, and by the migration bundle in the deployment pipeline for shared environments. It is safe on a populated database.

## Deploy to Azure

Nothing new: no new Azure resources, variables, or secrets. Deploy as usual after the migration bundle step.
