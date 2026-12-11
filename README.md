# IRMA

IRMA is a signed-in workspace for tracking personnel readiness and planning events around the people nearby. It brings current status, change history, and location-based scheduling into one application.

![IRMA readiness dashboard](docs/irma-homepage.png)

## What It Does

- **Readiness tracking:** View personnel and update anyone's Red, Yellow, or Green status, with an optional note. Status stays in effect until someone changes it.
- **Change history:** Review who changed a status, the previous and new values, the note, and the time.
- **Dashboard:** See readiness totals, recent changes, and upcoming events; drill into the people behind a status count.
- **Personnel management:** Administrators manage personnel records and addresses. Address validation derives coordinates for proximity searches.
- **Event planning:** Administrators create, edit, and cancel events with a location and radius in miles. Events support validated addresses or directly entered coordinates.
- **Location-aware views:** See nearby personnel and their current readiness, unknown locations, and scheduling overlaps. Events are available in calendar and agenda views, with maps for geographic context.

### Who Can Do What?

| Capability | User | Administrator |
| --- | --- | --- |
| View dashboard, personnel, history, and events | Yes | Yes |
| Change any person's readiness status | Yes | Yes |
| Add, edit, or remove personnel records | No | Yes |
| Manage personnel addresses | No | Yes |
| Create, edit, or cancel events | No | Yes |

Access requires Microsoft Entra ID sign-in and an appropriate API app role. Authorization is enforced by the API, not just by hiding controls in the browser.

## Why It Exists

The application connects three operational questions:

1. **What is our current readiness?** The dashboard summarizes manually maintained statuses without automatically expiring or reinterpreting them.
2. **Why did a status change?** History makes updates attributable and preserves the explanation supplied by the user.
3. **Who is near an upcoming event, and what is their readiness?** Radius-based matching connects personnel data to event planning without maintaining a separate attendee list by hand.

The organization defines what Red, Yellow, and Green mean. IRMA records those decisions; it does not calculate readiness from medical or administrative records. Detailed case management, email/push notifications, and native mobile applications are outside the current feature specifications.

## How It Works

```text
Browser: React + TypeScript
  | Microsoft Entra ID sign-in (MSAL)
  | /api requests through Vite locally or nginx when containerized
  v
ASP.NET Core API (.NET 10)
  | JWT validation and role-based authorization
  |-- EF Core + SQL Server spatial queries --> SQL Server / Azure SQL
  |-- Entra-authenticated requests ----------> Azure Maps
  `-- Health checks and telemetry -----------> Service defaults
```

- **Web:** React 19, TypeScript, Vite, React Router, and TanStack Query. The browser uses a same-origin API proxy; deployed authentication settings are supplied at container startup rather than baked into the image.
- **API:** ASP.NET Core endpoints under `/api/v1`, FluentValidation, EF Core, and NetTopologySuite. The API owns authorization, validation, readiness history, and proximity matching.
- **Data:** SQL Server locally and an existing Azure SQL database when deployed. Development applies EF Core migrations at startup; shared environments use a separate migration bundle.
- **Maps:** Azure Maps provides geocoding and base-map tiles through the API. Browser sign-in and the API's Maps credentials are separate concerns.
- **Local orchestration:** Aspire starts SQL Server, the API, and Vite together, with service discovery, health checks, and a persistent database volume.
- **Cloud hosting:** Bicep and Azure Developer CLI configuration describe Azure Container Apps hosting, supporting resources, and managed identities. GitHub Actions uses federated sign-in for deployment.

### Important Behavior

- New personnel default to Green unless another status is selected. Readiness is manually maintained and never changes automatically.
- The dashboard's **Needs attention** section and the **Not updated** page list active personnel whose last status update (or the date they were added, if they never updated) is older than `StatusFreshness:StaleAfterMonths`, default 3, whole months from 1 to 120. Override it with the `StatusFreshness__StaleAfterMonths` environment variable locally, or `azd env set STATUS_STALE_AFTER_MONTHS <n>` before deploying; the API validates it at startup and needs a restart to pick up a change.
- Event matching uses geographic distance, not driving distance or travel time. Personnel on the radius boundary are included.
- Event personnel are derived from current locations, not a fixed registration or attendance list. People without coordinates are reported separately.
- Personnel address changes go through geocoding; clearing an address removes its coordinates. Events also allow manual coordinates when an address lookup is not appropriate or available.
- The local database starts empty. Synthetic data is optional and should never be confused with real personnel data.

## Run Locally

Run the following commands from this directory, the one containing [Irma.slnx](Irma.slnx).

### Prerequisites

- .NET 10 SDK.
- Node.js 22 and npm, matching the CI configuration.
- Docker running with Linux-container support for SQL Server and API integration tests.
- PowerShell 7 for the infrastructure helper scripts.
- Azure CLI signed in to the intended cloud and Entra tenant for the registration helper.
- Permission to create/configure Entra app registrations and assign the required app roles, or equivalent configuration supplied by an administrator.
- An Azure Maps account and an authorized API credential for address validation and map tiles. The API can start without Maps configuration, but Maps-dependent workflows will be unavailable.

### 1. Restore Dependencies

```powershell
dotnet restore Irma.slnx
Push-Location src/Irma.Web
npm ci
Pop-Location
```

### 2. Configure Sign-In

The helper below **creates or updates cloud app registrations**, assigns your account the Administrator role, and writes local AppHost user secrets:

```powershell
./infra/azure/setup-app-registrations.ps1 -AssignCurrentUserAsAdministrator -ConfigureUserSecrets
```

It configures an API registration with the `access_as_user` scope and `User` / `Administrator` roles, plus a SPA registration with the local redirect URI `http://localhost:5173/`. It does not create client secrets. It manages the registrations' scopes, roles, and API permissions, so review the [script's ownership notes](infra/azure/setup-app-registrations.ps1) before using it with existing registrations.

