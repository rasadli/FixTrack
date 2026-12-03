import joblib
import numpy as np
from sklearn.metrics import mean_absolute_error

from app.features import MODEL_PATH, VERSION
from training.train import interval, simulated_split


def evaluate() -> None:
    bundle = joblib.load(MODEL_PATH)
    if bundle["version"] != VERSION:
        raise ValueError(f"Expected model version {VERSION}")

    rows, x, _, test = simulated_split()
    print(f"{VERSION} | {len(test)} held-out simulated cases")
    for target, unit in (("cost", "AZN"), ("days", "days")):
        actual = rows[target].to_numpy()[test]
        low, high = interval(bundle["models"], target, x[test])
        covered = np.count_nonzero((low <= actual) & (actual <= high))
        mae = mean_absolute_error(actual, (low + high) / 2)
        print(f"{target}: coverage {covered}/{len(test)} ({covered / len(test):.1%}), "
              f"midpoint MAE {mae:.2f} {unit}")


if __name__ == "__main__":
    evaluate()
