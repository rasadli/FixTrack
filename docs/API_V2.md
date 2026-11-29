# FixTrack API v2 (final project)

This contract is shared by the backend, frontend and AI service. Change it only through a pull request that all three members approve.

Base URL: `http://localhost:8080` in Docker, `http://localhost:5072` with `dotnet run`

Every JSON response keeps the Assignment 2 envelope:
`{ "success": true, "message": "...", "data": ..., "meta"?: {...} }` and
`{ "success": false, "error": { "code": "...", "message": "...", "details"?: [{ "field", "message" }] } }`.

Auth: `Authorization: Bearer <JWT>`. Roles: `FrontDesk`, `Technician`, `Manager`.

| Method | Path | Roles | Purpose |
|---|---|---|---|
| POST | `/api/v1/auth/login` | anonymous | `{ email, password }` → `{ token, expiresAt, user: { id, name, email, role } }` |
| GET | `/api/v1/auth/me` | any | current user |
| GET | `/api/v1/cases?status=&q=&trackingCode=&assignedToMe=&page=&perPage=` | any staff | list + search (FR-05). `q` matches customer name/phone/email/device |
| POST | `/api/v1/cases` | FrontDesk, Manager | create (FR-02) |
| GET | `/api/v1/cases/{id}` | any staff | full case incl. `statusHistory`, `assessment`, `aiPrediction`, `review` |
| PUT | `/api/v1/cases/{id}` | FrontDesk, Manager | edit customer/device/issue/type/assigned technician |
| DELETE | `/api/v1/cases/{id}` | Manager | delete |
| POST | `/api/v1/cases/{id}/status` | any staff | `{ status, note? }` → appends history entry with user + time (FR-03) |
| PUT | `/api/v1/cases/{id}/assessment` | Technician, Manager | `{ diagnosis, repairNotes, partsNeeded[], partsAvailable, estimatedCost, estimatedDays, estimatedCompletionDate, explanation? }` → calls AI, sets `flagged`; **400 `VALIDATION_ERROR` on `explanation`** if flagged and explanation missing/short (FR-04, 09–12) |
| POST | `/api/v1/cases/{id}/review` | Manager | `{ decision: "Approved" \| "Rejected", note }` for flagged estimates (FR-13) |
| POST | `/api/v1/cases/{id}/close` | FrontDesk, Manager | `{ outcome, completedAt? }` → sets `closedAt`, status `Closed` (FR-07) |
| GET | `/api/v1/dashboard` | Manager | `{ counts: { open, overdue, needsReview }, overdue: [...], needsReview: [...], recent: [...] }` (FR-08) |
| GET | `/api/v1/users?role=Technician` | FrontDesk, Manager | for the "assign technician" dropdown |
| GET | `/api/v1/public/track/{trackingCode}` | anonymous | `{ trackingCode, caseType, device, status, createdAt, estimatedCompletionDate?, estimatedCost?, outcome?, closedAt?, statusHistory: [{ status, at }] }` — **no customer data, no staff names** (FR-06) |
| GET | `/health` | anonymous | `{ status: "ok" }` |
| GET | `/health/db` | anonymous | 200 if PostgreSQL answers, else 503 |
| GET | `/api/v1/greeting` | anonymous | kept from Assignment 2 |

Enums (sent as strings):
- `caseType`: `Repair`, `Warranty`, `Return`
- `status`: `Received`, `Diagnosing`, `AwaitingParts`, `InRepair`, `ReadyForPickup`, `Closed`
- `outcome`: `Repaired`, `Replaced`, `ReturnApproved`, `RequestRejected`
- `deviceCategory`: `Laptop`, `Smartphone`, `Tablet`, `Desktop`, `Headphones`, `Smartwatch`, `Other`
- `role`: `FrontDesk`, `Technician`, `Manager`

Case JSON (`data` of GET `/cases/{id}`):
```json
{
  "id": "6f1c…", "trackingCode": "FT-84A2", "caseType": "Repair", "status": "Diagnosing",
  "customer": { "name": "Aylin Mammadova", "phone": "+994501234567", "email": "aylin@example.com" },
  "deviceCategory": "Laptop", "device": "Lenovo ThinkPad T14", "issueDescription": "Does not power on after a liquid spill.",
  "assignedTechnician": { "id": "…", "name": "Tural Technician" },
  "createdAt": "…", "createdBy": { "id": "…", "name": "…" }, "updatedAt": "…",
  "estimatedCompletionDate": "2026-12-05", "completedAt": null, "closedAt": null, "outcome": null,
  "isOverdue": false,
  "assessment": { "diagnosis": "…", "repairNotes": "…", "partsNeeded": ["keyboard"], "partsAvailable": true,
                  "estimatedCost": 150, "estimatedDays": 3, "explanation": null, "flagged": false,
                  "flagReasons": [], "assessedBy": { "id": "…", "name": "…" }, "assessedAt": "…" },
  "aiPrediction": { "costLow": 80, "costHigh": 170, "daysLow": 2, "daysHigh": 5, "currency": "AZN", "modelVersion": "gbr-q-1", "predictedAt": "…" },
  "review": null,
  "statusHistory": [ { "status": "Received", "note": null, "changedBy": { "id": "…", "name": "…" }, "changedAt": "…" } ]
}
```

Rules:
- Overdue = `estimatedCompletionDate < today` and status ≠ `ReadyForPickup`/`Closed`.
- Flagged = `estimatedCost` outside `[costLow, costHigh]` **or** `estimatedDays` outside `[daysLow, daysHigh]`. `flagReasons` e.g. `["COST_ABOVE_RANGE"]`.
- Needs review = flagged and no manager review yet.
- If the AI service is down, the assessment is still saved with `aiPrediction: null`, `flagged: false`, and the response `message` says the AI estimate is unavailable.

Seed users (development only, password `FixTrack123!`, stored hashed):
`frontdesk@fixtrack.local` (FrontDesk), `tech1@fixtrack.local`, `tech2@fixtrack.local` (Technician), `manager@fixtrack.local` (Manager).

CORS: backend allows `http://localhost:5173` (Vite dev) and `http://localhost:3000` (Docker frontend).

## Ports (Docker Compose)

| Service | Port |
|---|---|
| frontend (nginx) | 3000 |
| backend | 8080 |
| ai-service | 8000 |
| postgres | 5432 |
| uptime-kuma | 3001 |

Secrets (`TELEGRAM_BOT_TOKEN`, `TELEGRAM_CHAT_ID`, `JWT_SIGNING_KEY`, `POSTGRES_PASSWORD`) live in `.env` (git-ignored). `.env.example` is committed with placeholders.
