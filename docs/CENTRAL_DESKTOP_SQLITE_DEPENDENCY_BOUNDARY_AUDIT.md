# Central Desktop SQLite Dependency Boundary Audit

**Audit date:** 2026-12-01  
**Branch:** `feature/monarch-release-packaging-net8-2026-11-30`  
**Scope:** dependency tracing only; no application source, database, migration, or release artifact was changed by this audit.

## Executive finding

The Central Desktop preview is implemented as an HTTP/OIDC client and does not construct the legacy SQLite ledger store in its inspected startup and UI path. However, its project references `Monarch.Core`, and that project unconditionally references `Microsoft.Data.Sqlite` for both `net8.0` and `net461`. The Core project also contains SQLite-backed persistence classes. Consequently, SQLite assemblies are carried into the Central Desktop publish output as transitive dependencies.

This is a **dependency/package boundary issue**, not proof that the Central Desktop preview opens or writes a local SQLite database at runtime. Do not remove the package or legacy classes based only on this finding.

## Evidence inspected

1. `src/Monarch.Desktop.Central/Monarch.Desktop.Central.csproj`
   - Targets `net8.0-windows`.
   - References `Monarch.Core` and `Monarch.Desktop.Authentication`.

2. `src/Monarch.Desktop.Authentication/Monarch.Desktop.Authentication.csproj`
   - Targets `net8.0`.
   - References `Monarch.Core` and `Microsoft.Identity.Client` 4.92.0.

3. `src/Monarch.Core/Monarch.Core.csproj`
   - Targets `net8.0;net461`.
   - Declares `Microsoft.Data.Sqlite` 8.0.11 without a target-framework condition.
   - Also declares Newtonsoft.Json and System.Security.Cryptography.Xml.

4. `src/Monarch.Core/Accounting/SqliteLedgerStore.cs`
   - Directly imports `Microsoft.Data.Sqlite`.
   - Implements local SQLite ledger initialization, account/journal reads and writes, posting, and reversal persistence.
   - This legacy implementation must remain intact for the existing local desktop workflow unless a separately validated migration is approved.

5. `src/Monarch.Desktop.Central/MainWindow.xaml.cs`
   - The inspected Central Desktop path creates authenticated HTTP tenant-discovery and General Ledger clients.
   - Its UI operations call the remote API for tenant discovery, accounts, journals, journal details, and trial balance.
   - The inspected path contains no construction of `SqliteLedgerStore` and reports that no local database fallback is available.

5a. A recursive source-tree inventory of the current branch found these SQLite-specific Core implementations:
   - `src/Monarch.Core/Accounting/SqliteLedgerStore.cs`
   - `src/Monarch.Core/Autonomy/SqliteAuthorizedErpQueryExecutor.cs`
   - `src/Monarch.Core/Autonomy/SqliteAutonomousProcurementDraftGateway.cs`
   - `src/Monarch.Core/Autonomy/SqlitePredictiveProcurementAnalyzer.cs`
   This inventory is limited to paths whose names identify SQLite; it is not a proof that no other source file has SQLite-related references.

6. Previously inspected release publish output contained `Microsoft.Data.Sqlite.dll`, `e_sqlite3.dll`, and SQLitePCLRaw runtime assemblies. This is consistent with the unconditional transitive Core package reference.

## Risk classification

- **Confirmed:** SQLite is a compile/publish dependency of the current Central Desktop project graph through `Monarch.Core`.
- **Confirmed:** Core contains legacy SQLite persistence implementation(s).
- **Not established:** whether any Central Desktop execution path loads or invokes those SQLite types at runtime.
- **Not established:** whether all SQLite assemblies can be excluded safely from the Central Desktop publish output.
- **Not acceptable:** removing the package from Core globally, deleting SQLite files, or changing the legacy desktop target as a shortcut. Such changes could break the existing application and tests.

## Safe remediation options to evaluate

1. **Preferred architectural direction:** separate storage-neutral domain contracts/models from persistence implementations. Keep SQLite adapters in the legacy/local persistence assembly and PostgreSQL adapters in the server-side persistence assembly. Central Desktop should depend only on the storage-neutral contracts it actually needs plus HTTP/authentication adapters.
2. **Lower-scope alternative:** introduce a dedicated Central/Desktop contract assembly containing only the shared DTOs and value types required by the HTTP client. Move or link the required neutral types without duplicating their definitions. This requires careful namespace/API compatibility review.
3. **Conditional compilation/package split:** only consider after enumerating every SQLite-dependent source file and all types it references. A framework condition on the package alone is insufficient if SQLite source files are still compiled for `net8.0`.

## Required validation before changing dependencies

- Produce a complete dependency graph for Central Desktop and Authentication, including `project.assets.json` and published `.deps.json`.
- Enumerate every `Microsoft.Data.Sqlite` import and every Core type used by Central Desktop/Authentication.
- Build and run the existing local desktop regression suite unchanged.
- Build Central Desktop on Windows with the proposed split.
- Verify Central Desktop startup, OIDC sign-in, tenant discovery, and all read-only GL views against a test API.
- Confirm the Central Desktop output no longer contains SQLite packages **only if** the architecture no longer needs them; otherwise document why they remain.
- Verify that the existing local SQLite desktop still opens its database and passes ledger, posting, reversal, backup, and restore tests.

## Change control

This audit intentionally makes no code or database changes. Existing SQLite files, PostgreSQL code, migrations, branches, pull requests, and release artifacts must be preserved. Do not merge a dependency refactor or claim PostgreSQL desktop cutover until the validation above is complete.
