# Local Preview — SQLite Consumer Object Inventory

Date: 2026-12-02

## Purpose and boundary

This inventory was extracted from the current source of the eight SQLite
consumers below. It is a source-derived dependency inventory, not a schema
migration and not evidence that the database currently initializes.

- CommercialStore.cs
- CommercialDocumentStore.cs
- InventoryMasterDataStore.cs
- InventoryMovementLineageStore.cs
- InventoryValuationStore.cs
- SqliteLedgerStore.cs
- TenantLedgerStore.cs
- CommercialAccountingOutboxWorker.cs

The Central host, PostgreSQL migrations, Neon, Vercel, production settings,
and existing release branches were not changed.

## Object inventory

### Identity, tenancy, RBAC, and audit

- monarch_users
- monarch_companies
- monarch_branches
- monarch_user_roles
- monarch_role_permissions
- monarch_user_company_access
- monarch_user_branch_access
- monarch_company_audit_log

These objects participate in authorization checks and/or audit writes across
the stores. They must not be replaced with permissive preview-only shortcuts.
A Local Preview seed must establish explicit, narrow local identities and
permissions, with no production credentials or central identity reuse.

### Commercial master data

- monarch_parties
- monarch_units
- monarch_item_groups
- monarch_items
- monarch_warehouses

Observed operations include party, unit, item-group, item, and warehouse
creation/update/activation, scoped reads, group-parent validation, and checks
that prevent deactivating referenced groups/units/warehouses with dependent
records or nonzero stock.

### Inventory ledger and valuation

- monarch_stock_movements
- monarch_stock_balances
- monarch_inventory_cost_allocations
- monarch_inventory_valuation_runs
- monarch_inventory_valuation_entries
- monarch_inventory_valuation_layers

Observed behavior includes append-only movement lineage, per-warehouse/item
sequence allocation, a compatibility path that adds/backfills
ledger_sequence, a unique sequence index, negative-stock checks, persisted
cost allocations, and valuation run/entry/layer persistence.

### Commercial documents and accounting hand-off

- monarch_commercial_documents
- monarch_commercial_document_lines
- monarch_accounting_posting_outbox

The document store creates drafts, validates party/warehouse/item scope,
posts stock movements and cost allocations, updates document status, and
writes an outbox event. The worker reads Pending/Failed events, creates a
deterministic journal, posts it through TenantLedgerStore, then acknowledges
the outbox in a separate transaction. A failure between ledger posting and
acknowledgement must be safe to retry without duplicate journals.

### Returns and return accounting

- monarch_commercial_returns
- monarch_inventory_return_cost_allocations
- monarch_return_accounting_outbox

These dependencies are referenced by InventoryMovementLineageStore. They
must be included in the eventual schema/acceptance scope or the Local Preview
surface must explicitly exclude returns until the feature is implemented and
tested. Silently omitting them would leave lineage queries incomplete.

### Tenant general ledger

- monarch_tenant_accounts
- monarch_tenant_journals
- monarch_tenant_journal_lines

TenantLedgerStore scopes ledger operations to company and branch, validates
access in the same transaction, and writes audit events. The outbox worker
depends on this tenant ledger path.

### Separate legacy single-company ledger

- monarch_company_settings
- monarch_currencies
- monarch_accounts
- monarch_journals
- monarch_journal_lines

These objects are referenced by SqliteLedgerStore, a separate single-company
ledger implementation. They are not interchangeable with the tenant ledger
tables. The Local Preview host must select one explicit accounting path and
must not accidentally initialize or mix both stores against the same
assumed schema.

## Compatibility and migration hazards observed

1. CommercialStore.EnsureMovementSequence performs a SQLite-specific schema
   inspection and may ALTER TABLE, backfill sequence values, and create a
   unique index. A fresh schema must match this upgrade path or the upgrade
   path must be explicitly revised and tested.
2. Several stores independently enable SQLite foreign keys and busy timeout.
   Those are connection-level settings and must be applied on every opened
   connection, not just during schema initialization.
3. RBAC checks are performed by SQL joins/existence checks. A preview schema
   that omits relationship tables or seeds broad permissions would invalidate
   the security behavior being reused.
4. Inventory valuation, returns, and commercial posting have dependencies
   beyond the core document and ledger tables.
5. The legacy single-company ledger and tenant ledger use different table
   families. They must remain separate.
6. The code inventory does not by itself establish complete DDL: exact
   constraints, indexes, triggers, nullable columns, FK actions, and seed
   ordering still need line-by-line SQL review.

## Implementation decision

Do not write one guessed all-purpose schema. First define the Local Preview
feature boundary. The safest initial preview scope is a tenant-scoped local
company/branch, master data, stock movements, sales/purchase draft and posting,
inventory cost allocation, and tenant ledger outbox flow. Returns and
valuation should be either brought in with their complete contracts and tests
or explicitly hidden from the preview UI until then.

The next code gate is a per-table DDL contract with exact columns, types,
nullability, keys, indexes, foreign keys, triggers, and seed dependencies,
followed by temporary-file SQLite integration tests. Only after those pass
should a WPF preview host or installer be wired.

## Status

- 35 distinct `monarch_*` objects were found across the eight consumers.
- Source-level object inventory added; full DDL contract is not yet complete.
- No schema was generated, no tests were claimed, and no installer was built.
