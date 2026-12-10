# Research: Person Address with Automatic Location

All Technical Context items are resolved. Items that rely on an assumption are listed under "Open items to confirm".

## Decisions

### D1. Where geocoding runs
- **Decision**: In the API only. The browser sends an address; the API calls Azure Maps and sets `Person.Location`.
- **Rationale**: Latitude and longitude must not be editable by users (FR-009). If the browser geocoded and sent coordinates, any user with dev tools could save arbitrary coordinates. It also keeps Azure Maps credentials out of the browser and keeps business rules in the API (constitution II and IV).
- **Alternatives considered**: Azure Maps Web SDK autocomplete in the browser with coordinates sent to the API (forgeable, needs a browser-exposed token); client-side lookup plus server re-check (two code paths for one rule).

### D2. Azure Maps operation
- **Decision**: Search - Get Geocoding, `GET {endpoint}/geocode?api-version=2025-01-01&query={address}&top=5`. The `query` form is used because the address is one free-form field (spec assumption). Coordinates come from `features[].geometry.coordinates` as `[longitude, latitude]`; the display address comes from `properties.address.formattedAddress`.
- **Rationale**: This is the current Azure Maps geocoding API; it returns a ranked list, a confidence level, and match codes needed to decide between accept, ambiguous, and not found. It is a single GET, so a typed `HttpClient` is enough.
- **Alternatives considered**: The older Search Address API (superseded by Get Geocoding); Batch geocoding (needs the Data Contributor role and is unnecessary for one address); a newer `2026-01-01` API version (available; the version is configurable and can be raised after the response shape is re-verified).

### D3. Authentication to Azure Maps
- **Decision**: Microsoft Entra. In Azure, the API container's existing user-assigned managed identity (`AZURE_CLIENT_ID` is already set) obtains a token for the Maps scope through `DefaultAzureCredential`. Requests send `Authorization: Bearer <token>` and `x-ms-client-id: <maps account unique ID>`. The identity gets the built-in role Azure Maps Search and Render Data Reader at the Maps account scope. Locally, `DefaultAzureCredential` uses the developer's signed-in Azure account, which needs the same role on the account.
- **Rationale**: Constitution II forbids hard-coded secrets and requires least privilege. The account is created with `disableLocalAuth: true`, so there is no shared key to leak or rotate. The Search and Render Data Reader role is narrower than Data Reader and covers geocoding reads.
- **Alternatives considered**: Subscription key from Key Vault (adds a secret to rotate and leaves a master key valid); SAS token (24 hour maximum lifetime, extra signing identity, no benefit for a server-to-server call).

### D4. What counts as a usable match
- **Decision**: Keep only features where `properties.type` is `Address`, `matchCodes` does not contain `UpHierarchy`, and `confidence` is not `Low`. Then:
  1. none left: not found (422, code `address_not_found`);
  2. the first is `High` confidence and either it is the only one left or no remaining feature has `Ambiguous` in `matchCodes`: accept it;
  3. otherwise: return up to five candidates (422, code `address_ambiguous`) for the administrator to confirm or choose. A lone `Medium` match is therefore always confirmed by the administrator.
- **Rationale**: `UpHierarchy` means Azure Maps could not match the street address and fell back to a broader area such as a postal code or city. Saving that would put a person at a city centroid, which silently breaks one-mile event linking (SC-005, SC-006). Real calls against the Azure Government endpoint (2026-12-09) showed two more cases: a made-up address (`99999 Nowhere Lane Zz`) came back as one `Low` confidence `Address` match on a different street in Oklahoma City, and `128 Main St` with no city came back as one `Medium` match in Oneonta, NY. Accepting those silently would store a wrong location, so `Low` is dropped and a lone `Medium` is sent back for confirmation. The verified `High` example (`15127 NE 24th St, Redmond, WA 98052`) is accepted.
- **Alternatives considered**: Accept any result with confidence `High` (would accept city-level matches); store the confidence and let events ignore low-confidence people (more schema and logic than the spec needs). The strictness is a single method and can be relaxed later, for example to allow `RoadBlock` for rural addresses.

### D5. Resolving an ambiguous address
- **Decision**: The candidate list contains each candidate's `formattedAddress` and coordinates (display only). When the administrator picks one, the form re-submits that candidate's `formattedAddress` as the address, and the API geocodes it again like any other address.
- **Rationale**: Keeps the save path stateless and tamper-proof; no match tokens or server-side session state. A standardized address from Azure Maps normally resolves to one `High` confidence result.
- **Alternatives considered**: Return an opaque match ID the client sends back (needs cache or signing); trust coordinates from the chosen candidate (forgeable).

### D6. Detecting an address change
- **Decision**: Compare the submitted address to the stored `Address` after trimming, collapsing internal whitespace, and ignoring case. Equal means no geocoding and `Location` is untouched. Different means geocode and replace `Address`, `Location`, and `LocationResolvedAt` together. An empty submitted address clears all three.
- **Rationale**: Implements FR-004 and FR-008 and avoids paying for a lookup on every name or email edit. Storing the standardized address means the edit form shows exactly what was validated.
- **Alternatives considered**: Always re-geocode on save (cost, and can move a person if the provider data changes); a client-set "address changed" flag (forgeable and fragile).

