# Solution Notes

## How to Run

**LocalDB (easiest on Windows):**
```bash
dotnet restore
cd src/InvoiceApi
dotnet run
```
Migrations apply automatically on first run in Development. Swagger is at `https://localhost:5001/swagger`.

**Docker Compose (cross-platform):**
```bash
docker-compose up
```
This starts SQL Server in a container and the API pointed at it.

**Tests:**
```bash
dotnet test
# Tests use EF Core's in-memory provider — no SQL Server needed
```

---

## Assumptions

- One organisation = one tenant. TenantId comes from a JWT claim (`tenant_id`).
- Users within a tenant share access — no per-user row-level permissions in this version.
- Invoice numbers are sequential per tenant per year: `INV-2024-0001`. Not globally unique.
- The API is the system of record for invoice state. Payment confirmation comes from an external system (e.g. Stripe webhook) and would call the status endpoint.
- Currency is stored as ISO 4217. Conversion/FX is out of scope.
- No soft delete in this version — cancellation is the end state.

---

## Architecture Overview

Intentionally flat. For a team of 3–6 engineers working on a SaaS product, a deeply layered architecture (repositories, unit of work, CQRS, mediators) would be premature and slow everyone down. The code is:

```
Controllers      → handle HTTP concerns (routing, response codes, auth)
Services         → business logic, orchestration
Models           → domain entities + DTOs + validation rules
Data             → EF Core DbContext, migrations, tenant context
Middleware       → cross-cutting: error handling, logging
```

If this grew significantly, I'd introduce a service boundary between, say, billing and customers — but as a module inside a larger SaaS product, this structure is appropriate.

---

## Domain Model

**Invoice** is the aggregate root. It owns:
- Core fields: customer info, dates, currency, status, notes
- A collection of **LineItems** (description, qty, unit price)
- Computed totals (not stored — calculated from line items + tax amount)

**Design decisions:**
- `TaxAmount` is a flat field rather than a percentage. In practice, tax rules are complex enough that they're usually calculated externally (Avalara, TaxJar) and passed in. Storing a flat amount keeps us honest about what we actually know.
- `Subtotal` and `Total` are not stored in the database — they're computed properties. This avoids sync bugs. The trade-off is you can't sort by Total at the DB level without a computed column (acknowledged limitation).
- `DateOnly` for `IssuedOn` / `DueOn` — dates don't have times. Using `DateTime` here is a common mistake that causes off-by-one bugs around timezones.

---

## Status Lifecycle

```
Draft → Sent → Viewed → PartiallyPaid → Paid (terminal)
             ↘ PartiallyPaid ↗
             ↘ Overdue → Paid / Disputed
             ↘ Disputed → Paid / Cancelled
             ↘ Cancelled (terminal)
```

Transition rules live in `InvoiceStatusRules` — a single static class with a lookup table. This is tested directly. Nothing in the codebase makes a transition decision outside of this class.

Paid and Cancelled are terminal. Once an invoice is paid, you don't move it backward. If there's a refund, that's a separate operation (not modelled here).

---

## Database Design

Two tables: `Invoices` and `LineItems`. Simple, normalised, no surprises.

**Indexing strategy** — every index starts with `TenantId` because every app query is scoped to a tenant. An index without `TenantId` as the leading column would be useless for our query patterns (and could scan across all tenants):

| Index | Purpose |
|-------|---------|
| `(TenantId, Number)` UNIQUE | Invoice number uniqueness per tenant |
| `(TenantId, Status)` | Filter by status (dashboard, list view) |
| `(TenantId, DueOn)` | Overdue queries, sorted by due date |
| `(TenantId, CreatedAt)` | Default sort on list view |
| `(TenantId, CustomerEmail)` | Customer lookup |
| `(InvoiceId)` on LineItems | Join from invoice to its lines |

NEWSEQUENTIALID() for Guids rather than NEWID() — avoids page fragmentation from random Guid inserts.

---

## API Design

REST-ish. A few deliberate choices:

- `PATCH /invoices/{id}/status` instead of `PUT /invoices/{id}` for status updates. Status change is a distinct operation with its own validation (transition rules). A full PUT would be ambiguous about whether you're also editing the invoice content.
- The `InvoiceDetail` response includes `availableTransitions` — the list of valid next statuses. This lets the client (React app, mobile) render the right buttons without encoding transition rules in the frontend.
- List response is paginated by default, max page size 100. Uncapped pagination is a production footgun.
- Enums serialise as strings (`"Draft"` not `0`). Always. Numeric enum values in JSON APIs cause hard-to-debug bugs when anyone adds a new value.

---

## Validation

FluentValidation with `AddFluentValidationAutoValidation()`. Validation errors come back as the standard ASP.NET validation problem response (HTTP 400 with `errors` dictionary). Validators live in `Validators/` and are tested independently.

Key rules:
- Due date must be on or after issue date
- At least one line item required
- Currency must be from the supported set (not just any 3-char string)
- Quantities and prices can't be negative
- Email must be a valid format

---

## Tenant Isolation

The `ITenantContext` interface is injected into both `AppDb` and `InvoiceService`. `AppDb` uses EF Core's global query filter on `Invoices`:

```csharp
e.HasQueryFilter(x => x.TenantId == _tenantId);
```

This means every LINQ query that goes through `db.Invoices` automatically includes `WHERE TenantId = @tenantId`. You can't accidentally forget it. The filter is captured at DbContext construction time from the scoped `ITenantContext`, which reads from the JWT claim.

This isn't a silver bullet — you can call `IgnoreQueryFilters()` and bypass it (which the tests do deliberately to seed data for other tenants). But for application code, it's the safest default.

