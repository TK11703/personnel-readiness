# Synthetic Personnel

The saved manifest contains 1,000 fictional personnel at distinct, real public
bank-branch addresses across all 50 US states. These are demonstration locations,
not claims about anyone's residence or affiliation with those organizations.
Names and reserved `example.invalid` emails are fictional; no Entra identities
or sign-in accounts are created. Readiness is 700 Green, 200 Yellow, and 100 Red.

Addresses originate from the [FDIC public locations API](https://api.fdic.gov/banks/locations?limit=1&format=json).
Each manifest entry retains its original address, organization, source URL,
verification timestamp, standardized address, and coordinates. Azure Maps must
return a High-confidence street-level match accepted by the application's
`AddressMatchRules`, close to the FDIC coordinates. Duplicate standardized
addresses and duplicate locations are excluded. This is geocoding verification,
not postal deliverability certification.

## Use The Saved Manifest

Run from the `irma` directory with .NET 10. Set `IRMA_SEED_LOCAL_CONNECTION`
securely to the local SQL Server connection string; do not commit credentials.

```powershell
dotnet run infra/azure/seed-synthetic-people.cs -- dry-run infra/azure/synthetic-people.json
dotnet run infra/azure/seed-synthetic-people.cs -- seed-local infra/azure/synthetic-people.json

$env:AZURE_AUTHORITY_HOST = 'https://login.microsoftonline.us/'
$env:AZURE_TOKEN_CREDENTIALS = 'AzureCliCredential'
dotnet run infra/azure/seed-synthetic-people.cs -- copy-to-azure infra/azure/synthetic-people.json sql-irma-3b6be6f9.database.usgovcloudapi.net irma
```

The Azure CLI must already be signed in to the correct Government-cloud account
with SQL data permissions. SQL network access must be allowed temporarily for
the client IP and removed afterward; the utility does not change firewall rules.

`dry-run` inserts and reads back the batch, then rolls back. Seeding and copying
are additive and transactional, preserve existing data, and verify every field
before committing. Copying reads the actual local records, checks them against
the manifest, and preserves their IDs, timestamps, readiness, and map locations.
Unchanged reruns add zero records. Conflicts or edited seed records cause failure
rather than overwriting data. Other local personnel and events are not copied.

## Prepare Another Manifest

`prepare` requires `AZURE_TENANT_ID`, `AZURE_CLIENT_ID`, `AZURE_CLIENT_SECRET`,
`IRMA_SEED_MAPS_CLIENT_ID`, and `IRMA_SEED_MAPS_ENDPOINT` from secure local settings.
It uses the existing development Maps principal with Azure Government authority.
It calls the public FDIC API and the configured Azure Maps geocoder; normal
Maps usage charges may apply. It refuses to overwrite an existing manifest.

```powershell
dotnet run infra/azure/seed-synthetic-people.cs -- prepare path/to/new-manifest.json 1000
```

Reuse the saved manifest when rerunning the seed. Preparing another manifest
uses the same synthetic IDs with different verification timestamps and potentially
different addresses, so it is not an update operation for an already seeded batch.