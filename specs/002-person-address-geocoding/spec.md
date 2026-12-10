# Feature Specification: Person Address with Automatic Location

**Feature Branch**: `002-person-address-geocoding`

**Created**: 2026-12-09

**Status**: Draft

**Input**: User description: "we need to adjust the person, where we use an address and from the address we generate the lat and log."

## User Scenarios & Testing *(mandatory)*

### User Story 1 - Enter a Person's Address and Get a Location Automatically (Priority: P1)

An administrator adds or edits a person and enters a street address instead of latitude and longitude. When the address is saved, the system determines the corresponding latitude and longitude and stores them with the person. The administrator never has to look up or type coordinates.

**Why this priority**: This replaces the current manual coordinate entry and is the core of the change. Event linking depends on every person's location being accurate.

**Independent Test**: Can be fully tested by creating a person with a known address and confirming the person is saved with an address and with coordinates that fall at that address.

**Acceptance Scenarios**:

1. **Given** an administrator is adding a person, **When** they enter a valid address and save, **Then** the person is saved with that address and with latitude and longitude derived from it.
2. **Given** an existing person with an address, **When** an administrator changes the address and saves, **Then** the latitude and longitude are recalculated to match the new address.
3. **Given** an existing person, **When** an administrator edits other details without changing the address, **Then** the stored latitude and longitude are not changed.
4. **Given** an administrator is viewing a person, **When** the person has an address, **Then** the address is displayed, and the derived coordinates are available for reference but not editable.
5. **Given** a non-administrator user, **When** they try to add or change a person's address, **Then** the action is denied.

---

### User Story 2 - Handle Addresses That Cannot Be Located (Priority: P2)

When the system cannot determine a location for an address (it is not found, is ambiguous, or the lookup is temporarily unavailable), the administrator is told clearly and no incorrect location is stored.

**Why this priority**: Bad or missing locations silently break event linking, so failures must be visible and recoverable.

**Independent Test**: Can be tested by saving a person with a nonsense address and confirming a clear message is shown and no coordinates are stored.

**Acceptance Scenarios**:

1. **Given** an administrator enters an address that cannot be found, **When** they save, **Then** the system explains that the address could not be located and asks them to correct it.
2. **Given** an address matches several places, **When** the administrator saves, **Then** the system shows the candidate matches and the administrator picks one before the person is saved.
3. **Given** the location lookup is temporarily unavailable, **When** the administrator saves, **Then** the system reports the problem and the person's existing location is left unchanged.
4. **Given** a person was saved without a located address, **When** an event is viewed, **Then** that person is listed as "location unknown".

---

### User Story 3 - Convert Existing Personnel to Addresses (Priority: P3)

Existing people who currently have only latitude and longitude continue to work. Their coordinates are preserved, and an administrator can add an address to them later, at which point the coordinates are recalculated from the address.

**Why this priority**: Protects existing data and keeps event linking working during the transition.

**Independent Test**: Can be tested by loading a person with coordinates only, confirming event linking still uses those coordinates, then adding an address and confirming coordinates update.

**Acceptance Scenarios**:

1. **Given** a person has coordinates but no address, **When** an event is created nearby, **Then** the person is linked based on the existing coordinates.
2. **Given** a person has coordinates but no address, **When** an administrator adds an address and saves, **Then** the coordinates are replaced by those derived from the address.

---

### Edge Cases

- An address is blank or whitespace only: the system treats the person as having no address and no location, and lists them as "location unknown".
- An administrator clears a person's existing address: the address and derived coordinates are both removed, and the person becomes "location unknown".
- An address is in another country: the system accepts it if it can be located, otherwise reports it as not found.
- Two people share the same address: both get the same coordinates.
- A person's address is changed after an event was created: linked personnel are recalculated when the event is next viewed or edited, as before.
- Two administrators change the same person's address at nearly the same time: the later save wins.
- An address is extremely long or contains unusual characters: the system rejects input beyond the allowed length with a clear message and handles special characters without error.

## Requirements *(mandatory)*

### Functional Requirements

- **FR-001**: Each person MUST have an optional address, and administrators MUST be able to enter, change, and clear it when adding or editing a person.
- **FR-002**: Administrators MUST NOT be required to enter latitude or longitude; the system MUST derive them from the address.
- **FR-003**: When a person is saved with a new or changed address, the system MUST determine the corresponding latitude and longitude and store them with the person.
- **FR-004**: When a person is saved without any change to the address, the system MUST NOT change the stored latitude and longitude.
- **FR-005**: If an address cannot be located, the system MUST NOT save new coordinates, MUST tell the administrator clearly that the address could not be located, and MUST let them correct it.
- **FR-006**: If an address matches multiple places, the system MUST let the administrator choose the intended match before saving.
- **FR-007**: If the location lookup is unavailable, the system MUST report the problem and MUST leave the person's existing address and coordinates unchanged.
- **FR-008**: When an address is cleared, the system MUST also clear the derived coordinates and treat the person as "location unknown".
- **FR-009**: Derived latitude and longitude MUST be viewable but MUST NOT be directly editable by users.
- **FR-010**: Event linking MUST continue to use each person's stored latitude and longitude, so personnel within an event's radius are linked as before.
- **FR-011**: People who already have coordinates but no address MUST keep those coordinates until an address is provided.
- **FR-012**: The system MUST validate address input, including a maximum length, and reject invalid input with a clear message.
- **FR-013**: Only Administrators MUST be able to add or change a person's address; address and location data MUST remain restricted to signed-in, authorized users.
- **FR-014**: The system MUST record when a person's location was last derived from their address, so stale or unlocated entries can be identified.

### Key Entities *(include if feature involves data)*

- **Person**: An individual tracked by the system. Gains an optional address as the way a location is specified. Continues to hold a latitude and longitude, now derived from the address rather than entered directly.
- **Address**: Free-form text describing where a person is located, such as a street address, city, state, and postal code.
- **Derived Location**: The latitude and longitude produced from a person's address, along with when it was last derived. Used for event linking and distance calculations.

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-001**: An administrator can add a person with an address and have a location saved without entering any coordinates, in under 1 minute.
- **SC-002**: At least 95% of well-formed street addresses are located on the first attempt in verification against a sample of real addresses.
- **SC-003**: 100% of addresses that cannot be located result in a clear message to the administrator and no incorrect coordinates being stored.
- **SC-004**: Saving a person with a new address completes and shows the result within 5 seconds in normal conditions.
- **SC-005**: 100% of existing personnel with coordinates continue to be linked to events correctly after the change.
- **SC-006**: Event linking results for people whose address was entered match results for the same people entered by coordinates, in 100% of verification checks.

## Assumptions

- The address is entered as a single free-form text field; splitting it into separate street, city, state, and postal code fields is out of scope for this version.
- Location lookup uses an external address-search service chosen during planning; sending addresses to that service is acceptable for this data.
- Addresses are primarily United States addresses, though other countries are accepted when the service can locate them.
- Only the person's location changes; an event's location is still specified as it is today, and changing it to an address is out of scope for this version.
- Existing personnel keep their coordinates and are not bulk-converted; addresses are added over time by administrators.
- Latitude and longitude are not shown for editing, but may be displayed as read-only reference values.
- Bulk import of addresses is out of scope for this version.
- Re-locating all personnel periodically (for example, when the lookup service data improves) is out of scope.
