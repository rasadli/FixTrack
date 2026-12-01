import json
import random
from typing import get_args

import pandas as pd

from app.features import CaseType, KEYWORDS, ROOT

DATA_PATH = ROOT / "data" / "repairs.csv"
# Base customer price (AZN) and turnaround (days) before parts and adjustments.
BASE = {"Laptop": (85, 3), "Desktop": (95, 3), "Smartphone": (65, 2),
        "Tablet": (70, 2.5), "Headphones": (25, 1), "Smartwatch": (45, 2), "Other": (40, 2)}
SURCHARGE = dict(zip(KEYWORDS, (30, 15, 45, 40, 75, 20, 12), strict=True))


def generate() -> None:
    rng = random.Random(42)
    rows = []
    for _ in range(3000):
        category = rng.choice(list(BASE))
        kind = rng.choices(get_args(CaseType), weights=(70, 22, 8))[0]
        issue, diagnosis = rng.sample(KEYWORDS, 2)
        parts = rng.sample(list(KEYWORDS), rng.randrange(6))
        available = rng.choice([True, False])
        load = rng.randint(0, 24)
        cost, days = BASE[category]
        cost += 25 * len(parts) + SURCHARGE[issue] + SURCHARGE[diagnosis]
        days += 0.5 * len(parts) + 3 * (not available) + 0.12 * load
        cost *= rng.uniform(0.65, 1.35)
        days *= rng.uniform(0.70, 1.30)
        if kind == "Warranty":
            cost *= 0.25
        elif kind == "Return":
            cost = rng.choices([0, 12], weights=[8, 2])[0]
            days *= 0.25
        rows.append(dict(caseType=kind, deviceCategory=category, issueDescription=f"{issue} issue",
                         diagnosis=f"{diagnosis} fault", partsNeeded=json.dumps(parts),
                         partsAvailable=available, technicianOpenCases=load,
                         cost=round(cost, 2), days=round(days, 1)))
    DATA_PATH.parent.mkdir(exist_ok=True)
    pd.DataFrame(rows).to_csv(DATA_PATH, index=False)


if __name__ == "__main__":
    generate()
