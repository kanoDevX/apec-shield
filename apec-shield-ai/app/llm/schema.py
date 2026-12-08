"""JSON Schema for `response_format: json_schema` with `strict: true`.

Strict mode wants every property listed in `required` and `additionalProperties: false`; optional fields become
nullable instead. Keywords that some providers reject (`default`, length and range limits, `title`…) are removed:
the answer is validated by Pydantic afterwards, so the real constraints still apply. LLM output models should
declare optional fields as `X | None = None`.
"""

from __future__ import annotations

from typing import Any

from pydantic import BaseModel

_DROP = {
    "default",
    "title",
    "examples",
    "maxLength",
    "minLength",
    "maxItems",
    "minItems",
    "pattern",
    "format",
    "minimum",
    "maximum",
    "exclusiveMinimum",
    "exclusiveMaximum",
    "multipleOf",
}


def _nullable(node: dict[str, Any]) -> dict[str, Any]:
    if node.get("type") == "null" or any(o.get("type") == "null" for o in node.get("anyOf", [])):
        return node
    return {"anyOf": [node, {"type": "null"}]}


def _strict(node: Any) -> Any:
    if isinstance(node, list):
        return [_strict(item) for item in node]
    if not isinstance(node, dict):
        return node
    result: dict[str, Any] = {}
    for key, value in node.items():
        if key in ("properties", "$defs", "definitions") and isinstance(value, dict):
            result[key] = {name: _strict(sub) for name, sub in value.items()}  # names, not keywords: keep them all
        elif key not in _DROP:
            result[key] = _strict(value)
    if result.get("type") == "object" and "properties" in result:
        required = set(node.get("required", []))
        result["properties"] = {name: (prop if name in required else _nullable(prop)) for name, prop in result["properties"].items()}
        result["required"] = list(result["properties"])
        result["additionalProperties"] = False
    return result


def strict_json_schema(model: type[BaseModel]) -> dict[str, Any]:
    schema: dict[str, Any] = _strict(model.model_json_schema())
    return schema
