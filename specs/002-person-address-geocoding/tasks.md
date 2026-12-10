---

description: "Task list for Person Address with Automatic Location"
---

# Tasks: Person Address with Automatic Location

**Input**: Design documents from `/specs/002-person-address-geocoding/`

**Prerequisites**: [plan.md](plan.md), [spec.md](spec.md), [research.md](research.md), [data-model.md](data-model.md), [contracts/openapi.yaml](contracts/openapi.yaml), [quickstart.md](quickstart.md)

**Tests**: REQUIRED. The IRMA constitution (Principle I, Test-First) requires tests written first and seen failing before the code that satisfies them. Every implementation group below is preceded by its tests.

**Organization**: Tasks are grouped by user story so each story can be implemented and tested independently. All paths are relative to the repository root `irma/`.

## Format: `[ID] [P?] [Story] Description`

- **[P]**: Can run in parallel (different files, no dependency on an incomplete task)
- **[Story]**: US1, US2, US3 from [spec.md](spec.md)

## Path Conventions

- API: `src/Irma.Api/` (feature folders under `Features/`)
- Front end: `src/Irma.Web/src/`
- API tests: `tests/Irma.Api.Tests/` (`Unit/`, `Integration/`, `Contract/`)
- Infrastructure: `infra/`

---

## Phase 1: Setup (Shared Infrastructure)

**Purpose**: Dependencies and configuration the whole feature needs

- [X] T001 Add the latest stable `Azure.Identity` package to `src/Irma.Api/Irma.Api.csproj`; first run `dotnet list src/Irma.Api package --include-transitive` and skip the explicit reference only if it already resolves transitively at a current version
- [X] T002 [P] Add an `AzureMaps` section to `src/Irma.Api/appsettings.json` with commercial-cloud defaults: `Endpoint` = `https://atlas.microsoft.com`, `TokenScope` = `https://atlas.microsoft.com/.default`, `ApiVersion` = `2025-01-01`, `ClientId` = empty string. No key or secret setting exists
- [X] T003 [P] In `src/Irma.AppHost/AppHost.cs`, read `Parameters:azure-maps-client-id` (user secret, required for geocoding but do not fail startup if absent) and optional `Parameters:azure-maps-endpoint`, and pass them to the `api` resource as `AzureMaps__ClientId` and `AzureMaps__Endpoint`, following the existing `entra-*` parameter pattern

---

## Phase 2: Foundational (Blocking Prerequisites)

**Purpose**: The geocoding component, the schema change, and the test seam that every user story depends on

**⚠️ CRITICAL**: No user story work can begin until this phase is complete

### Tests first (must fail before the implementation below)

- [X] T004 [P] Create Azure Maps response fixtures in `tests/Irma.Api.Tests/Unit/Fixtures/AzureMaps/` (`single-address.json`, `ambiguous.json`, `up-hierarchy-only.json`, `empty.json`, `malformed.json`) shaped like the Get Geocoding `2025-01-01` response (`features[].properties.type`, `.confidence`, `.matchCodes`, `.address.formattedAddress`, `features[].geometry.coordinates` as `[longitude, latitude]`); mark them `CopyToOutputDirectory` in `tests/Irma.Api.Tests/Irma.Api.Tests.csproj`
- [X] T005 [P] Write failing unit tests in `tests/Irma.Api.Tests/Unit/AddressMatchRulesTests.cs` for [research.md](research.md) D4: keep only `properties.type == "Address"` features whose `matchCodes` lack `UpHierarchy`; none left is NotFound; exactly one left, or first is `High` and no `Ambiguous` code, is Success with that match; otherwise Ambiguous with at most 5 candidates; malformed or empty JSON is NotFound; coordinates are read as longitude then latitude and rejected unless latitude is -90..90 and longitude is -180..180
- [X] T006 [P] Write failing unit tests in `tests/Irma.Api.Tests/Unit/AzureMapsGeocoderTests.cs` using a stub `HttpMessageHandler`: request is `GET {Endpoint}/geocode` with query `api-version=2025-01-01`, `top=5`, and the URL-encoded address in `query`; sends `x-ms-client-id` from options and `Authorization: Bearer` from a fake `TokenCredential` using `TokenScope`; HTTP 5xx, 401, 403, 408, 429, timeout, and network exceptions return Unavailable; 200 responses are interpreted by `AddressMatchRules`
- [X] T007 [P] Write failing unit tests in `tests/Irma.Api.Tests/Unit/AddressTextTests.cs`: `Normalize` trims and collapses internal whitespace; `Same(a, b)` ignores case and whitespace differences; null and blank both normalize to empty