For Azure Government, sign the CLI into that cloud first and pass `-Cloud AzureUSGovernment` to the helper. It also configures the appropriate sign-in authority for local runs.

If registrations already exist and are managed separately, configure these AppHost user-secret keys instead:

| Key | Value |
| --- | --- |
| `Parameters:entra-tenant-id` | Entra tenant ID |
| `Parameters:entra-api-client-id` | API application/client ID |
| `Parameters:entra-web-client-id` | SPA application/client ID |
| `Parameters:entra-api-scope` | `api://<api-client-id>/access_as_user` |
| `Parameters:entra-authority-host` | Optional; defaults to `https://login.microsoftonline.com`; use `https://login.microsoftonline.us` for Government |

For example:

```powershell
dotnet user-secrets set "Parameters:entra-tenant-id" "<tenant-id>" --project src/Irma.AppHost
```

Repeat for the other required keys. Assign users to the appropriate role on the **IRMA API enterprise application**. See the [core quickstart](specs/001-readiness-dashboard-scheduling/quickstart.md) for the full manual configuration.

### 3. Configure Maps

Set the Maps account's client ID, which is distinct from the Entra application IDs:

```powershell
dotnet user-secrets set "Parameters:azure-maps-client-id" "<maps-account-client-id>" --project src/Irma.AppHost
```

The default endpoint is `https://atlas.microsoft.com`. For Azure Government:

```powershell
dotnet user-secrets set "Parameters:azure-maps-endpoint" "https://atlas.azure.us" --project src/Irma.AppHost
```

The API uses `DefaultAzureCredential`. Its identity needs **Azure Maps Search and Render Data Reader** on the Maps account. In Azure, this is the API's managed identity.

For local development, do not assume Azure CLI sign-in alone can obtain a Maps token. The AppHost supports a dedicated development service principal through these user-secret keys:

- `Parameters:azure-maps-dev-tenant-id`
- `Parameters:azure-maps-dev-client-id`
- `Parameters:azure-maps-dev-client-secret`

Set all three when using that option and grant the development identity the Maps role. Keep the secret out of source control, documentation, and shared terminal output. .NET user secrets are a local development convenience, not an encrypted production secret store.

The [person address guide](specs/002-person-address-geocoding/quickstart.md) and [event address guide](specs/003-event-address-geocoding/quickstart.md) describe the lookup workflows. Their CLI-only credential advice should be read with the local credential limitation above in mind.

### 4. Start the Application

```powershell
dotnet run --project src/Irma.AppHost --launch-profile https
```

Open the Aspire dashboard URL printed in the console and check `sql`, `api`, and `web`. Then open **http://localhost:5173/** and sign in.

The API applies local database migrations automatically in Development. Aspire generates the SQL password and keeps database data in a persistent Docker volume, so restarting the app does not reset your records.

### 5. Try the Main Workflow

1. As an Administrator, add personnel and validate their addresses.
2. Change a person's readiness with a note, then inspect their history and the dashboard totals.
3. Create an event with coordinates or a validated address and a positive radius in miles.
4. Review linked personnel, current readiness, and unknown locations.
5. Sign in with a User-role account to verify that readiness updates are available but personnel/event management is restricted.

Optional sample-data tools and their requirements are documented in the [synthetic personnel guide](infra/azure/seed-synthetic-people.md) and [synthetic events guide](infra/azure/seed-synthetic-events.md). Review their target-database settings before running them.

### Common Setup Issues

| Symptom | Check |
| --- | --- |
| AppHost reports missing parameters | Configure the four required Entra keys on `src/Irma.AppHost`, not only on the API project. |
| SQL container fails to start | Confirm Docker is running and inspect the SQL resource logs in Aspire. |
| Redirect URI mismatch | Ensure the SPA registration includes `http://localhost:5173/` exactly. |
| API returns 401 or 403 | Check the token's tenant, audience, scope, and API app-role assignment; sign in again after role changes. |
| Geocoding is unavailable or tiles fail | Check the Maps account client ID, cloud endpoint, API credential, and Maps role assignment. Browser sign-in alone does not configure Maps access. |
| Port 5173 is occupied | Stop the conflicting process, or update both the AppHost port and SPA redirect URI together. |

