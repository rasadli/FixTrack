# FixTrack API v2 (final project)

This contract is shared by the backend, frontend and AI service. Change it only through a pull request that all three members approve.

Base URL: `http://localhost:8080` in Docker, `http://localhost:5072` with `dotnet run`. All API paths start with `/api/v1`.

## Responses

Every JSON response keeps the Assignment 2 envelope:

- success: `{ "success": true, "message": "...", "data": ..., "meta"?: {...} }` — `meta` only on the case list: `{ total, page, perPage, totalPages }`
- error: `{ "success": false, "error": { "code": "...", "message": "...", "details"?: [{ "field", "message" }] } }`

| Status | `error.code` | When |
|---|---|---|
| 400 | `VALIDATION_ERROR` | invalid body or query; `details` names each field (nested fields as `customer.name`) |
| 401 | `UNAUTHORIZED` | missing, invalid or expired token; wrong email or password |
| 403 | `FORBIDDEN` | signed in, but the role is not allowed |
| 404 | `NOT_FOUND` | unknown case, tracking code or URL |
| 409 | `CONFLICT` | the case's state does not allow the change (closed case; nothing to review; already reviewed) |
| 429 | `TOO_MANY_REQUESTS` | public tracking limit reached |

Unknown JSON fields are rejected (`400`, "x is not an allowed field."). Enums are sent and received as strings. Times are ISO 8601 with an offset (`2026-12-01T09:30:00+00:00`); `estimatedCompletionDate` is a date (`2026-12-05`).

## Endpoints

Auth: `Authorization: Bearer <JWT>`. Roles: `FrontDesk`, `Technician`, `Manager`. Every endpoint needs a token unless it says anonymous.

| Method | Path | Roles | Purpose |
|---|---|---|---|
| POST | `/api/v1/auth/login` | anonymous | `{ email, password }` → `{ token, expiresAt, user: { id, name, email, role } }`; token lasts 8 hours |
| GET | `/api/v1/auth/me` | any | current user `{ id, name, email, role }` |
| GET | `/api/v1/users?role=Technician` | FrontDesk, Manager | users for the "assign technician" dropdown, sorted by name |
| GET | `/api/v1/cases?status=&q=&trackingCode=&assignedToMe=&page=&perPage=` | any staff | list + search (FR-05), newest first; `q` (up to 100 chars) matches customer name/phone/email/device; `assignedToMe=true` shows the caller's cases; 10 per page, max 50 |
| POST | `/api/v1/cases` | FrontDesk, Manager | create (FR-02) → `201` with the full case |
| GET | `/api/v1/cases/{id}` | any staff | full case incl. `statusHistory`, `assessment`, `aiPrediction`, `review` |
| PUT | `/api/v1/cases/{id}` | FrontDesk, Manager | edit customer/device/issue/type/assigned technician (replaces these fields) |
| DELETE | `/api/v1/cases/{id}` | Manager | delete with its history, assessment, prediction, review and evidence → `data: null` |
| POST | `/api/v1/cases/{id}/status` | any staff | `{ status, note? }` → appends history entry with user + time (FR-03) |
| PUT | `/api/v1/cases/{id}/assessment` | Technician, Manager | technician estimate; calls the AI service and flags it (FR-04, FR-09–12) |
| POST | `/api/v1/cases/{id}/review` | Manager | `{ decision: "Approved" \| "Rejected", note }` for flagged estimates (FR-13) |
| GET | `/api/v1/cases/{id}/evidence` | any staff | evidence files of the case, oldest first, without the file content |
| POST | `/api/v1/cases/{id}/evidence` | any staff | `multipart/form-data` with `file` and optional `note` → `201` with the evidence entry |
| GET | `/api/v1/cases/{id}/evidence/{evidenceId}/file` | any staff | the file itself (`image/jpeg`, `image/png` or `application/pdf`) |
| DELETE | `/api/v1/cases/{id}/evidence/{evidenceId}` | Manager | delete one evidence file → `data: null` |
| POST | `/api/v1/cases/{id}/close` | FrontDesk, Manager | `{ outcome, completedAt? }` → sets `closedAt`, status `Closed` (FR-07) |
| GET | `/api/v1/dashboard` | Manager | counts and lists for the manager (FR-08) |
| GET | `/api/v1/public/track/{trackingCode}` | anonymous | case status for customers — **no customer data, no staff names** (FR-06) |
| GET | `/health` | anonymous | `{ "status": "ok" }` |
| GET | `/health/db` | anonymous | `200 { "status": "ok" }` if PostgreSQL answers, else `503 { "status": "unavailable" }` |
| GET | `/api/v1/greeting` | anonymous | HTML page kept from Assignment 2 |

