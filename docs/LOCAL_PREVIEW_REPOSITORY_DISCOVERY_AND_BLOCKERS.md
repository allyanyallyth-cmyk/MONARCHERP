# MONARCH Local Preview — Repository Discovery and Implementation Blockers

Status: discovery complete; implementation is intentionally gated on schema and workflow verification.

## Repository facts verified on 2026-12-02

- The isolated work branch is `feature/monarch-local-preview-sqlite-2026-12-02`, based on the previously validated release-packaging branch.
- `Monarch.Core` targets `net8.0;net461` and references `Microsoft.Data.Sqlite 8.0.11`.
- Reusable SQLite domain stores exist, including:
  - `Accounting/SqliteLedgerStore.cs`
  - `Commercial/CommercialStore.cs`
  - `Commercial/CommercialDocumentStore.cs`
  - `Commercial/InventoryMasterDataStore.cs`
  - `Commercial/InventoryMovementLineageStore.cs`
  - `Commercial/InventoryValuationStore.cs`
- `CommercialStore.Initialize()` expects `database/commercial-data.sql` under the application base directory unless a schema path is explicitly supplied.
- `SqliteLedgerStore.Initialize()` expects `database/ledger-storage.sql` under the application base directory unless a schema path is explicitly supplied.
- The complete tracked source tree on this branch contains PostgreSQL migration SQL files, but no tracked `commercial-data.sql` or `ledger-storage.sql` file. Therefore the existing stores cannot yet be initialized by a clean Local Preview installation using the documented default paths.
- Commercial stores enforce company/branch and permission checks using user, company, branch, and role/permission tables. A local first-run bootstrap must create a clearly labelled local demo identity and narrowly scoped grants, or use a reviewed local-only authorization adapter. It must not weaken the shared Central API authorization model.
- `CommercialDocumentStore.Post()` atomically posts the commercial document, stock movements, and an accounting outbox event. Its own documentation explicitly states that the outbox is a hand-off, not a general-ledger posting. A separate accounting outbox worker must process that event and produce the journal; a UI must not claim a balanced journal exists merely because the invoice was posted.
- `Monarch.Desktop.Central` is a separate WPF host targeting `net8.0-windows`. Its composition root configures MSAL and HTTP API clients only. It explicitly reports that no local database fallback is available. It should remain unchanged.
- The solution file currently includes the legacy `Monarch.Desktop` compatibility project and Central API/PostgreSQL projects; the new Local Preview host is not yet registered in the solution.

## Implementation blockers before a functional local installer

1. Recover or author and review a versioned SQLite commercial schema compatible with the current store SQL, including all required foreign keys, indexes, uniqueness constraints, audit tables, inventory tables, document/outbox tables, and RBAC tables.
2. Recover or author and review the ledger schema expected by `SqliteLedgerStore`, and verify that its account/journal identifiers and currency setup are consistent with the commercial posting worker.
3. Inspect the full outbox worker and its configuration contract; prove idempotent processing, balanced journal creation, retry/restart behavior, and no duplicate posting.
4. Define a Local Preview-only bootstrap transaction for the demo company, branch, user, roles, grants, base currency, accounts, unit, warehouse, and sample stock. Seed only when the database is genuinely new; never overwrite existing data.
5. Add a separate WPF Local Preview host and composition root that references only the approved local services. Do not reference the Central authentication/API composition path.
6. Add integration tests using a temporary SQLite database for initialization, seed-once behavior, invoice draft/post, outbox processing, journal balance, inventory/COGS reconciliation, rollback, duplicate prevention, and reopen persistence.
7. Add the new host to the solution and a separate x64 publish/installer workflow only after the tests pass.

## Safety and release boundary

- Do not modify Central Desktop, Entra configuration, Vercel, Neon, production credentials, or production data in this workstream.
- Do not remove existing SQLite dependencies or legacy consumers.
- Do not silently migrate or synchronize Local Preview data to PostgreSQL.
- The Local Preview database belongs under the current user's application-data directory and must be preserved on uninstall unless the user explicitly chooses a separate data-removal action.
- No claim of functional readiness is allowed until CI tests pass and Windows 10/11 install, launch, persistence, and upgrade behavior are manually verified.

## Current conclusion

A separate Local Preview host remains the correct architecture. However, creating a working installer before the SQLite schema and outbox integration are resolved would produce a misleading shell or a database that cannot initialize. The next code change should therefore begin with schema recovery/authoring and integration tests, not with a cosmetic WPF window.
