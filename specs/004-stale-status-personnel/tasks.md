---

description: "Task list for Stale Status Personnel List"
---

# Tasks: Stale Status Personnel List

**Input**: Design documents from `/specs/004-stale-status-personnel/`

**Prerequisites**: [plan.md](plan.md), [spec.md](spec.md), [research.md](research.md), [data-model.md](data-model.md), [contracts/openapi.yaml](contracts/openapi.yaml), [quickstart.md](quickstart.md)

**Tests**: REQUIRED. The IRMA constitution (Principle I, Test-First) requires tests written first and seen failing before the code that satisfies them. Every implementation group below is preceded by its tests.

**Organization**: Tasks are grouped by user story so each story can be implemented and tested independently, with one dependency noted below: User Story 2 (dashboard) reuses the stale query built in User Story 1. All paths are relative to the repository root `irma/`.

## Format: `[ID] [P?] [Story] Description`

- **[P]**: Can run in parallel (different files, no dependency on an incomplete task)
- **[Story]**: US1, US2, US3 from [spec.md](spec.md)

## Path Conventions

- API: `src/Irma.Api/` (feature folders under `Features/`; new folder `Features/Freshness/`)
- Front end: `src/Irma.Web/src/`; Playwright specs in `src/Irma.Web/e2e/`
- API tests: `tests/Irma.Api.Tests/` (`Unit/`, `Integration/`, `Contract/`)
- Infrastructure: `infra/`

---

## Phase 1: Setup (Shared Infrastructure)

**Purpose**: None needed. No new packages, projects, Azure resources, or database changes (see [plan.md](plan.md)). Start at Phase 2.

---

## Phase 2: Foundational (Blocking Prerequisites)

**Purpose**: The threshold setting exists and is validated, the cutoff rule is defined, the test harness can control time and settings, and the shared contract and generated types are updated. Every user story depends on this.

**⚠️ CRITICAL**: No user story work can begin until this phase is complete

### Tests and test support first (must fail before the implementation below)

- [X] T001 [P] Write failing unit tests in `tests/Irma.Api.Tests/Unit/StatusFreshnessOptionsTests.cs` for `StatusFreshnessOptions` validated with `System.ComponentModel.DataAnnotations.Validator.TryValidateObject`: the default `StaleAfterMonths` is 3; 1, 3, and 120 are valid; 0, -1, and 121 are invalid (rule: whole number from 1 to 120)
- [X] T002 [P] Write failing unit tests in `tests/Irma.Api.Tests/Unit/StatusFreshnessCutoffTests.cs` for `StatusFreshnessOptions.CutoffFor(DateTimeOffset now)` (stale means last update strictly earlier than the cutoff): with 3 months, `2026-12-10T12:00:00Z` gives `2026-09-10T12:00:00Z`; with 3 months, `2026-05-31T00:00:00Z` clamps to `2026-02-28T00:00:00Z`; with 1 month, `2026-03-31T00:00:00Z` gives `2026-02-28T00:00:00Z`; the offset of the input is preserved
- [X] T003 [P] Add test support in `tests/Irma.Api.Tests/Integration/`: (a) `AdjustableTimeProvider.cs`, a `TimeProvider` that returns the system time unless a test calls `SetUtcNow(...)`, with a `Reset()`; register it in `TestApiFactory` in `IrmaApiFactory.cs` in place of `TimeProvider.System`, expose it as `ApiFixture.Clock`, and call `Clock.Reset()` from `ApiFixture.ResetAsync`; (b) `ApiFixture.CreateClient(TestUser? user, IReadOnlyDictionary<string, string?> settings)`, which builds a second host from the same factory with `WithWebHostBuilder(b => b.UseSetting(...))` against the same database; (c) `StaleDataHelpers.cs` with `SetLastStatusUpdateAsync(this ApiFixture api, Guid personId, DateTimeOffset when)`, which sets `ChangedAt` of all the person's `StatusChanges` to `when` and `People.CreatedAt` to `when`, and `RemoveStatusHistoryAsync(this ApiFixture api, Guid personId, DateTimeOffset createdAt)`, which deletes the person's `StatusChanges` and sets `CreatedAt` (the "never changed, measured from added date" case); existing integration tests must still pass
- [X] T004 [P] Write failing integration test in `tests/Irma.Api.Tests/Integration/StatusFreshnessSettingTests.cs`: a host started with `StatusFreshness:StaleAfterMonths` set to `0`, to `121`, and to `abc` fails at startup with an options validation error (use `ApiFixture.CreateClient(user, settings)` from T003 and assert the exception on first request or host build); a host with the setting omitted starts normally

