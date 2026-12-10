# Implementation Plan: Person Address with Automatic Location

**Branch**: `002-person-address-geocoding` | **Date**: 2026-12-09 | **Spec**: [spec.md](spec.md)

**Input**: Feature specification from `/specs/002-person-address-geocoding/spec.md`, plus planning input: the address is editable when a person is viewed or entered, it is validated against Azure Maps to obtain latitude and longitude, and the user cannot edit latitude or longitude.

## Summary

Replace manual latitude/longitude entry on a person with a single address field. When an administrator saves a new or changed address, the API calls the Azure Maps geocoding service, and only on a clear match stores the standardized address, the latitude and longitude (the existing `Person.Location` point), and the time it was resolved. The browser never sends coordinates and never calls Azure Maps: the API is the only component that sets `Location`, so the coordinates cannot be edited or forged by a user. The person form gains a "Validate address" step that previews the match (or lists candidates when ambiguous), and the person detail page gains an Administrator-only Edit action so the address can be changed while viewing a person. Event linking is unchanged because it still reads `Person.Location`.

## Technical Context

**Language/Version**: C# on .NET 10; TypeScript 5.x on Node 22 (unchanged from feature 001)

**Primary Dependencies**:
- API: existing stack plus `Azure.Identity` (token for Azure Maps; the managed identity is already attached to the API container) and a typed `HttpClient` for the Azure Maps Search Geocoding REST API (`api-version=2025-01-01`). No Azure Maps SDK package is needed for one GET call.
- Front end: existing React stack; no new packages and no map control (coordinates are shown as text)
- Infrastructure: one `Microsoft.Maps/accounts` resource in Bicep with local (key) authentication disabled

**Storage**: Microsoft SQL Server. Two new nullable columns on `People` (`Address`, `LocationResolvedAt`) through one EF Core migration. `Location` (geography) is unchanged and existing rows are untouched.

**Testing**: xUnit unit tests for the Azure Maps response interpreter using saved JSON fixtures; integration tests with `WebApplicationFactory` and Testcontainers SQL Server using a fake `IGeocoder` (tests never call Azure Maps); OpenAPI contract tests; Vitest and React Testing Library with Mock Service Worker for the form and detail page; one Playwright flow against the fake API

**Target Platform**: Linux containers on Azure Container Apps (unchanged)

