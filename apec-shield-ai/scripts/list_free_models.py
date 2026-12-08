"""Lists OpenRouter's free models and suggests `OPENROUTER_MODELS` / `OPENROUTER_VISION_MODELS` (AI prompt 02 §1).

    uv run python scripts/list_free_models.py            # live list from https://openrouter.ai/api/v1/models
    uv run python scripts/list_free_models.py models.json  # from a saved response

The admin still decides: prefer large instruction-tuned models with >= 32k context, structured-output support and
good Russian/Kazakh quality; try a few real imports before switching. The models list is public: no key is sent.
"""

from __future__ import annotations

import json
import sys
from pathlib import Path
from typing import Any

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))

from app.llm.catalog import ModelInfo, OutputMode, parse_models

MODELS_URL = "https://openrouter.ai/api/v1/models"
MIN_CONTEXT = 32_000
SUGGESTED = 3


def rank_key(model: ModelInfo) -> tuple[int, int, int]:
    structured = {OutputMode.JSON_SCHEMA: 0, OutputMode.JSON_OBJECT: 1, OutputMode.PROMPT_ONLY: 2}[model.output_mode]
    return (structured, 0 if model.context_length >= MIN_CONTEXT else 1, -model.context_length)


def free_models(payload: dict[str, Any]) -> list[ModelInfo]:
    models = [m for m in parse_models(payload).values() if m.free and not m.id.endswith(":online")]
    return sorted(models, key=rank_key)


def render(payload: dict[str, Any]) -> str:
    models = free_models(payload)
    lines = [f"{'model':<60} {'context':>9}  {'output':<12} vision"]
    lines += [f"{m.id:<60} {m.context_length:>9}  {m.output_mode.value:<12} {'yes' if m.vision else 'no'}" for m in models]
    text = [m.id for m in models if m.context_length >= MIN_CONTEXT][:SUGGESTED] or [m.id for m in models][:SUGGESTED]
    vision = [m.id for m in models if m.vision][:SUGGESTED]
    lines += ["", "# Suggested configuration (check the quality in Russian and Kazakh before using it):"]
    lines.append(f"OPENROUTER_MODELS={','.join(text)}")
    lines.append(f"OPENROUTER_VISION_MODELS={','.join(vision)}")
    return "\n".join(lines)


def load(argv: list[str]) -> dict[str, Any]:
    if len(argv) > 1:
        data: dict[str, Any] = json.loads(Path(argv[1]).read_text(encoding="utf-8"))
        return data
    import httpx

    response = httpx.get(MODELS_URL, timeout=30, follow_redirects=False)
    response.raise_for_status()
    body: dict[str, Any] = response.json()
    return body


if __name__ == "__main__":
    print(render(load(sys.argv)))
