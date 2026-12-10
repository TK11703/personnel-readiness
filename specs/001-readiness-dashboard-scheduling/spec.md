# Feature Specification: Readiness Dashboard & Event Scheduling

**Feature Branch**: `001-readiness-dashboard-scheduling`

**Created**: 2026-12-08

**Status**: Draft

**Input**: User description: "I need to build a web front end, which will be used for dashboard display, scheduling events, and keeping track of personnel readiness." Clarified: readiness has no expiration and is a Red, Yellow, or Green status; the User role may change other personnel's status values; events link to personnel within a mile radius of the event.

## User Scenarios & Testing *(mandatory)*

### User Story 1 - Track and Update Personnel Readiness (Priority: P1)

A signed-in user views the list of personnel with each person's readiness status (Red, Yellow, or Green). A user can change the status of any person, including themselves and others, and can add an optional note explaining the change. Status values do not expire; a status stays in effect until someone changes it.

**Why this priority**: Readiness tracking is the core purpose of IRMA. The dashboard and scheduling both depend on this data, so it delivers standalone value as the MVP.

**Independent Test**: Can be fully tested by signing in as a user, changing a person's status from Green to Yellow, and confirming the new status is shown everywhere the person appears and persists across sessions.

**Acceptance Scenarios**:

1. **Given** a signed-in user is viewing the personnel list, **When** they change another person's status to Red, **Then** the person is shown as Red and the change is saved.
2. **Given** a person has a status, **When** time passes with no changes, **Then** the status is unchanged (it never expires or reverts automatically).
3. **Given** a user changes a status, **When** they add a note, **Then** the note is stored with the change and visible in the person's history.
4. **Given** a person's status was changed, **When** anyone views their history, **Then** they see who changed it, the previous and new values, and when.
5. **Given** a user is not signed in, **When** they try to view or change any status, **Then** access is denied.

---

### User Story 2 - Readiness Dashboard (Priority: P2)

A signed-in user opens a dashboard that summarizes readiness across all personnel: the count of people in each of Red, Yellow, and Green, recent status changes, and upcoming events. Each summary can be drilled into to see the people behind it.

**Why this priority**: The dashboard gives at-a-glance visibility and builds on the status data from Story 1.

**Independent Test**: Can be tested by loading a known set of personnel and statuses and verifying that dashboard totals match and that drill-down lists show the expected people.

**Acceptance Scenarios**:

1. **Given** personnel exist with mixed statuses, **When** a user opens the dashboard, **Then** the Red, Yellow, and Green counts match the underlying records and sum to the total number of personnel.
2. **Given** the dashboard shows a status count, **When** the user selects it, **Then** they see the list of people with that status.
3. **Given** a status is changed, **When** the dashboard is refreshed, **Then** the counts and recent-changes list reflect the change.
4. **Given** events are scheduled, **When** the dashboard is viewed, **Then** upcoming events are listed in date order.

---

### User Story 3 - Schedule Events and Link Nearby Personnel (Priority: P3)

An administrator creates an event with a title, date and time, and location, and specifies a radius in miles. The system links the event to personnel whose recorded location is within that radius of the event location and shows each linked person's status. Administrators can edit or cancel events. All signed-in users can view events and their linked personnel.

**Why this priority**: Scheduling extends readiness data to operational planning and depends on both personnel and location data.

**Independent Test**: Can be tested by creating an event with a radius and personnel at known locations, then confirming that exactly those inside the radius are linked and their statuses are displayed.

**Acceptance Scenarios**:

1. **Given** personnel have recorded locations, **When** an administrator creates an event with a location and radius in miles, **Then** all personnel within that radius are linked and those outside it are not.
2. **Given** an event has linked personnel, **When** a user views the event, **Then** each linked person's current status is shown and Red personnel are highlighted.
3. **Given** an existing event, **When** an administrator changes its location or radius, **Then** the linked personnel are recalculated.
4. **Given** a person has no recorded location, **When** an event is created, **Then** that person is not linked and is listed as "location unknown".
5. **Given** an event is cancelled, **When** the calendar is viewed, **Then** the event is shown as cancelled and no longer counted as upcoming.
6. **Given** a user views the calendar, **When** they choose a date range, **Then** all events in that range are shown.
7. **Given** a signed-in user who is not an administrator, **When** they try to create, edit, or cancel an event, **Then** the action is denied.

---

### Edge Cases

