# Implementation Plan: Event Address Lookup for Coordinates

**Branch**: `003-event-address-geocoding` | **Date**: 2026-12-09 | **Spec**: [spec.md](spec.md)

**Input**: Feature specification from `/specs/003-event-address-geocoding/spec.md`, plus planning input: an administrator either enters latitude and longitude directly, or enters an address and validates it to get the coordinates; either way latitude and longitude are required; the existing person address lookup API is reused.

## Summary

Add an optional address field and a "Validate address" action to the event form. Validation calls the existing address lookup endpoint (built for people in feature 002), shows the matched address, and fills the form's latitude and longitude fields; ambiguous results use the existing candidate picker. Nothing changes about how an event's location is stored or sent: the form still submits `location` (latitude and longitude, both required), so event linking, validation, and the proximity query are untouched. The event also stores the validated address, as one new nullable column, so it can be shown on the event page. The form sends the address only when it is still the last validated match, and drops it if the coordinates are edited by hand afterwards. There is no new endpoint, no server-side geocoding on save, and no new Azure resource.

## Technical Context

**Language/Version**: C# on .NET 10; TypeScript 5.x on Node 22 (unchanged)

**Primary Dependencies**: Existing stack only. Reuses `POST /api/v1/personnel/address-lookup` (operation `lookupAddress`), the `useLookupAddress` hook, and `AddressMatchPicker` from feature 002. No new packages.

**Storage**: Microsoft SQL Server. One nullable column `Address` (nvarchar(500)) on `Events` through one EF Core migration. `Location` (geography, required) is unchanged.

**Testing**: xUnit unit tests for the event validator; integration tests (`WebApplicationFactory`, Testcontainers SQL Server) for create and update with and without an address; OpenAPI contract tests; Vitest and React Testing Library with Mock Service Worker for the event form and detail page; Playwright flows against the fake API

**Target Platform**: Linux containers on Azure Container Apps (unchanged); modern desktop browsers

