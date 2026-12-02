# Local Preview SQLite Consumer SQL Contract

**Status:** source-derived contract inventory; not recovered DDL and not approved for runtime initialization.  
**Branch:** `feature/monarch-local-preview-sqlite-2026-12-02`  
**Baseline inspected:** `da492ba13047d93da49759e1ae14414fd445e2af`  
**Inspection date:** 2026-12-02

## Purpose and safety boundary

This document records the SQL objects and behavioral contracts directly referenced by the eight SQLite consumer services. It supplements (and does not replace) the object-name inventory. It does not invent column types, nullability, constraints, triggers, or foreign-key actions where the consumers alone do not establish them.

No database, central API, PostgreSQL/Neon resource, Vercel environment, production secret, or existing release artifact was changed.

## Source files and inspected blob identities

| Consumer | Blob SHA | Lines | Default schema asset |
|---|---|---:|---|
| `Accounting/SqliteLedgerStore.cs` | `07912103ea9a5ed8bc0dddf1369ecfe6f2d0b3df` | 226 | `database/ledger-storage.sql` |
| `Accounting/TenantLedgerStore.cs` | `d6d2d4665d26d69257a9725078f7dfeae6dbb8a0` | 321 | `database/tenant-accounting.sql` |
| `Commercial/CommercialAccountingOutboxWorker.cs` | `1606081ccdbf2f2022d68eb68b3a76779a3078cf` | 250 | none; consumes commercial + tenant-ledger schema |
| `Commercial/CommercialDocumentStore.cs` | `b848e9022f762d7b9f8d4e1385654072e280317e` | 256 | none; consumes commercial + security + tenancy |
| `Commercial/CommercialStore.cs` | `82ffcdd2666e4f98be5bfcf97de5f2b5b38eedc8` | 502 | `database/commercial-data.sql` |
| `Commercial/InventoryMasterDataStore.cs` | `589ba834099d5cd0e1f4e78bac18b586ed22357c` | 195 | none; consumes commercial + security + tenancy |
| `Commercial/InventoryMovementLineageStore.cs` | `5b2e9cbb61154865c5306215a403cc9f0166dc5a` | 196 | none; read/report consumer |
| `Commercial/InventoryValuationStore.cs` | `85a02cc406340454fa7af12ff06603b7e239f357` | 128 | `database/inventory-valuation.sql` |

## Initialization dependency contract

The source explicitly documents this ordering for the tenant ledger:

1. `ledger-storage.sql`
2. `security.sql`
3. `tenancy.sql`
4. `tenant-accounting.sql`

Other consumers require the following shared objects before they can be used:
- `commercial-data.sql`: commercial master data, stock movements/balances, documents, allocations, and accounting outbox objects.
- `inventory-valuation.sql`: valuation runs, entries, and FIFO layers.
- Security/tenancy objects: users, companies, branches, role/permission mappings, company/branch access, and audit log.

The exact dependency graph between individual CREATE statements is not recoverable from consumer references alone. The ordered schema initialization must be validated by executing it against a fresh temporary SQLite database.

## Consumer-to-object map

| Consumer | SQLite objects referenced |
|---|---|
| Legacy single-company ledger | `monarch_company_settings`, `monarch_currencies`, `monarch_accounts`, `monarch_journals`, `monarch_journal_lines` |
| Tenant ledger | `monarch_users`, `monarch_companies`, `monarch_branches`, `monarch_user_company_access`, `monarch_user_branch_access`, `monarch_tenant_accounts`, `monarch_tenant_journals`, `monarch_tenant_journal_lines`, `monarch_company_audit_log` |
| Commercial outbox worker | `monarch_accounting_posting_outbox`, `monarch_commercial_documents`, `monarch_commercial_document_lines`, `monarch_items`, `monarch_inventory_cost_allocations`, plus company/branch/user access objects |
| Commercial document store | `monarch_commercial_documents`, `monarch_commercial_document_lines`, `monarch_parties`, `monarch_items`, `monarch_warehouses`, `monarch_stock_movements`, `monarch_inventory_cost_allocations`, `monarch_accounting_posting_outbox`, audit and access objects |
| Commercial store | `monarch_parties`, `monarch_units`, `monarch_item_groups`, `monarch_items`, `monarch_warehouses`, `monarch_stock_movements`, `monarch_stock_balances`, audit and access objects |
| Inventory master data | `monarch_units`, `monarch_item_groups`, `monarch_items`, `monarch_warehouses`, `monarch_stock_balances`, audit and access objects |
| Inventory movement lineage | `monarch_stock_movements`, `monarch_warehouses`, `monarch_items`, `monarch_inventory_cost_allocations`, `monarch_commercial_documents`, `monarch_accounting_posting_outbox`, `monarch_commercial_returns`, `monarch_inventory_return_cost_allocations`, `monarch_return_accounting_outbox`, `monarch_tenant_journals`, plus access objects |
| Inventory valuation | `monarch_warehouses`, `monarch_items`, `monarch_stock_movements`, `monarch_inventory_valuation_runs`, `monarch_inventory_valuation_entries`, `monarch_inventory_valuation_layers`, `monarch_company_audit_log`, plus access objects |

