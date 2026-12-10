# Implementation Plan: Readiness Dashboard & Event Scheduling

**Branch**: `001-readiness-dashboard-scheduling` | **Date**: 2026-12-08 | **Spec**: [spec.md](spec.md)

**Input**: Feature specification from `/specs/001-readiness-dashboard-scheduling/spec.md`

## Summary

Build IRMA as three deployable parts orchestrated by .NET Aspire: a React single-page front end, a C# ASP.NET Core API, and a SQL Server database. Users sign in with their Azure (Microsoft Entra ID) account in the browser; the API validates the resulting token and enforces the User and Administrator roles. The API owns all business rules (status changes with history, dashboard counts, proximity linking of personnel to events). Locally, Aspire runs the API, the front end, and a SQL Server container. When deployed, the API and front end run as containers in Azure and the API connects to the already provisioned (new, empty) database, whose schema the first migration creates.

## Technical Context

**Language/Version**: C# on .NET 10 (LTS); TypeScript 5.x on Node 22 for the front end

**Primary Dependencies**:
- API: ASP.NET Core minimal APIs, Entity Framework Core (SQL Server provider and NetTopologySuite for spatial), Microsoft.Identity.Web (JWT bearer validation), FluentValidation, OpenAPI document generation
- Front end: React 19, Vite, React Router, TanStack Query, `@azure/msal-browser` and `@azure/msal-react`
- Orchestration: latest stable .NET Aspire (AppHost and ServiceDefaults) with the SQL Server, JavaScript/Vite, and Azure Container Apps hosting integrations

**Storage**: Microsoft SQL Server. Local: SQL Server container started by Aspire. Deployed: the existing Azure SQL / SQL Server database; the API connects with a managed identity (no password).

**Testing**: xUnit, `WebApplicationFactory`, and Testcontainers (SQL Server) for the API; Vitest, React Testing Library, and Mock Service Worker for the front end; Playwright for a small set of end-to-end flows (sign-in is stubbed in automated runs)

**Target Platform**: Linux containers on Azure Container Apps; modern desktop browsers (tablet-usable layout)

