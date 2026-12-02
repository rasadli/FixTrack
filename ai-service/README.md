# FixTrack AI service

Build from the repository root. The image includes the trained model and starts as a non-root user.

```powershell
docker build -t fixtrack-ai ./ai-service
docker run --rm -d --name fixtrack-ai -p 127.0.0.1:8000:8000 fixtrack-ai
docker exec fixtrack-ai python -c "import httpx; print(httpx.get('http://localhost:8000/health').json())"
docker exec fixtrack-ai python -c "import httpx; case=dict(caseType='Repair',deviceCategory='Laptop',issueDescription='Liquid spill',diagnosis='Water damage',partsNeeded=['keyboard'],partsAvailable=False,technicianOpenCases=4); print(httpx.post('http://localhost:8000/predict',json=case).json())"
docker run --rm fixtrack-ai python -m pytest -q -p no:cacheprovider
docker stop fixtrack-ai
```

Health returns 503 if the model fails to load. Invalid assessments return HTTP 400 with field-level details. Predictions give the estimated 10th and 90th percentiles for customer cost in AZN and completion time in days. See the [backend integration contract](../docs/AI_SERVICE_CONTRACT.md).

## Reproduce the model

Run in PowerShell from the repository root. The bind mount saves the model and generated CSV to your checkout. Rebuild the image after retraining.

```powershell
docker run --rm --mount "type=bind,source=${PWD}/ai-service,target=/service" fixtrack-ai python -m training.train
docker build -t fixtrack-ai ./ai-service
```

Training generates 3,000 simulated cases with a fixed seed. The assumed shop mix is 70% repairs, 22% warranty cases and 8% returns. Each device category has a base cost and turnaround. Parts and diagnosis keywords increase costs. Missing parts and open cases increase turnaround. Warranty customers pay a reduced price. Most returns cost zero and take less time. Random variation represents differences between cases. Training writes the generated records to `data/repairs.csv`; the CSV can be regenerated.

Four gradient boosting models share the same feature extractor as the API. They learn separate cost and time quantiles on 80% of the records. Training prints the fraction of the other 20% covered by each interval and writes `models/model.joblib`. Coverage measures performance on simulated repairs only.