**Project Type**: Web application (React front end + C# API + Aspire AppHost), existing

**Performance Goals**: Validation shows its result within 5 seconds (SC-004), already enforced by the lookup's 5 second deadline. Saving an event is unchanged: no external call.

**Constraints**: Only Administrators use the lookup or manage events (existing policies); the lookup remains the only place Azure Maps is called; addresses are never logged; coordinates stay required and range-checked by the API

**Scale/Scope**: Tens of events per month; a few lookups per event

## Constitution Check

*GATE: Must pass before Phase 0 research. Re-check after Phase 1 design.*

| Principle | Status | How the plan satisfies it |
|-----------|--------|---------------------------|
| I. Test-First | Pass | Tasks order failing tests first: validator, integration, contract, form and detail component tests, e2e flows (see [quickstart.md](quickstart.md)) |
| II. Security & Least Privilege | Pass | No new endpoint; the existing lookup and event endpoints stay Administrator-only; no new credentials or Azure resources; address length and control characters validated at the API boundary; addresses not logged |
| III. Simplicity (YAGNI) | Pass | Reuses the person lookup endpoint, hook, picker, and error messages. No server-side geocoding on save (coordinates are supplied by the client, as today), no new interface, no new project. One nullable column. See Complexity Tracking (empty) |
| IV. Clear Frontend/API Contract | Pass | HTTP only; additive contract change in [contracts/openapi.yaml](contracts/openapi.yaml) (`address` on `EventInput` and `EventDetail`), contract version 1.2.0, no breaking change |
| V. Data Integrity & Schema Change | Pass | One versioned EF Core migration, applied by the pipeline migration bundle; integration tests on real SQL Server |
| Tech & Hosting constraints | Pass | Nothing new to host or configure |

**Post-design re-check (after Phase 1)**: Pass. The design adds no projects, services, packages, endpoints, or infrastructure.

## Project Structure

### Documentation (this feature)

```text
specs/003-event-address-geocoding/
├── plan.md              # This file (/speckit-plan command output)
├── research.md          # Phase 0 output
├── data-model.md        # Phase 1 output
├── quickstart.md        # Phase 1 output
├── contracts/
│   └── openapi.yaml     # Phase 1 output (changes to the shared contract)
├── checklists/
│   └── requirements.md
└── tasks.md             # Phase 2 output (/speckit-tasks command - NOT created by /speckit-plan)
```

### Source Code (repository root: `irma/`)

```text
src/
├── Irma.Api/
│   ├── Domain/Event.cs                       # + Address
│   ├── Data/Configurations/                  # Address max length 500 (EventConfiguration)
│   ├── Data/Migrations/                      # New migration AddEventAddress
│   ├── Features/Events/EventDtos.cs          # EventInput and EventDetail gain Address
│   ├── Features/Events/EventValidators.cs    # Address: max 500, no control characters
│   ├── Features/Events/EventHandlers.cs      # Create/Update store the trimmed address (blank -> null)
│   └── Features/Events/EventProximityQuery.cs# BuildDetail returns Address
└── Irma.Web/src/
    ├── api/events.ts, schema.d.ts            # Regenerated types
    ├── components/EventFormDialog.tsx        # Address field, Validate address, picker, fills lat/long
    ├── components/addressErrors.ts           # NEW: addressErrorMessage moved out of PersonFormDialog and shared
    ├── components/PersonFormDialog.tsx       # Imports the shared message helper
    └── pages/EventDetailPage.tsx             # Shows the saved address

tests/Irma.Api.Tests/
├── Unit/EventValidatorTests.cs               # Address rules
├── Integration/EventsEndpointsTests.cs       # Address stored, trimmed, blank -> null, legacy events unaffected
└── Contract/EventsContractTests.cs           # Updated event contract checks

src/Irma.Web/e2e/
├── support/fakeApi.ts                        # Events carry address
└── event-address.spec.ts                     # NEW: validate -> fill -> save flows
```

Front end tests live beside the code in `src/Irma.Web/src/**/*.test.tsx`.

**Structure Decision**: Extend the existing web application in place. The only new source file is a small shared helper extracted from `PersonFormDialog`. No new projects.

## Key Design Decisions (detail in [research.md](research.md))

1. **The client supplies coordinates; the server does not geocode events.** Unlike a person's location, an event's coordinates may be typed by hand, so the API keeps accepting and range-checking `location` exactly as today. Validation is a client convenience that fills those fields from the existing lookup endpoint.
2. **Reuse the lookup endpoint unchanged.** `POST /api/v1/personnel/address-lookup` already has the right authorization (Administrator), validation, match rules, and error codes. Its path says "personnel" for historical reasons; it is not renamed or aliased now (renaming would be a breaking change, an alias would add surface for no benefit).
3. **Store the address only when it was validated.** The form remembers the last validated match. On save it sends `address` only if the address field still equals that match's standardized address; otherwise `null`. Editing latitude or longitude by hand after validating clears the address field (FR-010).
4. **The server stores the address as informational text.** It trims it, treats blank as null, and enforces the length and control-character rules. It does not check that the address matches the coordinates; that consistency is kept by the form, and the address never affects linking.
5. **Existing events are untouched, and `address` on update is the complete new value.** The new column is nullable, so existing rows keep their coordinates with a null address. On update the API stores whatever `address` it receives, and null or blank clears it. This differs from people (where null keeps the stored value) because an event's address is not derived on the server and must be droppable when the coordinates are edited. The SPA always sends the current value and is the API's only client, so a PUT that omits `address` clearing it is acceptable.
6. **Shared error messages.** `addressErrorMessage` moves to `components/addressErrors.ts` so both forms say the same thing for not found, ambiguous (including the single-match confirm wording), and unavailable.

## Complexity Tracking

No constitution violations to justify.
