# Feature Specification: Event Address Lookup for Coordinates

**Feature Branch**: `003-event-address-geocoding`

**Created**: 2026-12-09

**Status**: Draft

**Input**: User description: "I need to make a similar change to the event form. Right now the event only accepts a lat and long, but I need an address in there similar to the way a person address was completed." Clarified during planning: an administrator either enters latitude and longitude directly, or enters an address and validates it to get the coordinates. Either way latitude and longitude are required, and the existing address lookup used for people is reused.

## User Scenarios & Testing *(mandatory)*

### User Story 1 - Get an Event's Coordinates from an Address (Priority: P1)

An administrator creating or editing an event can type an address and validate it. The system finds the location, shows the matched address, and fills in the event's latitude and longitude. The administrator can still skip the address entirely and type the coordinates directly. Either way, latitude and longitude must be present before the event can be saved, and linking of nearby personnel works exactly as before.

**Why this priority**: Administrators usually know an address, not coordinates. Looking up coordinates by hand is the slowest and most error-prone step of creating an event.

**Independent Test**: Can be fully tested by opening the event form, entering a known address, validating it, and confirming the latitude and longitude fields are filled with values at that address and the event saves and links the expected personnel.

**Acceptance Scenarios**:

1. **Given** an administrator is creating an event, **When** they enter an address and validate it, **Then** the matched address is shown and the latitude and longitude fields are filled with the location of that address.
2. **Given** the coordinates were filled from a validated address, **When** the administrator saves the event, **Then** the event is saved with those coordinates and with that address, and nearby personnel are linked.
3. **Given** an administrator knows the coordinates, **When** they enter latitude and longitude directly without an address, **Then** the event saves as it does today.
4. **Given** latitude or longitude is missing, **When** the administrator tries to save, **Then** the event is rejected with a clear message, even if an address was typed but not validated.
5. **Given** the administrator validates an address, **When** they have not saved yet, **Then** nothing is saved; validation only fills in the form.
6. **Given** a non-administrator user, **When** they try to create or edit an event, **Then** the action is denied.

---

### User Story 2 - Handle Addresses That Cannot Be Located (Priority: P2)

When the system cannot determine a single location for an address (not found, unclear or several matches, or the lookup is temporarily unavailable), the administrator is told clearly what to do, and the coordinates already on the form are not changed. The administrator can still type coordinates by hand.

**Why this priority**: A failed lookup must never silently put an event in the wrong place.

**Independent Test**: Can be tested by validating a nonsense address and confirming a clear message appears and the coordinate fields stay as they were.

**Acceptance Scenarios**:

1. **Given** an administrator validates an address that cannot be found, **When** the lookup finishes, **Then** a clear "could not be located" message is shown and the coordinate fields are unchanged.
2. **Given** an address matches several places, or one match that is not clearly correct, **When** the administrator validates it, **Then** the candidate matches are listed and the coordinates are filled only after the administrator chooses one.
3. **Given** the lookup is temporarily unavailable, **When** the administrator validates an address, **Then** the system reports the problem, the coordinate fields are unchanged, and the administrator can still enter coordinates directly.

---

### User Story 3 - See the Address on Events and Keep Existing Events Working (Priority: P3)

An event that was saved with a validated address shows that address. Events created before this change, which have only coordinates, keep working and can be edited without losing their coordinates. If an administrator edits the coordinates by hand after validating an address, the address is dropped so an address is never shown that no longer matches the coordinates.

**Why this priority**: Keeps the data honest and protects existing events during the transition.

**Independent Test**: Can be tested by opening an existing coordinates-only event (still links personnel, editable), then saving a new event from a validated address and confirming its address is shown, then editing its coordinates by hand and confirming the address is removed.

**Acceptance Scenarios**:

1. **Given** an event has a saved address, **When** it is viewed, **Then** the address is shown with the coordinates.
2. **Given** an event has only coordinates, **When** it is viewed or edited, **Then** it still links nearby personnel, shows no address, and its coordinates are kept.
3. **Given** an administrator validated an address on the form, **When** they then change the latitude or longitude by hand, **Then** the address is cleared from the form and is not saved.
4. **Given** an administrator typed an address but changed it after validating, **When** they save, **Then** the unvalidated address text is not saved.

---

### Edge Cases

