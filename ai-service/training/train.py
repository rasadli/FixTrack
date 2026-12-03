import json

import joblib
import numpy as np
import pandas as pd
from sklearn.ensemble import GradientBoostingRegressor
from sklearn.model_selection import train_test_split

from app.features import Assessment, MODEL_PATH, VERSION, features
from training.generate_data import DATA_PATH, generate


def simulated_split() -> tuple[pd.DataFrame, np.ndarray, np.ndarray, np.ndarray]:
    generate()
    rows = pd.read_csv(DATA_PATH)
    inputs = rows[list(Assessment.model_fields)].to_dict("records")
    for record in inputs:
        record["partsNeeded"] = json.loads(record["partsNeeded"])
    x = np.array([features(Assessment(**record)) for record in inputs])
    fit, test = train_test_split(np.arange(len(x)), test_size=0.2, random_state=42)
    return rows, x, fit, test


def interval(models: dict[str, GradientBoostingRegressor], target: str,
             x: np.ndarray) -> tuple[np.ndarray, np.ndarray]:
    low, high = np.sort([models[target + label].predict(x) for label in ("Low", "High")], axis=0)
    digits = 2 if target == "cost" else 1
    return tuple(np.array([round(max(0.0, float(v)), digits) for v in bound]) for bound in (low, high))


def train() -> None:
    rows, x, fit, test = simulated_split()
    models = {}
    for target in ("cost", "days"):
        y = rows[target].to_numpy()
        for label, alpha in (("Low", 0.1), ("High", 0.9)):
            model = GradientBoostingRegressor(loss="quantile", alpha=alpha, random_state=42,
                                              n_estimators=180, min_samples_leaf=8)
            model.fit(x[fit], y[fit])
            models[target + label] = model
        low, high = interval(models, target, x[test])
        coverage = np.mean((low <= y[test]) & (y[test] <= high))
        print(f"{target} held-out interval coverage: {coverage:.1%} ({len(test)} cases)")
    MODEL_PATH.parent.mkdir(exist_ok=True)
    joblib.dump({"version": VERSION, "models": models}, MODEL_PATH, compress=3)


if __name__ == "__main__":
    train()
