"""Model metadata from `GET /api/v1/models`, refreshed at start-up and every few hours.

Model ids are configuration (`OPENROUTER_MODELS`, `OPENROUTER_VISION_MODELS`), never code: the free list changes
often. Configured models that disappeared from OpenRouter are skipped with a `MODEL_UNAVAILABLE` warning.
"""

from __future__ import annotations

import re
from dataclasses import dataclass
from enum import StrEnum
from typing import Any

import httpx

from app.logging import get_logger

log = get_logger("llm.catalog")


class OutputMode(StrEnum):
    JSON_SCHEMA = "json_schema"  # strict structured outputs
    JSON_OBJECT = "json_object"  # JSON mode + schema in the system prompt
    PROMPT_ONLY = "prompt_only"  # schema in the prompt only


@dataclass(frozen=True)
class ModelInfo:
    id: str
    context_length: int
    supported_parameters: frozenset[str]
    input_modalities: frozenset[str]
    free: bool

    @property
    def output_mode(self) -> OutputMode:
        if "structured_outputs" in self.supported_parameters:
            return OutputMode.JSON_SCHEMA
        if "response_format" in self.supported_parameters:
            return OutputMode.JSON_OBJECT
        return OutputMode.PROMPT_ONLY

    @property
    def vision(self) -> bool:
        return "image" in self.input_modalities


def _is_zero(value: Any) -> bool:
    try:
        return float(value) == 0.0
    except (TypeError, ValueError):
        return False


def parse_models(payload: dict[str, Any]) -> dict[str, ModelInfo]:
    models: dict[str, ModelInfo] = {}
    for item in payload.get("data") or []:
        model_id = item.get("id")
        if not isinstance(model_id, str):
            continue
        pricing = item.get("pricing") or {}
        architecture = item.get("architecture") or {}
        models[model_id] = ModelInfo(
            id=model_id,
            context_length=int(item.get("context_length") or 0),
            supported_parameters=frozenset(item.get("supported_parameters") or []),
            input_modalities=frozenset(architecture.get("input_modalities") or []),
            free=model_id.endswith(":free") or (_is_zero(pricing.get("prompt")) and _is_zero(pricing.get("completion"))),
        )
    return models


MIN_DISCOVERED_BILLIONS = 8
_SIZE = re.compile(r"(?<![\d.])(\d+(?:\.\d+)?)b(?![a-z\d])", re.IGNORECASE)


def too_weak(model_id: str) -> bool:
    """Not picked automatically: routers (an unknown model per call) and models named under 8B parameters."""
    if model_id.startswith("openrouter/"):
        return True
    sizes = [float(n) for n in _SIZE.findall(model_id.split("/", 1)[-1])]
    return bool(sizes) and max(sizes) < MIN_DISCOVERED_BILLIONS


class ModelCatalog:
    def __init__(self, text_models: list[str], vision_models: list[str]) -> None:
        self._text = list(text_models)
        self._vision = list(vision_models)
        self._known: dict[str, ModelInfo] | None = None

    @property
    def loaded(self) -> bool:
        return self._known is not None

    def load(self, models: dict[str, ModelInfo]) -> None:
        self._known = models
        for model_id in dict.fromkeys(self._text + self._vision):
            if model_id not in models:
                log.warning("llm.model_unavailable", code="MODEL_UNAVAILABLE", model=model_id)

    async def refresh(self, http: httpx.AsyncClient, base_url: str, headers: dict[str, str]) -> bool:
        try:
            response = await http.get(f"{base_url}/models", headers=headers)
            if response.status_code != 200:
                log.warning("llm.models_refresh_failed", status_code=response.status_code)
                return False
            self.load(parse_models(response.json()))
            log.info("llm.models_refreshed", known=len(self._known or {}), configured=len(self.chain(False)))
            return True
        except (httpx.HTTPError, ValueError) as error:
            log.warning("llm.models_refresh_failed", exception_type=type(error).__name__)
            return False

    def chain(self, vision: bool, auto_free: int = 0) -> list[str]:
        """Fallback order for a request; before the first refresh every configured model is tried.

        With `auto_free` > 0, up to that many free models from the live list follow the configured ones, so the
        service keeps working when OpenRouter retires the configured free models.
        """
        # ":online" variants add web search (a plugin): never used, documents must not leave via browsing.
        configured = [m for m in (self._vision if vision else self._text) if not m.endswith(":online")]
        if self._known is None:
            return list(configured)
        present = [m for m in configured if m in self._known]
        return present + self.discovered(vision, auto_free, exclude=set(present))

    def discovered(self, vision: bool, limit: int, exclude: set[str] | None = None) -> list[str]:
        """Free models from the live list: structured-output support first, then the largest context."""
        if limit <= 0 or not self._known:
            return []
        rank = {OutputMode.JSON_SCHEMA: 0, OutputMode.JSON_OBJECT: 1}
        skip = exclude or set()
        candidates = [
            info
            for info in self._known.values()
            if info.free
            and not info.id.endswith(":online")
            and info.id not in skip
            and (info.vision or not vision)
            and info.output_mode in rank
            and not too_weak(info.id)
        ]
        candidates.sort(key=lambda m: (rank[m.output_mode], -m.context_length, m.id))
        return [m.id for m in candidates[:limit]]

    def info(self, model_id: str) -> ModelInfo | None:
        return (self._known or {}).get(model_id)