## Column-level contracts directly evidenced by SQL

The following are observed column names, not a complete DDL specification.

### Legacy single-company ledger
- `monarch_company_settings`: `id`, `base_currency_code` (singleton row is queried with `id=1`).
- `monarch_currencies`: `code`, `minor_unit_exponent`, `is_active`.
- `monarch_accounts`: `id`, `code`, `name`, `account_type`, `is_active`.
- `monarch_journals`: `id`, `number`, `business_date`, `description`, `status`, `reversal_of_id`, `posted_at_utc`, `created_utc`.
- `monarch_journal_lines`: `id` (used for ordering), `journal_id`, `account_id`, `debit_minor`, `credit_minor`.

### Tenant ledger
- `monarch_tenant_accounts`: `id`, `company_id`, `code`, `name`, `account_type`, `is_active`, `created_utc`.
- `monarch_tenant_journals`: `id`, `company_id`, `branch_id`, `number`, `business_date`, `description`, `status`, `reversal_of_id`, `posted_at_utc`, `created_utc`.
- `monarch_tenant_journal_lines`: `company_id`, `journal_id`, `account_id`, `debit_minor`, `credit_minor`, `id` (ordering/read path).
- `monarch_company_audit_log`: `company_id`, `branch_id`, `actor_user_id`, `action`, `entity_type`, `entity_id`, `details`, `occurred_utc`.
- Access checks read active user, company and branch membership and role/permission data. Ledger mutations and their audit inserts occur in one transaction.

### Commercial documents and posting
- `monarch_commercial_documents`: observed fields include `id`, `company_id`, `branch_id`, `document_type`, `document_number`, `party_id`, `warehouse_id`, `status`, `currency_code`, `currency_scale`, `created_utc`, `created_by`, `subtotal_minor`, `tax_minor`, `total_minor`, `posted_utc`, `posted_by`.
- `monarch_commercial_document_lines`: observed fields include `id`, `company_id`, `document_id`, `line_number`, `item_id`, `item_sku_snapshot`, `item_name_snapshot`, `quantity_milli`, `unit_price_minor`, `tax_rate_bps`, `net_minor`, `tax_minor`, `total_minor`.
- `monarch_accounting_posting_outbox`: `id`, `company_id`, `branch_id`, `document_id`, `event_type`, `created_utc`, `status`, `processed_utc`, `last_error`, `attempts` (worker updates these fields).
- `monarch_inventory_cost_allocations`: observed fields include `id`, `company_id`, `branch_id`, `document_id`, `document_line_id`, `movement_id`, `allocation_type`, `quantity_milli`, `unit_cost_minor`, `total_cost_minor`, `cost_method`, `created_utc`.
- `monarch_stock_movements`: observed fields include `id`, `company_id`, `branch_id`, `warehouse_id`, `item_id`, `ledger_sequence`, `movement_type`, `quantity_milli`, `unit_cost_minor`, `source_type`, `source_id`, `idempotency_key`, `occurred_utc`, `actor_user_id`.
- Document creation/posting validates party, warehouse, item and user permissions. Posting, stock movements, cost allocations, outbox event, and audit writes are performed within the document transaction.

