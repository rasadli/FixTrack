# FixTrack AI service contract

This contract is shared by the backend, frontend and AI service. Change it only through a pull request that all three members approve.

Base URL: `http://localhost:8000`

`GET /health` → `200 { "status": "ok", "modelVersion": "gbr-q-1" }`

`POST /predict`
```json
{
  "caseType": "Repair",
  "deviceCategory": "Laptop",
  "issueDescription": "Does not power on after a liquid spill.",
  "diagnosis": "Water damage on keyboard and power circuit.",
  "partsNeeded": ["keyboard", "power-ic"],
  "partsAvailable": false,
  "technicianOpenCases": 4
}
```
→ `200`
```json
{
  "success": true,
  "message": "Prediction created.",
  "data": { "costLow": 80.0, "costHigh": 170.0, "daysLow": 2.0, "daysHigh": 6.0, "currency": "AZN", "modelVersion": "gbr-q-1" }
}
```
Invalid input → `400` `{ "success": false, "error": { "code": "VALIDATION_ERROR", "message": "...", "details": [...] } }`.
Low/high = 10th/90th percentile (Gradient Boosting `loss="quantile"`, alpha 0.1 and 0.9). Always `low ≤ high`, both ≥ 0.

The backend calls `POST /predict` when a technician saves an assessment and compares the technician's estimate with the returned range (see `docs/API_V2.md`, flag rule).
