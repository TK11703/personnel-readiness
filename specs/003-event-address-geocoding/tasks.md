---

description: "Task list for Event Address Lookup for Coordinates"
---

# Tasks: Event Address Lookup for Coordinates

**Input**: Design documents from `/specs/003-event-address-geocoding/`

**Prerequisites**: [plan.md](plan.md), [spec.md](spec.md), [research.md](research.md), [data-model.md](data-model.md), [contracts/openapi.yaml](contracts/openapi.yaml), [quickstart.md](quickstart.md). Feature 002 (person address lookup) must be in place: this feature reuses its endpoint, hook, picker, and messages.

**Tests**: REQUIRED. The IRMA constitution (Principle I, Test-First) requires tests written first and seen failing before the code that satisfies them. Every implementation group below is preceded by its tests.

**Organization**: Tasks are grouped by user story so each story can be implemented and tested independently. All paths are relative to the repository root `irma/`.

## Format: `[ID] [P?] [Story] Description`

- **[P]**: Can run in parallel (different files, no dependency on an incomplete task)
- **[Story]**: US1, US2, US3 from [spec.md](spec.md)

## Path Conventions

- API: `src/Irma.Api/` (feature folders under `Features/`)
- Front end: `src/Irma.Web/src/`; Playwright specs in `src/Irma.Web/e2e/`
- API tests: `tests/Irma.Api.Tests/` (`Unit/`, `Integration/`, `Contract/`)

---

## Phase 1: Setup (Shared Infrastructure)

**Purpose**: None needed. No new packages, projects, configuration, or Azure resources (see [plan.md](plan.md)). Start at Phase 2.

---

## Phase 2: Foundational (Blocking Prerequisites)

**Purpose**: The server can store and return an event address, the contract and generated types are updated, and the shared error-message helper exists. Every user story depends on this.

**⚠️ CRITICAL**: No user story work can begin until this phase is complete

### Tests first (must fail before the implementation below)

- [X] T001 [P] Add failing unit tests to `tests/Irma.Api.Tests/Unit/EventValidatorTests.cs`: `Address` is optional (null, empty, and whitespace are valid); 500 characters is valid and 501 is invalid; control characters such as `\u0000`, `\u0007`, and `\u007f` are invalid; tab and line breaks are valid (same rules as the person address). Keep the existing `Location_is_required_and_range_checked` test unchanged
- [X] T002 [P] Write failing integration tests in `tests/Irma.Api.Tests/Integration/EventAddressTests.cs`: create with `location` and an address stores and returns the address trimmed; a blank address is stored as null; create without an address returns `address` null; update replaces the address; update with `address` null or omitted clears a stored address (the value received is the complete new value); `location` is still required and range-checked on create and update (400 without it, 400 for latitude 91); an address of 501 characters or with a control character returns 400 and 500 characters is accepted; the address does not change which personnel are linked (an event whose address text is unrelated still links by coordinates); an event seeded directly in the database with a location and no address returns `address` null and still links nearby personnel (FR-012); a `User`-role caller gets 403 on create and update; `GET /api/v1/events/{id}` returns the address
- [X] T003 [P] Extend `tests/Irma.Api.Tests/Contract/EventsContractTests.cs` to assert, against the merged contract from T004, that `EventInput` and `EventDetail` have an optional nullable `address` (maximum 500 characters) and that create and get responses for an event with an address conform to the schema
- [X] T004 [P] Write a failing unit test in `src/Irma.Web/src/components/addressErrors.test.ts` for the shared helper `addressErrorMessage(error)`: returns the not-located text for code `address_not_found`; the "Confirm this address below to save it." text when `address_ambiguous` has exactly one candidate; the "More than one address matches. Choose the correct one below." text for several candidates; the unavailable text for `geocoding_unavailable`; and `null` for other errors and non-`ApiError` values (copy the exact texts from the existing function in `src/Irma.Web/src/components/PersonFormDialog.tsx`)

### Implementation

