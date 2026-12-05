# Contributors

FixTrack was developed by a three-person team (Group 9) for CSCI 3509 — Introduction to Software Engineering at ADA University.

## Final project

| Name | Student ID | GitHub | Branches | Responsibilities |
|---|---|---|---|---|
| Rashad Asadli | 17960 | [@rasadli](https://github.com/rasadli) | `docs/api-v2-contract`, `feature/backend-database`, `feature/backend-auth`, `feature/backend-cases`, `feature/backend-assessment`, `feature/backend-dashboard`, `docs/api-v2-update`, `feature/backend-telegram-alerts`, `docs/final-project-readme` | Backend (`backend/`): API v2 and AI service contracts (`docs/API_V2.md`, `docs/AI_SERVICE_CONTRACT.md`); domain model and PostgreSQL schema with EF Core migrations and demo data; JWT sign-in, roles, users endpoint and failed sign-in counter; cases, search, status history, closing and rate-limited public tracking; assessment with the AI client, flag and explanation rules, and manager review; manager dashboard; `[SECURITY]` and `[REVIEW]` Telegram alerts; backend Dockerfile; backend tests; project plan, root README and CONTRIBUTORS |
| Khavar Jabbarli | 18167 | [@khavarjavar](https://github.com/khavarjavar) | `feature/frontend-setup`, `feature/frontend-cases`, `feature/frontend-assessment`, `feature/frontend-dashboard-tracking`, `feature/frontend-polish` | Frontend (`frontend/`): React + TypeScript + MUI app, API client and types, sign-in and role-based navigation, case list with search and filters, create/edit forms, case detail with status timeline and actions, technician assessment with AI range and explanation flow, manager review, manager dashboard, public tracking page, feedback messages, frontend tests |
| Faig Almuradli | 23168 | [@falmuradli](https://github.com/falmuradli) | `feature/ai-service`, `feature/docker-compose`, `feature/compose-frontend-monitoring`, `feature/monitoring`, `feature/ai-evaluation-docs`, `fix/ai-open-cases-limit` | AI service (`ai-service/`): simulated training data, gradient boosting quantile models, `/predict` and `/health`, evaluation script, tests; `docker-compose.yml` and `.env.example`; frontend Dockerfile and nginx config; Uptime Kuma monitors with Telegram; `docs/MONITORING.md` and `docs/AI_SERVICE.md` |

Each member worked on their own feature branches from their own GitHub account and merged their work into `main` through pull requests (#11–#29). See the [README](README.md#13-team-and-contributions) for the commit summary.

## Assignment 2 (REST API)

Assignment 2 is preserved on the [`rest-assignment`](https://github.com/rasadli/FixTrack/tree/rest-assignment) branch.

| Name | Student ID | GitHub | Branch | Responsibilities |
|---|---|---|---|---|
| Rashad Asadli | 17960 | [@rasadli](https://github.com/rasadli) | `feature/api-contract`, `feature/cases-core` | Shared API contract (domain model, request/response types, envelopes, error codes, requester abstraction, test infrastructure, `docs/API_CONTRACT.md`); repair case CRUD (in-memory repository and seed data, case service with ownership rules, `CasesController`, CRUD and ownership tests); integration and review; README and CONTRIBUTORS |
| Khavar Jabbarli | 18167 | [@khavarjavar](https://github.com/khavarjavar) | `feature/mock-auth-validation` | Mock bearer-token authentication, request body validation, JSON error envelopes for 401/404/405/415/500, authentication, validation and error tests |
| Faig Almuradli | 23168 | [@falmuradli](https://github.com/falmuradli) | `feature/greeting-docs-demo` | HTML greeting page, example API requests (`FixTrack.Api.http`), greeting page tests |
