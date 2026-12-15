# FixTrack use cases

Five use cases cover the main work of the service center. Each one appears in the live demo (step numbers refer to [README section 5](../README.md#5-demo-walkthrough)). All demo accounts use the password `FixTrack123!`.

| ID | Use case | Actor | Demo step |
|---|---|---|---|
| UC-1 | Register a device case | Front desk | 1 |
| UC-2 | Assess a case with the AI check | Technician | 2–3 |
| UC-3 | Review a flagged estimate | Manager | 4 |
| UC-4 | Track a case | Customer (no account) | 6 |
| UC-5 | Monitor the shop and close a case | Manager, front desk | 4–5 |

## UC-1 Register a device case

- **Actor:** Front desk (`frontdesk@fixtrack.local`). A manager can do the same.
- **Goal:** Record a repair, warranty or return request, keep evidence of the device's condition, and give the customer a tracking code.
- **Main steps:**
  1. The front desk signs in and opens **New case**.
  2. They enter the case type, customer name and phone, device category and model, the issue, and optionally a technician.
  3. The frontend sends `POST /api/v1/cases`. The backend validates every field, normalizes the phone number and creates a random tracking code such as `FT-84A2` that is checked to be unique.
  4. The case is stored with status **Received**, and the first status-history entry records who created it and when.
  5. On the case page, under **Evidence**, they upload a photo of the device with a note (`POST /api/v1/cases/{id}/evidence`). The photo is stored with the case, the user and the time.
- **Alternative and error paths:**
  - A field is invalid (e.g. the phone has fewer than 7 digits or the issue is too short): **400**, and the form highlights each field with its message. Nothing is saved.
  - A technician tries to create a case: the menu item is hidden, and the API answers **403**.
  - The evidence file is not a JPEG, PNG or PDF, or is over 5 MB: **400**, and the form shows the message. A closed case cannot receive evidence: **409**.
- **Result:** The case is in the list with its tracking code, which the customer receives, and its evidence is visible to staff.

## UC-2 Assess a case with the AI check

- **Actor:** Technician (`tech1@fixtrack.local`). A manager can do the same.
- **Goal:** Record the diagnosis and an estimate of cost and days, and check the estimate against the AI range.
- **Main steps:**
  1. The technician opens an assigned case and changes the status to **Diagnosing** (`POST /cases/{id}/status`, saved in the history).
  2. They enter the diagnosis, parts, parts availability, estimated cost and days, then click **Save assessment** (`PUT /cases/{id}/assessment`).
  3. The backend counts the technician's open cases and calls the AI service (`POST /predict`, 5-second limit). The AI returns an 80% range for cost and days.
  4. The estimate is inside the range, so it is saved and the page shows it next to the AI range.
- **Alternative and error paths:**
  - **Outside the range:** the backend returns **400** on `explanation` with the AI range. The technician adds an explanation of at least 20 characters and saves again. The estimate is saved as **flagged** with reasons such as `COST_ABOVE_RANGE`, the case shows **Needs review**, and a `[REVIEW]` alert is sent to Telegram.
  - **AI service down, slow or invalid:** the assessment is still saved, without a range and without a flag ("AI estimate is unavailable"), and an `[AI]` fallback alert is sent.
  - **Closed case:** **409**, nothing changes.
- **Result:** The case has a saved assessment and, if needed, waits for manager review.

## UC-3 Review a flagged estimate

- **Actor:** Manager (`manager@fixtrack.local`).
- **Goal:** Decide whether an unusual estimate is acceptable.
- **Main steps:**
  1. The manager opens the dashboard, where the case appears under **Needs review**.
  2. They open the case and read the estimate, the AI range, the reasons and the technician's explanation.
  3. They choose **Approve** and write a note (`POST /cases/{id}/review`).
- **Alternative and error paths:**
  - **Reject:** the estimate is rejected and the technician must submit a new assessment, which needs a new review.
  - The note is missing or too short: **400**.
  - The case has no flagged estimate or was already reviewed: **409**.
  - A technician or front desk calls the endpoint: **403**.
- **Result:** The decision, note, manager and time are stored. The case leaves **Needs review**, and the approved cost becomes visible on the public tracking page.

## UC-4 Track a case

- **Actor:** Customer, without an account.
- **Goal:** See the progress of their device.
- **Main steps:**
  1. The customer opens `/track` and enters the tracking code from the receipt.
  2. The frontend calls `GET /api/v1/public/track/{code}`.
  3. The page shows the status, device, dates, the approved estimate and the status timeline.
- **Alternative and error paths:**
  - Unknown code: **404**, "No case found for this tracking code."
  - More than 30 lookups per minute from one address: **429**, which makes guessing codes impractical.
  - A flagged estimate that is not approved yet is hidden.
- **Result:** The customer sees the progress without any customer data or staff names.

## UC-5 Monitor the shop and close a case

- **Actors:** Manager (dashboard), front desk (closing).
- **Goal:** Find work that needs attention and finish cases properly.
- **Main steps:**
  1. The manager opens the dashboard (`GET /api/v1/dashboard`): open cases, overdue cases (past the estimated completion date and not finished), cases that need review, counts per status and recent activity.
  2. The manager opens an overdue case from the list (in the demo data, `FT-2H6P`).
  3. When the repair is done, the technician sets **Ready for pickup**, and the front desk closes the case with an outcome (Repaired, Replaced, Return approved or Request rejected) through `POST /cases/{id}/close`.
- **Alternative and error paths:**
  - A technician or front desk opens `/dashboard`: the frontend redirects them, and the API answers **403**.
  - Closing without an outcome: **400**. Closing an already closed case: **409**.
  - Any change to a closed case: **409**.
- **Result:** The manager sees the shop's state at a glance, and closed cases keep their outcome, closing time and full history.