### Implementation

- [X] T005 Merge [contracts/openapi.yaml](contracts/openapi.yaml) into `specs/001-readiness-dashboard-scheduling/contracts/openapi.yaml`: add the `/personnel/stale` operation (`listStalePersonnel`), the `StalePerson`, `StalePersonnelPage`, and `NeedsAttention` schemas, make `needsAttention` required on `Dashboard`, and set `info.version` to `1.4.0`; then run `npm run gen:api` in `src/Irma.Web` to regenerate `src/Irma.Web/src/api/schema.d.ts`
- [X] T006 [P] Create `src/Irma.Api/Features/Freshness/StatusFreshnessOptions.cs`: `SectionName = "StatusFreshness"`, `[Range(1, 120)] int StaleAfterMonths { get; set; } = 3`, and `DateTimeOffset CutoffFor(DateTimeOffset now) => now.AddMonths(-StaleAfterMonths)` (makes T001 and T002 pass)
- [X] T007 Register the options in `src/Irma.Api/Program.cs` with `AddOptions<StatusFreshnessOptions>().BindConfiguration(StatusFreshnessOptions.SectionName).ValidateDataAnnotations().ValidateOnStart()`, and add `"StatusFreshness": { "StaleAfterMonths": 3 }` to `src/Irma.Api/appsettings.json` (depends on T006; makes T004 pass)
- [X] T008 [P] Add the deployment setting: parameter `statusStaleAfterMonths string = '3'` in `infra/main.bicep` passed to the resources module, `"statusStaleAfterMonths": { "value": "${STATUS_STALE_AFTER_MONTHS=3}" }` in `infra/main.parameters.json`, the same parameter in `infra/resources.bicep`, and `{ name: 'StatusFreshness__StaleAfterMonths', value: statusStaleAfterMonths }` in the API container app `env` list next to the `AzureMaps__*` entries; run `az bicep build --file infra/main.bicep` (or `dotnet`-installed Bicep) to confirm it compiles

**Checkpoint**: `dotnet test tests/Irma.Api.Tests` passes (all pre-existing tests included), the solution builds, an API started with an invalid threshold refuses to start, and `schema.d.ts` contains `NeedsAttention` and `listStalePersonnel`.

---

## Phase 3: User Story 1 - See who has gone stale (Priority: P1) 🎯 MVP

**Goal**: A signed-in user can open a page listing active personnel whose last status update is older than the threshold, longest-overdue first, with name, status, and last update date.

**Independent Test**: Seed people with recent and old updates (use `StaleDataHelpers` and `Clock`), call `GET /api/v1/personnel/stale` and open `/personnel/stale`; only stale people appear, longest-overdue first. See quickstart scenarios 1-7, 10, 14.

### Tests for User Story 1 (write first, must fail)

