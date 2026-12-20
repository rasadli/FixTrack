# FixTrack

FixTrack is a repair, warranty and return case management system for an electronics repair shop, built for **CSCI 3509 — Introduction to Software Engineering** (ADA University, Fall 2026, Group 9).

Front-desk staff register a device and give the customer a tracking code. Technicians record a diagnosis and their cost and time estimate. An AI service predicts a cost range and a completion-time range for the same case; an estimate outside that range is flagged, needs an explanation and goes to a manager for approval. Customers follow their case on a public page with the tracking code, and the team gets Telegram alerts when a service goes down, when someone keeps entering wrong passwords, or when an estimate needs review.

- **Repository:** https://github.com/rasadli/FixTrack
- **Presentation slides:** _link to be added_
- **Use cases:** [`docs/USE_CASES.md`](docs/USE_CASES.md) · **AI-use disclosure:** [`docs/AI_DISCLOSURE.md`](docs/AI_DISCLOSURE.md)

> **Assignment 2** (the in-memory REST API with mock tokens) is preserved unchanged on the [`rest-assignment`](https://github.com/rasadli/FixTrack/tree/rest-assignment) branch.

---

## Contents

1. [Features](#1-features)
2. [Architecture](#2-architecture) (system, database and sequence diagrams, API endpoints)
3. [Run with Docker](#3-run-with-docker)
4. [Demo accounts and data](#4-demo-accounts-and-data)
5. [Demo walkthrough](#5-demo-walkthrough)
6. [Requirements coverage](#6-requirements-coverage)
7. [Monitoring and alerts](#7-monitoring-and-alerts)
8. [Tests](#8-tests)
9. [Development without Docker](#9-development-without-docker)
10. [Project structure and documentation](#10-project-structure-and-documentation)
11. [Security](#11-security)
12. [Limitations](#12-limitations)
13. [Team and contributions](#13-team-and-contributions)

## 1. Features

| Role | Can do |
|---|---|
| **Front desk** | Register repair, warranty and return cases; assign a technician; edit customer and device details; change status; close a case with an outcome |
| **Technician** | See their assigned cases; change status with a note; enter the diagnosis, parts, cost and time estimate and compare it with the AI range |
| **Manager** | Everything above, plus the dashboard (open, overdue, needs review), approving or rejecting flagged estimates, and deleting cases |
| **Customer** (no account) | Check status, estimated completion date and approved cost with the tracking code |

Every status change is stored with the user and the time. Staff can attach evidence to a case (photos of the device's condition, damaged parts, receipts or warranty papers; JPEG, PNG or PDF up to 5 MB); customers never see it. Cases can be searched by tracking code, customer name, phone, email or device, and filtered by status.

## 2. Architecture

```mermaid
flowchart LR
    browser["Browser<br/>staff and customers"]
    subgraph compose["Docker Compose"]
        frontend["frontend<br/>React + TypeScript + MUI<br/>nginx :3000"]
        backend["backend<br/>ASP.NET Core .NET 10<br/>:8080"]
        ai["ai-service<br/>FastAPI + scikit-learn<br/>:8000"]
        db[("postgres<br/>PostgreSQL 17")]
        kuma["uptime-kuma<br/>:3001"]
    end
    telegram["Telegram<br/>team chat"]

    browser -->|"pages"| frontend
    browser -->|"REST + JWT"| backend
    backend -->|"EF Core"| db
    backend -->|"POST /predict"| ai
    backend -->|"[SECURITY] / [REVIEW] / [AI]"| telegram
    kuma -->|"health checks"| frontend
    kuma -->|"/health, /health/db"| backend
    kuma -->|"/health"| ai
    kuma -->|"[CRITICAL] / [WARNING]"| telegram
```

| Service | Technology | Owner | Details |
|---|---|---|---|
| `frontend` | React 19, TypeScript, Vite, Material UI, served by nginx | Khavar | [`frontend/README.md`](frontend/README.md) |
| `backend` | ASP.NET Core (.NET 10), EF Core + Npgsql, JWT | Rashad | [`backend/README.md`](backend/README.md) |
| `ai-service` | Python, FastAPI, scikit-learn gradient boosting (quantile regression) | Faig | [`ai-service/README.md`](ai-service/README.md), [`docs/AI_SERVICE.md`](docs/AI_SERVICE.md) |
| `postgres` | PostgreSQL 17 | Rashad (schema) | inside the Docker network only |
| `uptime-kuma` | Uptime Kuma + Telegram | Faig | [`docs/MONITORING.md`](docs/MONITORING.md) |

The backend is layered: `FixTrack.Api` (controllers, auth, configuration) → `FixTrack.Application` (request/response contracts, validation, use-case interfaces) and `FixTrack.Infrastructure` (EF Core, services, AI and Telegram clients) → `FixTrack.Domain` (entities and business rules such as overdue, needs-review and the AI flag rule).

The browser talks to the backend directly (CORS allows the frontend origins). The backend is the only service that reads the database or calls the AI service. Contracts between the parts are in [`docs/API_V2.md`](docs/API_V2.md) and [`docs/AI_SERVICE_CONTRACT.md`](docs/AI_SERVICE_CONTRACT.md).

### Database design

Seven PostgreSQL tables, created by EF Core migrations. Every table has a primary key; foreign keys connect cases to users and to their history, assessment, AI prediction, review and evidence files. Tracking codes and emails are unique, required columns are `NOT NULL`, text columns have length limits, and enums are stored as readable strings.

```mermaid
erDiagram
    users ||--o{ cases : "creates (created_by_id)"
    users |o--o{ cases : "is assigned (assigned_technician_id)"
    users ||--o{ status_changes : "changes (changed_by_id)"
    users ||--o{ case_assessments : "assesses (assessed_by_id)"
    users ||--o{ manager_reviews : "reviews (reviewed_by_id)"
    users ||--o{ case_evidence : "uploads (uploaded_by_id)"
    cases ||--|{ status_changes : "has history"
    cases ||--o| case_assessments : "has"
    cases ||--o| ai_predictions : "has"
    cases ||--o| manager_reviews : "has"
    cases ||--o{ case_evidence : "has evidence"

    users {
        uuid id PK
        string email UK
        string name
        string password_hash
        string role
        timestamptz created_at
    }
    cases {
        uuid id PK
        string tracking_code UK
        string case_type
        string status
        string customer_name
        string customer_phone
        string customer_email
        string device_category
        string device
        string issue_description
        uuid created_by_id FK
        uuid assigned_technician_id FK
        date estimated_completion_date
        string outcome
        timestamptz created_at
        timestamptz updated_at
        timestamptz completed_at
        timestamptz closed_at
    }
    status_changes {
        bigint id PK
        uuid case_id FK
        string status
        string note
        uuid changed_by_id FK
        timestamptz changed_at
    }
    case_assessments {
        uuid case_id PK, FK
        string diagnosis
        string repair_notes
        text_array parts_needed
        bool parts_available
        decimal estimated_cost
        int estimated_days
        string explanation
        bool flagged
        text_array flag_reasons
        uuid assessed_by_id FK
        timestamptz assessed_at
    }
    ai_predictions {
        uuid case_id PK, FK
        decimal cost_low
        decimal cost_high
        decimal days_low
        decimal days_high
        string currency
        string model_version
        timestamptz predicted_at
    }
    manager_reviews {
        uuid case_id PK, FK
        string decision
        string note
        uuid reviewed_by_id FK
        timestamptz reviewed_at
    }
    case_evidence {
        uuid id PK
        uuid case_id FK
        string file_name
        string content_type
        bigint size_bytes
        bytea data
        string note
        uuid uploaded_by_id FK
        timestamptz uploaded_at
    }
```

Deleting a case also deletes its history, assessment, prediction, review and evidence (cascade). A user who created, assessed or reviewed a case or uploaded evidence cannot be deleted (restrict); removing a technician only clears the assignment (set null).

### Main sequence: a technician saves an assessment

```mermaid
sequenceDiagram
    actor T as Technician
    participant F as Frontend
    participant B as Backend
    participant A as AI service
    participant D as PostgreSQL
    participant G as Telegram

    T->>F: Enter diagnosis, cost and days, click Save
    F->>B: PUT /api/v1/cases/{id}/assessment (JWT)
    B->>B: Check role and validate fields
    B->>D: Load case, count technician's open cases
    B->>A: POST /predict (5 s limit)
    alt AI answers with a valid range
        A-->>B: costLow–costHigh, daysLow–daysHigh
        alt estimate inside the range
            B->>D: Save assessment and prediction
            B-->>F: 200 "within the AI range"
        else outside the range, no explanation
            B-->>F: 400 on explanation, with the range
            F-->>T: Show range, explanation required
        else outside the range, explanation of 20+ characters
            B->>D: Save as flagged with reasons
            B--)G: [REVIEW] estimate, AI range, reasons
            B-->>F: 200 "needs manager review"
        end
    else AI down, slow or invalid
        B->>D: Save without a range, not flagged
        B--)G: [AI] fallback
        B-->>F: 200 "AI estimate is unavailable"
    end
```

### API endpoints

All endpoints are under `/api/v1` and return the same JSON envelope (`success`, `message`, `data` or `error`). The full contract is in [`docs/API_V2.md`](docs/API_V2.md); in development, Swagger UI is at `/swagger`.

| Method and path | Who | Purpose |
|---|---|---|
| `POST /auth/login` | anyone | Sign in, returns a JWT |
| `GET /auth/me` | signed in | Current user |
| `GET /cases` | staff | List and search cases (status, text, tracking code, assigned to me, paging) |
| `GET /cases/{id}` | staff | Case details with history, assessment, AI range and review |
| `POST /cases` | front desk, manager | Create a case and its tracking code |
| `PUT /cases/{id}` | front desk, manager | Edit customer and device details |
| `DELETE /cases/{id}` | manager | Delete a case |
| `POST /cases/{id}/status` | staff | Change the status with a note |
| `POST /cases/{id}/close` | front desk, manager | Close with an outcome |
| `PUT /cases/{id}/assessment` | technician, manager | Save the assessment and check it with the AI |
| `POST /cases/{id}/review` | manager | Approve or reject a flagged estimate |
| `GET /cases/{id}/evidence` | staff | List the case's evidence files |
| `POST /cases/{id}/evidence` | staff | Upload a photo or PDF (multipart `file`, optional `note`); not on closed cases |
| `GET /cases/{id}/evidence/{evidenceId}/file` | staff | Download an evidence file |
| `DELETE /cases/{id}/evidence/{evidenceId}` | manager | Delete an evidence file |
| `GET /dashboard` | manager | Open, overdue, needs review, counts by status |
| `GET /users?role=Technician` | front desk, manager | Technicians for the assign list |
| `GET /public/track/{code}` | anyone (30 per minute) | Public case status without personal data |
| `GET /health`, `GET /health/db` | anyone (no `/api/v1`) | Health checks for Docker and Uptime Kuma |

## 3. Run with Docker

Requirements: **Git** and **Docker Desktop** (running). Nothing else needs to be installed.

```powershell
git clone https://github.com/rasadli/FixTrack.git
cd FixTrack
Copy-Item .env.example .env
```

Fill in `.env`:

| Variable | Value |
|---|---|
| `POSTGRES_PASSWORD` | any random value (generate it with the command below) |
| `JWT_SIGNING_KEY` | a random value of at least 32 characters (same command) |
| `TELEGRAM_BOT_TOKEN`, `TELEGRAM_CHAT_ID` | optional; without them backend alerts are only logged (see [section 7](#7-monitoring-and-alerts)) |

Generate a random value in PowerShell (run it once per variable):

```powershell
$b = New-Object byte[] 48; [Security.Cryptography.RandomNumberGenerator]::Create().GetBytes($b); [Convert]::ToBase64String($b)
```

Start everything:

```powershell
docker compose up --build
```

The first build downloads about 1 GB of images and packages; later starts take about a minute. When all services are up:

| What | URL |
|---|---|
| FixTrack web app | http://localhost:3000 |
| Public tracking page | http://localhost:3000/track |
| Backend API | http://localhost:8080 (health: `/health`, `/health/db`) |
| AI service | http://localhost:8000/health |
| Uptime Kuma | http://localhost:3001 |

PostgreSQL is not published on a host port. On the first start the backend creates the tables and loads the demo data.

Stop with `docker compose down`. Delete all data (database and Uptime Kuma settings) with `docker compose down -v`; the next start loads fresh demo data.

## 4. Demo accounts and data

All demo accounts use the password **`FixTrack123!`** (stored as a PBKDF2 hash).

| Email | Role | Name |
|---|---|---|
| `frontdesk@fixtrack.local` | Front desk | Nigar Hasanova |
| `tech1@fixtrack.local` | Technician | Tural Mammadli |
| `tech2@fixtrack.local` | Technician | Elvin Guliyev |
| `manager@fixtrack.local` | Manager | Sevinj Karimova |

The seven demo cases cover every state the dashboard shows. Their dates are relative to when the database was created.

| Tracking code | Case | State |
|---|---|---|
| `FT-84A2` | Lenovo ThinkPad, liquid spill | Diagnosing, not assessed yet |
| `FT-3K9D` | Samsung Galaxy S24, warranty | In repair, estimate within the AI range |
| `FT-7Q2M` | Sony headphones, return | Received, no technician |
| `FT-5T8X` | iPad Air | Closed, repaired |
| `FT-9W4C` | HP Pavilion | Estimate above the AI range, **waiting for manager review** |
| `FT-2H6P` | iPhone 13 | **Overdue** |
| `FT-6R3N` | Apple Watch | Flagged estimate, approved by the manager |

## 5. Demo walkthrough

The steps follow the five use cases in [`docs/USE_CASES.md`](docs/USE_CASES.md).

1. Open http://localhost:3000 and sign in as **`frontdesk@fixtrack.local`**. Create a case, assign *Tural Mammadli* and note the tracking code. Under **Evidence**, upload a photo of the device with a note.
2. Sign in as **`tech1@fixtrack.local`**. The case list shows "assigned to me". Open the new case, change the status to *Diagnosing*, and save an assessment. The page shows the technician's estimate next to the AI range.
3. Save it again with a cost far above the range: the explanation field becomes required. Add an explanation and save — the estimate is **flagged** and a `[REVIEW]` alert is sent.
4. Sign in as **`manager@fixtrack.local`**. The dashboard shows open, overdue and needs-review counts, the status chart and the flagged case. Approve it with a note.
5. As the technician, move the case to *Ready for pickup*; as front desk, close it with the outcome *Repaired*.
6. Sign out and open **Track a case** with the tracking code: status, dates, approved cost and timeline, without customer data or staff names.
7. Enter a wrong password for the same account 10 times within 5 minutes: a `[SECURITY]` alert naming that account is sent.
8. Run `docker compose stop ai-service`: new assessments are still saved with the message "AI estimate is unavailable" and an `[AI]` fallback alert, and Uptime Kuma reports `[CRITICAL] FixTrack AI service is unavailable.` within about three minutes. Start it again with `docker compose start ai-service`.

## 6. Requirements coverage

Requirements from the project proposal (*Project Proposal, Group 9*):

| ID | Requirement | Where |
|---|---|---|
| FR-01 | Staff sign-in with roles (front desk, technician, manager) | JWT login `POST /api/v1/auth/login`, role checks on every endpoint; login page and role-based menus |
| FR-02 | Store repair, warranty and return cases with customer, device and issue; tracking code | `POST /api/v1/cases`, PostgreSQL; case form |
| FR-03 | Status updates record the time and the user | `POST /api/v1/cases/{id}/status`, `status_changes` table; status dialog and timeline |
| FR-04 | Technician records diagnosis, notes, parts, cost, time and completion date | `PUT /api/v1/cases/{id}/assessment`; assessment form |
| FR-05 | Search by tracking code, customer and status | `GET /api/v1/cases?status=&q=&trackingCode=`; case list filters |
| FR-06 | Public tracking page by code, without personal data | `GET /api/v1/public/track/{code}` (rate-limited); `/track` page |
| FR-07 | Completion date, closure date and outcome | `POST /api/v1/cases/{id}/close`; close dialog |
| FR-08 | Manager dashboard: open, overdue, needs review | `GET /api/v1/dashboard`; dashboard page |
| FR-09 | AI cost estimate | AI service `POST /predict` (10th–90th percentile cost range) |
| FR-10 | AI completion-time range | same model, time range in days |
| FR-11 | Flag technician estimates outside the AI range | backend flag rule with reasons (`COST_ABOVE_RANGE`, …); highlighted in the UI |
| FR-12 | Explanation required for flagged estimates | backend returns 400 on `explanation`; UI makes the field required |
| FR-13 | Store predictions, estimates, manager decisions and results | `ai_predictions`, `case_assessments`, `manager_reviews` tables; `POST /api/v1/cases/{id}/review`; evaluation in [`docs/AI_SERVICE.md`](docs/AI_SERVICE.md) |
| Evidence | Evidence tracking from the proposal overview | `case_evidence` table; `/api/v1/cases/{id}/evidence` endpoints; Evidence section on the case page |
| Monitoring | Health monitoring and Telegram alerts | Uptime Kuma (5 monitors), backend `[SECURITY]`, `[REVIEW]` and `[AI]` alerts |

If the AI service is down or slow, the assessment is still saved without a range and is not flagged, so the shop keeps working.

## 7. Monitoring and alerts

| Alert | Sent by | When |
|---|---|---|
| `[CRITICAL] FixTrack web application is unavailable.` | Uptime Kuma | frontend fails 3 checks |
| `[CRITICAL] FixTrack backend is unavailable.` | Uptime Kuma | backend `/health` fails 3 checks |
| `[CRITICAL] FixTrack database connection failed.` | Uptime Kuma | backend `/health/db` fails 3 checks |
| `[WARNING] FixTrack backend response time exceeded two seconds.` | Uptime Kuma | 3 slow checks |
| `[CRITICAL] FixTrack AI service is unavailable.` | Uptime Kuma | AI `/health` fails 3 checks |
| `[SECURITY] Repeated failed sign-ins were detected.` with the count and threshold | backend | 10 wrong passwords for the same account or from the same IP within 5 minutes; at most one per account or IP per 5 minutes |
| `[REVIEW] Case FT-xxxx has an estimate outside the AI range and requires manager review.` with the estimate, AI range and reasons | backend | a flagged estimate is saved |
| `[AI] Case FT-xxxx was assessed without an AI range because the AI service gave no valid answer.` | backend | an assessment falls back because the AI is down, slower than 5 s or invalid |

Uptime Kuma is set up in its web UI; [`docs/MONITORING.md`](docs/MONITORING.md) has the thresholds with their reasons, the response steps for each alert, the step-by-step setup, the Telegram bot setup and how to test each alert. The backend sends its alerts when `TELEGRAM_BOT_TOKEN` and `TELEGRAM_CHAT_ID` are in `.env`; it always writes them to its log as well (`docker compose logs backend`).

## 8. Tests

| Part | Command | What is covered |
|---|---|---|
| Backend | `dotnet test backend/FixTrack.slnx` (needs Docker: tests start their own PostgreSQL) | 184 tests: domain rules, database, auth and roles, every endpoint, validation, evidence uploads, AI client failures, alerts and Telegram sending |
| Frontend | in `frontend/`: `npm ci`, `npm test`, `npm run lint`, `npm run build` | 23 tests: sign-in and sessions, role guards, public tracking, case list filters, create/edit forms, status/close/delete, AI explanation flow, dashboard, evidence upload and delete |
| AI service | `docker compose run --rm --no-deps ai-service python -m pytest -q -p no:cacheprovider` | 11 tests: health, predictions, validation, high workloads, expected effects, model unavailable |
| AI model | `docker compose run --rm --no-deps ai-service python -m training.evaluate` | interval coverage and MAE on held-out simulated cases |

The whole system was also tested end to end on `main` on 3 and 6 December 2026 with `docker compose up --build`: all five services healthy, and the full flow above (sign-in, create, status, assessment with a real AI range, flag and explanation, dashboard, review, close, public tracking) passed for every role. On 6 December the `[SECURITY]` and `[REVIEW]` alerts and Uptime Kuma's Down and Up messages arrived in the team's Telegram group.

## 9. Development without Docker

Each part can run on its own for development:

- **Backend:** PostgreSQL in Docker on port 55432 and `dotnet run --project backend/src/FixTrack.Api` (Swagger at http://localhost:5072/swagger). See [`backend/README.md`](backend/README.md).
- **Frontend:** `npm ci` and `npm run dev` in `frontend/` (http://localhost:5173). See [`frontend/README.md`](frontend/README.md).
- **AI service:** Docker only. See [`ai-service/README.md`](ai-service/README.md).

## 10. Project structure and documentation

```
backend/            ASP.NET Core API, EF Core migrations, xUnit tests, Dockerfile
frontend/           React app, Vitest tests, Dockerfile + nginx config
ai-service/         FastAPI service, training and evaluation scripts, trained model, pytest tests
monitoring/         Uptime Kuma screenshots
docs/               contracts and guides (below)
docker-compose.yml  all five services
.env.example        settings and secrets template (copy to .env)
```

| Document | Contents |
|---|---|
| [`docs/USE_CASES.md`](docs/USE_CASES.md) | Five use cases with actors, steps, error paths and results |
| [`docs/AI_DISCLOSURE.md`](docs/AI_DISCLOSURE.md) | AI tools used by the team, where, and how the output was checked |
| [`docs/API_V2.md`](docs/API_V2.md) | Backend REST API: endpoints, roles, request and response shapes, rules |
| [`docs/AI_SERVICE_CONTRACT.md`](docs/AI_SERVICE_CONTRACT.md) | `/predict` contract between backend and AI service |
| [`docs/AI_SERVICE.md`](docs/AI_SERVICE.md) | Model, features, simulated data, evaluation results |
| [`docs/MONITORING.md`](docs/MONITORING.md) | Metrics, thresholds and response steps; Uptime Kuma and Telegram setup; alert tests |
| [`backend/README.md`](backend/README.md) | Backend setup, configuration, alerts |
| [`docs/API_CONTRACT.md`](docs/API_CONTRACT.md) | Assignment 2 API (kept for reference) |

## 11. Security

- Passwords are stored as PBKDF2 hashes; sign-in errors do not reveal whether an email exists.
- JWT access tokens (8 hours) signed with `JWT_SIGNING_KEY`; the backend refuses to start without a strong key outside development.
- Every API endpoint except sign-in, public tracking and health checks requires a token, and each action checks the user's role; 401 and 403 responses use the standard error envelope.
- The public tracking page shows no customer data or staff names and is rate-limited (30 lookups per minute per address) so tracking codes cannot be guessed in bulk.
- Secrets live only in `.env`, which git ignores; the Telegram bot token is never written to logs.
- Evidence files are checked by their content (JPEG, PNG or PDF, up to 5 MB), not by the name the browser sends, and are served only to signed-in staff with `X-Content-Type-Options: nosniff`.
- Containers run as non-root users; PostgreSQL is reachable only inside the Docker network.

## 12. Limitations

- The AI model is trained on **simulated** repair data (3,000 generated cases), so its ranges show how the system works, not real shop prices. Real outcomes stored in FR-13 tables would be needed to retrain it.
- Alerts are held in memory until sent; alerts waiting during a backend restart are lost (they are still in the log).
- Staff accounts are created by the demo seed; there is no user-management screen.

## 13. Team and contributions

| Member | Student ID | GitHub | Final project contribution |
|---|---|---|---|
| Rashad Asadli | 17960 | [@rasadli](https://github.com/rasadli) | Backend: API and AI contracts, PostgreSQL schema and migrations, demo data, JWT sign-in and roles, cases and status history, assessment with AI client and flag rules, manager review, dashboard, public tracking, Telegram alerts, backend Docker image and tests; project plan and final README |
| Khavar Jabbarli | 18167 | [@khavarjavar](https://github.com/khavarjavar) | Frontend: React app, API client, sign-in and role-based navigation, case list, forms and detail page, assessment and review screens, manager dashboard, public tracking page, tests |
| Faig Almuradli | 23168 | [@falmuradli](https://github.com/falmuradli) | AI service (simulated data, quantile models, `/predict`, evaluation, tests), Docker Compose for all services, frontend container, Uptime Kuma monitoring with Telegram, monitoring and AI documentation |

Each member worked on feature branches from their own GitHub account and merged them into `main` through pull requests (#11–#34 for the final project). Details per member: [CONTRIBUTORS.md](CONTRIBUTORS.md).

Commits on `main` for the final project (from 29 November 2026, merge commits excluded, identities merged with `.mailmap`), output of `git shortlog -sn --no-merges --since=2026-11-29 main`:

```
    10	Rashad Asadli
     7	Faig Almuradli
     7	Khavar Jabbarli
```