- [X] T005 Merge [contracts/openapi.yaml](contracts/openapi.yaml) into `specs/001-readiness-dashboard-scheduling/contracts/openapi.yaml` (`address` on `EventInput` and `EventDetail`), set its `info.version` to `1.2.0`, then run `npm run gen:api` in `src/Irma.Web` to regenerate `src/Irma.Web/src/api/schema.d.ts` (depends on T003 being written; T003 passes once this is done)
- [X] T006 [P] Add `string? Address` (at most 500 characters, nullable) to `src/Irma.Api/Domain/Event.cs` and configure it with `HasMaxLength(500)` in `EventConfiguration` in `src/Irma.Api/Data/Configurations/EntityConfigurations.cs`; leave `Location` required and unchanged
- [X] T007 Create the EF Core migration `AddEventAddress` in `src/Irma.Api/Data/Migrations/` (`dotnet ef migrations add AddEventAddress --project src/Irma.Api --output-dir Data/Migrations`; run `dotnet tool restore` first): adds nullable `Address` nvarchar(500) to `Events`; confirm it changes nothing else and review `IrmaDbContextModelSnapshot.cs` (depends on T006)
- [X] T008 [P] Update `src/Irma.Api/Features/Events/EventDtos.cs`: add `string? Address = null` as the last parameter of `EventInput` (after `RadiusMiles`, so existing positional constructions still compile) and `string? Address` after `LocationLabel` in `EventDetail`
- [X] T009 [P] Update `src/Irma.Api/Features/Events/EventValidators.cs`: `RuleFor(e => e.Address).MaximumLength(500).Must(AddressRules.HasNoControlCharacters).WithMessage("'{PropertyName}' must not contain control characters.")` (`AddressRules` is in `Features/Personnel/PersonValidators.cs`); make no change to the existing location, title, label, time, and radius rules (makes T001 pass)
- [X] T010 Update `Create` and `Update` in `src/Irma.Api/Features/Events/EventHandlers.cs` to set `Address` from the input trimmed, with blank stored as null, in the same way `LocationLabel` is handled; `Update` stores whatever it receives (null clears it); do not call any geocoder (depends on T006, T008)
- [X] T011 Update `BuildDetail` in `src/Irma.Api/Features/Events/EventProximityQuery.cs` to pass `e.Address` to `EventDetail` (depends on T008; makes T002 and T003 pass)
- [X] T012 [P] Create `src/Irma.Web/src/components/addressErrors.ts` exporting `addressErrorMessage` moved out of `src/Irma.Web/src/components/PersonFormDialog.tsx` (same texts and behavior), and import it in `PersonFormDialog.tsx`; the existing `PersonFormDialog.test.tsx` tests must still pass (makes T004 pass)

**Checkpoint**: `dotnet test tests/Irma.Api.Tests` passes, the solution builds, the migration applies to a fresh SQL Server container, and `npm test` in `src/Irma.Web` passes.

---

## Phase 3: User Story 1 - Get an Event's Coordinates from an Address (Priority: P1) 🎯 MVP

**Goal**: On the event form an administrator can type an address, validate it, and have latitude and longitude filled in, or skip the address and type coordinates directly. Coordinates remain required. The address is saved only when validated.

**Independent Test**: Open the event form, enter a known address, validate it, confirm latitude and longitude are filled and the matched address is shown, save, and confirm the event links the expected personnel and stores the address.

### Tests for User Story 1 (write first, confirm they fail)