- [X] T009 [P] [US1] Write failing integration tests in `tests/Irma.Api.Tests/Integration/StalePersonnelEndpointTests.cs` for `GET /api/v1/personnel/stale`: a person whose last update is 4 months old is returned and one updated 2 weeks ago is not; results are ordered by last update ascending, then name; a person with no status history is measured from `CreatedAt` and returned when older than the threshold; a person whose last update is exactly at the cutoff is not returned and one second earlier is (use `Clock.SetUtcNow`); changing the status (including to the same status) removes the person from the list (FR-006, FR-008); editing name, email, or address via `PUT /api/v1/personnel/{id}` does not remove them (FR-007); a deactivated person is excluded (FR-005); a Red person with a recent update is excluded and a Green person with an old update is included; `thresholdMonths` in the response equals the setting (use the settings overload from T003 with `StatusFreshness:StaleAfterMonths=1` and assert the result changes); paging returns `total`, `page`, `pageSize` with `page` at least 1 and `pageSize` defaulting to 50 and clamped to 1-200; an empty result returns `items: []` and `total: 0`; no token gets 401; a caller with no role gets 403; a `User` and an `Administrator` both get 200
- [X] T010 [P] [US1] Write failing contract tests in `tests/Irma.Api.Tests/Contract/StalePersonnelContractTests.cs` using `ContractAssert.ResponseConforms("/personnel/stale", "get", 200, ...)` for an empty result and a populated result (depends on T005)
- [X] T011 [P] [US1] Write failing component tests in `src/Irma.Web/src/pages/StalePersonnelPage.test.tsx` (Mock Service Worker, see `src/test/server.ts` and `src/test/utils.tsx`): lists people with name link to `/personnel/{id}`, a status badge (text, not color alone), and the last update date from `formatStamp`; shows the heading text "Not updated in N months" using `thresholdMonths` from the response (N = 3 and N = 1 variants, singular "month" for 1); shows an empty state message when no one is stale; shows an error alert when the request fails; paging controls move between pages and call the API with the `page` query value
- [X] T012 [P] [US1] Write a failing Playwright flow in `src/Irma.Web/e2e/stale-personnel.spec.ts` using the fake API: open Personnel, follow the link to the stale page, see only the stale seeded people longest-overdue first, change one person's status to remove them from the list

### Implementation for User Story 1

- [X] T013 [P] [US1] Create `src/Irma.Api/Features/Freshness/StalePersonnelDtos.cs`: `StalePersonDto(Guid Id, string DisplayName, string Email, ReadinessStatus Status, DateTimeOffset LastStatusUpdateAt)` and `StalePersonnelPage(int ThresholdMonths, IReadOnlyList<StalePersonDto> Items, int Total, int Page, int PageSize)` matching [contracts/openapi.yaml](contracts/openapi.yaml)
- [X] T014 [US1] Create `src/Irma.Api/Features/Freshness/StalePersonnelQuery.cs`: a static method taking `IrmaDbContext`, `DateTimeOffset cutoff` that returns an `IQueryable` of active people with `LastStatusUpdateAt = db.StatusChanges.Where(c => c.PersonId == p.Id).Max(c => (DateTimeOffset?)c.ChangedAt) ?? p.CreatedAt`, filtered to `LastStatusUpdateAt < cutoff`, ordered by `LastStatusUpdateAt`, then `DisplayName`, then `Id`; use `AsNoTracking`; do not use `Person.UpdatedAt` (depends on T013)
- [X] T015 [US1] Create `src/Irma.Api/Features/Freshness/StalePersonnelHandler.cs` with `List(IrmaDbContext db, IOptions<StatusFreshnessOptions> options, TimeProvider time, int? page, int? pageSize, CancellationToken ct)`: cutoff from `options.Value.CutoffFor(time.GetUtcNow())`, `page` at least 1, `pageSize` default 50 clamped to 1-200 (same constants as `PersonnelHandlers`), returns `Ok<StalePersonnelPage>` with `ThresholdMonths` from the options (depends on T014)
- [X] T016 [US1] Map `GET /stale` as `listStalePersonnel` in `src/Irma.Api/Endpoints/PersonnelEndpoints.cs` before the `/{id:guid}` routes, with `.RequireAuthorization(Policies.UserOrAdministrator)` (explicit, like the dashboard endpoint) (depends on T015; makes T009 and T010 pass; `EndpointAuthorizationCoverageTests` must still pass)
- [X] T017 [P] [US1] Create `src/Irma.Web/src/api/stale.ts` exporting types `StalePerson` and `StalePersonnelPage` from `schema.d.ts` and `useStalePersonnel({ page, pageSize })` (`useQuery` with key `['stale-personnel', params]`, `keepPreviousData`, calling `apiFetch<StalePersonnelPage>('/personnel/stale', { query })`), and add `'stale-personnel'` to `DATA_KEYS` in `src/Irma.Web/src/api/invalidate.ts` so a status change refreshes the list
- [X] T018 [US1] Create `src/Irma.Web/src/pages/StalePersonnelPage.tsx` (title via `useDocumentTitle('Not updated')`, heading "Not updated in N months", table or list reusing the markup and classes of `PersonnelPage.tsx`, `StatusBadge`, `formatStamp`, `Loading`, `Empty`, error alert, and paging like `PersonnelPage`); makes T011 pass (depends on T017)
- [X] T019 [US1] Register the route `personnel/stale` in `src/Irma.Web/src/App.tsx` before `personnel/:id`, and add a link "Not updated" to the page header of `src/Irma.Web/src/pages/PersonnelPage.tsx` so users can reach the list from Personnel (depends on T018)
- [X] T020 [US1] Add the `/personnel/stale` route handler to `src/Irma.Web/e2e/support/fakeApi.ts` (active people whose last history entry is older than 3 months, oldest first, response shape `StalePersonnelPage`), and seed at least one stale person; makes T012 pass (depends on T019)