Enums:
- `caseType`: `Repair`, `Warranty`, `Return`
- `status`: `Received`, `Diagnosing`, `AwaitingParts`, `InRepair`, `ReadyForPickup`, `Closed`
- `outcome`: `Repaired`, `Replaced`, `ReturnApproved`, `RequestRejected`
- `deviceCategory`: `Laptop`, `Smartphone`, `Tablet`, `Desktop`, `Headphones`, `Smartwatch`, `Other`
- `role`: `FrontDesk`, `Technician`, `Manager`
- `decision`: `Approved`, `Rejected`
- `flagReasons`: `COST_BELOW_RANGE`, `COST_ABOVE_RANGE`, `DAYS_BELOW_RANGE`, `DAYS_ABOVE_RANGE`

## Cases

Create and edit body (`POST /cases`, `PUT /cases/{id}`):

```json
{
  "caseType": "Repair",
  "customer": { "name": "Aylin Mammadova", "phone": "+994 50 123 45 67", "email": "aylin@example.com" },
  "deviceCategory": "Laptop",
  "device": "Lenovo ThinkPad T14",
  "issueDescription": "Does not power on after a liquid spill.",
  "assignedTechnicianId": "…"
}
```

| Field | Rule |
|---|---|
| `caseType`, `deviceCategory` | required enum |
| `customer.name` | 2–100 characters |
| `customer.phone` | 7–15 digits, may start with `+`; spaces, dashes and brackets allowed; stored as `+994501234567` |
| `customer.email` | optional, valid email, stored in lower case |
| `device` | 2–100 characters |
| `issueDescription` | 10–1000 characters |
| `assignedTechnicianId` | optional; must be a Technician's id; `null` removes the technician |

A new case starts as `Received` with a tracking code like `FT-7Q2M` (`FT-` + 4 characters without 0/O/1/I) and one history entry.

List row (`GET /cases` items and the dashboard lists):

```json
{
  "id": "…", "trackingCode": "FT-84A2", "caseType": "Repair", "status": "Diagnosing",
  "customer": { "name": "…", "phone": "…", "email": null },
  "deviceCategory": "Laptop", "device": "…",
  "assignedTechnician": { "id": "…", "name": "…" },
  "createdAt": "…", "updatedAt": "…", "estimatedCompletionDate": "2026-12-05",
  "isOverdue": false, "needsReview": false
}
```

Full case (`data` of `GET /cases/{id}` and of every change). Optional fields are always present, as `null` when empty:

```json
{
  "id": "6f1c…", "trackingCode": "FT-84A2", "caseType": "Repair", "status": "Diagnosing",
  "customer": { "name": "Aylin Mammadova", "phone": "+994501234567", "email": "aylin@example.com" },
  "deviceCategory": "Laptop", "device": "Lenovo ThinkPad T14", "issueDescription": "Does not power on after a liquid spill.",
  "assignedTechnician": { "id": "…", "name": "Tural Mammadli" },
  "createdAt": "…", "createdBy": { "id": "…", "name": "…" }, "updatedAt": "…",
  "estimatedCompletionDate": "2026-12-05", "completedAt": null, "closedAt": null, "outcome": null,
  "isOverdue": false, "needsReview": false,
  "assessment": { "diagnosis": "…", "repairNotes": "…", "partsNeeded": ["keyboard"], "partsAvailable": true,
                  "estimatedCost": 150, "estimatedDays": 3, "explanation": null, "flagged": false,
                  "flagReasons": [], "assessedBy": { "id": "…", "name": "…" }, "assessedAt": "…" },
  "aiPrediction": { "costLow": 80, "costHigh": 170, "daysLow": 2, "daysHigh": 5, "currency": "AZN", "modelVersion": "gbr-q-1", "predictedAt": "…" },
  "review": null,
  "statusHistory": [ { "status": "Received", "note": null, "changedBy": { "id": "…", "name": "…" }, "changedAt": "…" } ]
}
```

`review`, when present: `{ "decision": "Approved", "note": "…", "reviewedBy": { "id", "name" }, "reviewedAt": "…" }`.

Status and closing:
- `POST /status`: `note` up to 500 characters. `400` if the case already has that status; `Closed` is only reachable through `/close`. Moving to `ReadyForPickup` sets `completedAt` (if not set yet).
- `POST /close`: `outcome` required; `completedAt` optional, between the case's creation and now (defaults to the existing `completedAt`, else now). Adds a `Closed` history entry with the note `Outcome: <outcome>`.
- A closed case cannot be edited, change status, be assessed or reviewed, or be closed again: `409 CONFLICT`.

## Assessment and review

`PUT /cases/{id}/assessment`:

```json
{ "diagnosis": "…", "repairNotes": "…", "partsNeeded": ["keyboard"], "partsAvailable": true,
  "estimatedCost": 150, "estimatedDays": 3, "estimatedCompletionDate": "2026-12-05", "explanation": null }
```

| Field | Rule |
|---|---|
| `diagnosis` | required, 5–1000 characters |
| `repairNotes` | optional, up to 2000 characters |
| `partsNeeded` | optional, up to 20 items, each 1–50 characters (duplicates removed) |
| `partsAvailable` | required |
| `estimatedCost` | required, 0–100000 AZN, at most 2 decimals |
| `estimatedDays` | required whole number, 0–365 |
| `estimatedCompletionDate` | optional, today to 365 days ahead; defaults to today + `estimatedDays` |
| `explanation` | optional, up to 1000 characters; required (≥ 20 characters) when the estimate is flagged |

What happens:
1. The backend calls the AI service (`docs/AI_SERVICE_CONTRACT.md`) with the case type, device category, issue, diagnosis, parts, parts availability and the assigned technician's number of open cases.
2. Flagged = `estimatedCost` outside `[costLow, costHigh]` **or** `estimatedDays` outside `[daysLow, daysHigh]` (bounds included). `flagReasons` lists why.
3. Flagged without an explanation of at least 20 characters → `400 VALIDATION_ERROR` with one `details` entry for `explanation` whose message shows the AI range. Nothing is saved.
4. Saved messages: `Assessment saved. The estimate is within the AI range.` / `Assessment saved. The estimate is outside the AI range and needs manager review.`
5. If the AI service is down, slower than 5 seconds or returns an unusable answer, the assessment is still saved with `aiPrediction: null`, `flagged: false`, and the message `Assessment saved, but the AI estimate is unavailable.`
6. Saving again replaces the assessment and prediction and removes an earlier manager review.

`POST /cases/{id}/review`: `decision` required, `note` 5–1000 characters. Only for a flagged estimate without a review, otherwise `409`. `Approved` → message `Estimate approved.`; `Rejected` → `Estimate rejected. The technician needs to submit a new assessment.`

## Evidence

Photos and documents for a case, such as the device's condition at intake, a damaged part or a warranty receipt. Staff only; the public tracking response never includes evidence.

Entry: `{ "id", "fileName", "contentType", "sizeBytes", "note", "uploadedBy": { "id", "name" }, "uploadedAt" }`.

