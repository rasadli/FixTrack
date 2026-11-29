# FixTrack backend

ASP.NET Core (.NET 10) API with PostgreSQL through EF Core (Npgsql). The API contract is in [`docs/API_V2.md`](../docs/API_V2.md).

## Projects

| Project | Contents |
|---|---|
| `FixTrack.Domain` | Entities (`User`, `RepairCase`, `StatusChange`, `CaseAssessment`, `AiPrediction`, `ManagerReview`), enums, case rules (overdue, needs review, AI flag) |
| `FixTrack.Application` | Response envelope and error types shared by the endpoints |
| `FixTrack.Infrastructure` | `FixTrackDbContext`, table mappings, migrations, demo data seeder |
| `FixTrack.Api` | Program, endpoints, configuration |
| `tests/FixTrack.Tests` | xUnit tests; database tests run against a real PostgreSQL started by Testcontainers |

## Run locally

Requires the .NET 10 SDK and Docker. The development database runs on host port **55432**, so it does not clash with a PostgreSQL already installed on 5432/5433.

```powershell
docker run -d --name fixtrack-postgres -e POSTGRES_USER=fixtrack -e POSTGRES_PASSWORD=fixtrack_dev -e POSTGRES_DB=fixtrack -p 55432:5432 -v fixtrack-pgdata:/var/lib/postgresql/data postgres:17-alpine
```
```powershell
dotnet run --project src/FixTrack.Api
```

On startup the API applies migrations and, in Development, seeds demo data into an empty database. Then open:

- `http://localhost:5072/health` → `{"status":"ok"}`
- `http://localhost:5072/health/db` → `{"status":"ok"}`, or `503 {"status":"unavailable"}` if PostgreSQL is down
- `http://localhost:5072/swagger`

To start again from an empty database: `docker rm -f fixtrack-postgres` and `docker volume rm fixtrack-pgdata`.

## Demo accounts (development seed)

Password for all: `FixTrack123!` (stored as a PBKDF2 hash).

| Email | Role |
|---|---|
| `frontdesk@fixtrack.local` | FrontDesk |
| `tech1@fixtrack.local` | Technician |
| `tech2@fixtrack.local` | Technician |
| `manager@fixtrack.local` | Manager |

The seed also creates seven cases: `FT-84A2` (diagnosing), `FT-3K9D` (warranty, in repair), `FT-7Q2M` (return, new, unassigned), `FT-5T8X` (closed, repaired), `FT-9W4C` (estimate above the AI range, waiting for manager review), `FT-2H6P` (overdue), `FT-6R3N` (flagged, approved by the manager).

## Configuration

| Setting (environment variable) | Default | Purpose |
|---|---|---|
| `ConnectionStrings__FixTrack` | Development: `localhost:55432` | PostgreSQL connection string |
| `Database__MigrateOnStartup` | `true` | Apply pending migrations at startup |
| `Database__SeedDemoData` | `true` in Development, `false` otherwise | Seed demo users and cases into an empty database |
| `ASPNETCORE_URLS` | `http://localhost:5072` | Set to `http://+:8080` in Docker |

Docker Compose example for the backend service:

```yaml
environment:
  ConnectionStrings__FixTrack: "Host=postgres;Port=5432;Database=fixtrack;Username=fixtrack;Password=${POSTGRES_PASSWORD}"
  Database__SeedDemoData: "true"
  ASPNETCORE_URLS: "http://+:8080"
```

## Database changes

```powershell
dotnet ef migrations add <Name> --project src/FixTrack.Infrastructure --startup-project src/FixTrack.Infrastructure --output-dir Persistence/Migrations
```

## Tests

Docker must be running; the tests start their own throwaway PostgreSQL container.

```powershell
dotnet test
```