**Checkpoint**: User Story 1 works on its own: the endpoint, the page, and the link from Personnel. `dotnet test tests/Irma.Api.Tests` and `npm test` in `src/Irma.Web` pass.

---

## Phase 4: User Story 2 - "Needs attention" shows stale personnel (Priority: P2)

**Goal**: The dashboard's "Needs attention" section lists the longest-overdue stale people (any status) instead of Red people, with the total and a link to the full list; the section is hidden when no one is stale.

**Independent Test**: Seed a Red person updated last week and a Green person last updated 5 months ago; the dashboard lists only the Green person and its link opens `/personnel/stale` with the same total. See quickstart scenarios 8, 9, 10, 15.

**Dependency**: Reuses `StalePersonnelQuery` (T014) from User Story 1.

### Tests for User Story 2 (write first, must fail)

- [X] T021 [P] [US2] Add failing integration tests to `tests/Irma.Api.Tests/Integration/DashboardEndpointTests.cs`: `needsAttention` is `{ thresholdMonths: 3, total: 0, items: [] }` on an empty database; a Red person updated recently is not in `needsAttention.items`; a Green person with an old update is; `items` holds at most 6 people, longest-overdue first, while `total` counts all stale people; `needsAttention.total` equals `total` from `GET /api/v1/personnel/stale` for the same data (SC-002); deactivated people are excluded; the existing counts, recent changes, and upcoming events assertions are unchanged
- [X] T022 [P] [US2] Extend `tests/Irma.Api.Tests/Contract/DashboardContractTests.cs` so the empty and populated dashboard responses (the populated case includes a stale person via `StaleDataHelpers`) conform to the contract with `needsAttention` required
- [X] T023 [P] [US2] Update the dashboard fixtures and write failing component tests in `src/Irma.Web/src/pages/DashboardPage.test.tsx`: remove the `GET /personnel` mock from `serve()`; add `needsAttention` to the `populated` and empty fixtures; "Needs attention" lists each stale person with name link to `/personnel/{id}`, status badge, and last update date; the section is hidden when `needsAttention.total` is 0 even if `counts.red` is greater than 0; a Red person who is not in `needsAttention` is not listed; the footer link "All N not updated in M months" appears only when `total` exceeds the items shown, goes to `/personnel/stale`, and uses `thresholdMonths` from the response; the Red tally still links to `/personnel?status=Red`
- [X] T024 [P] [US2] Add `needsAttention` to the dashboard payloads in `src/Irma.Web/src/pages/accessibility.test.tsx` and `src/Irma.Web/src/App.test.tsx` so they match the new contract (the dashboard page reads it), and confirm the axe accessibility test still passes with the section visible
- [X] T025 [P] [US2] Update `src/Irma.Web/e2e/dashboard.spec.ts` and the `/dashboard` handler in `src/Irma.Web/e2e/support/fakeApi.ts` (add `needsAttention` computed with the same rule as T020): the flow asserts the stale person appears under "Needs attention" and disappears after their status is changed

### Implementation for User Story 2

