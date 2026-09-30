# Retired: single-database migrations

These are the EF Core migrations of the old design, where every shop shared one database
(`CrmDbContext`). They are kept for reference only and are **not compiled** (this folder is outside
every project).

The app now uses one master database plus one database per shop, each with its own migration set:

- `CRMFlorafern.infrastructure/Migrations/Master` – `MasterDbContext`
- `CRMFlorafern.infrastructure/Migrations/Tenant` – `TenantDbContext`

Both start from a fresh initial migration. Data in an old single database is not migrated; the API
refuses to start when its master connection string points at a database that still has these
migrations applied.