- The address field is empty or whitespace: no lookup is made and the validate action is not available.
- An address is outside the United States: it is accepted if the system can locate it, otherwise reported as not found.
- A very long address or one with unusual characters: input beyond the allowed length is rejected with a clear message and special characters are handled without error.
- Coordinates are out of range or only one is provided: rejected with the existing messages, whether or not an address was used.
- An event's coordinates or radius change after personnel were linked: links are recalculated when the event is next viewed, as before.
- The administrator validates an address, then validates a different one: the form shows the latest result only.
- Editing an existing event that has an address and changing only its title: the address and coordinates are kept.
- A cancelled event is edited: it follows the same rules as any other event.

## Requirements *(mandatory)*

### Functional Requirements

- **FR-001**: An event MUST always have latitude and longitude, supplied either by entering them directly or by validating an address; an event MUST NOT be saved without both.
- **FR-002**: The event form MUST offer an optional address field and a way to validate it.
- **FR-003**: Validating an address MUST show the matched address and fill the event's latitude and longitude with its location.
- **FR-004**: Validating an address MUST NOT save the event.
- **FR-005**: If an address cannot be located, the system MUST tell the administrator clearly and MUST NOT change the coordinate fields.
- **FR-006**: If an address matches several places, or one match that is not clearly correct, the system MUST list the candidates and MUST fill the coordinates only after the administrator chooses one.
- **FR-007**: If the lookup is unavailable, the system MUST report it, MUST NOT change the coordinate fields, and MUST still let the administrator enter coordinates directly.
- **FR-008**: Latitude and longitude validation (both required, latitude -90 to 90, longitude -180 to 180) MUST be unchanged and MUST apply however the coordinates were supplied.
- **FR-009**: The event MUST store the validated address only when the address text still equals the most recently validated match; unvalidated address text MUST NOT be saved.
- **FR-010**: If the administrator changes latitude or longitude by hand after validating an address, the system MUST drop the address so that a saved address always agrees with the coordinates it supplied.
- **FR-011**: An event's saved address, if any, MUST be shown when the event is viewed.
- **FR-012**: Existing events that have coordinates and no address MUST keep their coordinates, MUST continue to link personnel, and MUST remain editable.
- **FR-013**: Event linking MUST continue to use the event's latitude, longitude, and radius exactly as before.
- **FR-014**: The address lookup MUST be the same lookup that people use, with the same rules for what counts as a clear match and when confirmation is needed.
- **FR-015**: Only Administrators MUST be able to use the address lookup or create and change events; event and location data MUST remain restricted to signed-in, authorized users.
- **FR-016**: The system MUST validate address input, including a maximum length, and reject invalid input with a clear message.
- **FR-017**: The optional place name (a free-text label for display) MUST remain available and independent of the address.

### Key Entities *(include if feature involves data)*

- **Event**: A scheduled occurrence. Keeps its required latitude and longitude, radius, optional place name, and active or cancelled state. Gains an optional validated address.
- **Address**: Free-form text describing where an event takes place. Saved with an event only when it was validated and still matches.
- **Address Match**: The result of validating an address: the standardized address and its latitude and longitude, shown to the administrator and used to fill the form. Not stored by itself.

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-001**: An administrator can create an event from an address, without typing coordinates, in under 2 minutes.
- **SC-002**: At least 95% of well-formed street addresses are located on the first attempt in verification against a sample of real addresses.
- **SC-003**: 100% of addresses that cannot be located, or that need confirmation, produce a clear message and leave the coordinate fields unchanged.
- **SC-004**: Validating an address shows its result within 5 seconds in normal conditions.
- **SC-005**: 100% of existing events with coordinates continue to link the correct personnel after the change.
- **SC-006**: Personnel linked to an event whose coordinates came from a validated address match the people within the radius of that address in 100% of verification checks.

## Assumptions

- The address lookup built for people (feature 002) is reused as is: one free-form address field, the same lookup service, the same match rules, and the same confirmation step.
- Coordinates remain directly editable by administrators; unlike a person's location, an event's coordinates may be entered by hand.
- The saved address is informational. The coordinates, not the address, decide which personnel are linked.
- Once coordinates are edited by hand after a validation, the address is treated as no longer applicable and is dropped (FR-010).
- Addresses are primarily United States addresses, though other countries are accepted when the service can locate them.
- Existing events are not bulk-converted; addresses are added over time as events are edited.
- The address is a single field; splitting it into separate street, city, state, and postal code fields is out of scope.
- Bulk import of events or addresses is out of scope.
- Sending event addresses to the lookup service is acceptable for this data.
