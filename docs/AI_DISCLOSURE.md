# AI-use disclosure

FixTrack, CSCI 3509 Introduction to Software Engineering, ADA University, Fall 2026, Group 9.

This page lists the AI tools the team used, where they were used, and how the output was checked. Each member wrote their own section.

**Checks used across the project:** every change went through a pull request into `main`; the backend has 164 automated tests, the frontend 21 and the AI service 11; the whole Docker stack was tested end to end by hand for every role; alerts were checked in the team's Telegram group.

> This is not part of the product's AI feature. The repair estimate model in `ai-service/` is our own scikit-learn model trained on simulated data; it calls no external AI service.

### Rashad Asadli — backend and database

| AI tool | Where it was used | How the output was checked |
|---|---|---|
| Claude Code | Backend and database code from my specifications: layers, EF Core schema and migrations, JWT sign-in, case and assessment services, AI client, Telegram alerts | Reviewed every change before merging; 164 xUnit tests against a real PostgreSQL; ran the whole Docker stack and tried every role by hand |
| Claude Code | Tests and end-to-end checks: xUnit tests, a 55-step API check script, UI run-throughs | Read the results myself; confirmed the `[SECURITY]`, `[REVIEW]` and Kuma alerts arrived in our Telegram group |
| Claude Code | Documentation and planning: README, API contract, use cases, monitoring thresholds, PR descriptions, demo guide | Compared each document with the code and the running system |

**Own work:** I designed the layered architecture, the API and AI service contracts with the team, and the business rules: roles, statuses, the AI flag rule, the explanation requirement and the data hidden on the public page. I reviewed and merged every pull request.
**Example of a corrected AI mistake:** The AI described the database as having CHECK constraints; checking the migration showed it has primary keys, foreign keys, unique, NOT NULL and length constraints but no CHECK constraints, so the claim was corrected before it reached the README.

### Khavar Jabbarli — Frontend

| AI tool | Where it was used | How the output was checked |
|---|---|---|
| ChatGPT | Helped explain the React implementation of the repair assessment and manager review flow. | I tried the flow in the browser and ran the frontend tests. |
| Codex | Helped with the same repair assessment and manager review flow. | I checked the flow in the browser and ran frontend tests covering form resubmission when the API asks for an explanation. |

**Own work:** I worked through and debugged the AI-suggested code to understand how the flow worked. I shared no secrets or personal data with either tool.
**Example of a corrected AI mistake:** None noted.

### Faig Almuradli — AI Service and Monitoring

| AI tool | Where it was used | How the output was checked |
|---|---|---|
| OpenAI Codex | AI service implementation, model selection assistance and training code | Ran automated AI service tests. |
| OpenAI Codex | Uptime Kuma setup and outage drills | Stopped and restarted Docker services to verify outage detection and recovery. |
| OpenAI Codex | Backend Telegram alert testing | Confirmed that both security and manager-review notifications arrived in Telegram. |
| OpenAI Codex | Git commit message suggestions | Reviewed each suggestion and used it when satisfactory. |

**Own work:** I configured Uptime Kuma with Codex guidance, performed outage drills, verified Telegram notifications and ran automated AI service tests. I also reviewed and selected commit messages myself.

**Example of a corrected AI mistake:** None noted.