### Commercial master data and stock
- `monarch_parties`: observed fields include `id`, `company_id`, `code`, `party_type`, `legal_name`, `display_name`, `tax_number`, `phone`, `email`, `address`, `credit_limit_minor`, `payment_terms_days`, `is_active`, `created_utc`.
- `monarch_units`: `id`, `company_id`, `code`, `name`, `decimal_places`.
- `monarch_item_groups`: `id`, `company_id`, `parent_id`, `code`, `name`, `is_active`.
- `monarch_items`: observed fields include `id`, `company_id`, `group_id`, `unit_id`, `sku`, `barcode`, `name`, `item_type`, `cost_minor`, `sale_price_minor`, `reorder_level_milli`, `allow_negative`, `is_active`, `created_utc`.
- `monarch_warehouses`: `id`, `company_id`, `branch_id`, `code`, `name`, `is_active`, `created_utc`.
- `monarch_stock_balances`: `company_id`, `warehouse_id`, `item_id`, `quantity_milli` are directly read by stock validation/report paths.
- Stock movement sequencing uses `MAX(ledger_sequence)+1` per company/warehouse/item, with a unique index on that scope. The legacy upgrade helper inspects `PRAGMA table_info`, adds `ledger_sequence` if missing, backfills ordered values, creates the partial unique index `ux_stock_movement_ledger_sequence` for positive sequence values, and recreates `trg_stock_movement_no_update` in the same transaction. The source therefore explicitly restores the append-only guard after backfill; integration tests must still prove that the multi-statement command executes atomically on the supported Microsoft.Data.Sqlite version and that failed migration rolls back cleanly.

### Inventory valuation and lineage
- `monarch_inventory_valuation_runs`: `id`, `company_id`, `branch_id`, `warehouse_id`, `item_id`, `cost_method`, `closing_quantity_milli`, `closing_value_minor`, `average_unit_cost_minor`, `movement_count`, `calculated_utc`, `calculated_by`.
- `monarch_inventory_valuation_entries`: `run_id`, `line_number`, `movement_id`, `balance_quantity_milli`, `balance_value_minor`, `movement_cost_minor`, `average_unit_cost_minor`.
- `monarch_inventory_valuation_layers`: `run_id`, `layer_number`, `remaining_quantity_milli`, `unit_cost_minor`.
- Valuation reads stock movements ordered by `ledger_sequence`, checks active stock item/warehouse within the selected company/branch, writes run + entries + remaining FIFO layers + audit record in one transaction.
- Lineage reporting joins commercial document/return cost allocations and their outboxes to tenant journals. For commercial document journals it expects deterministic number `AUTO-COM-` plus the upper-case document GUID without hyphens; return journals use `AUTO-RET-` plus the return GUID without hyphens. It classifies pending/failed/missing outbox and journal states separately.

## Transaction, authorization, and integrity rules

1. **Tenant ledger:** authorize selected user/company/branch before reads or writes. Writes, ledger persistence, and audit event share one transaction. Journal post/reversal additionally verifies that the journal belongs to the exact selected branch in that transaction.
2. **Commercial document:** draft creation and posting use transactions. Posting verifies document state and selected branch; updates stock movements/cost allocations, marks the document Posted, inserts an accounting outbox event, and writes audit data atomically.
3. **Outbox worker:** selects pending events, resolves document and lines, verifies branch/company role authorization, posts tenant-ledger journal, and updates event to Processed; failures are recorded with incremented attempts and error text. A Processed state must only be accepted after the journal has been persisted successfully. Retry/restart/idempotency behavior still requires executable integration tests.
4. **Stock:** negative stock is controlled by item `allow_negative`; inactive/non-stock items and warehouses outside the selected branch must be rejected. Movement sequence uniqueness is required per company/warehouse/item.
5. **Valuation:** role gate permits writes only to Administrator or Accountant in the selected company/branch; valuation snapshot and audit event are atomic.
6. **SQLite connection settings:** every store enables `PRAGMA foreign_keys=ON`; ledger and tenant ledger also set `PRAGMA busy_timeout=5000`. Ensure every connection path retains these settings.

## Explicitly unresolved before schema authoring or runtime

- Exact declared SQLite types, nullability, default values, primary keys, unique constraints, foreign-key targets/actions, CHECK constraints, collations, indexes, and triggers for every object.
- Complete identity/security/tenancy DDL and seed dependency order.
- Whether the Local Preview will intentionally exclude legacy single-company ledger, returns, and inventory valuation, or implement and test them fully. Do not combine legacy and tenant ledger models accidentally.
- Exact outbox claim/concurrency semantics and all retry/idempotency race conditions.
- Whether `stock_balances` is maintained by triggers or explicit statements in all write paths.
- Whether the movement-sequence migration and trigger recreation execute atomically and roll back cleanly under injected failures.
- Complete rollback and recovery behavior under injected failures.
- Full SQL contract for additional commercial consumers (payments, supplier payables, purchase orders, returns, reconciliation) must be scoped explicitly before enabling those modules.

