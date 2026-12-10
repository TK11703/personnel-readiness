---

description: "Task list for Readiness Dashboard & Event Scheduling"
---

# Tasks: Readiness Dashboard & Event Scheduling

**Input**: Design documents from `/specs/001-readiness-dashboard-scheduling/`

**Prerequisites**: plan.md, spec.md, research.md, data-model.md, contracts/openapi.yaml, quickstart.md

**Tests**: Included. The constitution makes Test-First non-negotiable, so within every phase the test tasks come first and MUST fail before the implementation tasks that satisfy them.

**Organization**: Tasks are grouped by user story so each story can be implemented and tested independently.

## Format: `[ID] [P?] [Story] Description`

- **[P]**: Can run in parallel (different files, no dependency on an incomplete task)
- **[Story]**: US1 = Track and Update Personnel Readiness, US2 = Readiness Dashboard, US3 = Schedule Events and Link Nearby Personnel
- All paths are relative to the repository root `irma/`

## Path Conventions

- API: `src/Irma.Api/`; orchestration: `src/Irma.AppHost/`, `src/Irma.ServiceDefaults/`; front end: `src/Irma.Web/`
- API tests: `tests/Irma.Api.Tests/`; front end tests sit beside the code as `*.test.tsx`; Playwright specs in `src/Irma.Web/e2e/`
- Front end file paths below are relative to `src/Irma.Web/` unless they start with `src/`, `tests/`, `infra/`, or `.github/`

---

## Phase 1: Setup (Shared Infrastructure)

**Purpose**: Create the solution, projects, and tooling

- [X] T001 Create solution `Irma.slnx` with projects `src/Irma.AppHost` (Aspire AppHost), `src/Irma.ServiceDefaults`, `src/Irma.Api` (ASP.NET Core minimal API, net10.0), and `tests/Irma.Api.Tests` (xUnit); add project references (AppHost → Api and ServiceDefaults, Api → ServiceDefaults, Tests → Api)
- [X] T002 Scaffold the React + TypeScript app in `src/Irma.Web` with Vite and add dependencies: `react-router-dom`, `@tanstack/react-query`, `@azure/msal-browser`, `@azure/msal-react`, `openapi-typescript`
- [X] T003 Add NuGet packages: Api (`Microsoft.EntityFrameworkCore.SqlServer`, `Microsoft.EntityFrameworkCore.SqlServer.NetTopologySuite`, `Microsoft.Identity.Web`, `FluentValidation`, ASP.NET Core OpenAPI), AppHost (Aspire SQL Server and JavaScript hosting integrations), Tests (`xunit`, `Microsoft.AspNetCore.Mvc.Testing`, `Testcontainers.MsSql`, an OpenAPI schema validator for contract tests)
- [X] T004 [P] Add `Directory.Build.props` and `.editorconfig` at the repository root (nullable enabled, warnings as errors, analyzers on)
- [X] T005 [P] Configure ESLint and Prettier in `src/Irma.Web` (`eslint.config.js`, `.prettierrc`) and add npm scripts `lint`, `test`, `e2e`, `gen:api` to `src/Irma.Web/package.json`
- [X] T006 [P] Configure Vitest, React Testing Library, and Mock Service Worker in `src/Irma.Web/vitest.config.ts`, `src/Irma.Web/src/test/setup.ts`, `src/Irma.Web/src/test/server.ts`
- [X] T007 [P] Configure Playwright in `src/Irma.Web/playwright.config.ts` (sign-in stubbed for automated runs)
- [X] T008 [P] Add `.gitignore` at the repository root (build output, `node_modules`, user secrets, local SQL volumes)

---

## Phase 2: Foundational (Blocking Prerequisites)

**Purpose**: Authentication, authorization, database, orchestration, and front end shell that every story needs

**CRITICAL**: No user story work can begin until this phase is complete

### Tests first (backend)

