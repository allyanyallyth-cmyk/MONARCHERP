# MONARCH Local Preview — Architecture and Acceptance Criteria

Status: approved implementation track; not production functionality.

## Purpose

Provide an independently launchable Windows Local Preview so a user can evaluate supported desktop workflows without Microsoft Entra registration or a Central API deployment.

## Non-negotiable isolation boundaries

- Local Preview uses a dedicated SQLite database named `MONARCH-Local-Preview.db` under the current user's application-data directory.
- The database must never be stored beside the executable, inside the installer payload, or in the repository.
- Local Preview must be a separate application mode/entry point. It must not be an automatic fallback from Central Desktop.
- Central Desktop remains MSAL-authenticated and API-only. Its PostgreSQL access remains behind the Central API.
- Local Preview must not read Central API configuration, Neon connection strings, HMAC material, or production credentials.
- No implicit migration, synchronization, or copying between local SQLite and PostgreSQL is allowed.
- Existing SQLite consumers and the existing Core multi-target configuration must remain intact until separately reviewed and tested.

## Proposed implementation sequence

1. Inspect existing SQLite repositories, schema/migrations, domain services, and transaction boundaries before reusing any code.
2. Select the narrowest safe reuse path. Prefer a separate Local Preview WPF host and explicit local composition root over adding fallback behavior to Central Desktop.
3. Create/open the per-user SQLite database with restrictive user-profile storage defaults and deterministic schema initialization.
4. Add an unmistakable `LOCAL PREVIEW` banner and a separate launch target/shortcut.
5. Seed clearly labelled demonstration company, branch, chart-of-accounts, and inventory data only when the local database is first initialized. Never reseed or overwrite an existing user database.
6. Implement only workflows supported by the existing domain services. Do not represent a workflow as complete until it has real persistence and accounting invariants.
7. Add automated tests for first-run initialization, repeat launch persistence, invoice-to-journal posting, inventory movement/COGS consistency, rollback, and duplicate prevention.
8. Publish a separate Windows x64 preview installer and document database location, backup, reset, and uninstall behavior. Uninstall must not silently delete user data.

## Acceptance gates

- [ ] Local Preview starts without Entra, Central API, Neon, or network access.
- [ ] Local database is created under the current user's application-data directory.
- [ ] Reopening the app preserves company, branch, accounts, invoices, journals, and stock movements.
- [ ] First-run demo seed runs once and does not overwrite existing records.
- [ ] Invoice posting creates a balanced journal exactly once.
- [ ] Inventory issue and cost-of-goods-sold values reconcile under the configured costing policy.
- [ ] Failed transactions roll back without partial financial or stock writes.
- [ ] Local Preview cannot invoke Central API clients or access production configuration.
- [ ] Central Desktop behavior and its Entra/API-only boundary remain unchanged.
- [ ] CI build and tests pass; Windows 10/11 x64 install, launch, upgrade, and uninstall are manually verified.

## Current known baseline

The Central Desktop project currently targets `net8.0-windows`, references `Monarch.Core` and `Monarch.Desktop.Authentication`, and initializes only the MSAL + HTTP API composition path. Its current sign-out status explicitly says no local fallback is available. `Monarch.Core` currently multi-targets `net8.0;net461` and references `Microsoft.Data.Sqlite` 8.0.11. This confirms SQLite is present in the Core dependency graph, but does not establish which existing local repositories/schema can safely be reused by the new host.

## Explicitly out of scope for this track

- Enabling production sign-in or changing Entra registrations.
- Changing Vercel, Neon branches, production secrets, or production data.
- Removing SQLite from Core or migrating legacy desktop consumers.
- Claiming full ERP or commercial production readiness.
