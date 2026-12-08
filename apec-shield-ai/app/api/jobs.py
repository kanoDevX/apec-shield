"""Job endpoints (spec §12.2). All require a valid HMAC signature; bodies are validated against the contract models.

Validation errors list only field locations and error types — never the submitted values.
"""

from __future__ import annotations

from typing import Annotated, Any
from uuid import UUID

import orjson
from fastapi import APIRouter, Depends, Request
from fastapi.responses import JSONResponse, Response
from pydantic import BaseModel, ValidationError

from app.api.auth import verify_hmac
from app.jobs.contracts import AttemptAnalysisRequest, CohortAnalysisRequest, ImportMeta, JobType
from app.jobs.model import JobPayload
from app.jobs.queue import JobQueue, JobRegistry, JobTypeConflictError, QueueFullError

router = APIRouter(prefix="/v1/jobs")
SignedBody = Annotated[bytes, Depends(verify_hmac)]

MAX_META_BYTES = 64 * 1024


def _problem(status: int, code: str, **extra: Any) -> JSONResponse:
    return JSONResponse({"code": code, **extra}, status_code=status)


def _invalid(error: ValidationError) -> JSONResponse:
    details = [{"loc": [str(part) for part in item["loc"]], "type": item["type"]} for item in error.errors()[:20]]
    return _problem(422, "INVALID_REQUEST", errors=details)


def _submit(request: Request, job_id: UUID, job_type: JobType, payload: JobPayload) -> Response:
    queue: JobQueue = request.app.state.queue
    try:
        submission = queue.submit(job_id, job_type, payload)
    except QueueFullError:
        return JSONResponse({"code": "QUEUE_FULL"}, status_code=503, headers={"Retry-After": "30"})
    except JobTypeConflictError:
        return _problem(409, "JOB_ID_CONFLICT")
    return JSONResponse({"jobId": str(submission.job.job_id)}, status_code=202)


def _parse[T: BaseModel](model: type[T], body: bytes) -> T | JSONResponse:
    try:
        return model.model_validate_json(body)
    except ValidationError as error:
        return _invalid(error)


@router.post("/question-import", status_code=202)
async def question_import(request: Request, _body: SignedBody) -> Response:
    if not request.headers.get("content-type", "").startswith("multipart/form-data"):
        return _problem(415, "MULTIPART_REQUIRED")
    form = await request.form(max_files=1, max_fields=2, max_part_size=MAX_META_BYTES)
    try:
        meta_raw, upload = form.get("meta"), form.get("file")
        if upload is None or isinstance(upload, str) or meta_raw is None:
            return _problem(422, "INVALID_REQUEST", errors=[{"loc": ["meta|file"], "type": "missing"}])
        meta_bytes = meta_raw.encode("utf-8") if isinstance(meta_raw, str) else await meta_raw.read(MAX_META_BYTES + 1)
        meta = _parse(ImportMeta, meta_bytes)
        if isinstance(meta, JSONResponse):
            return meta
        data = await upload.read()
        payload = JobPayload(request=meta, file_bytes=data, content_type=upload.content_type)
        return _submit(request, meta.job_id, JobType.QUESTION_IMPORT, payload)
    finally:
        await form.close()  # removes the spooled temporary copy of the upload


@router.post("/attempt-analysis", status_code=202)
async def attempt_analysis(request: Request, body: SignedBody) -> Response:
    parsed = _parse(AttemptAnalysisRequest, body)
    if isinstance(parsed, JSONResponse):
        return parsed
    return _submit(request, parsed.job_id, JobType.ATTEMPT_ANALYSIS, JobPayload(request=parsed))


@router.post("/cohort-analysis", status_code=202)
async def cohort_analysis(request: Request, body: SignedBody) -> Response:
    parsed = _parse(CohortAnalysisRequest, body)
    if isinstance(parsed, JSONResponse):
        return parsed
    return _submit(request, parsed.job_id, JobType.COHORT_ANALYSIS, JobPayload(request=parsed))


@router.get("/{job_id}")
async def get_job(request: Request, job_id: UUID, _body: SignedBody) -> Response:
    registry: JobRegistry = request.app.state.registry
    job = registry.get(job_id)
    if job is None:
        return _problem(404, "JOB_NOT_FOUND")
    return Response(orjson.dumps(job.envelope()), media_type="application/json")
