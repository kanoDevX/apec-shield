"""App factory (AI prompt 01). Run with `uvicorn --factory app.main:create_app`.

The service is internal: it listens only on the private Docker network, has no database, no user accounts and no
browser clients. Interactive docs exist only with ENVIRONMENT=development.
"""

from __future__ import annotations

from collections.abc import AsyncIterator, Callable
from contextlib import asynccontextmanager
from dataclasses import dataclass, field

import httpx
from fastapi import FastAPI, Request
from fastapi.exceptions import RequestValidationError
from fastapi.responses import JSONResponse, Response

from app.api import health, jobs
from app.api.auth import UnauthorizedError
from app.api.limits import MULTIPART_OVERHEAD, BodySizeLimitMiddleware
from app.config import Settings
from app.importer.pipeline import QuestionImportHandler
from app.jobs.callback import CallbackClient
from app.jobs.contracts import JobType
from app.jobs.queue import JobHandler, JobQueue, JobRegistry
from app.logging import configure_logging, get_logger
from app.outbound import create_http_client
from app.security.hmac import HmacVerifier, InMemoryNonceCache, NonceCache

log = get_logger("app")


@dataclass
class Overrides:
    """Test seams: replace job handlers, the outbound transport or the nonce cache."""

    handlers: dict[JobType, JobHandler] = field(default_factory=dict)
    transport: httpx.AsyncBaseTransport | None = None
    nonce_cache: NonceCache | None = None
    callback_attempts: int = 5
    callback_initial_wait: float = 1.0


def default_handlers(settings: Settings) -> dict[JobType, JobHandler]:
    return {JobType.QUESTION_IMPORT: QuestionImportHandler(settings)}


def create_app(settings: Settings | None = None, overrides: Overrides | None = None) -> FastAPI:
    settings = settings or Settings()  # type: ignore[call-arg]  # fails fast on missing or weak configuration
    overrides = overrides or Overrides()
    configure_logging(settings.log_level)

    @asynccontextmanager
    async def lifespan(app: FastAPI) -> AsyncIterator[None]:
        http = create_http_client(settings, overrides.transport)
        callbacks = CallbackClient(
            settings, http, attempts=overrides.callback_attempts, initial_wait=overrides.callback_initial_wait
        )
        handlers = {**default_handlers(settings), **overrides.handlers}
        registry = JobRegistry(ttl_seconds=settings.job_ttl_minutes * 60)
        queue = JobQueue(
            registry,
            handlers,
            callbacks.send,
            workers=settings.workers,
            capacity=settings.queue_capacity,
            job_timeout_seconds=settings.job_timeout_seconds,
        )
        app.state.settings = settings
        app.state.http = http
        app.state.registry = registry
        app.state.queue = queue
        app.state.verifier = HmacVerifier(
            settings.ai_inbound_key_id,
            settings.ai_inbound_secret.get_secret_value(),
            overrides.nonce_cache or InMemoryNonceCache(),
        )
        app.state.llm_status = _llm_status_placeholder
        await queue.start()
        log.info("service.started", workers=settings.workers, environment=settings.environment)
        try:
            yield
        finally:
            await queue.stop()
            await http.aclose()
            log.info("service.stopped")

    app = FastAPI(
        title="APEC Shield AI service",
        lifespan=lifespan,
        docs_url="/docs" if settings.docs_enabled else None,
        redoc_url=None,
        openapi_url="/openapi.json" if settings.docs_enabled else None,
    )
    app.add_middleware(BodySizeLimitMiddleware, max_bytes=settings.max_upload_bytes + MULTIPART_OVERHEAD)
    app.include_router(health.router)
    app.include_router(jobs.router)
    _register_error_handlers(app)
    return app


def _llm_status_placeholder() -> str:
    """Replaced by the OpenRouter client's health in AI prompt 02."""
    return "ok"


def _register_error_handlers(app: FastAPI) -> None:
    async def unauthorized(_request: Request, _error: Exception) -> Response:
        return Response(status_code=401)

    async def invalid(_request: Request, error: Exception) -> Response:
        assert isinstance(error, RequestValidationError)
        details = [{"loc": [str(p) for p in item["loc"]], "type": item["type"]} for item in error.errors()[:20]]
        return JSONResponse({"code": "INVALID_REQUEST", "errors": details}, status_code=422)

    async def unexpected(_request: Request, error: Exception) -> Response:
        log.error("request.unexpected_error", exception_type=type(error).__name__)
        return JSONResponse({"code": "INTERNAL"}, status_code=500)

    app.add_exception_handler(UnauthorizedError, unauthorized)
    app.add_exception_handler(RequestValidationError, invalid)
    app.add_exception_handler(Exception, unexpected)


LlmStatus = Callable[[], str]