### Implementation

- [X] T008 [P] Create `src/Irma.Api/Features/Geocoding/GeocodeModels.cs`: `AddressMatch(string FormattedAddress, GeoPoint Location, string Confidence)` and a `GeocodeOutcome` result type with the cases Success (one match), Ambiguous (1-5 candidates), NotFound, Unavailable
- [X] T009 [P] Create `src/Irma.Api/Features/Geocoding/IGeocoder.cs`: `Task<GeocodeOutcome> GeocodeAsync(string address, CancellationToken ct)`
- [X] T010 [P] Create `src/Irma.Api/Features/Geocoding/AddressMatchRules.cs` implementing the rules from T005 as a pure function from the response JSON to a `GeocodeOutcome` (no HTTP, no logging); make T005 pass
- [X] T011 [P] Create `src/Irma.Api/Features/Geocoding/AddressText.cs` with `Normalize` and `Same` per T007; make T007 pass
- [X] T012 [P] Create `src/Irma.Api/Features/Geocoding/AzureMapsOptions.cs` bound to the `AzureMaps` section (`Endpoint`, `TokenScope`, `ApiVersion`, `ClientId`)
- [X] T013 Create `src/Irma.Api/Features/Geocoding/AzureMapsGeocoder.cs`: typed `HttpClient` implementation of `IGeocoder` per T006; builds the URL with `QueryHelpers` so the address is encoded; gets a token from `TokenCredential`; passes the response body to `AddressMatchRules`; never logs the address or coordinates, only the outcome category and the `x-ms-request-id` header (depends on T008-T012; makes T006 pass)
- [X] T014 Register in `src/Irma.Api/Program.cs`: bind `AzureMapsOptions`, register a singleton `TokenCredential` as `DefaultAzureCredential`, and `AddHttpClient<IGeocoder, AzureMapsGeocoder>()` with a 5 second per-attempt timeout and one retry on transient failure (check `src/Irma.ServiceDefaults/Extensions.cs`: if the standard resilience handler is already applied through `ConfigureHttpClientDefaults`, override its timeout and retry count for this client instead of adding a second handler)
- [X] T015 [P] Add to `src/Irma.Api/Domain/Person.cs`: `string? Address` (at most 500 characters) and `DateTimeOffset? LocationResolvedAt`; configure `Address` with `HasMaxLength(500)` in `src/Irma.Api/Data/Configurations/EntityConfigurations.cs` (`PersonConfiguration`); keep `Location` as is. Rule from [data-model.md](data-model.md): `Address` is null if and only if `LocationResolvedAt` is null
- [X] T016 Create the EF Core migration `AddPersonAddress` in `src/Irma.Api/Data/Migrations/` (`dotnet ef migrations add AddPersonAddress --project src/Irma.Api`): adds nullable `Address` nvarchar(500) and nullable `LocationResolvedAt` datetimeoffset to `People`; confirm it changes nothing else (including the spatial index) and review the generated `IrmaDbContextModelSnapshot.cs` (depends on T015)
- [X] T017 Test seam in `tests/Irma.Api.Tests/Integration/`: add `FakeGeocoder` (implements `IGeocoder`; records every call; lets a test queue a specific outcome; by default resolves addresses created by `TestAddress.At(lat, lon)` to those coordinates and any other text to NotFound), register it in `TestApiFactory` in `IrmaApiFactory.cs` replacing `IGeocoder`, expose it as `ApiFixture.Geocoder`, clear its calls and queued outcomes in `ApiFixture.ResetAsync`, and add an additive `address` parameter to `ApiHelpers.CreatePersonAsync` in `ApiHelpers.cs` (keep the existing `latitude`/`longitude` parameters until T030 removes them) (depends on T008, T009)

**Checkpoint**: `dotnet test tests/Irma.Api.Tests --filter "FullyQualifiedName~Unit"` passes, the solution builds, and the migration applies to a fresh SQL Server container

---