- [X] T026 [P] [US2] Add `NeedsAttentionPerson(Guid PersonId, string DisplayName, ReadinessStatus Status, DateTimeOffset LastStatusUpdateAt)` and `NeedsAttention(int ThresholdMonths, int Total, IReadOnlyList<NeedsAttentionPerson> Items)` to `src/Irma.Api/Features/Dashboard/DashboardDtos.cs`, and add `NeedsAttention NeedsAttention` to `DashboardDto` (after `Counts`)
- [X] T027 [US2] Update `src/Irma.Api/Features/Dashboard/DashboardQuery.cs`: take `IOptions<StatusFreshnessOptions>`, build the cutoff from `now`, run `StalePersonnelQuery` for `CountAsync` and `Take(ListSize)` with the existing `ListSize` constant lowered or a separate `NeedsAttentionSize = 6`, and populate `NeedsAttention`; update the call site in `src/Irma.Api/Endpoints/DashboardEndpoints.cs` (depends on T014, T026; makes T021 and T022 pass)
- [X] T028 [US2] Rewrite `NeedsAttention` in `src/Irma.Web/src/pages/DashboardPage.tsx` to render `data.needsAttention` (pass it in as a prop), keep the "Needs attention" heading and `section-title--alert` styling, show each person's `StatusBadge` and last update date, show a footer link `/personnel/stale` with text "All {total} not updated in {thresholdMonths} months" when `total` exceeds the items shown, replace the `counts.red > 0` guard with `needsAttention.total > 0`, and remove the `usePersonnel` call and its import; replace the heading's Red glyph with a neutral marker already available in `StatusGlyph.tsx` or `index.css` (a stale list is not all Red); makes T023 and T024 pass (depends on T005, T027)

**Checkpoint**: User Stories 1 and 2 both work: the dashboard and the stale page agree on the total.

---

## Phase 5: User Story 3 - Narrow the list by status (Priority: P3)

**Goal**: The stale page can be filtered by current status (Red, Yellow, Green), and the filter can be cleared.

**Independent Test**: With stale people in all three statuses, choose each filter and see only matching people, then clear it. See quickstart scenario 11.

### Tests for User Story 3 (write first, must fail)

- [X] T029 [P] [US3] Add failing integration tests to `tests/Irma.Api.Tests/Integration/StalePersonnelEndpointTests.cs`: `?status=Red`, `Yellow`, and `Green` return only stale people with that status and a matching `total`; no `status` returns everyone stale; an invalid value such as `?status=Blue` returns 400; filtering combines correctly with paging
- [X] T030 [P] [US3] Extend `tests/Irma.Api.Tests/Contract/StalePersonnelContractTests.cs` with a filtered request (`?status=Red`) conforming to the contract
- [X] T031 [P] [US3] Add failing component tests to `src/Irma.Web/src/pages/StalePersonnelPage.test.tsx`: a status filter group ("All", "Red", "Yellow", "Green", `aria-pressed` buttons like `PersonnelPage`) sends `status` to the API, stores it in the URL (`?status=Red`) so the view can be shared and reloaded, resets to page 1 when changed, and "All" clears it; the empty state names the filter ("No stale Red personnel.") when a filter is applied
- [X] T032 [P] [US3] Add a status-filter step to `src/Irma.Web/e2e/stale-personnel.spec.ts` (filter to Red, then clear)

### Implementation for User Story 3

- [X] T033 [US3] Add `ReadinessStatus? status` to `StalePersonnelHandler.List` in `src/Irma.Api/Features/Freshness/StalePersonnelHandler.cs`, filtering the query before counting and paging (an unparseable `status` is rejected by model binding with 400, as in `GET /personnel`); makes T029 and T030 pass
- [X] T034 [US3] Add `status` to `useStalePersonnel` in `src/Irma.Web/src/api/stale.ts` and the filter group to `src/Irma.Web/src/pages/StalePersonnelPage.tsx`, driven by `useSearchParams` like `PersonnelPage.tsx` (reuse `STATUSES`, `StatusGlyph`, and the `segmented` classes); makes T031 pass (depends on T033)
- [X] T035 [US3] Update the `/personnel/stale` handler in `src/Irma.Web/e2e/support/fakeApi.ts` to honor the `status` query parameter; makes T032 pass (depends on T034)

**Checkpoint**: All three user stories work independently.

---

## Phase 6: Polish & Cross-Cutting Concerns

**Purpose**: Performance, documentation, and final validation across stories