- [X] T009 [P] Create the integration test fixture in `tests/Irma.Api.Tests/Integration/IrmaApiFactory.cs`: `WebApplicationFactory` backed by a Testcontainers SQL Server that applies migrations and exposes helpers to seed data and create authenticated clients
- [X] T010 [P] Create `tests/Irma.Api.Tests/Integration/TestAuthHandler.cs`, a test authentication scheme that builds a principal from headers `X-Test-Oid`, `X-Test-Name`, `X-Test-Email`, `X-Test-Roles` (comma-separated `User`/`Administrator`)
- [X] T011 [P] Write failing tests in `tests/Irma.Api.Tests/Integration/AuthorizationTests.cs`: no token returns 401; a token with neither role returns 403; a `User` token and an `Administrator` token each return 200 from `GET /api/v1/me`
- [X] T012 [P] Write failing tests in `tests/Irma.Api.Tests/Integration/MeEndpointTests.cs`: returns `displayName`, `email`, `roles`; `personId` is matched by token `oid` first, then by email; the `oid` is stored in `Person.EntraObjectId` on the first email match; `personId` is null when no Person matches

### Implementation (backend)

- [X] T013 [P] Create `src/Irma.Api/Domain/ReadinessStatus.cs` with values `Red`, `Yellow`, `Green`
- [X] T014 [P] Create `src/Irma.Api/Domain/Person.cs` with: `Id` (GUID, primary key), `EntraObjectId` (GUID, nullable, "Unique when present"), `DisplayName` (string (200), "Required"), `Email` (string (320), "Required, unique"), `Status` ("Required; defaults to `Green`"), `Location` (`geography` point (SRID 4326), nullable; "Latitude -90..90, longitude -180..180; null means 'location unknown'"), `IsActive` (default true), `CreatedAt`, `UpdatedAt` (datetimeoffset)
- [X] T015 [P] Create `src/Irma.Api/Domain/StatusChange.cs` with: `Id`, `PersonId` (required FK), `PreviousStatus` (nullable; "Null for the initial value recorded when a person is added"), `NewStatus` (required), `Note` (string (1000), nullable), `ChangedByObjectId` (GUID), `ChangedByName` (string (200)), `ChangedAt` (datetimeoffset); append-only
- [X] T016 [P] Create `src/Irma.Api/Domain/Event.cs` with: `Id`, `Title` (string (200), "Required"), `StartsAt` (required), `EndsAt` ("Required; must be after `StartsAt`"), `Location` (`geography` point (SRID 4326), "Required"), `LocationLabel` (string (200), nullable), `RadiusMiles` (decimal(8,2), "Required; must be greater than 0"), `IsCancelled` (default false), `CreatedByObjectId`, `CreatedAt`, `UpdatedAt`
- [X] T017 Create `src/Irma.Api/Data/IrmaDbContext.cs` and entity configurations in `src/Irma.Api/Data/Configurations/` applying the T014–T016 constraints; unique indexes on `Person.Email` and `Person.EntraObjectId` (filtered, non-null); indexes on `Person.Status`, spatial index on `Person.Location`, (`StatusChange.PersonId`, `ChangedAt` descending), `StatusChange.ChangedAt`, and (`Event.StartsAt`, `Event.EndsAt`)
- [X] T018 Generate the initial EF Core migration `InitialCreate` in `src/Irma.Api/Data/Migrations/` for Person, StatusChange, and Event
- [X] T019 [P] Create `src/Irma.Api/Security/Policies.cs` (policies `UserOrAdministrator` and `AdministratorOnly`; an Administrator satisfies both) and `src/Irma.Api/Security/CurrentUser.cs` (reads `oid`, name, email, and `roles` claims)
- [X] T020 Wire `src/Irma.Api/Program.cs`: ServiceDefaults, JWT bearer via Microsoft.Identity.Web (reads tenant and client IDs from configuration), authorization policies, `IrmaDbContext` with the SQL Server connection and NetTopologySuite, CORS allowing only the configured front end origin (`Cors:AllowedOrigins`), ProblemDetails error handling, OpenAPI document, and a `/api/v1` route group that requires authorization by default
- [X] T021 [P] Create `src/Irma.Api/Features/Validation/ValidationFilter.cs`, an endpoint filter that runs FluentValidation validators and returns `application/problem+json` matching the `ValidationProblem` schema in `contracts/openapi.yaml`
- [X] T022 Implement `GET /api/v1/me` in `src/Irma.Api/Endpoints/MeEndpoints.cs` (policy `UserOrAdministrator`) and register it in `Program.cs`; makes T011 and T012 pass
- [X] T023 [P] Implement `src/Irma.ServiceDefaults/Extensions.cs`: OpenTelemetry (logs, metrics, traces), health endpoints `/health` and `/alive`, HTTP resilience, service discovery
- [X] T024 Implement `src/Irma.AppHost/Program.cs`: SQL Server container with a persistent data volume and a generated password parameter, database `irma`, the API project (references the database, receives Entra tenant ID and API client ID parameters, waits for SQL), and the Vite front end (references the API)