## Phase 3: User Story 1 - Enter a Person's Address and Get a Location Automatically (Priority: P1) 🎯 MVP

**Goal**: An administrator enters or edits an address on a person (when adding, or when viewing a person) and the API derives and stores the latitude and longitude. Coordinates are never accepted from or editable by clients.

**Independent Test**: Add a person with a known address, confirm the person is saved with that address and with coordinates at that address; change the address and confirm coordinates change; edit only the name and confirm coordinates do not.

### Tests for User Story 1 (write first, confirm they fail)

- [X] T018 [P] [US1] Write failing integration tests in `tests/Irma.Api.Tests/Integration/PersonAddressTests.cs` using `FakeGeocoder`: create with an address stores standardized `address`, `location`, and a non-null `locationResolvedAt` (FR-001, FR-003, FR-014); update with a different address re-geocodes and replaces all three together (FR-003); update with the same address (differing only in case or spacing) and update that omits the address make no geocoder call and leave `location` unchanged (FR-004); an empty-string address clears `address`, `location`, and `locationResolvedAt` (FR-008); a `location` property in a POST or PUT body is ignored (FR-009); an address of 501 characters returns 400 and 500 characters is accepted (FR-012); a blank address on create creates a person with no location; `POST /api/v1/personnel/address-lookup` returns matches and saves nothing; a `User`-role caller gets 403 on the lookup and on create and update (FR-013)
- [X] T019 [P] [US1] Extend `tests/Irma.Api.Tests/Contract/PersonnelContractTests.cs` to assert the new `address`, `locationResolvedAt`, and read-only `location` fields on `Person`, the absence of `location` in `PersonInput`, and the `lookupAddress` operation, against the merged contract from T024
- [X] T020 [P] [US1] Update `tests/Irma.Api.Tests/Unit/PersonValidatorTests.cs`: `Address` of 500 characters is valid and 501 is invalid; control characters are invalid; null, empty, and whitespace are valid; remove the person `Location` range cases (event `Location` tests in `EventValidatorTests.cs` stay)
- [X] T021 [P] [US1] Rewrite `src/Irma.Web/src/components/PersonFormDialog.test.tsx` for the new form: no Latitude or Longitude inputs exist; an Address input exists; Validate address calls the lookup and shows the matched address and coordinates as plain text (not inputs); Save sends `displayName`, `email`, `address` (and `status` on create) and no `location`; an unchanged address on edit is sent as stored; clearing the address sends an empty string
- [X] T022 [P] [US1] Update `src/Irma.Web/src/pages/PersonDetailPage.test.tsx`: shows the address, shows coordinates and resolved time as read-only text, shows an Edit button only for Administrators, and Edit opens the person form with the current address
- [X] T023 [P] [US1] Write a failing test for the lookup hook in `src/Irma.Web/src/api/personnel.test.tsx` (mock service worker): `useLookupAddress` posts `{ address }` to `/personnel/address-lookup` and returns the matches

### Contract and generated types

- [X] T024 [US1] Merge [contracts/openapi.yaml](contracts/openapi.yaml) into `specs/001-readiness-dashboard-scheduling/contracts/openapi.yaml` (new `lookupAddress` operation, `Person` and `PersonInput` changes, 422 and 503 responses, new schemas), set its `info.version` to `1.1.0`, then run `npm run gen:api` in `src/Irma.Web` to regenerate `src/Irma.Web/src/api/schema.d.ts`

### Implementation for User Story 1 (API)

