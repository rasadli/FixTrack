## What

<!-- What does this PR change? Keep it to one feature or fix. -->

## Why

<!-- Which requirement (FR-01 … FR-13, monitoring) or bug does it address? -->

## How tested

<!-- Delete the lines that do not apply and add what you ran. -->

```powershell
dotnet test backend/FixTrack.slnx                         # backend (Docker must be running)
npm --prefix frontend run build; npm --prefix frontend test   # frontend
docker compose run --rm ai-service pytest                 # AI service
docker compose up --build                                 # whole system
```

Scenarios checked manually (action → expected result):

- 

## Demo flow affected

<!-- Tick the parts of the final demo this PR makes possible or changes. -->

- [ ] Sign-in and role-based access (FrontDesk, Technician, Manager)
- [ ] Create a case and get a tracking code
- [ ] Status changes with history
- [ ] Technician assessment, AI range, flag and explanation
- [ ] Manager dashboard and review (approve / reject)
- [ ] Close a case with an outcome
- [ ] Public tracking page
- [ ] Docker Compose (`docker compose up --build`)
- [ ] Monitoring and Telegram alerts (`[CRITICAL]`, `[WARNING]`, `[SECURITY]`, `[REVIEW]`)

## Screenshots

<!-- Optional: UI screens, Swagger responses, Uptime Kuma, Telegram messages. -->

## Checklist

- [ ] Builds and tests pass for the parts this PR touches
- [ ] Only my own folder changed, or the owner agreed
- [ ] `docs/API_V2.md` / `docs/AI_SERVICE_CONTRACT.md` changed only with all three members' approval
- [ ] README or docs updated if behavior changed
- [ ] No secrets, tokens, real credentials or `.env` files committed
- [ ] No invented data (student IDs, contributions, results)
- [ ] A teammate is requested as reviewer
