<!--
Sync Impact Report
Version change: (template) → 1.0.0
Modified principles: none renamed (initial adoption)
Added sections: Core Principles I-V, Technology & Hosting Constraints, Development Workflow & Quality Gates, Governance
Removed sections: none
Follow-up TODOs: none
-->
# IRMA Constitution

## Core Principles

### I. Test-First (NON-NEGOTIABLE)
Tests MUST be written before implementation and MUST fail before the code that satisfies them
is written (Red-Green-Refactor). API changes MUST have xUnit tests; React components and hooks
MUST have tests covering user-visible behavior. A change without a corresponding failing-then-
passing test MUST NOT be merged. Rationale: tests written first define behavior and prevent
regressions.

### II. Security & Least Privilege
All API endpoints MUST require authentication and authorization unless explicitly documented as
public. Services, managed identities, and database accounts MUST be granted only the minimum
permissions needed. Secrets MUST NOT be committed or hard-coded; they MUST come from Azure Key
Vault or managed identity. All input MUST be validated at the API boundary, and SQL access MUST
use parameterized queries or an ORM. Code MUST be free of OWASP Top 10 vulnerabilities.

### III. Simplicity (YAGNI)
Build only what current requirements demand. New abstractions, layers, libraries, or services
MUST be justified by a present need and recorded in the plan's complexity tracking. Prefer the
simplest solution that works with the standard React and ASP.NET Core toolset.

### IV. Clear Frontend/API Contract
The React front end and the C# API MUST communicate only through a documented HTTP API
(OpenAPI). The front end MUST NOT access the database directly. Breaking API changes MUST be
versioned and called out in the plan. Business rules MUST live in the API, not the client.

### V. Data Integrity & Controlled Schema Change
MSSQL is the system of record. Schema changes MUST be made through versioned, reviewable
migrations and MUST NOT be applied manually to shared environments. Non-trivial data access
MUST be covered by integration tests against a real SQL Server instance (or container).

## Technology & Hosting Constraints

- Front end: React (TypeScript preferred).
- API: C# on current supported .NET (ASP.NET Core).
- Data: Microsoft SQL Server (MSSQL), including Azure SQL where applicable.
- Hosting: Microsoft Azure. Infrastructure MUST be defined as code (Bicep or Terraform) and
  deployed through a repeatable pipeline.
- Environment configuration MUST be externalized; no environment-specific values in source.

## Development Workflow & Quality Gates

- All changes MUST go through pull requests with at least one review.
- A PR MUST pass build, lint, and all tests before merge.
- Reviewers MUST verify compliance with this constitution; any deviation MUST be justified in
  the PR or plan.
- Features follow the Spec Kit flow: specify, plan, tasks, implement.

## Governance

This constitution supersedes other practices. Amendments require a documented change to this
file, review approval, and a version bump per semantic versioning: MAJOR for backward-
incompatible principle removals or redefinitions, MINOR for new principles or materially expanded
guidance, PATCH for clarifications. All plans and PRs MUST include a constitution compliance
check, and complexity violations MUST be justified.

**Version**: 1.0.0 | **Ratified**: 2026-12-08 | **Last Amended**: 2026-12-08