- [X] T025 [P] [US1] Update `src/Irma.Api/Features/Personnel/PersonDtos.cs`: `PersonInput` becomes `(string DisplayName, string Email, ReadinessStatus? Status, string? Address)` with no location; `PersonDto` gains `Address` and `LocationResolvedAt` and keeps `Location`; add `AddressLookupRequest(string Address)`, `AddressLookupResult(IReadOnlyList<AddressMatch> Matches)`
- [X] T026 [P] [US1] Update `src/Irma.Api/Features/Personnel/PersonValidators.cs`: `Address` at most 500 characters, no control characters, null or blank allowed; remove the `Location` rule from `PersonInputValidator` (keep `GeoPointValidator`, events use it); add `AddressLookupRequestValidator` (required, at most 500)
- [X] T027 [P] [US1] Create `src/Irma.Api/Features/Geocoding/AddressProblems.cs` mapping a non-success `GeocodeOutcome` to an RFC 9457 problem result with a `code` extension: NotFound to 422 `address_not_found`, Unavailable to 503 `geocoding_unavailable` (Ambiguous is added in T037)
- [X] T028 [US1] Update `Create` and `Update` in `src/Irma.Api/Features/Personnel/PersonnelHandlers.cs` per [data-model.md](data-model.md) state transitions: inject `IGeocoder`; on create, a non-blank address is geocoded, and Success sets `Address` (the standardized `FormattedAddress`), `Location`, and `LocationResolvedAt = now` together; on update, a null address leaves all three untouched, a blank (empty or whitespace) address clears all three, an address equal to the stored one by `AddressText.Same` leaves all three untouched, and any other address is geocoded; a non-success outcome returns `AddressProblems` and saves nothing (no field of the person changes, including name and email); stop reading any client location (depends on T025, T027)
- [X] T029 [US1] Add `AddressLookupHandler` in `src/Irma.Api/Features/Personnel/` and map `POST /personnel/address-lookup` in `src/Irma.Api/Endpoints/PersonnelEndpoints.cs` with `.Validate<AddressLookupRequest>()`, `.RequireAuthorization(Policies.AdministratorOnly)`, and `.WithName("lookupAddress")`: Success returns 200 with one match, Ambiguous returns 200 with its candidates, other outcomes use `AddressProblems`; it never writes to the database (depends on T025-T027)
- [X] T030 [US1] Update existing tests that send coordinates, then remove `latitude`/`longitude` from `ApiHelpers.CreatePersonAsync` in `tests/Irma.Api.Tests/Integration/ApiHelpers.cs`: replace coordinates with `address: TestAddress.At(lat, lon)` in `EventProximityTests.cs` (including `Links_recalculate_when_a_persons_location_changes`, which must now update the address instead of sending `location`, and clear with an empty-string address), `EventsContractTests.cs`, and `PersonnelContractTests.cs`; in `PersonnelEndpointsTests.cs` update `Invalid_input_returns_400_with_field_errors` (drop `location`, assert on `Address`), `Get_returns_the_person_and_404_for_unknown_or_removed`, and `Update_changes_details_but_never_the_status` to use addresses (depends on T018, T028)

### Implementation for User Story 1 (front end)

- [X] T031 [P] [US1] In `src/Irma.Web/src/api/personnel.ts` add `useLookupAddress()` (mutation calling `POST /personnel/address-lookup`) and export `AddressMatch` and `AddressLookupResult` types from the regenerated schema (depends on T023, T024)
- [X] T032 [US1] Update `src/Irma.Web/src/components/PersonFormDialog.tsx`: remove the latitude and longitude state, inputs, and validation; add an Address input pre-filled from `person.address`; add a Validate address button that calls `useLookupAddress` and shows the first match's `formattedAddress` and coordinates as plain text; when a single match is shown, selecting nothing else is required; submit sends `address` (empty string when cleared, as stored when unchanged on edit) and never a `location` (depends on T021, T031)
- [X] T033 [US1] Update `src/Irma.Web/src/pages/PersonDetailPage.tsx`: show the address, the coordinates, and the resolved time as read-only text; for Administrators (use `useRole` from `src/Irma.Web/src/auth/`) add an Edit button that opens `PersonFormDialog` with the current person (depends on T022, T032)
- [X] T034 [US1] Update `src/Irma.Web/e2e/support/fakeApi.ts` so personnel create and update accept `address` and resolve it through a fixed address-to-coordinates table, return `address` and `locationResolvedAt`, and so `POST /personnel/address-lookup` is handled; add `src/Irma.Web/e2e/person-address.spec.ts` covering adding a person by address and editing the address from the detail page

**Checkpoint**: User Story 1 works on its own. An administrator can add and edit a person's address, coordinates follow the address, and no coordinate input exists. `dotnet test tests/Irma.Api.Tests` and `npm test` in `src/Irma.Web` pass.

---

## Phase 4: User Story 2 - Handle Addresses That Cannot Be Located (Priority: P2)

**Goal**: When an address is not found, is ambiguous, or the lookup is unavailable, the administrator gets a clear message (and a choice of candidates when ambiguous) and no incorrect location is stored.