- [X] T013 [P] [US1] Add failing tests to `src/Irma.Web/src/components/EventFormDialog.test.tsx` (use the file's existing `fill` and `fillValid` helpers and Mock Service Worker for `POST */api/v1/personnel/address-lookup`): the form has an Address input and a Validate address button that is disabled while the address is empty; validating a single `High` match calls the lookup with the typed address, fills the Latitude and Longitude inputs with the match's coordinates, and shows the matched address as text (`role="status"`); validating does not submit the event; saving after a validation sends `location` (the filled coordinates) and `address` equal to the match's `formattedAddress`; saving with only typed coordinates and an empty address sends `address: null`; saving with an address typed but never validated and no coordinates shows "Latitude and longitude are required" and sends nothing
- [X] T014 [P] [US1] Write failing end-to-end flows in `src/Irma.Web/e2e/event-address.spec.ts`: an Administrator creates an event by validating an address, sees the coordinates filled, saves, and the event appears; an Administrator creates an event by typing only coordinates and it saves as before; a `User` has no New event control (uses `FakeApi` from `e2e/support/fakeApi.ts`)

### Implementation for User Story 1

- [X] T015 [US1] Update `src/Irma.Web/src/components/EventFormDialog.tsx`: add `address` state (initialized from `event?.address ?? ''`), a `validated` state holding the last validated `formattedAddress`, an Address input labelled "Address" and a "Validate address" button (disabled when the trimmed address is empty or a lookup is pending) using `useLookupAddress` from `src/Irma.Web/src/api/personnel.ts`; on a single match set the latitude and longitude inputs from the match, set `address` and `validated` to its `formattedAddress`, and show it in a `role="status"` paragraph; on submit send `address` only when the trimmed address equals `validated`, otherwise `null`; keep every existing coordinate, title, time, and radius rule exactly as is (makes T013 pass)
- [X] T016 [US1] Update `src/Irma.Web/e2e/support/fakeApi.ts` so events store and return `address` (seed, create, update, detail) and so the existing `POST /personnel/address-lookup` handler is available to Administrators in event flows (it already resolves addresses registered with `addAddress`); make T014 pass

**Checkpoint**: User Story 1 works on its own. An administrator can create or edit an event from an address or from typed coordinates; both paths require coordinates.

---

## Phase 4: User Story 2 - Handle Addresses That Cannot Be Located (Priority: P2)

**Goal**: A not-found address, an unclear or ambiguous match, or an unavailable lookup gives a clear message, leaves the coordinate fields untouched, and never blocks typing coordinates.

**Independent Test**: Validate a nonsense address and confirm a clear message appears and the coordinates stay as they were; validate an ambiguous address and choose a candidate; simulate an outage and still save with typed coordinates.

### Tests for User Story 2 (write first, confirm they fail)

- [X] T017 [P] [US2] Add failing tests to `src/Irma.Web/src/components/EventFormDialog.test.tsx`: a 422 `address_not_found` from the lookup shows an alert containing "could not be located" and leaves Latitude and Longitude unchanged (pre-fill them with typed values and assert they are kept); a 503 `geocoding_unavailable` shows an alert containing "unavailable", leaves coordinates unchanged, and typing coordinates then saving still works; a lookup that returns several matches shows the picker (`group` named "Choose the matching address") and does not fill the coordinates until a candidate is chosen, after which they are filled and the address field shows the chosen `formattedAddress`; a lookup that returns one `Medium` match shown through a 422 `address_ambiguous` with one candidate shows "Confirm this address below to save it." and the picker with one option
- [X] T018 [P] [US2] Add failing flows to `src/Irma.Web/e2e/event-address.spec.ts`: validating a not-found address shows the message and leaves the coordinates; validating an ambiguous address lists candidates and choosing one fills the coordinates; with `geocodingDown` set, validating shows the unavailable message and the event can still be saved with typed coordinates

### Implementation for User Story 2

- [X] T019 [US2] Update `src/Irma.Web/src/components/EventFormDialog.tsx`: on lookup success with several matches render `AddressMatchPicker` (from `src/Irma.Web/src/components/AddressMatchPicker.tsx`) and fill coordinates only when a candidate is chosen (`onChoose` sets latitude, longitude, `address`, and `validated`); on lookup error show `addressErrorMessage(lookup.error)` from `src/Irma.Web/src/components/addressErrors.ts` (or "Could not validate the address. Try again." when it returns null) in a `role="alert"` paragraph, and when the error is `address_ambiguous` render the picker from `problem.candidates`; never modify the coordinate inputs on any failure (makes T017 pass)

**Checkpoint**: User Stories 1 and 2 both work. Every failed lookup leaves the form's coordinates as they were and tells the administrator what to do.

---

## Phase 5: User Story 3 - See the Address on Events and Keep Existing Events Working (Priority: P3)

**Goal**: A saved address is shown on the event, existing coordinates-only events keep working and can be edited, and editing coordinates by hand after validating drops the address.

**Independent Test**: Open an existing coordinates-only event (still links, no address, editable); save a new event from a validated address and see its address on the event page; edit its coordinates by hand and confirm the address is removed.

### Tests for User Story 3 (write first, confirm they fail)

- [X] T020 [P] [US3] Add failing tests to `src/Irma.Web/src/pages/EventDetailPage.test.tsx`: an event with `address` shows the address text alongside the coordinates and the place name; an event with `address` null shows no address text and still shows the coordinates
- [X] T021 [P] [US3] Add failing tests to `src/Irma.Web/src/components/EventFormDialog.test.tsx`: editing an event that has an address pre-fills the Address input, and saving after changing only the title sends the same `address` and `location`; editing an event with no address pre-fills nothing and keeps its coordinates when only the title changes; after validating an address, changing Latitude (or Longitude) by hand clears the Address input and the saved request has `address: null` with the typed coordinates; after validating, changing the address text without validating again keeps the coordinates and sends `address: null`
- [X] T022 [P] [US3] Add failing flows to `src/Irma.Web/e2e/event-address.spec.ts`: an event saved from a validated address shows its address on the event page; editing its coordinates by hand removes the address; an event seeded without an address can be edited (title only) without losing its coordinates

### Implementation for User Story 3

- [X] T023 [US3] Update `src/Irma.Web/src/pages/EventDetailPage.tsx` to show `data.address` (when present) in the existing location paragraph or an adjacent paragraph, before the coordinates (makes T020 pass)
- [X] T024 [US3] Update `src/Irma.Web/src/components/EventFormDialog.tsx`: when editing, initialize `validated` to `event.address` so unchanged addresses are kept; changing the Latitude or Longitude input clears `address` and `validated`; changing the address text leaves `validated` as it is so only an unchanged validated address is sent (makes T021 pass)

**Checkpoint**: All three user stories work independently, and existing events are unaffected by the migration.

---

## Phase 6: Polish & Cross-Cutting Concerns

- [X] T025 [P] Add axe checks to `src/Irma.Web/src/pages/accessibility.test.tsx` for the event form with the address field and the candidate picker, and for the event detail page with an address
- [X] T026 [P] Update `specs/001-readiness-dashboard-scheduling/data-model.md` (Event: new nullable `Address`; `Location` is still client-supplied) and the Event row in its spec assumptions, each with a pointer to this feature
- [X] T027 Security review: confirm no log statement or exception message includes an event address (search `src/Irma.Api` for logging), that `tests/Irma.Api.Tests/Integration/EndpointAuthorizationCoverageTests.cs` still passes (no new endpoint was added), and that the event create and update endpoints still require the Administrator policy
- [X] T028 Run everything: `dotnet build`, `dotnet test tests/Irma.Api.Tests`, and in `src/Irma.Web` `npm test`, `npm run lint`, `npm run format:check`, `npx tsc -b`, `npm run e2e`; confirm `src/Irma.Web/src/api/schema.d.ts` matches `npm run gen:api` output
- [X] T029 Run the [quickstart.md](quickstart.md) validation scenarios by hand against the real Azure Maps account (scenarios 1, 2, 7, 8, and 10 as an Administrator, scenario 12 as a `User`), following the local setup in the 002 quickstart

---

## Dependencies & Execution Order

### Phase Dependencies

- **Setup (Phase 1)**: Nothing to do
- **Foundational (Phase 2)**: Blocks all user stories
- **User Story 1 (Phase 3)**: Depends on Foundational; it is the MVP
- **User Story 2 (Phase 4)**: Depends on Foundational; builds on the form changes in T015, so start after US1
- **User Story 3 (Phase 5)**: Depends on Foundational; builds on T015 and T019 in the same form file, so start after US2
- **Polish (Phase 6)**: Depends on the stories being complete

### Within Each Story

- Tests are written first and must fail before implementation
- Server before front end (Foundational covers all server work)
- Tasks T015, T019, and T024 all edit `src/Irma.Web/src/components/EventFormDialog.tsx` and must run in order

### Key task dependencies

- T005 (contract merge and regenerated types) precedes T008 only loosely; T003 passes after T005, T008, and T011
- T007 depends on T006; T010 depends on T006 and T008; T011 depends on T008
- T015 depends on T005 (regenerated types) and T012 (shared helper is used from US2 on)
- T019 depends on T012 and T015; T024 depends on T015 and T019

### Parallel Opportunities

- Foundational tests T001-T004 together; then T006, T008, T009, T012 together (different files)
- US1 tests T013 and T014 together; US2 tests T017 and T018 together; US3 tests T020, T021, and T022 together
- Polish T025 and T026 together

---

## Parallel Example: Foundational

```text
# Write the failing tests together:
Task: "Validator tests in tests/Irma.Api.Tests/Unit/EventValidatorTests.cs"             (T001)
Task: "Integration tests in tests/Irma.Api.Tests/Integration/EventAddressTests.cs"      (T002)
Task: "Contract tests in tests/Irma.Api.Tests/Contract/EventsContractTests.cs"          (T003)
Task: "Helper tests in src/Irma.Web/src/components/addressErrors.test.ts"               (T004)

# Then the independent implementation pieces:
Task: "Event.Address and configuration in src/Irma.Api/Domain/Event.cs"                 (T006)
Task: "DTOs in src/Irma.Api/Features/Events/EventDtos.cs"                               (T008)
Task: "Validator in src/Irma.Api/Features/Events/EventValidators.cs"                    (T009)
Task: "Shared helper in src/Irma.Web/src/components/addressErrors.ts"                   (T012)
```

---

## Implementation Strategy

### MVP First (User Story 1 Only)

1. Phase 2: Foundational (server storage, contract, shared helper)
2. Phase 3: User Story 1 (validate an address and fill the coordinates)
3. **Stop and validate**: create an event from an address locally against the real Azure Maps account (quickstart scenarios 1-3) and run the automated suites

### Incremental Delivery

1. Foundational + US1 (MVP: address to coordinates on the event form)
2. US2 before real use, so failed lookups explain themselves
3. US3 to show the saved address and protect existing events
4. Polish last

### Notes

- [P] tasks touch different files and have no unfinished dependencies
- Each story's tests must be seen failing before its implementation
- No new endpoint, package, Azure resource, or configuration is introduced; the existing person lookup is reused as is
- Never log addresses; coordinates remain required and range-checked by the API
- Commit after each task or logical group
