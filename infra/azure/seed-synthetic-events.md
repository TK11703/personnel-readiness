# Synthetic Events

The saved event manifest contains 100 scheduled demo events: 25 in each calendar
year from 2027 through 2030. Events start every two weeks from January 15 at
16:00 UTC and last six hours. Radii vary from 50 through 100 miles inclusive.
Titles begin with `[Demo]` and the events are not cancelled.

The 100 distinct public-location addresses cover all 50 states and come from
the previously Azure Maps-verified personnel manifest. Each event retains its
FDIC source URL, original address, organization, standardized address,
coordinates, and address verification timestamp. These are demo locations,
not confirmed event venues or claims of affiliation with those organizations.
No additional geocoding calls are required to reuse these verified addresses.

## Rerun

From the `irma` directory with .NET 10, securely set
`IRMA_SEED_LOCAL_CONNECTION` to the local SQL Server connection string.

```powershell
dotnet run infra/azure/seed-synthetic-events.cs -- dry-run infra/azure/synthetic-events.json
dotnet run infra/azure/seed-synthetic-events.cs -- seed-local infra/azure/synthetic-events.json

$env:AZURE_AUTHORITY_HOST = 'https://login.microsoftonline.us/'
$env:AZURE_TOKEN_CREDENTIALS = 'AzureCliCredential'
dotnet run infra/azure/seed-synthetic-events.cs -- copy-to-azure infra/azure/synthetic-events.json sql-irma-3b6be6f9.database.usgovcloudapi.net irma
```

Azure copying requires the existing Government-cloud CLI sign-in, SQL data
permissions, and temporary network access restricted to the client IP. Remove
that access afterward; the utility does not manage firewall rules.

Generation uses the application's event validator. Inserts are additive and
transactional, and every event field is checked after database readback.
Copying reads the actual local event records and preserves their IDs, dates,
addresses, locations, radii, creator identity, and timestamps. Unchanged reruns
add zero records. Conflicts stop the operation rather than overwrite existing
data. Personnel and pre-existing events are not modified.

The initial run added 100 events to each database while preserving the one
pre-existing event, leaving 101 total events in each database.

## Generate A Manifest

```powershell
dotnet run infra/azure/seed-synthetic-events.cs -- prepare infra/azure/synthetic-people.json path/to/events.json 2027 <creator-object-id>
```

Preparation refuses to overwrite a manifest. Use a future first calendar year
and the creating administrator's actual Entra object ID. Reuse the saved
manifest for reruns: generating another for the same years uses the same IDs
but new creation timestamps and is not an update operation.