**Independent Test**: Save a person with a nonsense address and confirm a clear message and that no coordinates change; make the address ambiguous and pick a candidate; simulate an outage and confirm nothing changes.

### Tests for User Story 2 (write first, confirm they fail)

- [X] T035 [P] [US2] Write failing integration tests in `tests/Irma.Api.Tests/Integration/PersonAddressFailureTests.cs` using `FakeGeocoder`: create and update with an ambiguous address return 422 `address_ambiguous` with 2-5 `candidates` (each with `formattedAddress`, `location`, `confidence`) and change nothing (FR-006); NotFound returns 422 `address_not_found` and the person row, including name and email edits sent in the same request, is unchanged (FR-005); Unavailable returns 503 `geocoding_unavailable` and the previous address, location, and `locationResolvedAt` are unchanged (FR-007); on create, a failed lookup creates no person and no status history row; the lookup endpoint returns 200 with several matches for an ambiguous address and 422 for not found; a person saved without a located address (blank address) appears under "location unknown" on an event
- [X] T036 [P] [US2] Write failing front end tests: `src/Irma.Web/src/components/AddressMatchPicker.test.tsx` (lists each candidate's address as a radio option, reports the chosen one, is keyboard accessible) and additions to `src/Irma.Web/src/components/PersonFormDialog.test.tsx` (422 not found shows "could not be located" and keeps the dialog open with the typed address; 422 ambiguous or a multi-match lookup shows the picker and choosing a candidate re-submits that candidate's `formattedAddress`; 503 shows an "unavailable, try again" message)

### Implementation for User Story 2

- [X] T037 [US2] Extend `src/Irma.Api/Features/Geocoding/AddressProblems.cs` so Ambiguous returns 422 `address_ambiguous` with a `candidates` array (at most 5) matching `AddressProblem` in the contract; update the handlers from T028 only if T035 shows a gap
- [X] T038 [P] [US2] Create `src/Irma.Web/src/components/AddressMatchPicker.tsx` (radio list of candidates, accessible labels, `onChoose(match)` callback)
- [X] T039 [US2] Update `src/Irma.Web/src/components/PersonFormDialog.tsx`: map `ApiError` 422 and 503 responses to the messages from T036; render `AddressMatchPicker` for ambiguous results (from the lookup or from a 422); when a candidate is chosen, set the Address input to its `formattedAddress` and show it as the validated match (depends on T036, T038)
- [X] T040 [US2] Check `src/Irma.Web/src/api/client.ts` so `ApiError` exposes the problem `code` and `candidates` from the response body; add them if missing (needed by T039)
- [X] T041 [US2] Ensure `src/Irma.Api/Features/Geocoding/AzureMapsGeocoder.cs` logs only the outcome category and `x-ms-request-id`, and add a unit test in `tests/Irma.Api.Tests/Unit/AzureMapsGeocoderTests.cs` using a capturing logger asserting no log message contains the address text or coordinates
- [X] T042 [US2] Extend `src/Irma.Web/e2e/support/fakeApi.ts` and `src/Irma.Web/e2e/person-address.spec.ts` with a not-found address, an ambiguous address that offers two candidates, and an outage case

**Checkpoint**: User Stories 1 and 2 both work. Every failure leaves the person's existing data unchanged and tells the administrator what to do.

---

## Phase 5: User Story 3 - Convert Existing Personnel to Addresses (Priority: P3)

**Goal**: People who only have coordinates keep working for event linking, and gain an address later, at which point the coordinates are replaced by the derived ones.

**Independent Test**: Seed a person with coordinates and no address; confirm they link to a nearby event; edit only their name and confirm coordinates remain; add an address and confirm the coordinates update.

### Tests for User Story 3 (write first, confirm they fail)

- [X] T043 [P] [US3] Write integration tests in `tests/Irma.Api.Tests/Integration/LegacyLocationTests.cs` (seed `Location` directly through `ApiFixture.WithDbAsync`, as `EventProximityTests.cs` already does): a person with `Location` and null `Address` is returned with `address` null and the stored location (FR-011); a name-only update (no `address`) keeps `Location` and makes no geocoder call; an event near the seeded coordinates links the person (FR-010); supplying an address replaces `Location` and sets `Address` and `LocationResolvedAt`; an empty-string address on a legacy person clears the coordinates
- [X] T044 [P] [US3] Add a test to `src/Irma.Web/src/pages/PersonDetailPage.test.tsx` for a person with coordinates and no address: the page shows the coordinates read-only with a note that no address is on file, and the form opens with an empty Address field

