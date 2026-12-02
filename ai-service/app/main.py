from collections.abc import AsyncIterator
from contextlib import asynccontextmanager
import logging

import joblib
from fastapi import FastAPI, Request
from fastapi.exceptions import RequestValidationError
from fastapi.responses import JSONResponse

from app.features import Assessment, MODEL_PATH, VERSION, features


@asynccontextmanager
async def lifespan(app: FastAPI) -> AsyncIterator[None]:
    app.state.models = None
    try:
        bundle = joblib.load(MODEL_PATH)
        if bundle["version"] != VERSION:
            raise ValueError("Unexpected model version")
        app.state.models = {key: bundle["models"][key] for key in ("costLow", "costHigh", "daysLow", "daysHigh")}
    except Exception:
        logging.getLogger(__name__).exception("Could not load prediction models")
    yield


app = FastAPI(lifespan=lifespan)


@app.exception_handler(RequestValidationError)
async def invalid_request(request: Request, exc: RequestValidationError) -> JSONResponse:
    details = [{"field": ".".join(map(str, error["loc"][1:])) or "body", "message": error["msg"]}
               for error in exc.errors()]
    return JSONResponse({"success": False, "error": {"code": "VALIDATION_ERROR",
                        "message": "Invalid request.", "details": details}}, status_code=400)


@app.get("/health")
def health(request: Request) -> JSONResponse:
    ready = request.app.state.models is not None
    return JSONResponse({"status": "ok" if ready else "unavailable", "modelVersion": VERSION},
                        status_code=200 if ready else 503)


@app.post("/predict")
def predict(case: Assessment, request: Request) -> JSONResponse:
    models = request.app.state.models
    if models is None:
        return JSONResponse({"success": False, "error": {"code": "MODEL_UNAVAILABLE",
                            "message": "Model is unavailable."}}, status_code=503)
    row = [features(case)]
    data = {}
    for target, digits in (("cost", 2), ("days", 1)):
        low, high = sorted(max(0.0, float(models[target + label].predict(row)[0]))
                           for label in ("Low", "High"))
        data[target + "Low"], data[target + "High"] = round(low, digits), round(high, digits)
    return JSONResponse({"success": True, "message": "Prediction created.",
                         "data": {**data, "currency": "AZN", "modelVersion": VERSION}})
