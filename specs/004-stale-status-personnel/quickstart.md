# Quickstart: Stale Status Personnel List

Run and validation guide. Contract changes are in [contracts/openapi.yaml](contracts/openapi.yaml); the rule and setting are in [data-model.md](data-model.md). Everything in the [001 quickstart](../001-readiness-dashboard-scheduling/quickstart.md) (Entra registrations, local secrets, running with Aspire) still applies. This feature adds no new Azure resources, secrets, or migrations.

## Prerequisites

- IRMA running locally through the AppHost, signed in as a `User` or `Administrator`
- A way to set people's dates for testing: the automated tests control time with a fake clock; by hand, either seed people and then lower the threshold, or run with `StatusFreshness__StaleAfterMonths=1` and set the clock-sensitive data in the database (see scenario notes)

## Setting

| Where | How |
|-------|-----|
| Default | `StatusFreshness:StaleAfterMonths` is `3` in `src/Irma.Api/appsettings.json` |
| Local override | Environment variable `StatusFreshness__StaleAfterMonths`, or API user secrets |
| Azure | `azd env set STATUS_STALE_AFTER_MONTHS <n>` then `azd deploy` (emitted as `StatusFreshness__StaleAfterMonths` on the API container app) |

A value that is not a whole number from 1 to 120 stops the API at startup. A change takes effect after the API restarts.

## Validation scenarios

| # | Scenario | Expected outcome | Spec reference |
|---|----------|------------------|----------------|
| 1 | Person last updated 4 months ago, another 2 weeks ago; open `/personnel/stale` | Only the 4-month person is listed, with status and last update date | FR-001, FR-002, FR-003 |
| 2 | Several stale people | Oldest last update first | FR-004 |
| 3 | A person added 4 months ago who never changed status | Listed, with the add date as their last update | FR-001 |
| 4 | Update a stale person's status (including to the same status) | They disappear from the list and from the dashboard on the next load | FR-006, FR-008 |
| 5 | Edit a stale person's name or address | They remain stale | FR-007 |
| 6 | Remove (deactivate) a stale person | Not listed, not counted | FR-005 |
| 7 | Last update exactly at the cutoff | Not listed | Edge case |
| 8 | Dashboard with a Red person updated last week and a Green person last updated 5 months ago | "Needs attention" lists the Green person, not the Red one | FR-009, FR-009a |
| 9 | More stale people than the preview shows | Six longest-overdue are shown and "All N not updated in 3 months" opens `/personnel/stale` with the same total | FR-009, SC-002 |
| 10 | No stale people | The "Needs attention" section is not shown; the stale page shows an empty-state message | FR-009, FR-011 |
| 11 | Filter the stale page to Red, then clear it | Only stale Red people, then everyone stale | FR-010 |
| 12 | Set `StatusFreshness__StaleAfterMonths=1` and restart | The lists and the dashboard text use "1 month" and the results change accordingly | FR-002a |
| 13 | Set `StatusFreshness__StaleAfterMonths=0` and start the API | Startup fails with a clear configuration error | FR-002a |
| 14 | Call `GET /api/v1/personnel/stale` with no token | 401 | FR-012, SC-005 |
| 15 | Red tally on the dashboard | Still opens the personnel list filtered to Red | FR-009a |

Scenarios 1-14 are covered by automated tests (unit, integration with a fake clock, contract, component, and Playwright flows with the fake API); run 8, 9, and 12 by hand against a local database before release.

## Run the tests

From `irma/` unless noted:

- API (unit, integration with a SQL Server container, contract): `dotnet test tests/Irma.Api.Tests`
- Front end in `src/Irma.Web`: `npm test`, `npm run lint`, `npm run format:check`, `npx tsc -b`, `npm run e2e`
- After merging the contract changes into `specs/001-readiness-dashboard-scheduling/contracts/openapi.yaml`, regenerate API types with `npm run gen:api` in `src/Irma.Web` (CI fails if `src/api/schema.d.ts` is stale)

Tests are written first and must fail before the implementation that satisfies them (constitution principle I).

## Deploy to Azure

No migration step is needed. Optionally set `STATUS_STALE_AFTER_MONTHS` (default 3) before `azd deploy`.