### Implementation for User Story 3

- [X] T045 [US3] Run T043; only if a test fails, adjust `Update` in `src/Irma.Api/Features/Personnel/PersonnelHandlers.cs` so legacy rows follow the rules in [data-model.md](data-model.md) (null `Address` with non-null `Location` is valid and untouched unless an address is supplied)
- [X] T046 [US3] Update `src/Irma.Web/src/pages/PersonDetailPage.tsx` to show "No address on file" next to legacy coordinates (depends on T044)

**Checkpoint**: All three user stories work independently and existing personnel are unaffected by the migration.

---

## Phase 6: Infrastructure and Deployment

**Purpose**: Create the Azure Maps account and grant the API access, as infrastructure as code. Local development does not depend on these tasks; deployment does.

- [X] T047 Look up the built-in role ID for **Azure Maps Search and Render Data Reader** with `az role definition list --name "Azure Maps Search and Render Data Reader" --query "[0].name"` and use that value in T048 (do not copy it from memory)
- [X] T048 In `infra/resources.bicep` add a `Microsoft.Maps/accounts` resource (Gen2 / `G2` SKU, `properties.disableLocalAuth: true`, location from the new parameter), a role assignment for `apiIdentity` scoped to that account using the role ID from T047, and these API container app settings: `AzureMaps__ClientId` (the account's `properties.uniqueId`), `AzureMaps__Endpoint`, `AzureMaps__TokenScope`; add an output for the Maps account name
- [X] T049 [P] In `infra/main.bicep` add parameters `azureMapsLocation` (default `global`), `azureMapsEndpoint` (default `https://atlas.microsoft.com`), and `azureMapsTokenScope` (default `https://atlas.microsoft.com/.default`) and pass them to `resources.bicep`
- [X] T050 [P] In `infra/main.parameters.json` add `azureMapsLocation` from `${AZURE_MAPS_LOCATION=global}`, `azureMapsEndpoint` from `${AZURE_MAPS_ENDPOINT=https://atlas.microsoft.com}`, and `azureMapsTokenScope` from `${AZURE_MAPS_TOKEN_SCOPE=https://atlas.microsoft.com/.default}`
- [X] T051 [P] In `.github/workflows/deploy.yml` add `AZURE_MAPS_LOCATION`, `AZURE_MAPS_ENDPOINT`, and `AZURE_MAPS_TOKEN_SCOPE` to the deploy job `env` from `vars.*` (optional variables; the defaults in T050 apply when unset)
- [X] T052 Confirm the Azure Government values (endpoint, account location, token scope, API version availability) against current Azure Government documentation and record them in [research.md](research.md) open item 1 and in the Deploy section of [quickstart.md](quickstart.md); validate the Bicep with `az bicep build --file infra/main.bicep` and a what-if against the target subscription

---

## Phase 7: Polish & Cross-Cutting Concerns

- [X] T053 [P] Add one live smoke test `tests/Irma.Api.Tests/Integration/AzureMapsLiveTests.cs` that calls the real `AzureMapsGeocoder` with a known address and asserts the response shape and rough coordinates; skip it unless `AzureMaps__ClientId` is set in the environment
- [X] T054 [P] Update `src/Irma.Web/src/pages/accessibility.test.tsx` so the person form (with the Address field and candidate picker) and the detail page Edit button are covered by the existing axe checks
- [X] T055 [P] Update `specs/001-readiness-dashboard-scheduling/data-model.md` (Person `Location` is derived from `Address`; new `Address` and `LocationResolvedAt` fields) and the `Person` and `PersonInput` descriptions in `specs/001-readiness-dashboard-scheduling/spec.md` assumptions, each with a pointer to this feature
- [X] T056 Security review: search `src/Irma.Api` for log statements and exception messages that could include an address or coordinates; confirm every new or changed personnel endpoint is covered by `tests/Irma.Api.Tests/Integration/EndpointAuthorizationCoverageTests.cs` (add `lookupAddress` if the test enumerates endpoints by name); confirm no Azure Maps key, SAS token, or subscription key appears anywhere in source or configuration
- [X] T057 Run everything: `dotnet build`, `dotnet test tests/Irma.Api.Tests`, and in `src/Irma.Web` `npm test`, `npm run lint`, `npm run format:check`, `npx tsc -b`, `npm run e2e`; confirm `src/Irma.Web/src/api/schema.d.ts` matches `npm run gen:api` output
- [X] T058 Run the [quickstart.md](quickstart.md) validation scenarios by hand against a real Azure Maps account, in particular scenarios 1, 5, 6, and 8 (Administrator and User roles, real sign-in)

---

## Dependencies & Execution Order

### Phase Dependencies

- **Setup (Phase 1)**: No dependencies; start immediately
- **Foundational (Phase 2)**: Depends on Setup; blocks all user stories
- **User Story 1 (Phase 3)**: Depends on Foundational; it is the MVP
- **User Story 2 (Phase 4)**: Depends on Foundational; builds on the US1 handlers and dialog (T028, T029, T032), so start it after US1
- **User Story 3 (Phase 5)**: Depends on Foundational; builds on US1 (T028, T033), so start it after US1
- **Infrastructure and Deployment (Phase 6)**: Depends only on T001-T003 for the setting names; can run in parallel with Phases 3-5
- **Polish (Phase 7)**: Depends on the stories being complete (T053 also needs Phase 6 applied or a local account)

### Within Each Story

- Tests are written first and must fail before implementation
- DTOs, validators, and problem mapping before handlers; handlers before endpoints; API before front end
- T030 (updating existing tests) must land in the same change as T025-T028, because removing `PersonInput.location` breaks them

### Key task dependencies

- T013 depends on T008-T012; T014 depends on T012, T013
- T016 depends on T015; T017 depends on T008, T009
- T024 must precede T019 and T031
- T028 depends on T025, T027; T029 depends on T025-T027
- T032 depends on T021, T031; T033 depends on T022, T032
- T039 depends on T036, T038, T040
- T048 depends on T047

### Parallel Opportunities

- Setup: T002 and T003
- Foundational tests T004-T007 together; then T008-T012 and T015 together (different files)
- US1 tests T018-T023 together; T025-T027 together; T031 alongside the API work once T024 is done
- US2 tests T035 and T036 together
- US3 tests T043 and T044 together
- Phase 6 (T049-T051) in parallel after T048's shape is decided; whole phase in parallel with the user stories

---

## Parallel Example: User Story 1

```text
# Write the failing tests together:
Task: "Integration tests in tests/Irma.Api.Tests/Integration/PersonAddressTests.cs"      (T018)
Task: "Contract tests in tests/Irma.Api.Tests/Contract/PersonnelContractTests.cs"        (T019)
Task: "Validator tests in tests/Irma.Api.Tests/Unit/PersonValidatorTests.cs"             (T020)
Task: "Form tests in src/Irma.Web/src/components/PersonFormDialog.test.tsx"              (T021)
Task: "Detail page tests in src/Irma.Web/src/pages/PersonDetailPage.test.tsx"            (T022)

# Then the independent API pieces:
Task: "DTOs in src/Irma.Api/Features/Personnel/PersonDtos.cs"                            (T025)
Task: "Validators in src/Irma.Api/Features/Personnel/PersonValidators.cs"                (T026)
Task: "Problem mapping in src/Irma.Api/Features/Geocoding/AddressProblems.cs"            (T027)
```

---

## Implementation Strategy

### MVP First (User Story 1 Only)

1. Phase 1: Setup
2. Phase 2: Foundational (geocoder, rules, schema, test seam)
3. Phase 3: User Story 1
4. **Stop and validate**: add and edit a person by address locally against a real Azure Maps account (quickstart scenarios 1-4) and run the automated suites
5. Deploy only after Phase 6 is done

### Incremental Delivery

1. Setup + Foundational, then US1 (MVP: address in, coordinates out, read-only)
2. US2 (clear failure handling and candidate choice) before any real use, because without it a bad address gives the administrator little guidance
3. US3 (legacy rows) before the migration reaches a populated database
4. Phase 6 in parallel; Phase 7 last

### Notes

- [P] tasks touch different files and have no unfinished dependencies
- Each story's tests must be seen failing before its implementation
- Never log addresses or coordinates; never accept coordinates from a client
- Commit after each task or logical group
