# Local Preview — SQL Asset and Legacy Host Verification

Date: 2026-12-02

This note supplements `LOCAL_PREVIEW_REPOSITORY_DISCOVERY_AND_BLOCKERS.md`.

## Additional verified finding

The legacy WPF compatibility project
`src/Monarch.Desktop/Monarch.Desktop.Net8.Compatibility.csproj`
declares six linked SQL content assets and copies them to its output directory:

- `database/ledger-storage.sql`
- `database/security.sql`
- `database/tenancy.sql`
- `database/tenant-accounting.sql`
- `database/commercial-data.sql`
- `database/inventory-valuation.sql`

The referenced project-relative directory is
`postgresql-overlay/monarch_erp_mvp/database/`.

A recursive Git tree inspection of the current Local Preview branch found only
`database/postgresql/001_central_tenancy.sql` under that database directory.
None of the six SQLite assets declared by the WPF project are tracked there.

This means the legacy compatibility WPF project also has unresolved build/content
dependencies; it is not a safe ready-made Local Preview host until the missing
assets are recovered and verified. Do not assume those files are generated at
build time.

## Consequences

- Do not create a new Local Preview installer yet.
- Do not author a guessed replacement schema from table names alone.
- Recover the six schema assets from the repository's history or an authoritative
  user-provided source, then compare each schema against every SQL statement used
  by its store and worker.
- If historical recovery is unavailable, design versioned schemas as a deliberate
  database migration project and validate them against all consumers before wiring
  them into the WPF host.
- Keep the Central PostgreSQL host and production environment untouched.

## Required recovery order

1. Inspect repository history for the six exact paths and identify the last
   authoritative commits where they existed.
2. Compare recovered files against current store SQL, schema-upgrade logic,
   outbox workers, and inventory valuation code.
3. Add SQLite schema initialization tests and seed-once tests using temporary
   databases.
4. Only after those pass, add the independent Local Preview host and installer.

## Status

Discovery only. No schema was fabricated, no legacy SQL file was overwritten,
and no database or production resource was changed.
