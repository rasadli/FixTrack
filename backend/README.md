# FixTrack backend

ASP.NET Core (.NET 10) API with PostgreSQL through EF Core (Npgsql). The API contract is in [`docs/API_V2.md`](../docs/API_V2.md).

## Projects

| Project | Contents |
|---|---|
| `FixTrack.Domain` | Entities (`User`, `RepairCase`, `StatusChange`, `CaseAssessment`, `AiPrediction`, `ManagerReview`), enums, case rules (overdue, needs review, AI flag) |
| `FixTrack.Application` | Response envelope, error types, request/response records, failed sign-in monitor |
| `FixTrack.Infrastructure` | `FixTrackDbContext`, table mappings, migrations, demo data seeder |
| `FixTrack.Api` | Program, controllers, JWT setup (`Auth/`), configuration |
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

## Docker image

`backend/Dockerfile` builds the API into a small runtime image:

- it listens on port 8080 and runs as a non-root user;
- it applies migrations on startup;
- its Docker health check calls `/health`;
- it runs in Production, so `JWT_SIGNING_KEY` must be set and Swagger is off.

```powershell
docker build -t fixtrack-backend backend
```
```powershell
docker run --rm -p 8080:8080 -e "ConnectionStrings__FixTrack=Host=host.docker.internal;Port=55432;Database=fixtrack;Username=fixtrack;Password=fixtrack_dev" -e JWT_SIGNING_KEY=local-dev-signing-key-0123456789abcdef -e Database__SeedDemoData=true fixtrack-backend
```

`host.docker.internal` reaches the development database on the host. In Docker Compose, use `Host=postgres;Port=5432` instead (see the example below).

## Sign-in

`POST /api/v1/auth/login` with `{ "email", "password" }` returns `{ token, expiresAt, user }`. Send the token as `Authorization: Bearer <token>` on every other `/api/v1` call (in Swagger: **Authorize**). Tokens last 8 hours.

- Missing or invalid token → `401 UNAUTHORIZED`; signed in but wrong role → `403 FORBIDDEN`. Both use the usual error envelope.
- All controller endpoints need a token unless marked `[AllowAnonymous]`. Use `[Authorize(Roles = RoleNames.FrontDeskOrManager)]` and the other constants in `Api/Auth/RoleNames.cs` for role rules.
- `GET /api/v1/auth/me` returns the signed-in user; `GET /api/v1/users?role=Technician` (FrontDesk, Manager) lists technicians.
- Wrong passwords are counted across all accounts. 10 failures within 5 minutes send one `[SECURITY]` alert, then at most one more per 5 minutes (see Alerts below).

## Cases

Endpoints and roles follow [`docs/API_V2.md`](../docs/API_V2.md). Details the contract leaves open:

- **Create/edit body** (`POST /cases`, `PUT /cases/{id}`): `{ caseType, customer: { name, phone, email? }, deviceCategory, device, issueDescription, assignedTechnicianId? }`. `PUT` replaces all of these fields. Status only changes through `/status` and `/close`.
- **Tracking codes** look like `FT-7Q2M`: four characters without 0/O/1/I.
- **Phone numbers** are stored as `+994501234567` (spaces, dashes and brackets removed). Search also finds local input such as `050 123 45 67`.
- **List** (`GET /cases`) returns rows without history or assessment: `id, trackingCode, caseType, status, customer, deviceCategory, device, assignedTechnician, createdAt, updatedAt, estimatedCompletionDate, isOverdue, needsReview`, newest first, 10 per page (max 50).
- **Full case** responses always include every field, using `null` for empty ones, and add `needsReview`.
- **Status rules:**
  - Changing to the current status is a `400`.
  - `Closed` is only reachable through `/close`.
  - Moving to `ReadyForPickup` sets `completedAt`.
  - A closed case can no longer be edited or change status: `409 CONFLICT`.
- **Public tracking** hides a flagged estimate's cost until a manager approves it. It allows 30 requests per minute per address; more get `429 TOO_MANY_REQUESTS`.

## Assessment, AI estimate and manager review

`PUT /cases/{id}/assessment` (Technician, Manager) takes this body:

`{ diagnosis, repairNotes?, partsNeeded?: [], partsAvailable, estimatedCost, estimatedDays, estimatedCompletionDate?, explanation? }`

1. The backend sends `POST /predict` to the AI service (see [`docs/AI_SERVICE_CONTRACT.md`](../docs/AI_SERVICE_CONTRACT.md)).
   - `technicianOpenCases` is the assigned technician's count of cases not yet `ReadyForPickup` or `Closed`.
2. If the cost or days fall outside the AI range, the estimate is **flagged** with reasons such as `COST_ABOVE_RANGE`.
   - It is only saved with an `explanation` of at least 20 characters.
   - Without one, the response is `400 VALIDATION_ERROR` on `explanation`, the message shows the AI range, and nothing is saved.
