# Repair cost and completion-time estimates

When a technician saves an assessment, the backend sends the case to `POST /predict`. Model `gbr-q-1` returns a range for customer cost in AZN and a range for completion time in days. The backend flags the assessment if either technician estimate falls outside its corresponding range. Both endpoints of each range count as inside. See the [AI service contract](AI_SERVICE_CONTRACT.md) for request fields, response envelopes and the five-second timeout.

## How the ranges are produced

Four gradient boosting regressors use quantile loss. For each outcome, one model estimates the 10th percentile and the other estimates the 90th. The loss penalizes underestimates and overestimates differently for each percentile, allowing the range to vary with the case. The central interval targets 80% coverage for each outcome separately. The API orders the two bounds, clamps them to zero, and rounds cost to two decimal places and time to one.

Training and prediction use the same inputs: one-hot case type and device category, number of requested parts, parts availability, technician open-case count, and seven keyword flags. Each flag checks the combined issue and diagnosis text for screen, battery, water, liquid, motherboard, keyboard or charging. Parts contribute their count; their individual names are not model features.

## Simulated data

The generator uses seed 42 to produce 3,000 records. It samples seven device categories and assigns case types with probabilities of 70% repair, 22% warranty and 8% return. Each device category has a base price and turnaround. Keyword surcharges and a charge of 25 AZN per part increase the simulated price. Unavailable parts add three days; each open case adds 0.12 days. Random variation scales both outcomes. Warranty customers pay a quarter of the simulated repair price. Returns take a quarter of the simulated time and cost either zero or 12 AZN.

The generated records use zero to five parts and technician workloads of zero to 24 open cases. The API accepts any nonnegative integer workload and caps the model input at 100. The held-out scores cover only the simulated workload range. Real shop outcomes are needed to assess production accuracy.

## Held-out evaluation

The evaluator loads the packaged model, regenerates the seeded records and selects the same 600 rows held out of fitting. The other 2,400 records were used for training. Coverage counts actual outcomes within the rounded bounds, inclusive. For mean absolute error (MAE), the midpoint of each range serves as the point estimate.

| Outcome | Covered cases | Interval coverage | Midpoint MAE |
| --- | ---: | ---: | ---: |
| Customer cost | 464 / 600 | 77.3% | 26.88 AZN |
| Completion time | 481 / 600 | 80.2% | 0.90 days |

On these simulated cases, cost coverage was 2.7 percentage points below the 80% target. Time coverage was 0.2 points above it. The Docker test suite covers health, predictions, validation, high technician workloads, expected average effects and model unavailability.

## Reproduce in Docker

From the repository root with the local Compose `.env` configured:

```powershell
docker compose build ai-service
docker compose run --rm --no-deps ai-service python -m training.evaluate
docker compose run --rm --no-deps ai-service python -m pytest -q -p no:cacheprovider
```

To retrain and save the new artifact to the checkout, run the following in PowerShell from the same directory. The bind mount writes the regenerated CSV and replaces `ai-service/models/model.joblib`. Rebuild the image before evaluating the replacement.

```powershell
docker compose run --rm --no-deps --volume "${PWD}/ai-service:/service" ai-service python -m training.train
docker compose build ai-service
docker compose run --rm --no-deps ai-service python -m training.evaluate
```