- A person's status is changed by two users at nearly the same time: the later change wins and both changes appear in the history.
- A person's location changes after an event is created: linked personnel are recalculated when the event is next viewed or edited.
- A person sits exactly on the radius boundary: they are included (distance less than or equal to the radius).
- An event is created with a radius of zero or a negative value, or an end time before the start time: the system rejects it with a clear message.
- Two events overlap in time for the same linked person: both events display and the overlap is flagged.
- A new person is added without a status: the system assigns Green by default, and the change history records the initial value.
- The dashboard has no data yet: an empty state explains how to add personnel.
- A user's session expires while editing: unsaved changes are not silently lost and the user is prompted to sign in again.

## Requirements *(mandatory)*

### Functional Requirements

- **FR-001**: System MUST require users to sign in and MUST support two roles: User and Administrator.
- **FR-002**: Each person MUST have exactly one readiness status, which is one of Red, Yellow, or Green, and a newly added person MUST default to Green unless another status is chosen.
- **FR-003**: Readiness statuses MUST NOT expire or change automatically; a status stays in effect until a user changes it.
- **FR-004**: Users and Administrators MUST be able to change the readiness status of any person, including others, and optionally attach a note.
- **FR-005**: System MUST record every status change with who made it, the previous and new values, any note, and when, and this history MUST be viewable.
- **FR-006**: Administrators MUST be able to add, edit, and remove personnel records, including each person's recorded location.
- **FR-007**: System MUST provide a dashboard showing the count of personnel in each status, recent status changes, and upcoming events.
- **FR-008**: Dashboard summaries MUST allow drill-down to the underlying personnel.
- **FR-009**: Administrators MUST be able to create, edit, and cancel events with a title, date and time, location, and radius in miles.
- **FR-010**: System MUST link to an event all personnel whose recorded location is within the event's radius of the event location, and MUST NOT link those outside it.
- **FR-011**: System MUST show each linked person's current status on the event and highlight those who are Red.
- **FR-012**: System MUST list personnel with no recorded location separately on an event so they can be resolved.
- **FR-013**: System MUST display events in a calendar view that can be filtered by date range.
- **FR-014**: System MUST validate required fields and reject invalid input (such as a non-positive radius or an end time before the start time) with clear messages.
- **FR-015**: Non-administrator users MUST NOT be able to create, edit, or cancel events, or add, edit, or remove personnel records.
- **FR-016**: System MUST restrict personnel, location, and readiness data to signed-in, authorized users only.

### Key Entities *(include if feature involves data)*

- **Person**: An individual tracked by the system. Has identity details, a recorded location, a role (User or Administrator), and a current readiness status.
- **Readiness Status**: The current state of a person: Red, Yellow, or Green. Has no expiration.
- **Status Change**: A record of a status update, including the person, previous and new status, optional note, who made the change, and when.
- **Event**: A scheduled occurrence. Has a title, date and time, location, radius in miles, and an active or cancelled state. The location is always latitude and longitude; an event can also keep the address it was validated from (see [003-event-address-geocoding](../003-event-address-geocoding/spec.md)).
- **Event Link**: The association of a person to an event based on proximity. Reflects the person's current status when viewed.

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-001**: A user can find a person and change their status in under 30 seconds.
- **SC-002**: The dashboard displays current readiness counts within 3 seconds for up to 5,000 personnel.
- **SC-003**: Dashboard counts match the underlying records in 100% of verification checks.
- **SC-004**: 100% of personnel with a recorded location inside an event's radius are linked to it, and 0% of those outside it are linked, in verification against a known test set.
- **SC-005**: An administrator can create an event and see its linked personnel and their statuses in under 2 minutes.
- **SC-006**: 90% of first-time users complete changing a status and viewing an event without assistance.
- **SC-007**: Every status change is traceable to a user and time in 100% of audit spot checks.

## Assumptions

- Users are authenticated through the organization's existing identity system; no separate account management is built here.
- The role previously described as "individual" is the User role. Users can view all personnel and change any person's status, but cannot manage personnel records or events.
- Administrators have all User abilities plus management of personnel records, locations, and events.
- Personnel records and locations are stored in a new IRMA database that starts empty; personnel are added through the application.
- Each person has a single current recorded location (for example, a home or duty-station location) maintained by an administrator or an existing data source. Since feature 002 (`specs/002-person-address-geocoding`), administrators enter an address and the system derives the latitude and longitude from it.
- Distance is measured in miles as a straight-line distance between the person's location and the event location.
- The status is set manually; no rules automatically derive Red, Yellow, or Green from other data, and the meaning of each color is defined by the organization.
- Medical and administrative detail tracking behind a status is out of scope for this version.
- Notifications (email or push) for status changes and new events are out of scope for this version.
- The interface targets modern desktop browsers; native mobile apps are out of scope, though the layout should remain usable on tablets.
