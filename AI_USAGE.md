# AI Usage

## Tools Used

Claude (Anthropic) — used as a coding assistant throughout.

## What I Used AI For

- **Initial scaffolding** — asked for a flat project structure for an ASP.NET Core 8 API. Took the suggestion but cut two layers it proposed (a repository abstraction and a separate application layer) because they'd add overhead without value at this scope.

- **EF Core configuration syntax** — I know what I want the schema to look like; I used Claude to get the Fluent API syntax right for things like `HasQueryFilter`, composite index definitions, and `decimal` column types without looking them up.

- **FluentValidation setup** — asked for the `AddFluentValidationAutoValidation` wiring in Program.cs. Checked it against the FluentValidation docs because this API changed between v10 and v11.

- **Serilog configuration** — the output template and `ReadFrom.Configuration` pattern.

## What I Personally Reviewed

Everything. Specifically:

- **All business logic** — the status transition rules, the invoice number generator, and the service methods are things I thought through myself. The transition table in `InvoiceStatusRules` reflects decisions I made about what makes sense in a real invoicing workflow (e.g. why Disputed can go to both Paid and Cancelled, why Draft can't jump to Paid).

- **The multi-tenant design** — the `ITenantContext` abstraction and the EF global query filter approach. AI suggested a middleware-based tenant resolver that stored TenantId in a singleton; I changed it to a scoped service seeded from the JWT claim, which is the correct pattern.

- **The DTO shape** — AI's first attempt at DTOs was too verbose. I pruned it to what a real API client would actually want, and added `AvailableTransitions` to `InvoiceDetail` which it didn't suggest.

- **The database indexing** — AI suggested indexes that didn't lead with `TenantId`. I corrected these. An index on `(Status)` without `TenantId` would scan all tenants on every query.

- **Test coverage choices** — AI suggested happy-path tests only. I added the cross-tenant isolation test and the terminal status tests because those are the failure modes that matter in production.

## What AI Got Wrong

- **Query filter scope** — suggested capturing TenantId in a `static` field on the DbContext. That would be a catastrophic shared-state bug in a multi-tenant API. Fixed to use constructor injection from the scoped `ITenantContext`.

- **Status enum serialisation** — generated code that left enums as integers in JSON responses. Changed to `JsonStringEnumConverter` everywhere.

- **Dashboard query** — initial version did the right aggregations but loaded all line items via navigation properties unnecessarily. Simplified the projection.

## What I Wrote or Significantly Changed

- `InvoiceStatusRules.cs` — entirely my own design
- `TenantContext.cs` — rewrote the AI version completely (wrong scope, wrong exception type)
- All index definitions in `AppDb.cs` — corrected to lead with TenantId
- `SOLUTION_NOTES.md` — written by me; AI drafted a few sections which I rewrote
- Test scenarios — added isolation and edge case tests that AI didn't generate
