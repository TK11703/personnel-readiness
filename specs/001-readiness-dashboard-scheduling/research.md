# Research: Readiness Dashboard & Event Scheduling

All Technical Context items are resolved. Items that rely on an assumption are listed under "Open items to confirm".

## Decisions

### D1. Runtime and framework versions
- **Decision**: .NET 10 (LTS) with ASP.NET Core minimal APIs; React + TypeScript with Vite on Node 22.
- **Rationale**: .NET 10 SDK and Node 22 are installed on the development machine, .NET 10 is the current LTS, and Aspire targets current .NET. Minimal APIs keep the API small (constitution III).
- **Alternatives considered**: MVC controllers (more ceremony for a small API); Next.js (adds a server runtime that is not needed for an authenticated SPA).

### D2. Authentication and roles
- **Decision**: Microsoft Entra ID. The SPA signs in with MSAL (authorization code + PKCE) and requests an access token for the API's scope. The API validates the JWT with Microsoft.Identity.Web. Roles `User` and `Administrator` are app roles defined on the API app registration and read from the `roles` claim.
- **Rationale**: Matches "log in with an Azure account"; keeps authorization server-side; no passwords stored; roles are managed in Entra rather than in the application database.
- **Alternatives considered**: Storing roles in the database (duplicates identity management and needs an admin screen not in scope); API-issued sessions (more code and attack surface).

### D3. Linking a signed-in user to a Person record
- **Decision**: Match the token's `oid` claim, falling back to email/UPN, to a `Person` row; store the `EntraObjectId` on first match.
- **Rationale**: Needed to show "me" and to record who changed a status. Signed-in users without a Person row can still use the app by role; history records their token identity.
- **Alternatives considered**: Requiring every user to have a Person row (blocks administrators who are not tracked personnel).

### D4. Proximity calculation
- **Decision**: Store person and event locations as SQL Server `geography` (SRID 4326) points via NetTopologySuite. Query with spatial distance in meters against radius miles × 1609.344. Boundary is inclusive. Links are computed on read, not persisted.
- **Rationale**: Straight-line distance matches the spec assumption; the database does the filtering efficiently at 5,000 rows; no stored links means no stale data when locations or radii change.
- **Alternatives considered**: Haversine in application code (loads all rows); persisted event links (needs recalculation triggers and drifts from the source data).

### D5. Status history and concurrency
- **Decision**: Single transaction updates `Person.Status` and inserts a `StatusChange`. No optimistic locking on status; the later write wins and both rows remain in history.
- **Rationale**: Directly implements the spec edge case; avoids user-facing conflict dialogs.
- **Alternatives considered**: Optimistic concurrency with retry prompt (contradicts the stated behavior).

### D6. Removing a person
- **Decision**: "Remove" deactivates the person (`IsActive = false`). Inactive people disappear from lists, counts, and event links but their history is retained.
- **Rationale**: FR-005 and SC-007 require traceable history; hard deletes would orphan or destroy it.
- **Alternatives considered**: Hard delete with cascading history removal (loses audit data).

### D7. Dashboard queries
- **Decision**: A single endpoint returns status counts (grouped query), the latest N status changes, and upcoming active events. Drill-down uses the personnel list endpoint with a status filter.
- **Rationale**: One round trip; trivially fast at 5,000 rows; no caching needed.
- **Alternatives considered**: Materialized or cached counts (premature).

### D8. Aspire orchestration and local database
- **Decision**: `Irma.AppHost` declares a SQL Server container (with a persistent data volume and a generated password parameter), the API, and the Vite front end for local development only. Deployed environments use the existing Azure SQL database through the API's managed identity; that is expressed in the hand-written Bicep under `infra/`, not in the AppHost.
- **Rationale**: Meets "database exists locally and already in the deployed location" without the pipeline creating a database; developers get one command to run everything.
- **Alternatives considered**: docker-compose (no Azure deployment generation); local SQL Server instance install (inconsistent across machines).

### D9. Database access in Azure
- **Decision**: The API container uses a managed identity that is a contained database user with only the roles it needs (read/write on IRMA tables). The migration bundle runs in the pipeline under a separate, more privileged identity.
- **Rationale**: Constitution II (least privilege, no secrets) and V (migrations not applied manually and not by the running app).
- **Alternatives considered**: SQL authentication with a Key Vault password (works but adds a secret to rotate); running migrations at API startup (requires the app identity to have DDL rights).

### D10. Front end container and configuration
- **Decision**: Multi-stage Docker build producing static files served by nginx. A startup script writes `config.json` from environment variables (Entra tenant ID, client ID, API scope); nginx proxies `/api/` to the internal API so no API URL or CORS is needed.
- **Rationale**: One image promotes unchanged across environments; no build-time environment values (constitution technology constraint).
- **Alternatives considered**: Build-time `VITE_*` variables (needs one image per environment); reverse proxy through the API (couples deployments).

### D11. Hosting and deployment
- **Decision**: Azure Container Apps with Azure Container Registry, provisioned from hand-written Bicep (`infra/`) and deployed by `azd`. (Aspire-generated infrastructure was tried and rejected: azd 1.38 with Aspire 17 emitted the local-run model.) GitHub Actions workflows build, test, provision, run migrations as a separate least-privilege-for-schema identity, and deploy.
- **Rationale**: Native fit for Aspire and containers; satisfies "infrastructure as code through a repeatable pipeline".
- **Alternatives considered**: AKS (heavier than needed); App Service for containers (loses Aspire manifest integration).

### D12. Testing approach
- **Decision**: Test-first. API: unit tests for proximity and status rules; integration tests with `WebApplicationFactory` against a Testcontainers SQL Server, including role enforcement; contract conformance against the OpenAPI document. Front end: Vitest and React Testing Library with Mock Service Worker. A few Playwright flows with sign-in stubbed.
- **Rationale**: Constitution I and V; real SQL Server is needed to verify geography queries.
- **Alternatives considered**: EF Core in-memory or SQLite providers (cannot exercise `geography`).

## Resolved items (confirmed 2026-12-08)

1. **Existing schema**: The database is new and contains no data, so there is no existing schema to map. IRMA owns every table defined in [data-model.md](data-model.md), and the first migration creates them.
2. **Coordinates for locations**: Person and event locations are entered as latitude/longitude in v1 (no address search). Address geocoding (for example Azure Maps) is deferred. *Update: person addresses are now geocoded with Azure Maps by feature 002 (`specs/002-person-address-geocoding`); event locations are still entered as latitude/longitude.*
3. **Entra app registrations**: Two registrations (SPA and API) in the organization's tenant, with app roles `User` and `Administrator` assigned to users or groups, created by an Entra administrator.
4. **Aspire version**: Use the latest stable Aspire release that supports .NET 10, pinned when the AppHost is created.