### D7. API shape
- **Decision**: `PersonInput` drops `location` and gains `address` (string, optional, max 500). `Person` gains `address` and `locationResolvedAt`; `location` stays and is documented read-only. New `POST /api/v1/personnel/address-lookup` (Administrator) takes `{ address }` and returns `{ matches: [{ formattedAddress, location, confidence }] }` without saving anything. Errors: 422 `address_not_found` and `address_ambiguous` (with `candidates`), 503 `geocoding_unavailable`, 400 for validation.
- **Rationale**: One new endpoint, and the existing create and update endpoints keep their roles. `POST` is used for the lookup so personal addresses are not placed in URLs or access logs.
- **Alternatives considered**: `GET` with the address in the query string (leaks addresses to logs); a lookup that returns a save token (see D5).

### D8. Existing data and migration
- **Decision**: Add nullable `Address` (nvarchar(500)) and `LocationResolvedAt` (datetimeoffset) with one EF Core migration. No data backfill. People with coordinates and no address keep their coordinates and show an empty address.
- **Rationale**: FR-011 and SC-005. The spec explicitly excludes bulk conversion.
- **Alternatives considered**: Reverse-geocode existing coordinates to fill addresses (extra cost, inexact, out of scope).

### D9. Resilience and logging
- **Decision**: The Maps `HttpClient` keeps the ServiceDefaults standard resilience handler (retries on 5xx, 408, 429). The geocoder additionally enforces a 5 second overall deadline covering token acquisition and any retries, and any remaining failure (timeout, network error, non-success status, token failure) maps to Unavailable and then to 503. Logs record the outcome category and Azure Maps request ID (`x-ms-request-id`), never the address or coordinates.
- **Rationale**: SC-004 (5 seconds) and personal-data protection. Azure Maps does not bill 5xx, 401, 403, 408, or 429 responses.
- **Alternatives considered**: Circuit breaker tuning and caching (premature for a few calls per administrator edit).

### D10. Infrastructure
- **Decision**: Add to `infra/resources.bicep` a `Microsoft.Maps/accounts` resource (Gen2 / `G2` SKU, `disableLocalAuth: true`), a role assignment for the API identity, and API app settings `AzureMaps__ClientId` (the account's `properties.uniqueId`), `AzureMaps__Endpoint`, and `AzureMaps__TokenScope`. Account location is a parameter (`global` by default). The AppHost takes the client ID as a user-secret parameter for local runs.
- **Rationale**: Constitution technology constraints require infrastructure as code and externalized configuration; nothing environment-specific enters source.
- **Alternatives considered**: Creating the account by hand (not repeatable); Aspire-provisioned Azure resources (the deployment model already rejected Aspire-generated infrastructure in feature 001, D11).

### D11. Front end behavior
- **Decision**: In `PersonFormDialog`, the latitude and longitude inputs are replaced by an Address input and a Validate address button. Validation shows the standardized address and the resolved coordinates as plain text (not inputs); an ambiguous result shows a radio list of candidates. Save is always allowed (the server re-validates) but shows the server's message on failure. `PersonDetailPage` shows the address, the coordinates as read-only text, and when they were resolved, plus an Administrator-only Edit button that opens the same dialog.
- **Rationale**: Meets "viewed or entered, we need to be able to edit the address" and "lat and long should not be editable". Reusing the existing dialog keeps the change small.
- **Alternatives considered**: Separate address-only dialog (duplicate form logic); making validation mandatory before the Save button enables (adds client state that the server does not rely on).

### D12. Testing approach
- **Decision**: Test-first. Unit tests feed saved Azure Maps JSON (one clear match, ambiguous, `UpHierarchy` only, empty, malformed) to the match rules. Integration tests replace `IGeocoder` with a fake and assert: create and update store address and coordinates; unchanged address does not call the geocoder; not found, ambiguous, and unavailable leave the row unchanged; clearing the address clears the location; legacy rows keep coordinates; a `location` property in the request body is ignored; a non-administrator gets 403 on the lookup. One live smoke test, skipped unless an Azure Maps client ID is configured, verifies the real response shape.
- **Rationale**: Constitution I and V; tests must be deterministic and free of external cost.
- **Alternatives considered**: Mocking `HttpMessageHandler` in every integration test (noisy); recording live responses with a proxy (brittle).

## Open items to confirm

1. **Azure Government**: The sign-in host in this repo can be `login.microsoftonline.us`, and the deployment target may be Azure Government. Microsoft's Azure Government comparison page lists the Azure Maps endpoint there as `atlas.azure.us` (confirmed 2026-12-09), so set `AZURE_MAPS_ENDPOINT=https://atlas.azure.us`. Still to confirm in the target tenant before the first deployment: the Maps account location (`AZURE_MAPS_LOCATION`, the default `global` may not apply), the Entra token scope (`AZURE_MAPS_TOKEN_SCOPE`; the commercial value is `https://atlas.microsoft.com/.default`), and that the `2025-01-01` geocoding API version is available. All four are configuration, not code. The role ID is cloud-independent and was looked up with `az role definition list` (`6be48352-4f82-47c9-ad5e-0acacefdb005`).
2. **Role definition ID**: The Bicep needs the built-in role ID for Azure Maps Search and Render Data Reader; look it up (`az role definition list --name "Azure Maps Search and Render Data Reader"`) when writing the task rather than copying it from memory.
3. **Address scope**: The spec assumes mostly US addresses with other countries accepted. If only US addresses are wanted, add `countryRegion=US` to the lookup; this is one query parameter.
4. **Strictness for rural or new addresses**: If administrators report valid addresses rejected as not found, relax D4 (for example allow `RoadBlock`) and consider letting an administrator confirm a low-precision match.
5. **Azure Maps SKU and cost**: The `G2` SKU is pay-as-you-go per transaction; confirm the subscription allows creating a Maps account.