## Next implementation gate

Do not generate a production schema from this inventory alone. First extract and review every statement and helper in the source files, resolve the remaining column/constraint details, then create a separately named, versioned Local Preview schema reconstructed from consumer contracts (clearly labeled as reconstructed, not recovered). Build a temporary-file SQLite integration suite and prove initialization, seed-once, company/branch isolation, invoice posting, outbox retry/restart/idempotency, balanced journal, stock/COGS reconciliation, rollback, reopen persistence, authorization denial, negative-stock policy, and sequence uniqueness before adding WPF startup wiring or an installer.

## Supplemental source verification (2026-12-02)

The following details were checked directly against the current branch source after the initial contract was written.

### Stock sequence migration clarification
- CommercialStore.EnsureMovementSequence drops trg_stock_movement_no_update only within its schema-upgrade transaction, backfills zero sequence values, then executes both the partial unique index creation and CREATE TRIGGER IF NOT EXISTS trg_stock_movement_no_update BEFORE UPDATE ... RAISE(ABORT,'Stock movements are immutable') before committing.
- This resolves the earlier source-inspection uncertainty: trigger recreation is present in the code. Remaining risk is runtime verification of SQLite multi-statement execution, transaction rollback, pre-existing positive sequence collisions, and immutability after migration.
- Sequence allocation in multiple write paths still uses MAX(ledger_sequence)+1; the unique index protects integrity but concurrent writers may surface a uniqueness conflict. Retry/serialization behavior must be tested, not assumed.

### Commercial posting and outbox retry semantics
- CommercialDocumentStore.Post performs stock movement creation, cost allocation, document state transition to Posted, outbox insertion, and audit insertion inside one SQLite transaction. A failed step before commit should leave none of these effects persisted; this needs fault-injection tests.
- Purchase receipts use the posted document line's unit price as receipt cost. Sales issues call the moving-average cost calculation inside the same transaction and persist the resulting allocation. The worker later derives COGS and inventory credit from persisted SalesIssue allocations, not from current item master cost.
- The worker uses deterministic journal number AUTO-COM- plus document GUID in uppercase N format. It checks for an existing posted journal before creating one, which is the intended retry/restart recovery path if the journal commits but outbox acknowledgement does not.
- Ledger journal persistence and outbox acknowledgement are separate transactions by design. LoadPending reads Pending/Failed rows without an explicit claim/lease transition. Thus simultaneous workers may select the same event; deterministic journal lookup is a useful idempotency guard, but concurrent duplicate processing and unique journal-number enforcement remain unproven until a two-worker race test is run.
- Acknowledge and RecordFailure use an IMMEDIATE transaction and re-check active company/branch authorization before changing outbox state. Access revocation is deliberately propagated rather than mutating the queue after revocation.
- A sales posting with stock subtotal but zero persisted SalesIssue allocations is rejected before journal posting. Purchase posting debits inventory for stock subtotal, purchases expense for non-stock subtotal, input tax, and credits goods-received-not-invoiced for the document total.

### Required executable checks added to the gate
1. Inject failures after each document-posting write and prove full rollback.
2. Stop the worker after ledger commit but before outbox acknowledgement; restart and prove exactly one posted journal and eventual Processed state.
3. Run two workers against the same pending event; prove no duplicate journal, no duplicate lines, and deterministic final outbox state.
4. Race branch-access revocation against acknowledgement/failure bookkeeping and prove the revoked worker cannot mutate the outbox.
5. Run concurrent stock movement writers for the same company/warehouse/item and prove sequence uniqueness with a defined retry or serialization result.
6. Force the sequence migration to fail after trigger drop and prove rollback restores the original trigger and data.

## Cross-service persistence and isolation contract (2026-12-02)

This section records additional consumer-side requirements verified in TenantLedgerStore, SqliteLedgerStore, InventoryMovementLineageStore, and CommercialDocumentStore. It is a consumer contract, not recovered DDL.

