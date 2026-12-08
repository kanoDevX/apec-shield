"""App factory (AI prompt 01). Run with `uvicorn --factory app.main:create_app`.

The service is internal: it listens only on the private Docker network, has no database, no user accounts and no
browser clients. Interactive docs exist only with ENVIRONMENT=development.
"""

from __future__ import annotations

import asyncio
from collections.abc import AsyncIterator
from contextlib import asynccontextmanager
from dataclasses import dataclass, field

import httpx
from fastapi import FastAPI, Request
from fastapi.exceptions import RequestValidationError
from fastapi.responses import JSONResponse, Response

from app.api import health, jobs
from app.api.auth import UnauthorizedError
from app.api.limits import MULTIPART_OVERHEAD, BodySizeLimitMiddleware
from app.calculated.handler import CalculatedVariantsHandler
from app.config import Settings
from app.essay.handler import EssayAssistHandler
from app.generation.handler import QuestionGenerationHandler
from app.importer.pipeline import QuestionImportHandler
from app.integrity.handlers import AttemptAnalysisHandler, CohortAnalysisHandler
from app.jobs.callback import CallbackClient
from app.jobs.contracts import JobType
from app.jobs.queue import JobHandler, JobQueue, JobRegistry
from app.llm.client import LlmClient, OpenRouterClient
from app.logging import configure_logging, get_logger
from app.outbound import create_http_client
from app.review.handler import QualityReviewHandler
from app.security.hmac import HmacVerifier, InMemoryNonceCache, NonceCache
from app.translation.handler import TranslationHandler

log = get_logger("app")


@dataclass
class Overrides:
    """Test seams: replace job handlers, the outbound transport, the nonce cache or the LLM client."""

    handlers: dict[JobType, JobHandler] = field(default_factory=dict)
    transport: httpx.AsyncBaseTransport | None = None
    nonce_cache: NonceCache | None = None
    callback_attempts: int = 5
    callback_initial_wait: float = 1.0
    llm: LlmClient | None = None


def default_handlers(settings: Settings, llm: LlmClient) -> dict[JobType, JobHandler]:
    summaries = llm if settings.integrity_llm_summary else None
    return {
        JobType.QUESTION_IMPORT: QuestionImportHandler(settings, llm),
        JobType.ATTEMPT_ANALYSIS: AttemptAnalysisHandler(summaries),
        JobType.COHORT_ANALYSIS: CohortAnalysisHandler(summaries),
        JobType.QUESTION_GENERATION: QuestionGenerationHandler(settings, llm),
        JobType.TRANSLATION: TranslationHandler(llm),
        JobType.CALCULATED_VARIANTS: CalculatedVariantsHandler(llm),
        JobType.QUALITY_REVIEW: QualityReviewHandler(llm),
        JobType.ESSAY_ASSIST: EssayAssistHandler(llm),
    }


def create_app(settings: Settings | None = None, overrides: Overrides | None = None) -> FastAPI:
    settings = settings or Settings()  # fails fast on missing or weak configuration
    overrides = overrides or Overrides()
    configure_logging(settings.log_level)

    @asynccontextmanager
    async def lifespan(app: FastAPI) -> AsyncIterator[None]:
        http = create_http_client(settings, overrides.transport)
        callbacks = CallbackClient(settings, http, attempts=overrides.callback_attempts, initial_wait=overrides.callback_initial_wait)
        llm = overrides.llm or OpenRouterClient(settings, http)
        refresher = (
            asyncio.create_task(_refresh_models(llm, settings.openrouter_models_refresh_hours), name="ai-models-refresh")
            if isinstance(llm, OpenRouterClient)
            else None
        )
        handlers = {**default_handlers(settings, llm), **overrides.handlers}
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
        app.state.llm = llm
        await queue.start()
        log.info("service.started", workers=settings.workers, environment=settings.environment)
        try:
            yield
        finally:
            await queue.stop()
            if refresher is not None:
                refresher.cancel()
                await asyncio.gather(refresher, return_exceptions=True)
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


async def _refresh_models(llm: OpenRouterClient, every_hours: float) -> None:
    """Model metadata at start-up, then every few hours; a failed refresh keeps the last list (retried in 5 min)."""
    while True:
        ok = await llm.refresh_models()
        await asyncio.sleep(every_hours * 3600 if ok else 300)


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
