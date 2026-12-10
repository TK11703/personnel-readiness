# Research: Event Address Lookup for Coordinates

All Technical Context items are resolved. Decisions build on [feature 002](../002-person-address-geocoding/research.md); only what differs for events is recorded here.

## Decisions

### D1. Where the lookup happens
- **Decision**: In the browser form, by calling the existing `POST /api/v1/personnel/address-lookup` (operation `lookupAddress`) and copying the chosen match's coordinates into the latitude and longitude fields. The event create and update endpoints do not geocode.
- **Rationale**: The requirement is "either enter coordinates, or enter an address and validate it to get them." Coordinates therefore stay a client-supplied, editable input, which is what the event API already accepts, validates, and persists. Server-side geocoding on save (the person design) would conflict with typing coordinates directly and would add a second lookup on every save.
- **Alternatives considered**: Geocode on the server whenever an address is supplied (then coordinates and address could disagree if both are sent, and the API needs rules to arbitrate); a new `/events/address-lookup` endpoint (duplicates an endpoint that already does exactly this).

### D2. Reusing the person endpoint
- **Decision**: Call the existing endpoint as is. Do not rename it or add an alias.
- **Rationale**: Authorization (Administrator only), input validation (required, at most 500 characters, no control characters), the match rules (street-level `Address`, drop `UpHierarchy` and `Low`, auto-accept only a clear `High` match, confirm otherwise), the 422 and 503 problem codes, and the 5 second deadline are all already built, tested, and verified against Azure Maps Government. Events are also Administrator-only, so the same policy applies.
- **Alternatives considered**: Moving the route to `/addresses/lookup` and keeping the old one (breaking or doubled surface, no user benefit); a generic route with both (extra code to test).

### D3. Saving the address
- **Decision**: Add a nullable `Address` (nvarchar(500)) to `Events` and to `EventInput` and `EventDetail`. The server trims it, treats blank as null, enforces the maximum length and the no-control-characters rule, and stores it. On update, the value received is the complete new value; null or blank clears it.
- **Rationale**: FR-009 and FR-011 require the validated address to be shown with the event. Storing it as informational text keeps the API simple, and linking keeps using only the coordinates (FR-013).
- **Alternatives considered**: Not storing the address (the page could not show it; spec FR-011); storing a "resolved at" time like people (nothing needs it, so it is not added).

### D4. Keeping the address honest in the form
- **Decision**: The form tracks the last validated match. The address is sent only if the address field still equals that match's standardized address. Editing latitude or longitude by hand after validating clears the address field, and editing the address text without validating again means it is not sent (and the coordinates stay as they were).
- **Rationale**: FR-009 and FR-010. The server cannot verify an address against coordinates without a second geocoding call, so the form guarantees that a saved address is one that was validated and has not been contradicted since.
- **Alternatives considered**: Server re-geocodes and compares distance on every save (extra cost and latency, plus a tolerance to choose); store the address unconditionally (could show an address that no longer matches the coordinates).

### D5. Editing existing events
- **Decision**: When editing an event that has an address, the form starts with that address as the "validated" value, so saving other changes keeps it. Editing coordinates by hand clears it. Events without an address start empty and keep their coordinates.
- **Rationale**: FR-012 and the user story 3 acceptance scenarios; no data migration or backfill is needed.
- **Alternatives considered**: Reverse-geocoding existing events to fill addresses (cost, inexact, out of scope).

### D6. Shared front-end pieces
- **Decision**: Reuse `useLookupAddress` and `AddressMatchPicker`. Move `addressErrorMessage` from `PersonFormDialog.tsx` to `components/addressErrors.ts` and import it from both forms.
- **Rationale**: Identical wording and behavior for not found, ambiguous (single-match confirm wording included), and unavailable, with one place to change it.
- **Alternatives considered**: Copying the function (drift between forms); a shared "AddressField" component for both forms (larger refactor of a working person form, not needed now).

### D7. Failure and edge behavior
- **Decision**: A failed or unavailable lookup leaves the latitude and longitude fields exactly as they were (FR-005, FR-007). A lone `Medium` or several matches show the picker, and coordinates are filled only after a choice (FR-006). Validation errors on coordinates and the 400 responses for bad addresses reuse the existing messages.
- **Rationale**: Directly matches the person behavior already verified against the real service.
- **Alternatives considered**: None needed.

### D8. Testing approach
- **Decision**: Test-first. API: validator tests for the address rules; integration tests for create and update (address stored trimmed, blank becomes null, address cleared on update, coordinates still required and range-checked, legacy events with no address unaffected, non-administrators denied); contract tests for the additive schema. Front end: component tests with Mock Service Worker for validate-then-fill, picker, error messages, hand-edit-clears-address, unvalidated-address-not-sent, legacy event edit; detail page test for the address line; Playwright flows with the fake API.
- **Rationale**: Constitution I and V. No test calls Azure Maps; the existing live smoke test already covers the service.
- **Alternatives considered**: Extra live tests for events (nothing new to verify against the service).

## Open items to confirm

1. **Coordinates typed alongside a validated address**: if an administrator validates an address and then pastes different but nearby coordinates, the address is dropped (D4). If administrators would rather keep the address in that case, the rule can be relaxed to a distance tolerance later.
2. **Endpoint path**: the shared lookup lives under `/personnel`. If a neutral path is wanted later, it should be introduced as a new route with a deprecation period for the old one.
