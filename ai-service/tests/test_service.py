import pytest
from fastapi.testclient import TestClient

from app.features import Assessment, features
from app.main import app


@pytest.fixture
def client():
    with TestClient(app) as client:
        yield client


CASE = dict(caseType="Repair", deviceCategory="Laptop", issueDescription="Liquid spill",
            diagnosis="Keyboard needs replacement", partsNeeded=["keyboard"],
            partsAvailable=True, technicianOpenCases=4)


def test_health(client):
    response = client.get("/health")
    assert response.status_code == 200
    assert response.json() == {"status": "ok", "modelVersion": "gbr-q-1"}


def prediction(client, **changes):
    response = client.post("/predict", json=CASE | changes)
    assert response.status_code == 200
    envelope = response.json()
    assert envelope["success"] is True
    assert envelope["message"] == "Prediction created."
    return envelope["data"]


def test_prediction(client):
    result = prediction(client, partsNeeded=[])
    assert 0 <= result["costLow"] <= result["costHigh"] < 100_000_000
    assert 0 <= result["daysLow"] <= result["daysHigh"] < 100_000
    assert result["currency"] == "AZN"
    assert result["modelVersion"] == "gbr-q-1"


def test_busy_technician_receives_prediction(client):
    busy = CASE | {"technicianOpenCases": 250}
    capped = CASE | {"technicianOpenCases": 100}
    assert features(Assessment(**busy)) == features(Assessment(**capped))
    result = prediction(client, technicianOpenCases=250)
    assert 0 <= result["costLow"] <= result["costHigh"]
    assert 0 <= result["daysLow"] <= result["daysHigh"]


@pytest.mark.parametrize("field,value", [("caseType", "Unknown"), ("deviceCategory", None),
                                         ("partsNeeded", ["part"] * 21), ("technicianOpenCases", -1),
                                         ("diagnosis", "x" * 1001)])
def test_invalid_input(client, field, value):
    payload = CASE.copy()
    if value is None:
        del payload[field]
    else:
        payload[field] = value
    response = client.post("/predict", json=payload)
    assert response.status_code == 400
    body = response.json()
    assert body["success"] is False
    assert body["error"]["code"] == "VALIDATION_ERROR"
    assert body["error"]["details"][0]["field"] == field


def test_malformed_json(client):
    response = client.post("/predict", content=b"{", headers={"Content-Type": "application/json"})
    assert response.status_code == 400
    assert response.json()["error"]["code"] == "VALIDATION_ERROR"


def test_average_effects(client):
    effects = []
    for device in ("Laptop", "Smartphone", "Tablet", "Desktop"):
        base = prediction(client, deviceCategory=device)
        parts = prediction(client, deviceCategory=device, partsNeeded=["screen", "battery", "keyboard", "charging"])
        delay = prediction(client, deviceCategory=device, partsAvailable=False)
        returned = prediction(client, deviceCategory=device, caseType="Return")
        effects.append((parts["costHigh"] - base["costHigh"], delay["daysHigh"] - base["daysHigh"],
                        base["costHigh"] - returned["costHigh"]))
    assert all(sum(column) > 0 for column in zip(*effects))


def test_missing_model(client, monkeypatch):
    monkeypatch.setattr(app.state, "models", None)
    assert client.get("/health").status_code == 503
    assert client.post("/predict", json=CASE).status_code == 503