**Project Type**: Web application (React front end + C# API + Aspire AppHost)

**Performance Goals**: Dashboard counts under 3 seconds at 5,000 personnel (SC-002); status change round trip under 1 second at the API; event proximity linking under 1 second for 5,000 personnel

**Constraints**: All endpoints authenticated; roles come from the Entra token; no secrets in source; schema changes only via versioned migrations; front end never talks to the database

**Scale/Scope**: Up to about 5,000 personnel, tens of concurrent users, 3 primary screens (personnel, dashboard, events/calendar) plus person history and event detail

## Constitution Check

*GATE: Must pass before Phase 0 research. Re-check after Phase 1 design.*

| Principle | Status | How the plan satisfies it |
|-----------|--------|---------------------------|
| I. Test-First | Pass | Tasks will order failing tests before implementation; xUnit/Testcontainers for API, Vitest/RTL for UI, per [quickstart.md](quickstart.md) |
| II. Security & Least Privilege | Pass | Entra ID sign-in; JWT validation and role policies on every endpoint; managed identity to SQL and Key Vault; secrets via Aspire parameters locally and Key Vault in Azure; FluentValidation at the boundary; EF Core parameterized queries |
| III. Simplicity (YAGNI) | Pass with justification | Aspire and containers were explicitly requested; no extra layers (no repository abstraction, no message bus, no cache). See Complexity Tracking |
| IV. Frontend/API Contract | Pass | HTTP only, contract in [contracts/openapi.yaml](contracts/openapi.yaml); business rules live in the API; `/api/v1` versioning |
| V. Data Integrity & Schema Change | Pass | EF Core migrations, applied by a migration bundle in the pipeline (not by the running API in Azure); integration tests against a real SQL Server container |
| Tech & Hosting constraints | Pass | React, C#/.NET, MSSQL, Azure; infrastructure as hand-written Bicep kept in `infra/` |

**Post-design re-check (after Phase 1)**: Pass. The data model, contracts, and quickstart introduce no new projects or services beyond those listed below.

## Project Structure

### Documentation (this feature)

```text
specs/001-readiness-dashboard-scheduling/
├── plan.md              # This file (/speckit-plan command output)
├── research.md          # Phase 0 output
├── data-model.md        # Phase 1 output
├── quickstart.md        # Phase 1 output
├── contracts/
│   └── openapi.yaml     # Phase 1 output
└── tasks.md             # Phase 2 output (/speckit-tasks command - NOT created by /speckit-plan)
```

### Source Code (repository root: `irma/`)

```text
src/
├── Irma.AppHost/                 # Aspire orchestration: SQL container (local), API, front end, parameters
├── Irma.ServiceDefaults/         # Shared telemetry, health checks, resilience defaults
├── Irma.Api/
│   ├── Endpoints/                # Personnel, Status, Dashboard, Events, Me
│   ├── Domain/                   # Person, StatusChange, Event, ReadinessStatus
│   ├── Features/                 # Request handlers, validators, proximity query
│   ├── Data/                     # DbContext, entity configuration, Migrations/
│   ├── Security/                 # Role policies, current-user accessor
│   └── Dockerfile
└── Irma.Web/
    ├── src/
    │   ├── auth/                 # MSAL setup, route guards, role hooks
    │   ├── api/                  # Typed API client generated from the OpenAPI contract
    │   ├── components/           # Status badge, tables, calendar, forms
    │   ├── pages/                # Dashboard, Personnel, PersonDetail, Events, EventDetail
    │   └── main.tsx
    ├── public/config.json        # Runtime configuration (replaced at container start)
    ├── nginx.conf.template
    └── Dockerfile

tests/
└── Irma.Api.Tests/
    ├── Unit/                     # Proximity math, status rules, validators
    ├── Integration/              # WebApplicationFactory + Testcontainers SQL Server
    └── Contract/                 # OpenAPI conformance checks

infra/                            # Hand-written Bicep (azd) and committed
```

Front end tests live beside the code in `src/Irma.Web/src/**/*.test.tsx`; Playwright specs live in `src/Irma.Web/e2e/`.

**Structure Decision**: A web application with an Aspire AppHost. `Irma.AppHost` and `Irma.ServiceDefaults` are the standard Aspire companions; `Irma.Api` and `Irma.Web` are the two deployable containers. One API test project keeps the test footprint small.

## Key Design Decisions (detail in [research.md](research.md))

1. **Sign-in**: The React app uses MSAL (authorization code flow with PKCE) against Microsoft Entra ID and calls the API with an access token for an API scope. The API validates the token; the User and Administrator roles are Entra app roles on the API registration and arrive in the token's `roles` claim. Signed-in accounts without either role receive 403.
2. **Authorization**: An Administrator holds every User ability. Endpoint policies: status change = User or Administrator; personnel and event management = Administrator; reads = User or Administrator.
3. **Proximity linking**: Locations are stored as SQL Server `geography` points (SRID 4326). Event links are computed at read time (distance in meters compared with radius miles × 1609.344), not stored. This satisfies the "recalculated when viewed" edge case with no sync logic.
4. **Status history**: A status change updates the person's current status and appends a `StatusChange` row in one transaction. Concurrent changes both appear in history and the later one wins.
5. **Database environments**: Local development and tests use a SQL Server container. In Azure the database already exists; the API connects with a managed identity granted least-privilege roles. Migrations are applied by a migration bundle step in the deployment pipeline.
6. **Containers and hosting**: Both services are built as containers. Azure Container Apps hosts them, Azure Container Registry stores images, and `azd` provisions the hand-written Bicep in `infra/` and deploys the images (the AppHost is local-only: azd 1.38 with Aspire 17 produced local-run infrastructure including a SQL container, so it is not used to generate deployment infrastructure). The front end is served by nginx with a runtime `config.json` (Entra client, tenant and scope) and proxies `/api/` to the internal API so the browser is same-origin (no CORS); one image works in every environment.
7. **Pipeline**: GitHub Actions (`ci.yml`, `deploy.yml`, OIDC sign-in) builds, tests, provisions, runs the migration bundle as a dedicated migration identity, and deploys. It is gated on build, lint, and tests as required by the constitution.

## Complexity Tracking

| Violation | Why Needed | Simpler Alternative Rejected Because |
|-----------|------------|-------------------------------------|
| Aspire AppHost and ServiceDefaults projects (2 extra projects) | Explicitly requested orchestration; also provides local SQL container, service discovery, and azd-generated Bicep | Plain docker-compose lacks Azure deployment generation and shared telemetry defaults |
| Separate front end container (nginx) | Explicitly requested container deployment of the front end | Serving the SPA from the API would couple release cycles and conflict with the independent front end/API contract principle |
