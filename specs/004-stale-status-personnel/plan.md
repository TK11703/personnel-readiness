# Implementation Plan: Stale Status Personnel List

**Branch**: `004-stale-status-personnel` | **Date**: 2026-12-10 | **Spec**: [spec.md](spec.md)

**Input**: Feature specification from `/specs/004-stale-status-personnel/spec.md`, plus planning input: the dashboard's "Needs attention" list (today: people whose status is Red) should instead list the people who have not updated their status within the threshold, keeping the "Needs attention" heading; the 3 month threshold must be an application setting.

## Summary

Add a "stale" rule to the API: an active person is stale when the time of their most recent status change (or, if there is none, the time they were added) is earlier than `now - N months`, where `N` comes from a new application setting (`StatusFreshness:StaleAfterMonths`, default 3, validated at startup). One shared query produces the stale people, longest-overdue first. It feeds two places:

1. The dashboard response gains a `needsAttention` block (threshold, total, and the six longest-overdue people), and the dashboard's "Needs attention" section switches from a Red-status personnel query to that block. Its "All N" link goes to a new page.
2. A new `GET /api/v1/personnel/stale` endpoint (optional status filter, paged) backs a new "Not updated" page listing every stale person.

No database change: the date comes from the existing append-only `StatusChanges` history (every person already has an initial row), and the existing `(PersonId, ChangedAt desc)` index serves the lookup. Person's `UpdatedAt` is deliberately not used, because name, email, and address edits also change it. The threshold ships in `appsettings.json` and can be overridden by environment variable (`StatusFreshness__StaleAfterMonths`), which the Bicep deployment passes to the API container app.

## Technical Context

**Language/Version**: C# on .NET 10; TypeScript 5.x on Node 22 (unchanged)

**Primary Dependencies**: Existing stack only (ASP.NET Core minimal APIs, EF Core SQL Server, FluentValidation, React 19, TanStack Query, React Router). The options pattern (`IOptions` with data-annotation validation and `ValidateOnStart`) is part of ASP.NET Core; no new packages.

**Storage**: Microsoft SQL Server. No schema change and no migration. Reads `People` and `StatusChanges`.

**Testing**: xUnit unit tests for the options validation and the cutoff rule; integration tests (`WebApplicationFactory`, Testcontainers SQL Server, fake `TimeProvider`) for the stale query, the dashboard block, the stale endpoint, and the setting; OpenAPI contract tests; Vitest, React Testing Library and Mock Service Worker for the dashboard section and the stale page; Playwright flows against the fake API

**Target Platform**: Linux containers on Azure Container Apps (unchanged); modern desktop browsers