### Tests first and implementation (front end)

- [X] T025 [P] Write failing tests in `src/Irma.Web/src/auth/useRole.test.tsx`: `isAdministrator` and `isUser` are derived from the `/me` response roles; Administrator implies User abilities
- [X] T026 [P] Write failing tests in `src/Irma.Web/src/auth/RequireRole.test.tsx`: children render for an allowed role, are hidden for other roles, and an unauthenticated visitor is sent to sign in
- [X] T027 [P] Create `src/Irma.Web/src/config.ts` (loads `/config.json`: `apiBaseUrl`, `tenantId`, `clientId`, `apiScope`) and development defaults in `src/Irma.Web/public/config.json`
- [X] T028 [P] Create `src/Irma.Web/src/auth/msalConfig.ts` and `src/Irma.Web/src/auth/AuthProvider.tsx` (MSAL authorization code flow with PKCE using values from `config.ts`)
- [X] T029 Create `src/Irma.Web/src/api/client.ts` (acquires a token silently, sends `Authorization: Bearer`, parses `application/problem+json` errors) and run `gen:api` to generate `src/Irma.Web/src/api/schema.d.ts` from `specs/001-readiness-dashboard-scheduling/contracts/openapi.yaml`
- [X] T030 Implement `src/Irma.Web/src/auth/useRole.ts` and `src/Irma.Web/src/auth/RequireRole.tsx` using `GET /me`; makes T025 and T026 pass
- [X] T031 Create `src/Irma.Web/src/main.tsx`, `src/Irma.Web/src/App.tsx`, and a layout with navigation (Dashboard, Personnel, Events) with React Router and `QueryClientProvider`; routes for each story are added in that story's phase

**Checkpoint**: Run the AppHost, sign in, and see the shell; `GET /api/v1/me` works; foundational tests pass

---

## Phase 3: User Story 1 - Track and Update Personnel Readiness (Priority: P1) 🎯 MVP

**Goal**: Signed-in users view personnel and change anyone's Red/Yellow/Green status with a note; Administrators add, edit, and remove personnel; every change is recorded in history.

**Independent Test**: Sign in as a User, change a person's status from Green to Yellow, and confirm it persists and appears in that person's history; as an Administrator, add a person without a status and confirm they are Green.

### Tests for User Story 1 (write first, confirm they FAIL)

