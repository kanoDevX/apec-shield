"""Structured JSON logs with redaction (AI prompt 01 §6, spec §10 #19).

Only metadata is logged: job ids, types, sizes, counts, durations, model ids and error codes. Any key that looks like
it could carry content or a secret is replaced by "[redacted]" at every nesting level, as a safety net for mistakes.
"""

from __future__ import annotations

import logging
import re
import sys
from collections.abc import MutableMapping
from typing import Any, TextIO

import orjson
import structlog

REDACTED = "[redacted]"
SENSITIVE_KEY = re.compile(r"authorization|api_?key|secret|signature|password|text|content|prompt|answer|essay", re.I)
_MAX_DEPTH = 6


def _redact(value: Any, depth: int = 0) -> Any:
    if depth > _MAX_DEPTH:
        return REDACTED
    if isinstance(value, dict):
        return {k: REDACTED if SENSITIVE_KEY.search(str(k)) else _redact(v, depth + 1) for k, v in value.items()}
    if isinstance(value, (list, tuple)):
        return [_redact(v, depth + 1) for v in value]
    return value


def redact_processor(_logger: Any, _method: str, event_dict: MutableMapping[str, Any]) -> MutableMapping[str, Any]:
    return {
        key: (REDACTED if key not in ("event", "level", "timestamp") and SENSITIVE_KEY.search(key) else _redact(value))
        for key, value in event_dict.items()
    }


def _drop_exception_text(_logger: Any, _method: str, event_dict: MutableMapping[str, Any]) -> MutableMapping[str, Any]:
    """Exception messages can quote input (a parser echoing a line): keep only the exception type."""
    exc = event_dict.pop("exc_info", None)
    if exc:
        error = exc if isinstance(exc, BaseException) else sys.exc_info()[1]
        if error is not None:
            event_dict["exception_type"] = type(error).__name__
    return event_dict


def _dumps(value: Any, **_: Any) -> str:
    return orjson.dumps(value, default=str).decode()


PARSER_LOGGERS = ("pypdf", "pdfminer", "pdfplumber", "openpyxl", "docx", "PIL")


def configure_logging(level: str = "INFO", stream: TextIO | None = None) -> None:
    structlog.configure(
        processors=[
            structlog.contextvars.merge_contextvars,
            structlog.processors.add_log_level,
            structlog.processors.TimeStamper(fmt="iso", utc=True),
            _drop_exception_text,
            redact_processor,
            structlog.processors.JSONRenderer(serializer=_dumps),
        ],
        wrapper_class=structlog.make_filtering_bound_logger(logging.getLevelNamesMapping()[level]),
        logger_factory=structlog.PrintLoggerFactory(file=stream or sys.stdout),
        cache_logger_on_first_use=False,
    )
    # Third-party loggers (uvicorn, httpx) must not print URLs with bodies or headers; keep them at warnings.
    for name in ("httpx", "httpcore", "uvicorn.access"):
        logging.getLogger(name).setLevel(logging.WARNING)
    # Document parsers quote file content in their warnings: silenced (they also run only in the isolated child).
    for name in PARSER_LOGGERS:
        logging.getLogger(name).setLevel(logging.CRITICAL + 1)


def get_logger(name: str) -> structlog.typing.FilteringBoundLogger:
    logger: structlog.typing.FilteringBoundLogger = structlog.get_logger(name)
    return logger
