# Local Preview — Cross-Branch Schema Recovery and SQL Contract

Date: 2026-12-02

## Scope

This is a read-only recovery pass across the repository's known working branches.
It does not alter the Central WPF host, PostgreSQL migrations, Neon, Vercel,
production credentials, or production data.

## Cross-branch recovery result

The six SQLite schema paths declared by
`src/Monarch.Desktop/Monarch.Desktop.Net8.Compatibility.csproj` were checked
on the known release-installer, release-packaging, and PostgreSQL-central branches:

- `database/ledger-storage.sql`
- `database/security.sql`
- `database/tenancy.sql`
- `database/tenant-accounting.sql`
- `database/commercial-data.sql`
- `database/inventory-valuation.sql`

The four primary database assets checked on those three branches
(ledger-storage, tenant-accounting, commercial-data, inventory-valuation)
returned GitHub 404 / not found on every checked branch. The current Local
Preview branch's earlier recursive-tree inspection also found none of the six.
This recovery pass therefore did not locate a reusable authoritative SQLite
schema in those branches. This is not proof that no copy exists outside the
checked repository refs or in an external backup.

## SQL contract confirmed from current consumers

The following object names and columns are directly referenced by the current
SQLite store/worker source. They are a minimum consumer contract, not a complete
DDL specification.

### Commercial documents and posting

- `monarch_commercial_documents`: company_id, branch_id, id, document_type,
  document_number, party_id, warehouse_id, status, currency_code,
  currency_scale, created_utc, created_by, subtotal_minor, tax_minor,
  total_minor.
- `monarch_commercial_document_lines`: id, company_id, document_id,
  line_number, item_id, item_sku_snapshot, item_name_snapshot,
  quantity_milli, unit_price_minor, tax_rate_bps, net_minor, tax_minor,
  total_minor.
- `monarch_accounting_posting_outbox`: id, document_id, event_type,
  company_id, branch_id, status, created_utc, processed_utc, last_error.
- Outbox statuses consumed by the worker include Pending, Failed, and
  Processed. Event types consumed include SalePosted and PurchasePosted.
- The worker requires posted documents and inventory cost allocations before
  it can safely produce the deterministic journal for stock sales.

### Inventory valuation and cost lineage

- `monarch_inventory_cost_allocations`: company_id, branch_id, document_id,
  allocation_type, total_cost_minor.
- The worker counts SalesIssue allocations and blocks COGS posting when a
  posted stock sale has stock subtotal but no persisted SalesIssue allocation.
- The commercial document store also reads item master data from
  `monarch_items` (company_id, id, sku, name, item_type, is_active).

### Tenant ledger

- `monarch_tenant_accounts`: id, company_id, code, name, account_type,
  is_active.
- `monarch_tenant_journals`: id, company_id, branch_id, number,
  business_date, description, status, reversal_of_id, posted_at_utc.
- `monarch_tenant_journal_lines`: company_id, journal_id, account_id,
  debit_minor, credit_minor.
- The ledger store also persists audit events and checks user/company/branch
  access before reads and mutations. Their complete schema and constraints
  must be extracted from all relevant source methods before authoring DDL.

## Why a guessed schema is still unsafe

Column lists alone do not specify primary keys, unique scopes, foreign keys,
check constraints, indexes, audit shape, concurrency behavior, migration
ordering, or seed dependencies. In particular, document posting and outbox
processing span two stores and separate transactions. A superficially
compatible schema could allow duplicate journals, missing cost allocations,
cross-branch references, or unbalanced postings.

## Required next implementation gate

1. Extract every SQL statement and authorization query from all six SQLite
   consumers and the worker, including helper methods and schema-upgrade logic.
2. Build a reviewed object/column/constraint matrix and identify any objects
   not yet accounted for.
3. Only then author a new, versioned Local Preview SQLite schema in a new
   local-only migration directory, explicitly documenting that it is a new
   implementation rather than recovered legacy DDL.
4. Add temporary-file SQLite integration tests for initialization, seed-once,
   company/branch isolation, invoice posting, outbox retry/restart/idempotency,
   balanced journal, inventory cost/COGS reconciliation, rollback, and reopen.
5. Wire a separate Local Preview host and installer only after these tests pass.

## Status

- Cross-branch recovery attempted on three known refs; the checked SQL assets
  were not found.
- Consumer SQL contract partially enumerated from source.
- No SQLite schema was fabricated or deployed.
- No WPF host, installer, production configuration, or database was changed.
- Local Preview remains blocked pending complete consumer-contract extraction
  and executable SQLite integration tests.