- [X] T032 [P] [US1] Contract tests in `tests/Irma.Api.Tests/Contract/PersonnelContractTests.cs`: responses of `/personnel`, `/personnel/{id}`, `/personnel/{id}/status`, `/personnel/{id}/status-history` conform to `contracts/openapi.yaml`
- [X] T033 [P] [US1] Integration tests in `tests/Irma.Api.Tests/Integration/PersonnelEndpointsTests.cs`: Administrator creates a person with no status and gets Green plus an initial `StatusChange` with null `PreviousStatus`; duplicate email returns 409; list excludes inactive people and supports `status`, `search`, `page`, `pageSize`; update does not change status; delete sets `IsActive` false and keeps history; a `User` gets 403 on POST, PUT, DELETE; no token gets 401
- [X] T034 [P] [US1] Integration tests in `tests/Irma.Api.Tests/Integration/StatusChangeTests.cs`: a `User` changes another person's status and their own; note is stored; history is newest first with who, old and new status, note, and time; status is unchanged after time passes with no change; two near-simultaneous changes both appear in history and the later wins; invalid status or note longer than 1000 characters returns 400; unknown or inactive person returns 404
- [X] T035 [P] [US1] Unit tests in `tests/Irma.Api.Tests/Unit/PersonValidatorTests.cs`: `DisplayName` required and at most 200 characters; `Email` valid and at most 320 characters; latitude within -90..90 and longitude within -180..180; status change `Note` at most 1000 characters

### Implementation for User Story 1 (backend)

- [X] T036 [P] [US1] Create `src/Irma.Api/Features/Personnel/PersonDtos.cs` with `Person`, `PersonInput`, `PersonnelPage`, `StatusChangeInput`, `StatusChange`, and `GeoPoint` records matching `contracts/openapi.yaml`
- [X] T037 [P] [US1] Create `src/Irma.Api/Features/Personnel/PersonValidators.cs` with `PersonInputValidator` and `StatusChangeInputValidator` enforcing the T014 and T015 constraints
- [X] T038 [US1] Implement `src/Irma.Api/Features/Personnel/PersonnelHandlers.cs`: list (active only, status filter, search, paging), get, create (defaults to Green and writes the initial `StatusChange` in the same transaction; maps unique-email violation to 409), update (never changes status), remove (sets `IsActive` to false)
- [X] T039 [US1] Implement `src/Irma.Api/Features/Personnel/ChangeStatusHandler.cs`: in one transaction update `Person.Status` and `UpdatedAt` and insert a `StatusChange` with the signed-in user's `oid`, name, and time; plus the history query, newest first
- [X] T040 [US1] Create `src/Irma.Api/Endpoints/PersonnelEndpoints.cs` mapping `GET/POST /personnel`, `GET/PUT/DELETE /personnel/{id}`, `PUT /personnel/{id}/status`, `GET /personnel/{id}/status-history` (reads and status change: `UserOrAdministrator`; create, update, delete: `AdministratorOnly`), apply `ValidationFilter`, and register in `Program.cs`; makes T032–T035 pass

### Tests for User Story 1 (front end, write first)

- [X] T041 [P] [US1] `src/Irma.Web/src/components/StatusBadge.test.tsx`: shows the text Red, Yellow, or Green (never color alone) with an accessible name
- [X] T042 [P] [US1] `src/Irma.Web/src/pages/PersonnelPage.test.tsx`: lists personnel with status; applies the `?status=` filter from the URL; search; add and remove controls visible only to Administrators
- [X] T043 [P] [US1] `src/Irma.Web/src/components/ChangeStatusDialog.test.tsx`: a User picks a status, adds a note limited to 1000 characters, submits, sees the updated status, and sees an error on failure
- [X] T044 [P] [US1] `src/Irma.Web/src/pages/PersonDetailPage.test.tsx`: history shows who, previous to new status, note, and time, including the initial entry
- [X] T045 [P] [US1] `src/Irma.Web/src/components/PersonFormDialog.test.tsx`: Administrator adds a person (status defaults to Green; coordinates validated), edits, and confirms removal

### Implementation for User Story 1 (front end)