3. If the AI service is down, slow (over 5 s) or returns a bad range, the assessment is saved anyway:
   - `aiPrediction: null` and `flagged: false`;
   - the message is "Assessment saved, but the AI estimate is unavailable."
4. Other details:
   - `estimatedCompletionDate` defaults to today + `estimatedDays`.
   - Saving again replaces the assessment and removes an earlier manager review.

`POST /cases/{id}/review` (Manager) takes `{ decision: "Approved" | "Rejected", note }`. It only works on a flagged estimate that has not been reviewed yet; otherwise it returns `409`.

- **Approved:** the cost also appears on the public tracking page.
- **Rejected:** the technician submits a new assessment.

## Manager dashboard

`GET /api/v1/dashboard` (Manager) returns:

```json
{
  "counts": { "open": 6, "overdue": 1, "needsReview": 1,
              "byStatus": { "Received": 1, "Diagnosing": 1, "AwaitingParts": 2, "InRepair": 2, "ReadyForPickup": 0, "Closed": 1 } },
  "overdue": [ ...cases ], "needsReview": [ ...cases ], "recent": [ ...cases ]
}
```

- **Lists:** the items use the same row shape as `GET /cases`.
  - `overdue`: most overdue first, up to 20.
  - `needsReview`: waiting longest first, up to 20.
  - `recent`: the 10 most recently created or changed cases.
- **Counts:** `open` is every case that is not `Closed`. `byStatus` always lists all six statuses and is an addition to the contract, meant for a chart.
- **Closed cases never need review.** This applies to the dashboard, the case list and the full case.

The demo cases' dates are relative to when the database was seeded. On an older dev database, more cases become overdue over time; recreate it to reset them.

## Alerts (Telegram)

The backend sends two alerts, with the wording from the project proposal:

| Alert | When |
|---|---|
| `[SECURITY] Repeated failed sign-ins were detected. 10 failed sign-ins in the last 5 minutes.` | 10 wrong passwords (any accounts) within 5 minutes; then at most one more per 5 minutes |
| `[REVIEW] Case FT-9W4C has an estimate outside the AI range and requires manager review. Reasons: COST_ABOVE_RANGE.` | each time a technician saves an estimate that is flagged |

- **Always logged:** every alert is written to the backend log as a warning.
- **Sent to Telegram** when `TELEGRAM_BOT_TOKEN` and `TELEGRAM_CHAT_ID` are set (in `.env` for Docker Compose). Without them the backend logs "Telegram alerts are off" at startup.
- **Never slows a request:** alerts go into an in-memory queue, and a background worker sends them, trying up to 3 times. If Telegram is down, a sign-in or assessment still answers normally.
- **The bot token is never written to the log.** Telegram puts it in the request address, so HTTP request logging is switched off for the Telegram client.

To test: put the real values in `.env`, run `docker compose up --build -d`, then enter 10 wrong passwords on the login page, or save an assessment far above the AI range with an explanation. `docker compose logs backend` shows each alert and "Alert sent to Telegram."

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
| `JWT_SIGNING_KEY` (or `Jwt__SigningKey`) | Development: random key per start | Secret for signing tokens, at least 32 characters. **Required outside Development**: the API refuses to start without it |
| `Jwt__LifetimeMinutes` | `480` | Token lifetime |
| `Cors__AllowedOrigins__0`, `__1`, … | `http://localhost:5173`, `http://localhost:3000` | Frontend origins allowed to call the API |
| `Security__FailedSignIns__Threshold` / `__WindowMinutes` | `10` / `5` | When the failed sign-in alert fires |
| `RateLimiting__PublicTracking__PermitLimit` / `__WindowSeconds` | `30` / `60` | Public tracking lookups allowed per client address |
| `AiService__BaseUrl` | `http://localhost:8000` | AI service address; `http://ai-service:8000` in Docker Compose |
| `AiService__TimeoutSeconds` | `5` | How long to wait for a prediction before saving without it |
| `TELEGRAM_BOT_TOKEN`, `TELEGRAM_CHAT_ID` | not set (alerts only logged) | Telegram bot and chat for `[SECURITY]` and `[REVIEW]` alerts |
| `ASPNETCORE_URLS` | `http://localhost:5072` | Set to `http://+:8080` in Docker |

Without `JWT_SIGNING_KEY` in Development, the key changes on every restart, so sign in again after restarting the API.

Docker Compose example for the backend service:

```yaml
environment:
  ConnectionStrings__FixTrack: "Host=postgres;Port=5432;Database=fixtrack;Username=fixtrack;Password=${POSTGRES_PASSWORD}"
  JWT_SIGNING_KEY: "${JWT_SIGNING_KEY}"
  AiService__BaseUrl: "http://ai-service:8000"
  Database__SeedDemoData: "true"
  ASPNETCORE_URLS: "http://+:8080"
```

Generate a signing key for `.env` with:

```powershell
$b = New-Object byte[] 48; [Security.Cryptography.RandomNumberGenerator]::Create().GetBytes($b); [Convert]::ToBase64String($b)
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