---

## Testing Approach

Three categories of tests, all in `InvoiceApi.Tests`:

1. **Status transition tests** (`InvoiceStatusRulesTests`) — pure unit tests, no DB. Every allowed and disallowed transition is explicitly tested. This is the most important business logic.

2. **Service tests** (`InvoiceServiceTests`) — test the service layer against EF Core's in-memory provider. Covers: creating invoices, pagination, tenant isolation, status updates, dashboard aggregates.

3. **Validator tests** (`CreateInvoiceValidatorTests`) — unit test each validation rule in isolation.

What's not tested: HTTP layer (controller routing, auth middleware). For a 5-hour scope that's reasonable — the logic is in the service layer. With more time I'd add integration tests using `WebApplicationFactory<Program>` + a real SQL Server container.

---

## Azure Deployment

**Target architecture:**

```
Azure API Management
        ↓
App Service (or Container Apps for more flexibility)
        ↓
Azure SQL (General Purpose tier, zone-redundant)
```

**Services I'd use:**

- **Azure App Service / Container Apps** — Container Apps if we expect variable load (scales to zero in dev/staging, scales out automatically in prod). App Service if the team wants simpler operations.
- **Azure SQL** — Managed SQL Server. Point-in-time restore, automatic backups, geo-replication if needed. General Purpose tier to start; scale up if query pressure justifies it.
- **Azure Key Vault** — JWT secret, connection string, any third-party API keys. Never in app settings or environment variables in production.
- **Azure Application Insights** — Serilog has an App Insights sink. Structured logs + distributed traces + dependency tracking out of the box.
- **Azure API Management** — Rate limiting per tenant, subscription keys, throttling, and a managed developer portal. Especially useful in a SaaS context where tenants are API consumers.
- **Azure Entra ID (formerly AAD)** — Replace the symmetric JWT key with Entra ID for production auth. The JWT validation code in `Program.cs` has one config change to point at Entra's OIDC endpoint.

**Configuration per environment:**

```
appsettings.json            (defaults, committed)
appsettings.Production.json (overrides, committed — no secrets)
Key Vault                   (secrets only, referenced via managed identity)
```

**Scaling:**

The API is stateless — no in-memory caches, no session state. Horizontal scaling is trivial. The main bottleneck at scale would be the database. Mitigations in order: read replicas for dashboard queries, connection pooling (PgBouncer equivalent: Azure SQL has built-in), caching aggregates in Redis (the dashboard stats are an obvious candidate), eventually sharding by TenantId if you hit very high tenant counts.

**Deployments / rollbacks:**

Blue-green via deployment slots in App Service. Warm up the new slot, run smoke tests, swap. If something goes wrong: swap back. EF migrations run as a pre-deploy step (not on startup) — a separate migration job that runs `dotnet ef database update` before traffic shifts. This means you design migrations to be backward-compatible with the previous app version (additive only during the deploy window).

**Monitoring:**

- Serilog → Application Insights. Every log message includes `tenant_id` and `user_id` as structured properties (not interpolated strings).
- Alert on: HTTP 5xx rate, P95 latency, failed login attempts, EF Core slow query log.
- Dashboard in Azure Monitor showing per-tenant invoice volume (useful for sales).

---

## Security Considerations

- **Tenant isolation via query filters** — described above. Belt-and-suspenders: also validate that `invoice.TenantId == tenant.TenantId` on write paths.
- **JWT auth** — short expiry tokens (15 min), refresh tokens managed by the identity provider.
- **No PII in logs** — customer email and name are not logged at the info level, only invoice number and tenant ID.
- **SQL injection** — EF Core parameterises all queries. No raw SQL in this codebase.
- **Input length limits** — all string fields have `MaxLength` set in both validation and the DB schema.
- **HTTPS only** — `UseHttpsRedirection()` in the pipeline. In production, HTTPS is terminated at APIM/load balancer.
- **Rate limiting** — not implemented in the API itself; handled at APIM. Could add ASP.NET Core's built-in rate limiting middleware as a defence-in-depth layer.

---

## Known Limitations

1. **No audit log** — status transitions are logged but not persisted to a queryable audit table. Important for billing disputes.
2. **Invoice number generation isn't race-safe** — `MAX + 1` inside a transaction works at low volume but would produce duplicates under high concurrent load. A sequences table or a DB sequence object would fix this.
3. **Dashboard loads all invoices into memory** — fine for small tenants, not for tenants with 50k+ invoices. Needs to move aggregation into the DB query.
4. **No soft delete** — cancelled invoices sit in the same table. A `DeletedAt` column would allow hiding them without data loss.
5. **No invoice PDF generation** — in a real product this is usually the first feature after CRUD.
6. **No webhook / event system** — status changes don't publish events. In a real system you'd want `InvoicePaid` to trigger downstream processes (revenue recognition, CRM update, Slack notification).
7. **Currency stored but not converted** — the dashboard mixes currencies in totals, which is wrong if a tenant invoices in multiple currencies.

---

## What I'd Improve With More Time

- Proper sequences table for invoice number generation (thread-safe, no gaps)
- Move dashboard aggregations into SQL (window functions, not in-memory LINQ)
- Integration tests with Testcontainers (real SQL Server in Docker per test run)
- Audit log table — every status transition recorded with timestamp, user, and optional note
- Soft delete with `DeletedAt`
- Event publishing on status change (Azure Service Bus)
- Per-tenant rate limiting at the API layer
- PDF generation endpoint (`GET /invoices/{id}/pdf`)
- Idempotency key on invoice creation to handle retry-on-failure safely
