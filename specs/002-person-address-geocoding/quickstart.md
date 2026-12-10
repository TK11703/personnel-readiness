# Quickstart: Person Address with Automatic Location

Run and validation guide for this feature. Contract changes are in [contracts/openapi.yaml](contracts/openapi.yaml); entity changes are in [data-model.md](data-model.md). Everything in the [001 quickstart](../001-readiness-dashboard-scheduling/quickstart.md) (Entra registrations, local run, deployment) still applies.

## Prerequisites (added by this feature)

- An Azure Maps account (created by `azd provision` from `infra/`, or one you create for local use; Gen2, local authentication disabled)
- Your signed-in Azure account (the one `az login` uses) assigned **Azure Maps Search and Render Data Reader** on that account, so `DefaultAzureCredential` can call it when running locally
- The account's **Client ID** (Azure portal > the Maps account > Authentication, or `az maps account show --name <name> --resource-group <rg> --query properties.uniqueId`)

## Local configuration

From `irma/`:

```powershell
dotnet user-secrets set "Parameters:azure-maps-client-id" "<maps-account-client-id>" --project src/Irma.AppHost
# Only when not using the commercial cloud defaults:
dotnet user-secrets set "Parameters:azure-maps-endpoint" "<endpoint>" --project src/Irma.AppHost
```

The AppHost passes these to the API as `AzureMaps__ClientId` and `AzureMaps__Endpoint`. No key or secret is stored. Without the client ID the API still starts; address lookups and saves that need geocoding return 503 `geocoding_unavailable`, and saves that do not change the address keep working.

Then run as before: `dotnet run --project src/Irma.AppHost` and open `http://localhost:5173/`.

## Validation scenarios

Sign in as an `Administrator` unless noted.

| # | Scenario | Expected outcome | Spec reference |
|---|----------|------------------|----------------|
| 1 | Add a person with a full street address and save | Person is saved; detail page shows the standardized address and read-only coordinates at that address; no latitude or longitude input exists on the form | FR-001, FR-002, FR-003, FR-009 |
| 2 | On the form, enter an address and choose Validate address | The matched address and coordinates are shown as text; nothing is saved yet | FR-003 |
| 3 | Open a person, choose Edit, change the address, save | Address and coordinates update together | User Story 1 |
| 4 | Edit only the name or email | Address and coordinates are unchanged and no lookup is made | FR-004 |
| 5 | Save an address that does not exist (for example `99999 Nowhere Lane, Zz`) | Clear "could not be located" message; the person keeps its previous address and coordinates | FR-005, SC-003 |
| 6 | Save a vague address such as only a street name with no number or city | Either candidates are listed to choose from, or a not-found message; never a city-center location | FR-005, FR-006 |
| 7 | Choose a candidate from the list | The person is saved with that address and its coordinates | FR-006 |
| 8 | Block access to Azure Maps (wrong client ID or no network) and save a changed address | Message that the lookup is unavailable; previous address and coordinates are unchanged | FR-007 |
| 9 | Clear the address field and save | Address and coordinates are removed; the person appears under "location unknown" on events | FR-008 |
| 10 | Person that had coordinates but no address (legacy) | Still linked to nearby events by those coordinates; adding an address replaces them | FR-010, FR-011 |
| 11 | Create an event near a person added by address | The person is linked exactly when inside the radius | FR-010, SC-006 |
| 12 | As `User`, open a person and call `PUT /api/v1/personnel/{id}` or `POST /api/v1/personnel/address-lookup` | UI hides Edit; API returns 403 | FR-013 |
| 13 | Send `PUT /api/v1/personnel/{id}` with a `location` property in the body | The property is ignored; stored coordinates do not change | FR-009 |
| 14 | Send an address longer than 500 characters | 400 with a clear validation message | FR-012 |

Scenarios 1-4, 7, and 9-14 are covered by automated tests with a fake geocoder; 5, 6, and 8 are covered by fixtures and failure injection. Run 1, 5, 6, and 8 by hand against the real Azure Maps account before the first release.

## Run the tests

From `irma/` unless noted:

- API (unit, integration with SQL Server container, contract): `dotnet test tests/Irma.Api.Tests`
- Optional live check: set `AzureMaps__ClientId` (and be signed in with `az login`) to enable the single smoke test that calls the real service; it is skipped otherwise
- Front end in `src/Irma.Web`: `npm test`, `npm run lint`, `npx tsc -b`, `npm run e2e`
- After merging the contract changes into `specs/001-readiness-dashboard-scheduling/contracts/openapi.yaml`, regenerate API types with `npm run gen:api` in `src/Irma.Web` (CI fails if `src/api/schema.d.ts` is stale)

Tests are written first and must fail before the implementation that satisfies them (constitution principle I).

## Database migration

The migration `AddPersonAddress` is created with EF Core and applied like every other migration: automatically on the local container in Development, and by the migration bundle in the deployment pipeline for shared environments. It only adds two nullable columns, so it is safe on a populated database.

## Deploy to Azure

`azd provision` now also creates the Azure Maps account and grants the API identity the Search and Render Data Reader role on it. New Bicep parameters (set as GitHub environment variables like the others; all optional, the commercial-cloud values apply when unset): `AZURE_MAPS_LOCATION` (default `global`), `AZURE_MAPS_ENDPOINT` (default `https://atlas.microsoft.com`), and `AZURE_MAPS_TOKEN_SCOPE` (default `https://atlas.microsoft.com/.default`). For Azure Government set `AZURE_MAPS_ENDPOINT=https://atlas.azure.us` and confirm the location and token scope first (see open items in [research.md](research.md)). No new secret is needed.
