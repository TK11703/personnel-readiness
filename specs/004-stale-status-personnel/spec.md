# Feature Specification: Stale Status Personnel List

**Feature Branch**: `004-stale-status-personnel`

**Created**: 2026-12-10

**Status**: Draft

**Input**: User description: "I want to be able to track or get a list of personnel that have not updated their status in 3 months."

## User Scenarios & Testing *(mandatory)*

### User Story 1 - See who has gone stale (Priority: P1)

A signed-in user opens a view of personnel whose readiness status has not been updated in the last 3 months. The list shows each person's name, current status, and the date of their most recent status update, ordered with the longest-overdue people first. This lets the user see at a glance whose recorded readiness can no longer be trusted.

**Why this priority**: This is the core request. A list of out-of-date personnel is the minimum useful slice and can ship on its own.

**Independent Test**: Seed people with a mix of recent and old status updates, open the view, and confirm only people whose last update is more than 3 months ago are listed, longest-overdue first.

**Acceptance Scenarios**:

1. **Given** a person whose last status update was 4 months ago and a person whose last update was 2 weeks ago, **When** the user opens the stale list, **Then** only the first person is shown, with their current status and last update date.
2. **Given** several stale people, **When** the list is shown, **Then** the person with the oldest last update appears first.
3. **Given** every active person has updated within the last 3 months, **When** the user opens the stale list, **Then** an empty-state message says no one is overdue.
4. **Given** a person who was added more than 3 months ago and has never changed their status, **When** the stale list is shown, **Then** that person is listed, with the date they were added as their last update.
5. **Given** a stale person, **When** their status is updated, **Then** they no longer appear in the stale list.

---

### User Story 2 - "Needs attention" on the dashboard shows stale personnel (Priority: P2)

The "Needs attention" section of the readiness dashboard, which today lists people whose status is Red, instead lists the stale personnel from Story 1 (longest-overdue first, a short preview), with the total number of stale people and a link to the full stale list. The "Needs attention" heading is kept. People who are Red but have a recent update are no longer listed there; Red people remain visible through the Red tally and the personnel list filtered to Red.

**Why this priority**: Tracking is part of the request, but the list in Story 1 already delivers the core value. Surfacing it on the dashboard makes it part of the daily view.

**Independent Test**: Seed a mix of Red, Yellow, and Green people with recent and old updates, open the dashboard, and confirm "Needs attention" lists exactly the stale people, regardless of status, and that its link opens the full list.

**Acceptance Scenarios**:

1. **Given** a Red person updated last week and a Green person last updated 5 months ago, **When** the user views the dashboard, **Then** "Needs attention" lists the Green person and not the Red person.
2. **Given** more stale people than fit in the dashboard preview, **When** the user views the dashboard, **Then** the preview shows the longest-overdue people and a link showing the total opens the full stale list.
3. **Given** no one is stale, **When** the user views the dashboard, **Then** the "Needs attention" section is not shown.
4. **Given** a stale person's status is updated, **When** the dashboard is viewed again, **Then** that person no longer appears in "Needs attention".

---

### User Story 3 - Narrow the list by status (Priority: P3)

The user filters the stale list by current status (Red, Yellow, Green), for example to focus on people last recorded as Red who have not been updated since.

**Why this priority**: Helpful for prioritizing follow-up, but not required for the list to be useful.

**Independent Test**: With stale people in all three statuses, apply each status filter and confirm only matching people remain, and that clearing the filter restores the full list.

**Acceptance Scenarios**:

1. **Given** stale people with Red, Yellow, and Green statuses, **When** the user filters to Red, **Then** only stale people currently Red are shown.
2. **Given** a filter is applied, **When** the user clears it, **Then** all stale people are shown again.

---

### Edge Cases

- A person is deactivated (removed): they are excluded from the stale list and count.
- A person's last update was exactly 3 months ago: they are not yet stale; they become stale once more than 3 months have passed.
- A user "updates" a status to the same value it already has: this counts as a status update and resets the person's stale clock.
- A person added less than 3 months ago who has never changed status: not stale; their add date is their last update.
- Changes to a person's other details (name, email, address) do not count as a status update.
- A very large number of stale people: the list stays usable and loads in a reasonable time.

## Requirements *(mandatory)*

### Functional Requirements

- **FR-001**: System MUST determine each active person's last status update date as the date of their most recent recorded status update, or the date they were added if they have never updated their status.
- **FR-002**: System MUST treat an active person as stale when their last status update date is more than the configured threshold (3 months by default) before the current date.
- **FR-002a**: The threshold MUST be an application setting that a deployer can change without a code change, MUST default to 3 months, and MUST be rejected at startup if it is not a whole number of months of at least 1. The stale list, the dashboard, and any text that mentions the period MUST all use the configured value.
- **FR-003**: System MUST provide signed-in users with a list of all stale personnel showing name, current status, last status update date, and how long ago that was.
- **FR-004**: System MUST order the stale list with the longest-overdue person first.
- **FR-005**: System MUST exclude deactivated people from the stale list and count.
- **FR-006**: System MUST count a status update to the same value as the current status as a status update for staleness purposes.
- **FR-007**: System MUST NOT treat edits to non-status details (name, email, address) as status updates.
- **FR-008**: System MUST remove a person from the stale list as soon as their status is updated.
- **FR-009**: System MUST show stale personnel, rather than Red personnel, in the dashboard's "Needs attention" section: a preview of the longest-overdue people with each person's last update date, the total number of stale people, and a link to the full stale list. The section MUST be hidden when no one is stale.
- **FR-009a**: The dashboard's "Needs attention" section MUST include stale people of every status, and MUST NOT include a person only because their status is Red.
- **FR-010**: System MUST let users filter the stale list by current status.
- **FR-011**: System MUST show a clear empty state when no personnel are stale.
- **FR-012**: System MUST make the stale list and count available to the same signed-in users who can view the dashboard and personnel, and MUST NOT expose them to unauthenticated users.
- **FR-013**: System MUST let a user open a stale person's record from the list to update their status.

### Key Entities *(include if feature involves data)*

- **Person**: A member of the personnel roster with a current readiness status and an active/inactive flag. Becomes "stale" based on how long ago their status was last updated.
- **Status Update**: A recorded status change for a person, including the date it was made. The most recent one defines the person's last status update date.
- **Stale Personnel List**: The set of active people whose last status update is more than 3 months old, with each person's current status and last update date.

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-001**: A user can find the full list of stale personnel in under 30 seconds from opening the application.
- **SC-002**: The stale list and the dashboard's "Needs attention" total agree with each other 100% of the time, and match each person's actual last status update date.
- **SC-003**: After a stale person's status is updated, they no longer appear in the stale list or count the next time it is viewed.
- **SC-004**: The stale list displays within 3 seconds for a roster of at least 5,000 people.
- **SC-005**: Unauthenticated users can never view the stale list or count.

## Assumptions

- The threshold is counted in whole calendar months before today and is read from an application setting that defaults to 3; a change takes effect after the application restarts. Editing it from within the application's screens is out of scope.
- Status updates are tracked through the existing status history, and a person with no updates is measured from the date they were added.
- Only active personnel are considered; deactivated people are never stale.
- Any signed-in user who can view the dashboard can view the stale list; no new role is introduced.
- Automatic reminders, notifications, or emails to stale personnel or their supervisors are out of scope.
- Exporting the list (CSV or similar) is out of scope for this version.
- Stale personnel are not automatically assigned a different status; status continues to change only when a user updates it.