- [X] T046 [P] [US1] Create `src/Irma.Web/src/api/personnel.ts` with TanStack Query hooks using the generated types
- [X] T047 [P] [US1] Create `src/Irma.Web/src/components/StatusBadge.tsx`
- [X] T048 [US1] Create `src/Irma.Web/src/pages/PersonnelPage.tsx` (table, status filter synced to the URL, search, paging)
- [X] T049 [US1] Create `src/Irma.Web/src/components/ChangeStatusDialog.tsx`
- [X] T050 [US1] Create `src/Irma.Web/src/pages/PersonDetailPage.tsx` (person info, change status, history)
- [X] T051 [US1] Create `src/Irma.Web/src/components/PersonFormDialog.tsx` (Administrator add, edit, remove; latitude and longitude optional)
- [X] T052 [US1] Register `/personnel` and `/personnel/:id` routes in `src/Irma.Web/src/App.tsx`; makes T041–T045 pass
- [X] T053 [US1] Playwright spec `src/Irma.Web/e2e/readiness.spec.ts`: User changes another person's status and it persists after reload; Administrator adds a person who shows as Green; User sees no add or remove controls (quickstart scenarios 1–4 and 10)

**Checkpoint**: User Story 1 is fully functional and independently testable (MVP)

---

## Phase 4: User Story 2 - Readiness Dashboard (Priority: P2)

**Goal**: A dashboard of Red/Yellow/Green counts, recent status changes, and upcoming events, with drill-down to the people behind each count.

**Independent Test**: Load a known set of personnel and statuses, open the dashboard, and confirm totals match and drill-down lists show the expected people.

### Tests for User Story 2 (write first, confirm they FAIL)

- [X] T054 [P] [US2] Contract test in `tests/Irma.Api.Tests/Contract/DashboardContractTests.cs` for `GET /dashboard`
- [X] T055 [P] [US2] Integration tests in `tests/Irma.Api.Tests/Integration/DashboardEndpointTests.cs`: counts match the data and sum to `total`; inactive people are excluded; recent changes are the 10 newest with `personName`; upcoming events are non-cancelled, start in the future, ordered by start, limited to 10; empty database returns zero counts; `User` and `Administrator` allowed, no token returns 401
- [X] T056 [P] [US2] Performance test in `tests/Irma.Api.Tests/Integration/DashboardPerformanceTests.cs` (category `Performance`): with 5,000 personnel the dashboard responds in under 3 seconds (SC-002)

### Implementation for User Story 2 (backend)

- [X] T057 [P] [US2] Create `src/Irma.Api/Features/Dashboard/DashboardDtos.cs` matching the `Dashboard` schema
- [X] T058 [US2] Implement `src/Irma.Api/Features/Dashboard/DashboardQuery.cs`: grouped status counts over active people, latest 10 `StatusChange` rows joined to `Person`, next 10 upcoming non-cancelled events
- [X] T059 [US2] Create `src/Irma.Api/Endpoints/DashboardEndpoints.cs` for `GET /dashboard` (`UserOrAdministrator`) and register in `Program.cs`; makes T054–T056 pass

### Tests for User Story 2 (front end, write first)

- [X] T060 [P] [US2] `src/Irma.Web/src/pages/DashboardPage.test.tsx`: shows Red, Yellow, Green counts and total; selecting a count navigates to `/personnel?status=<Status>`; lists recent changes and upcoming events; shows an empty state that explains how to add personnel

### Implementation for User Story 2 (front end)

- [X] T061 [P] [US2] Create `src/Irma.Web/src/api/dashboard.ts`
- [X] T062 [P] [US2] Create `src/Irma.Web/src/components/StatusCountCard.tsx`
- [X] T063 [US2] Create `src/Irma.Web/src/pages/DashboardPage.tsx`
- [X] T064 [US2] Register the `/` route (default landing page) in `src/Irma.Web/src/App.tsx`; makes T060 pass
- [X] T065 [US2] Playwright spec `src/Irma.Web/e2e/dashboard.spec.ts`: counts update after a status change and drill-down lists the right people (quickstart scenario 5)

**Checkpoint**: User Stories 1 and 2 both work independently

---

## Phase 5: User Story 3 - Schedule Events and Link Nearby Personnel (Priority: P3)

**Goal**: Administrators create, edit, and cancel events with a location and radius in miles; everyone sees events with the nearby personnel and their statuses.

**Independent Test**: Create an event with a radius and personnel at known locations, and confirm exactly those inside the radius (boundary included) are linked with their statuses, and personnel without a location are listed separately.

