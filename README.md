# Invoice API

A multi-tenant invoice management API built with ASP.NET Core 8, EF Core, and SQL Server.

## Quick Start

**Prerequisites:** .NET 8 SDK, SQL Server (LocalDB, Docker, or full install)

```bash
# 1. Clone and restore
git clone <repo>
cd InvoiceApi
dotnet restore

# 2. Update the connection string if needed
# src/InvoiceApi/appsettings.Development.json

# 3. Run (migrations apply automatically in dev)
cd src/InvoiceApi
dotnet run

# Swagger UI: https://localhost:5001/swagger
```

**With Docker Compose (SQL Server included):**

```bash
docker-compose up
```

**Running tests:**

```bash
dotnet test
```

## Getting a Token (Dev)

The API uses JWT auth. For local dev, you can generate a token using the `/auth/token` dev-only endpoint (see Swagger), or use any JWT tool with the settings in `appsettings.Development.json`.

The token needs two claims:
- `tenant_id` — a GUID identifying the organization
- `sub` — the user ID

## API Summary

| Method | Path | Description |
|--------|------|-------------|
| POST | `/api/invoices` | Create invoice |
| GET | `/api/invoices` | List with filters + pagination |
| GET | `/api/invoices/{id}` | Invoice detail |
| PATCH | `/api/invoices/{id}/status` | Update status |
| GET | `/api/invoices/dashboard` | Summary stats |

See [SOLUTION_NOTES.md](./SOLUTION_NOTES.md) for architecture decisions.