**Project Type**: Web application (React front end + C# API + Aspire AppHost), existing

**Performance Goals**: Dashboard and stale list under 3 seconds at 5,000 personnel (SC-004), same bar as the existing dashboard

**Constraints**: Endpoints require sign-in (any User or Administrator, existing reads policy); no new role; "now" always comes from the injected `TimeProvider` so tests control time; the threshold is validated at startup (whole months, at least 1, at most 120); the front end never computes staleness, it only displays what the API returns

**Scale/Scope**: About 5,000 personnel; one new endpoint, one extended endpoint, one new page, one edited dashboard section

## Constitution Check

*GATE: Must pass before Phase 0 research. Re-check after Phase 1 design.*

| Principle | Status | How the plan satisfies it |
|-----------|--------|---------------------------|
| I. Test-First | Pass | Tasks order failing tests first: options/cutoff unit tests, stale query and endpoint integration tests, dashboard integration test, contract tests, dashboard and stale-page component tests, e2e (see [quickstart.md](quickstart.md)) |
| II. Security & Least Privilege | Pass | New endpoint uses the same authenticated User or Administrator read policy as the other personnel reads; no new credentials; query parameters validated at the API boundary (status enum, page and page size clamped); EF Core parameterized queries; configuration holds no secret |
| III. Simplicity (YAGNI) | Pass | One shared query used by both the dashboard and the list; no new table, column, job, cache, or notification. The threshold is a single integer setting. Complexity Tracking is empty |
| IV. Clear Frontend/API Contract | Pass | HTTP only; additive contract change in [contracts/openapi.yaml](contracts/openapi.yaml) (`needsAttention` on `Dashboard`, new `listStalePersonnel` operation); the rule lives in the API; contract version 1.4.0, no breaking change to existing fields |
| V. Data Integrity & Schema Change | Pass | No schema change. Integration tests run on real SQL Server |
| Tech & Hosting constraints | Pass | Setting externalized as configuration and environment variable; Bicep passes it as a container app environment variable; nothing environment-specific in source |

**Post-design re-check (after Phase 1)**: Pass. The design adds no projects, packages, tables, jobs, or Azure resources.

## Project Structure

### Documentation (this feature)

```text
specs/004-stale-status-personnel/
├── plan.md              # This file (/speckit-plan command output)
├── research.md          # Phase 0 output
├── data-model.md        # Phase 1 output
├── quickstart.md        # Phase 1 output
├── contracts/
│   └── openapi.yaml     # Phase 1 output (changes to the shared contract)
├── checklists/
│   └── requirements.md
└── tasks.md             # Phase 2 output (/speckit-tasks command - NOT created by /speckit-plan)
```

### Source Code (repository root: `irma/`)

```text
src/
├── Irma.Api/
│   ├── appsettings.json                      # + "StatusFreshness": { "StaleAfterMonths": 3 }
│   ├── Program.cs                            # bind and validate StatusFreshnessOptions
│   ├── Endpoints/PersonnelEndpoints.cs       # + GET /personnel/stale
│   └── Features/
│       ├── Freshness/                        # NEW
│       │   ├── StatusFreshnessOptions.cs     # setting + validation
│       │   ├── StalePersonnelQuery.cs        # shared query (cutoff, last update, ordering)
│       │   └── StalePersonnelHandler.cs      # GET /personnel/stale
│       └── Dashboard/
│           ├── DashboardDtos.cs              # + NeedsAttention block
│           └── DashboardQuery.cs             # + call StalePersonnelQuery
└── Irma.Web/src/
    ├── api/                                  # regenerated schema.d.ts, + stale.ts hook
    ├── pages/
    │   ├── DashboardPage.tsx                 # NeedsAttention uses dashboard.needsAttention
    │   └── StalePersonnelPage.tsx            # NEW, route /personnel/stale with status filter
    └── App routes + navigation entry

infra/
├── main.bicep, main.parameters.json          # + statusStaleAfterMonths (default 3)
└── resources.bicep                           # + StatusFreshness__StaleAfterMonths env var on the API

tests/Irma.Api.Tests/
├── Unit/                                     # options validation, cutoff rule
├── Integration/                              # stale query, endpoint, dashboard block, setting
└── Contract/                                 # schema conformance
```

Front end tests live beside the code (`*.test.tsx`); Playwright specs in `src/Irma.Web/e2e/`.

**Structure Decision**: Existing web application layout. A small `Features/Freshness` folder follows the existing feature-folder convention (`Features/Personnel`, `Features/Dashboard`, `Features/Geocoding`) and holds the one query that both the dashboard and the list share, so the two can never disagree (SC-002).

## Key Design Decisions (detail in [research.md](research.md))

1. **Definition of "updated"**: the latest `StatusChange.ChangedAt` for the person (a same-status resubmission counts because it writes a row), falling back to `Person.CreatedAt` if no row exists. `Person.UpdatedAt` is not used.
2. **Setting**: section `StatusFreshness`, key `StaleAfterMonths`, integer, default 3, range 1 to 120, validated on start. Read once at startup (a change requires a restart).
3. **Cutoff**: `now.AddMonths(-StaleAfterMonths)` computed in the API from `TimeProvider`; stale means last update strictly earlier than the cutoff.
4. **Dashboard shape**: `needsAttention` block `{ thresholdMonths, total, items[] }` (items capped at 6, same as today's list) so the front end needs no second call and no threshold of its own.
5. **Full list**: a dedicated `GET /personnel/stale` (status filter, paging) rather than a flag on `GET /personnel`, because it returns a different item shape (last update date) and a different sort.
6. **Red people**: no longer listed in "Needs attention" unless stale. They stay reachable via the Red tally (`/personnel?status=Red`), unchanged.
7. **Front end**: the section keeps its heading and styling, hides when `total` is 0, shows each person with status badge and last-update date, and links to the new page.

## Complexity Tracking

No constitution violations to justify.