### Tests for User Story 3 (write first, confirm they FAIL)

- [X] T066 [P] [US3] Contract tests in `tests/Irma.Api.Tests/Contract/EventsContractTests.cs` for `/events`, `/events/{id}`, `/events/{id}/cancel`
- [X] T067 [P] [US3] Unit tests in `tests/Irma.Api.Tests/Unit/EventValidatorTests.cs`: `Title` required and at most 200 characters; `LocationLabel` at most 200; `EndsAt` after `StartsAt`; `RadiusMiles` greater than 0; latitude -90..90 and longitude -180..180
- [X] T068 [P] [US3] Unit tests in `tests/Irma.Api.Tests/Unit/GeoTests.cs`: miles to meters uses 1609.344; a point at exactly the radius counts as inside (distance less than or equal to radius)
- [X] T069 [P] [US3] Integration tests in `tests/Irma.Api.Tests/Integration/EventsEndpointsTests.cs`: Administrator creates, edits, and cancels; `User` gets 403 on create, edit, cancel; list by `from` and `to` returns overlapping events and 400 when `to` is before `from`; a cancelled event cannot be reactivated and no longer appears in the dashboard's upcoming events
- [X] T070 [P] [US3] Integration tests in `tests/Irma.Api.Tests/Integration/EventProximityTests.cs`: people inside the radius are linked with `distanceMiles` and outside are not; boundary person is included; people with no location appear in `locationUnknownPersonnel`; inactive people are excluded; links recalculate after the event's radius or location changes and after a person's location changes; a person linked to two overlapping non-cancelled events is flagged `overlapsOtherEvent`, and a cancelled event is ignored for overlap
- [X] T071 [P] [US3] Performance test in `tests/Irma.Api.Tests/Integration/EventProximityPerformanceTests.cs` (category `Performance`): with 5,000 personnel, event detail responds in under 1 second

### Implementation for User Story 3 (backend)

- [X] T072 [P] [US3] Create `src/Irma.Api/Features/Events/EventDtos.cs` (`EventInput`, `EventSummary`, `EventDetail`, `LinkedPerson`) matching `contracts/openapi.yaml`
- [X] T073 [P] [US3] Create `src/Irma.Api/Features/Events/EventValidators.cs` enforcing the T016 constraints
- [X] T074 [P] [US3] Create `src/Irma.Api/Features/Events/Geo.cs`: miles-to-meters conversion and a helper that creates a SRID 4326 point from latitude and longitude (longitude is X)
- [X] T075 [US3] Implement `src/Irma.Api/Features/Events/EventProximityQuery.cs`: database-side spatial distance against `RadiusMiles` × 1609.344 meters (inclusive), active people only, separate list for null locations, `distanceMiles`, and the overlap flag computed from other non-cancelled events that link the same person
- [X] T076 [US3] Implement `src/Irma.Api/Features/Events/EventHandlers.cs`: list by date range, get with computed links, create, update, cancel (no reactivation)
- [X] T077 [US3] Create `src/Irma.Api/Endpoints/EventEndpoints.cs` (reads: `UserOrAdministrator`; create, update, cancel: `AdministratorOnly`), apply `ValidationFilter`, and register in `Program.cs`; makes T066–T071 pass

### Tests for User Story 3 (front end, write first)

- [X] T078 [P] [US3] `src/Irma.Web/src/pages/EventsPage.test.tsx`: calendar loads events for the visible range, changing the range refetches, cancelled events are styled as cancelled, create and cancel controls visible only to Administrators
- [X] T079 [P] [US3] `src/Irma.Web/src/pages/EventDetailPage.test.tsx`: linked personnel list with status, Red people highlighted, overlap indicator, separate "location unknown" list
- [X] T080 [P] [US3] `src/Irma.Web/src/components/EventFormDialog.test.tsx`: validation messages for empty title, radius of zero or less, end before start, and out-of-range coordinates
- [X] T081 [P] [US3] `src/Irma.Web/src/components/Calendar.test.tsx`: month grid shows events on their days; previous and next navigation changes the range

