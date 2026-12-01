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

How the backend calls it:
- `POST {AiService__BaseUrl}/predict` (in Docker Compose `http://ai-service:8000/predict`), `Content-Type: application/json`, a normal body with `Content-Length` (not chunked), fields exactly as above.
- `technicianOpenCases` = cases assigned to the case's technician (or the assessing user when unassigned) that are not `ReadyForPickup` or `Closed`.

The backend uses the prediction only if all of these hold; otherwise it saves the assessment without a prediction and says the AI estimate is unavailable:
- the answer arrives within **5 seconds** (`AiService__TimeoutSeconds`);
- HTTP `200` with `success: true` and a `data` object;
- `0 ≤ costLow ≤ costHigh` and `0 ≤ daysLow ≤ daysHigh` (and below the database limits: cost < 100,000,000, days < 100,000);
- `currency` at most 3 characters (stored upper-case, `AZN` if empty); `modelVersion` at most 50 characters.