**Project Type**: Web application (React front end + C# API + Aspire AppHost), existing

**Performance Goals**: Saving a person with a new address shows its result within 5 seconds (SC-004); the geocoding call has a 5 second overall deadline (including the HTTP client's standard retries)

**Constraints**: Only the API calls Azure Maps; Azure Maps access uses Microsoft Entra (managed identity in Azure, developer sign-in locally) with no keys or secrets; the Maps account has `disableLocalAuth` on; addresses are personal data and are never written to logs; endpoint and token scope are configuration so Azure Government can be targeted

**Scale/Scope**: About 5,000 personnel; geocoding happens only on an administrator's address change, so volume is a few calls per edit

## Constitution Check

*GATE: Must pass before Phase 0 research. Re-check after Phase 1 design.*

| Principle | Status | How the plan satisfies it |
|-----------|--------|---------------------------|
| I. Test-First | Pass | Tasks order failing tests first: interpreter fixtures, endpoint integration tests with a fake geocoder, contract tests, component tests (see [quickstart.md](quickstart.md)) |
| II. Security & Least Privilege | Pass | New and changed endpoints are Administrator-only; Azure Maps called with the API's managed identity holding only the Search and Render Data Reader role on the one account; no keys; coordinates are never accepted from clients; input validated at the API boundary; addresses not logged |
| III. Simplicity (YAGNI) | Pass with justification | One small `IGeocoder` seam is added because tests must not call a paid external service. No cache, queue, background job, or map UI. See Complexity Tracking |
| IV. Clear Frontend/API Contract | Pass with a called-out breaking change | HTTP only; contract in [contracts/openapi.yaml](contracts/openapi.yaml). `PersonInput.location` is removed. This is breaking for API clients, but the only client is the in-repo SPA deployed in the same release, so the API stays on `/api/v1` and the contract version moves to 1.1.0. Business rules (what counts as a match) live in the API |
| V. Data Integrity & Schema Change | Pass | One versioned EF Core migration, applied by the pipeline migration bundle; integration tests run on real SQL Server |
| Tech & Hosting constraints | Pass | Azure Maps account defined in Bicep; endpoint, client ID, and scope are environment configuration |

**Post-design re-check (after Phase 1)**: Pass. The design adds no new projects or services beyond one Azure resource and one interface.

## Project Structure

### Documentation (this feature)

```text
specs/002-person-address-geocoding/
├── plan.md              # This file (/speckit-plan command output)
├── research.md          # Phase 0 output
├── data-model.md        # Phase 1 output
├── quickstart.md        # Phase 1 output
├── contracts/
│   └── openapi.yaml     # Phase 1 output (changes to the 001 contract)
├── checklists/
│   └── requirements.md
└── tasks.md             # Phase 2 output (/speckit-tasks command - NOT created by /speckit-plan)
```

### Source Code (repository root: `irma/`)

```text
src/
├── Irma.AppHost/
│   └── AppHost.cs                       # New parameter azure-maps-client-id passed to the API (AzureMaps__ClientId)
├── Irma.Api/
│   ├── Domain/Person.cs                 # + Address, LocationResolvedAt
│   ├── Data/Configurations/             # Address max length 500
│   ├── Data/Migrations/                 # New migration AddPersonAddress
│   ├── Endpoints/PersonnelEndpoints.cs  # + POST /personnel/address-lookup (Administrator)
│   ├── Features/Geocoding/              # NEW: IGeocoder, AzureMapsGeocoder, GeocodeResult, options, match rules
│   ├── Features/Personnel/              # PersonInput/PersonDto/validators/handlers updated
│   └── Program.cs                       # Register options, typed HttpClient, token credential
└── Irma.Web/src/
    ├── api/personnel.ts, schema.d.ts    # Address lookup hook; regenerated types
    ├── components/PersonFormDialog.tsx  # Address field, Validate address, candidate picker, read-only coordinates
    ├── components/AddressMatchPicker.tsx # NEW: lists candidate matches
    └── pages/PersonDetailPage.tsx       # Shows address and coordinates; Administrator-only Edit

tests/Irma.Api.Tests/
├── Unit/                                # Interpreter rules from saved Azure Maps JSON fixtures
├── Integration/                         # Create/update/lookup with a fake IGeocoder; legacy coordinate rows
└── Contract/                            # Updated personnel contract checks

infra/
├── resources.bicep                      # Maps account, role assignment for the API identity, API app settings
└── main.bicep, main.parameters.json     # azureMapsLocation, azureMapsEndpoint parameters
```

Front end tests live beside the code in `src/Irma.Web/src/**/*.test.tsx`.

**Structure Decision**: Extend the existing web application. New server code lives in one new folder, `Features/Geocoding/`, following the existing feature-folder layout. No new projects.

## Key Design Decisions (detail in [research.md](research.md))

1. **Geocode on the server, at save time.** The create and update endpoints geocode the submitted address themselves. The separate lookup endpoint exists only to preview a match and to list candidates; its result is never trusted on save. This keeps latitude and longitude non-editable (FR-009) and works even if a client skips the preview.
2. **Strict match rules.** A result is accepted only when Azure Maps returns it as a street-level `Address` with a non-`UpHierarchy` match and not `Low` confidence. It is used automatically only when it is `High` confidence and clearly the best (the only usable result, or no result is `Ambiguous`). Anything else, including a lone `Medium` match, goes back as up to five candidates for the administrator to confirm or choose (FR-006). City-level or postal-code-only matches are rejected so people are never placed at a city center (FR-005).
3. **Failure never corrupts data.** Not found returns 422 and unavailable returns 503; in both cases the person row is left exactly as it was (FR-005, FR-007).
4. **Change detection.** The stored `Address` is the standardized address from Azure Maps. Geocoding runs only when the submitted address differs from the stored one (ignoring case and extra spaces); otherwise `Location` is untouched (FR-004). Clearing the address clears `Address`, `Location`, and `LocationResolvedAt` (FR-008).
5. **Legacy rows.** A person with coordinates and no address keeps them. An update that omits the address leaves them alone; supplying an address replaces them (FR-011).
6. **Authentication to Azure Maps.** `DefaultAzureCredential` obtains a token for the Maps scope and the request carries `x-ms-client-id` (the account's unique ID). Azure role: Azure Maps Search and Render Data Reader, scoped to the single account.
7. **Cloud portability.** `AzureMaps:Endpoint`, `AzureMaps:TokenScope`, and `AzureMaps:ClientId` are configuration with commercial-cloud defaults; the Bicep takes the endpoint and account location as parameters for Azure Government (see open items in research).

## Complexity Tracking

| Violation | Why Needed | Simpler Alternative Rejected Because |
|-----------|------------|-------------------------------------|
| `IGeocoder` interface with one production implementation | Integration tests must run without calling or paying for Azure Maps, and failure paths (not found, ambiguous, outage) must be forced deterministically | Calling `HttpClient` directly in handlers would make those tests depend on a live service or on mocking HTTP handlers in every test |
| Breaking removal of `PersonInput.location` without a `/v2` | Accepting client coordinates would defeat the "not editable" requirement | Keeping the field and ignoring it would leave a misleading contract; a `/v2` is unjustified because the SPA is the only client and ships with the API |