### Implementation for User Story 3 (front end)

- [X] T082 [P] [US3] Create `src/Irma.Web/src/api/events.ts`
- [X] T083 [P] [US3] Create `src/Irma.Web/src/components/Calendar.tsx` (month grid with previous and next navigation that drives the `from` and `to` query)
- [X] T084 [US3] Create `src/Irma.Web/src/pages/EventsPage.tsx`
- [X] T085 [US3] Create `src/Irma.Web/src/pages/EventDetailPage.tsx`
- [X] T086 [US3] Create `src/Irma.Web/src/components/EventFormDialog.tsx` (title, start, end, latitude, longitude, label, radius in miles)
- [X] T087 [US3] Register `/events` and `/events/:id` routes in `src/Irma.Web/src/App.tsx`; makes T078–T081 pass
- [X] T088 [US3] Playwright spec `src/Irma.Web/e2e/events.spec.ts`: Administrator creates an event and sees linked people and statuses; editing the radius recalculates; cancelling updates the calendar; a User cannot create events (quickstart scenarios 6–10)

**Checkpoint**: All three user stories work independently

---

## Phase 6: Containers & Deployment

**Purpose**: Build containers and deploy to Azure with the pipeline

- [X] T089 [P] Create `src/Irma.Api/Dockerfile` (multi-stage build, runs as a non-root user, exposes the health endpoint)
- [X] T090 [P] Create `src/Irma.Web/Dockerfile`, `src/Irma.Web/nginx.conf.template` (renders at start; SPA fallback, `/api/` proxied to the API so the browser is same-origin, security headers include, `config.json` not cached), and `src/Irma.Web/docker-entrypoint.d/40-write-config.sh` that writes `config.json` from environment variables `API_BASE_URL`, `TENANT_ID`, `CLIENT_ID`, `API_SCOPE`
- [X] T091 Finish `src/Irma.AppHost/AppHost.cs` as the local orchestrator (SQL container, API, Vite web with the same-origin `/api` proxy, Entra parameters). Deviation: Aspire 17 with azd 1.38 generated infrastructure from the local-run model (including a SQL container), so deployment is described by hand-written Bicep in T094 instead of AppHost publish mode
- [X] T092 Configure the API to reach Azure SQL with its managed identity (Microsoft Entra authentication in the connection string, built in `infra/resources.bicep` and passed as `ConnectionStrings__irma`); no passwords or secrets in source
- [X] T093 [P] Create `infra/sql/grant-identities.sql`: contained database users for the API identity (`db_datareader`, `db_datawriter` only) and a separate migration identity with schema-change rights
- [X] T094 Add `azure.yaml` (services `api` and `web` built from their Dockerfiles) and hand-written Bicep in `infra/` (`main.bicep`, `resources.bicep`: Container Apps environment, registry, managed identities, GitHub OIDC credential for migrations); parameterize the existing SQL server and database names and Entra IDs in `infra/main.parameters.json`
- [X] T095 [P] Create `.github/workflows/ci.yml`: restore, build, `dotnet test` (Testcontainers), web lint and `npm test`, and a check that `schema.d.ts` is in sync with `contracts/openapi.yaml`
- [X] T096 Create `.github/workflows/deploy.yml`: provision with `azd`, build the EF Core migration bundle (`dotnet ef migrations bundle`), run it as the migration identity, then `azd deploy`; gated on `ci.yml`
- [X] T097 Build both images locally, run them with environment variables, and confirm the API `/health` and the web app load (quickstart "Build the containers")

---

## Phase 7: Polish & Cross-Cutting Concerns

**Purpose**: Hardening and final validation