- [X] T036 [P] Add a performance test in `tests/Irma.Api.Tests/Integration/StalePerformanceTests.cs`, modeled on `DashboardPerformanceTests.cs`: seed 5,000 people (mix of stale and recent, with history) and assert both `GET /api/v1/dashboard` and `GET /api/v1/personnel/stale` return in under 3 seconds (SC-004)
- [X] T037 [P] Document the setting in `README.md` (a short configuration note: `StatusFreshness:StaleAfterMonths`, default 3, range 1 to 120, `StatusFreshness__StaleAfterMonths` environment variable, `azd env set STATUS_STALE_AFTER_MONTHS`, restart required)
- [X] T038 Run the full checks and fix anything they report: `dotnet test tests/Irma.Api.Tests`; in `src/Irma.Web`: `npm test`, `npm run lint`, `npm run format:check`, `npx tsc -b`, `npm run e2e`; confirm `npm run gen:api` produces no diff
- [X] T039 Walk through [quickstart.md](quickstart.md) scenarios 1-15 against a local AppHost run (at minimum 8, 9, and 12 by hand) and note any gaps in the spec checklist

---

## Dependencies & Execution Order

### Phase Dependencies

- **Setup (Phase 1)**: none
- **Foundational (Phase 2)**: blocks all user stories
- **User Story 1 (Phase 3)**: after Phase 2; no dependency on other stories
- **User Story 2 (Phase 4)**: after Phase 2 and after T014 (stale query) from User Story 1
- **User Story 3 (Phase 5)**: after User Story 1 (extends its endpoint and page)
- **Polish (Phase 6)**: after the stories you intend to ship

### Within Each Story

- Tests first and failing before implementation
- DTOs, then query, then handler, then endpoint
- API before front end; regenerate API types (T005) before front-end code that uses them
- Front end `fakeApi.ts` updates come after the page they support

### Task Dependencies

- T006 before T007; T003 before T004, T009, T029 (they use the test support)
- T005 before T010, T022, T028 (generated types and contract)
- T013, T014, T015, T016 in order; T017 before T018; T018 before T019 and T020
- T026 before T027; T027 before T028
- T033 before T034; T034 before T035

### Parallel Opportunities

- Phase 2: T001, T002, T003, T004, T006, T008 are in different files and can run together; T005 and T007 follow
- Phase 3 tests: T009, T010, T011, T012 can be written together; T013 and T017 can start together
- Phase 4 tests: T021 to T025 can be written together; T026 can run alongside them
- Phase 5 tests: T029 to T032 can be written together
- Phase 6: T036 and T037 in parallel

### Parallel Example: User Story 1

```text
# Write all User Story 1 tests together (they fail until the implementation exists):
Task: "T009 Integration tests in tests/Irma.Api.Tests/Integration/StalePersonnelEndpointTests.cs"
Task: "T010 Contract tests in tests/Irma.Api.Tests/Contract/StalePersonnelContractTests.cs"
Task: "T011 Component tests in src/Irma.Web/src/pages/StalePersonnelPage.test.tsx"
Task: "T012 Playwright flow in src/Irma.Web/e2e/stale-personnel.spec.ts"

# Then the independent pieces:
Task: "T013 DTOs in src/Irma.Api/Features/Freshness/StalePersonnelDtos.cs"
Task: "T017 API hook in src/Irma.Web/src/api/stale.ts"
```

---

## Implementation Strategy

### MVP First (User Story 1 Only)

1. Complete Phase 2 (setting, cutoff, test support, contract)
2. Complete Phase 3 (stale endpoint and page)
3. **STOP and VALIDATE**: run quickstart scenarios 1-7, 10, 14
4. Deploy or demo if ready

### Incremental Delivery

1. Phase 2 + User Story 1: the list exists (core request)
2. Add User Story 2: the dashboard "Needs attention" section switches from Red people to stale people (the change the planning input asked for)
3. Add User Story 3: status filter
4. Polish: performance test, README note, full checks

Note: if only the dashboard change is wanted first, User Story 2 can ship right after T014 (the shared query) and its own tasks, but its footer link points at the page from User Story 1, so ship them together.

---

## Notes

- [P] tasks touch different files and have no unfinished dependency
- No migration is needed; do not add one
- Do not use `Person.UpdatedAt` for staleness (name, email, address, and deactivation edits change it)
- Time in tests comes from `ApiFixture.Clock` and backdated history rows, never from sleeping
- Commit after each task or logical group
