"""Exports the API ↔ AI contract (spec §12) as JSON Schemas from the Pydantic models (AI prompt 05 §1).

    uv run python scripts/export_schemas.py           # writes contracts/*.schema.json
    uv run python scripts/export_schemas.py --check   # exit 1 when the committed files are out of date

The backend test `ContractSchemaTests` reads the same files and checks its DTOs against them, so a change on either
side fails one of the two test suites until both agree.
"""

from __future__ import annotations

import argparse
import json
import sys
from pathlib import Path
from typing import Any, Literal

from pydantic import BaseModel

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))

from app.calculated.handler import CalculatedResult
from app.essay.handler import EssayAssistResult
from app.integrity.handlers import AttemptResult, CohortResult
from app.jobs.contracts import (
    AttemptAnalysisRequest,
    CalculatedVariantsRequest,
    CohortAnalysisRequest,
    EssayAssistRequest,
    GenerationMeta,
    ImportMeta,
    QualityReviewRequest,
    TranslationRequest,
)
from app.review.handler import QualityReviewResult

CONTRACTS = Path(__file__).resolve().parents[1] / "contracts"

# file stem → (model, direction). Requests are what the AI service accepts; results are what it sends back.
SCHEMAS: dict[str, tuple[type[BaseModel], Literal["validation", "serialization"]]] = {
    "import-meta": (ImportMeta, "validation"),
    "attempt-analysis-request": (AttemptAnalysisRequest, "validation"),
    "cohort-analysis-request": (CohortAnalysisRequest, "validation"),
    "attempt-analysis-result": (AttemptResult, "serialization"),
    "cohort-analysis-result": (CohortResult, "serialization"),
    "generation-meta": (GenerationMeta, "validation"),
    "translation-request": (TranslationRequest, "validation"),
    "calculated-variants-request": (CalculatedVariantsRequest, "validation"),
    "calculated-variants-result": (CalculatedResult, "serialization"),
    "quality-review-request": (QualityReviewRequest, "validation"),
    "quality-review-result": (QualityReviewResult, "serialization"),
    "essay-assist-request": (EssayAssistRequest, "validation"),
    "essay-assist-result": (EssayAssistResult, "serialization"),
}


def render(model: type[BaseModel], mode: Literal["validation", "serialization"]) -> str:
    schema: dict[str, Any] = {
        "$schema": "https://json-schema.org/draft/2020-12/schema",
        **model.model_json_schema(by_alias=True, mode=mode),
    }
    return json.dumps(schema, ensure_ascii=False, indent=2, sort_keys=True) + "\n"


def expected_files() -> dict[str, str]:
    return {f"{stem}.schema.json": render(model, mode) for stem, (model, mode) in SCHEMAS.items()}


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__.splitlines()[0] if __doc__ else None)
    parser.add_argument("--check", action="store_true", help="fail when contracts/ differs from the models")
    args = parser.parse_args()
    files = expected_files()
    if args.check:
        stale = [name for name, text in files.items() if not (CONTRACTS / name).is_file() or (CONTRACTS / name).read_text(encoding="utf-8") != text]
        extra = sorted(p.name for p in CONTRACTS.glob("*.schema.json") if p.name not in files)
        for name in stale + extra:
            print(f"out of date: contracts/{name}", file=sys.stderr)
        return 1 if stale or extra else 0
    CONTRACTS.mkdir(exist_ok=True)
    for name, text in files.items():
        (CONTRACTS / name).write_text(text, encoding="utf-8", newline="\n")
    print(f"wrote {len(files)} schemas to {CONTRACTS}")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