- [X] T098 [P] Write `tests/Irma.Api.Tests/Integration/EndpointAuthorizationCoverageTests.cs` that enumerates every `/api` endpoint and fails if any lacks an authorization requirement (constitution II)
- [X] T099 Apply security hardening and fix any gap found by T098: security headers and a Content-Security-Policy in `src/Irma.Web/security-headers.conf`, `no-store`/`nosniff` on API responses and a 1 MB request limit in `src/Irma.Api/Program.cs` (HSTS is applied by the Container Apps ingress/TLS edge, not the internal HTTP API); dev-only auto-migrate for the Aspire SQL container
- [X] T100 [P] Add automated accessibility checks to the page tests for Dashboard, Personnel, and Events (status shown as text as well as color)
- [X] T101 Update `specs/001-readiness-dashboard-scheduling/quickstart.md` with the actual commands, ports, and configuration names
- [X] T102 Run quickstart validation scenarios 1–12 against the local Aspire environment and record the results (all 12 passed 2026-12-09 against Azure Government Entra sign-in as Administrator and as User; API returned 403 for every Administrator-only endpoint and 401 without a token)
- [X] T103 Deploy to Azure with the pipeline and run scenarios 1–12 against the deployed web URL (done manually with `azd` on Azure Government, USGov Texas; the GitHub pipeline was not used. Verified on the deployed URL: sign-in as User and Administrator, add person, status change with history, event creation, radius query. Migrations were applied through the portal Query editor.)
- [X] T104 [P] Remove unused dependencies and dead code and run full lint and format

---

## Dependencies & Execution Order

### Phase Dependencies

- **Setup (Phase 1)**: No dependencies; start immediately
- **Foundational (Phase 2)**: Depends on Setup; BLOCKS all user stories
- **User Stories (Phases 3–5)**: Depend on Foundational
  - US1 has no dependency on other stories
  - US2 reads Person, StatusChange, and Event data created in Phase 2; it works with US1 data but is independently testable by seeding the database
  - US3 reads Person data; it is independently testable by seeding the database
- **Containers & Deployment (Phase 6)**: Needs the stories you intend to ship; T089 and T090 can start once Foundational is done
- **Polish (Phase 7)**: Depends on the desired stories and Phase 6

### Within Each Story

- Tests are written first and MUST fail before implementation
- DTOs and validators, then handlers, then endpoints; on the front end API hooks and components, then pages, then routes, then end-to-end spec
- Edits to shared files (`Program.cs`, `App.tsx`) are sequential and not marked [P]

### Within Phase 2

- T017 needs T013–T016; T018 needs T017; T020 needs T017 and T019; T022 needs T017 and T020; T029 needs T027 and T028; T030 needs T029; T031 needs T030

---

## Parallel Example: User Story 1

```text
# Backend tests together:
T032 PersonnelContractTests.cs
T033 PersonnelEndpointsTests.cs
T034 StatusChangeTests.cs
T035 PersonValidatorTests.cs

# Front end tests together:
T041 StatusBadge.test.tsx
T042 PersonnelPage.test.tsx
T043 ChangeStatusDialog.test.tsx
T044 PersonDetailPage.test.tsx
T045 PersonFormDialog.test.tsx

# Then DTOs and validators together:
T036 PersonDtos.cs
T037 PersonValidators.cs
```

---

## Implementation Strategy

### MVP First (User Story 1 Only)

1. Complete Phase 1 (Setup) and Phase 2 (Foundational)
2. Complete Phase 3 (User Story 1)
3. Stop and validate with quickstart scenarios 1–4 and 10
4. Optionally run Phase 6 to deploy the MVP

### Incremental Delivery

1. Setup and Foundational, then User Story 1 (MVP)
2. Add User Story 2 (dashboard), test, deploy
3. Add User Story 3 (events), test, deploy
4. Finish with Polish and the final Azure validation

### Parallel Team Strategy

After Phase 2, one developer can take each story; shared edits to `Program.cs` and `App.tsx` are merged sequentially.

---

## Notes

- [P] tasks touch different files with no dependency on an incomplete task
- Each story's tests must be seen failing before its implementation starts (constitution I)
- Schema changes after the initial migration require a new migration, never edits to `InitialCreate` once it has been applied to a shared environment (constitution V)
- Commit after each task or logical group
