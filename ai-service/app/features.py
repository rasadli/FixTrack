from pathlib import Path
from typing import Literal, get_args

from pydantic import BaseModel, ConfigDict, Field

ROOT = Path(__file__).resolve().parents[1]
MODEL_PATH = ROOT / "models" / "model.joblib"
VERSION = "gbr-q-1"
CaseType = Literal["Repair", "Warranty", "Return"]
Category = Literal["Laptop", "Smartphone", "Tablet", "Desktop", "Headphones", "Smartwatch", "Other"]
KEYWORDS = ("screen", "battery", "water", "liquid", "motherboard", "keyboard", "charging")


class Assessment(BaseModel):
    model_config = ConfigDict(extra="forbid", strict=True)
    caseType: CaseType
    deviceCategory: Category
    issueDescription: str = Field(max_length=1000)
    diagnosis: str = Field(max_length=1000)
    partsNeeded: list[str] = Field(max_length=20)
    partsAvailable: bool
    technicianOpenCases: int = Field(ge=0)


def features(case: Assessment) -> list[int]:
    text = (case.issueDescription + " " + case.diagnosis).lower()
    return [
        *(int(case.caseType == value) for value in get_args(CaseType)),
        *(int(case.deviceCategory == value) for value in get_args(Category)),
        len(case.partsNeeded), int(case.partsAvailable), min(case.technicianOpenCases, 100),
        *(int(word in text) for word in KEYWORDS),
    ]