- `file` is required: JPEG, PNG or PDF, up to 5 MB. The type is detected from the file's first bytes, not from its name or the browser's `Content-Type`; anything else is `400` on `file`.
- `note` is optional, up to 500 characters. The file name is reduced to its last path segment, up to 200 characters.
- A closed case cannot receive new evidence, and a case holds at most 20 files: `409 CONFLICT`.
- Unknown case → `404` (`Case not found.`); unknown evidence → `404` (`Evidence not found.`). A non-multipart body → `415`.
- Files are served with `X-Content-Type-Options: nosniff`. Messages: `Evidence retrieved.`, `Evidence added.`, `Evidence deleted.`

## Dashboard

`GET /dashboard` (Manager):

```json
{
  "counts": { "open": 6, "overdue": 1, "needsReview": 1,
              "byStatus": { "Received": 1, "Diagnosing": 1, "AwaitingParts": 2, "InRepair": 2, "ReadyForPickup": 0, "Closed": 1 } },
  "overdue": [ ...rows ], "needsReview": [ ...rows ], "recent": [ ...rows ]
}
```

`open` = not `Closed`. `overdue`: most overdue first, up to 20. `needsReview`: waiting longest first, up to 20. `recent`: the 10 most recently created or changed cases. `byStatus` always lists all six statuses.

## Public tracking

`GET /public/track/{trackingCode}` (anonymous, case-insensitive code):

```json
{ "trackingCode": "FT-84A2", "caseType": "Repair", "device": "Lenovo ThinkPad T14", "status": "InRepair",
  "createdAt": "…", "estimatedCompletionDate": "2026-12-05", "estimatedCost": 150,
  "outcome": "Repaired", "closedAt": "…",
  "statusHistory": [ { "status": "Received", "at": "…" } ] }
```

- Empty optional fields (`estimatedCompletionDate`, `estimatedCost`, `outcome`, `closedAt`) are left out.
- `estimatedCost` is shown when the estimate is in range, or flagged and approved by a manager; it is hidden while waiting for review or after a rejection.
- `404` "No case found for this tracking code."; more than 30 lookups per minute from one address → `429`.

## Rules

- Overdue = `estimatedCompletionDate < today (UTC)` and status ≠ `ReadyForPickup`/`Closed`.
- Needs review = flagged, no manager review yet, and the case is not `Closed`.
- 10 failed sign-ins (any accounts) within 5 minutes → one `[SECURITY]` alert, then at most one per 5 minutes. A newly flagged estimate → one `[REVIEW]` alert. Both are written to the backend log and sent to Telegram when `TELEGRAM_BOT_TOKEN` and `TELEGRAM_CHAT_ID` are set.

Seed users (development only, password `FixTrack123!`, stored hashed):
`frontdesk@fixtrack.local` (FrontDesk), `tech1@fixtrack.local`, `tech2@fixtrack.local` (Technician), `manager@fixtrack.local` (Manager).

CORS: backend allows `http://localhost:5173` (Vite dev) and `http://localhost:3000` (Docker frontend).

## Ports (Docker Compose)

| Service | Port |
|---|---|
| frontend (nginx) | 3000 |
| backend | 8080 |
| ai-service | 8000 |
| postgres | inside the Docker network only (no host port; use 55432 if one is needed) |
| uptime-kuma | 3001 |

Backend environment variables: `ConnectionStrings__FixTrack`, `JWT_SIGNING_KEY`, `Database__SeedDemoData`, `AiService__BaseUrl`, `TELEGRAM_BOT_TOKEN`, `TELEGRAM_CHAT_ID` (full list in `backend/README.md`).

Secrets (`TELEGRAM_BOT_TOKEN`, `TELEGRAM_CHAT_ID`, `JWT_SIGNING_KEY`, `POSTGRES_PASSWORD`) live in `.env` (git-ignored). `.env.example` is committed with placeholders.