## Build and Test

NuGet package versions for all .NET projects are managed centrally in [Directory.Packages.props](Directory.Packages.props). To add a dependency, add its version there and a versionless `PackageReference` in the consuming project. To update a dependency, change its central version. Frontend npm dependencies remain managed separately in [src/Irma.Web/package.json](src/Irma.Web/package.json).

From this directory:

```powershell
dotnet build Irma.slnx -c Release
dotnet test tests/Irma.Api.Tests -c Release
```

API tests include unit, contract, and SQL Server integration tests. Integration tests require Docker; normal automated checks do not require a real Entra sign-in or live Maps service.

From `src/Irma.Web`:

```powershell
npm run build
npm run lint
npm run format:check
npm test
npx playwright install chromium
npm run e2e
```

Playwright starts its own Vite server on port 5174 by default, with stubbed sign-in and a fake API. These tests do not replace a real signed-in smoke test or live Maps verification.

The web API types are generated from the [core OpenAPI contract](specs/001-readiness-dashboard-scheduling/contracts/openapi.yaml). After an intentional contract change, run `npm run gen:api` from `src/Irma.Web` and review the generated changes. CI checks that the committed types match the contract.

The [CI workflow](.github/workflows/ci.yml) also validates Bicep and builds both container images.

## Deploy and Operate

Deployment is configured in [azure.yaml](azure.yaml) and [infra/main.bicep](infra/main.bicep), and is run with [infra/azure/deploy.ps1](infra/azure/deploy.ps1). Deployment provisions billable Azure resources; it is separate from the local startup steps above.

During provisioning, all Azure resources defined by this project are created if they do not already exist, with one exception: the Azure SQL database is expected to exist first and is reused.

The intended sequence is:

1. Prepare the Entra registrations, an existing Azure SQL database, and an azd environment with the required values.
2. Provision infrastructure and obtain the web URL and managed identity outputs.
3. Add the deployed web URL to the SPA registration and grant the API and migration identities their database permissions.
4. Apply the EF Core migration bundle using the migration identity, then deploy the API and web containers.
5. Verify real sign-in, authorization, readiness updates, and Maps-dependent workflows.

The API identity has data read/write access; the separate migration identity has schema-change permissions. `deploy.ps1` runs provisioning, the migration bundle (as the signed-in user), and the container deployment. SQL network access must permit the machine running it to connect.

If the SQL database is not already present, create it first with [infra/azure/create-sql-database.ps1](infra/azure/create-sql-database.ps1), then continue with provisioning and deployment.

Use the [deployment section of the core quickstart](specs/001-readiness-dashboard-scheduling/quickstart.md#deploy-to-azure) for the required environment variables and bootstrap procedure. SQL setup helpers are in [infra/azure](infra/azure), and the identity grants are in [infra/sql/grant-identities.sql](infra/sql/grant-identities.sql). Cloud-specific authority, endpoint, and region settings must match the target environment.

Personnel, location, and readiness data are sensitive. Do not commit credentials or real personnel exports. Keep production migrations in the deployment process rather than relying on Development-only automatic migration behavior.

## Repository Guide

| Path | Purpose |
| --- | --- |
| [src/Irma.Web](src/Irma.Web) | React application, component tests, and Playwright flows |
| [src/Irma.Api](src/Irma.Api) | API endpoints, domain logic, geocoding/maps integration, and EF Core migrations |
| [src/Irma.AppHost](src/Irma.AppHost) | Aspire local orchestration and parameter wiring |
| [src/Irma.ServiceDefaults](src/Irma.ServiceDefaults) | Shared health checks, telemetry, and service configuration |
| [tests/Irma.Api.Tests](tests/Irma.Api.Tests) | API unit, integration, and contract tests |
| [infra](infra) | Bicep, SQL identity grants, and setup/seed helpers |
| [.github/workflows](.github/workflows) | CI pipeline |
| [specs](specs) | Feature requirements, design research, plans, contracts, and validation guides |
| [docs](docs) | Application screenshots |

## Further Reading

- [Readiness dashboard and scheduling specification](specs/001-readiness-dashboard-scheduling/spec.md)
- [Person address geocoding specification](specs/002-person-address-geocoding/spec.md)
- [Event address geocoding specification](specs/003-event-address-geocoding/spec.md)
- [Core data model](specs/001-readiness-dashboard-scheduling/data-model.md)

The specifications include intended behavior and acceptance targets; their presence is not evidence that performance targets or every live-cloud scenario have been verified in a particular environment.