### Tenant ledger persistence
- TenantLedgerStore initializes its schema from an external SQL file, then performs reads and writes through transaction-scoped operations. Its SQLite connection enables foreign keys and a 5000 ms busy timeout.
- Tenant account reads are company-scoped (`monarch_tenant_accounts.company_id`). Journal headers and journal lines are loaded by company and selected branch; line reads additionally scope by company and journal ID.
- Journal mutation authorizes the selected company/branch before resolving the journal ID, verifies the journal's actual branch equals the selected branch, then loads, persists, and audits within the same transaction. Cross-branch journal mutation must be denied.
- Tenant ledger writes insert new journal headers initially as Draft, insert all journal lines, then persist non-Draft state and posted timestamp in the same transaction. The schema must support this transition and atomic audit insertion.
- Tenant account upsert is keyed by ID and updates only name/active state when the existing row belongs to the same company. Tests must reject cross-company ID collision and verify account-code uniqueness per company if required by LedgerBook semantics.
- The legacy single-company ledger is a separate persistence model (`monarch_company_settings`, `monarch_currencies`, `monarch_accounts`, `monarch_journals`, `monarch_journal_lines`). Do not merge its tables into the tenant ledger schema or seed path.

### Commercial document and stock requirements
- Commercial document creation inserts one header and ordered lines, then updates subtotal/tax/total while the document remains Draft. Item snapshots (SKU/name), quantity in milli-units, unit price/tax in basis points, and net/tax/total minor-unit amounts are persisted per line.
- Party validation is company-scoped and requires an active Customer for Sale, Supplier for Purchase, or Both. Warehouse validation requires an active warehouse in the selected company and branch.
- Posting reads the document using company + branch + ID and only accepts Draft. It validates the matching commercial permission in the same transaction, creates stock movements and cost allocations, changes the document to Posted, inserts accounting outbox and audit rows, then commits.
- Sales issue cost is recalculated from the warehouse/item movement history using MovingWeightedAverage; purchase receipt cost uses the purchase document line unit price. The resulting movement and cost allocation are persisted together.
- `monarch_stock_movements` is append-only after migration, and the sequence index is scoped by company/warehouse/item for positive ledger_sequence values. Verify branch semantics explicitly: the current sequence allocator groups by company/warehouse/item, while valuation reads include company + branch + warehouse + item.

### Inventory movement lineage requirements
- InventoryMovementLineageStore joins movement rows to warehouse/item masters, commercial cost allocations, commercial documents, sales/purchase outbox, returns and return allocations/outbox, and tenant journals.
- The lineage report recognizes paired WarehouseTransfer movements only when exactly two peer movements exist with two distinct movement types and warehouses and matching quantity and unit cost.
- CommercialDocument and CommercialReturn lineage states distinguish missing cost allocation, missing source document, missing outbox, failed/pending outbox, missing journal, and journal-not-posted. Tests must verify each state and the successful Linked state.
- The report scopes movements by company + branch and cutoff timestamp, ordered by occurred_utc, ledger_sequence, and ID. It requires active user/company/branch membership and the reports.read permission; this permission differs from the write permissions used by commercial posting.
- Return lineage additionally depends on return source document, return cost allocations, return accounting outbox, and deterministic return journal number `AUTO-RET-` plus the return GUID without hyphens, uppercased.

### Schema reconstruction acceptance gates
1. Preserve the separate legacy single-company ledger and tenant ledger models, even though they use similar journal concepts.
2. Define and test compound tenant keys/FKs so company and branch ownership cannot be crossed by child rows; derive exact FK actions and nullability from all consumers before writing DDL.
3. Test account, journal, and journal-line persistence across Draft -> Posted -> Reversed transitions, including audit atomicity and branch mismatch rejection.
4. Test report permission independently from accounting write permission; do not grant reports.read merely because a user can post journals, or vice versa.
5. Test the complete lineage state matrix for sale, purchase, return, transfer, opening, and unknown source types.
6. Test branch-specific valuation versus the current company/warehouse/item sequence allocation scope; decide and document whether warehouse IDs are globally branch-bound before choosing the sequence key.
7. Test all GUID string representations used in source joins and deterministic journal numbers, including hyphenated and compact uppercase forms.
8. Do not convert these consumer observations into guessed CHECK/FK/index definitions without confirming all writers, readers, migration paths, and seed code.