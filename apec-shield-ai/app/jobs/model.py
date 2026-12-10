"""Job state kept in memory for `JOB_TTL_MINUTES` (the API is the system of record)."""

from __future__ import annotations

import time
from dataclasses import dataclass, field
from enum import StrEnum
from typing import Any
from uuid import UUID

from pydantic import BaseModel

from app.jobs.contracts import JobType


class JobStatus(StrEnum):
    QUEUED = "Queued"
    PROCESSING = "Processing"
    COMPLETED = "Completed"
    FAILED = "Failed"


class ErrorCode(StrEnum):
    FILE_UNSUPPORTED = "FILE_UNSUPPORTED"
    FILE_TOO_LARGE = "FILE_TOO_LARGE"
    FILE_CORRUPT = "FILE_CORRUPT"
    FILE_PROTECTED = "FILE_PROTECTED"
    NO_QUESTIONS_FOUND = "NO_QUESTIONS_FOUND"
    LLM_UNAVAILABLE = "LLM_UNAVAILABLE"
    LLM_QUOTA_EXCEEDED = "LLM_QUOTA_EXCEEDED"
    TIMEOUT = "TIMEOUT"
    INTERNAL = "INTERNAL"
    SOURCE_TOO_SHORT = "SOURCE_TOO_SHORT"
    SOURCE_SCANNED = "SOURCE_SCANNED"
    FORMULA_MISMATCH = "FORMULA_MISMATCH"
    NO_QUESTIONS_GENERATED = "NO_QUESTIONS_GENERATED"
    TRANSLATION_FAILED = "TRANSLATION_FAILED"
    ESSAY_GRADING_FAILED = "ESSAY_GRADING_FAILED"


# Fixed, content-free messages: the API logs them, users never see them.
ERROR_MESSAGES: dict[ErrorCode, str] = {
    ErrorCode.FILE_UNSUPPORTED: "The file type is not supported.",
    ErrorCode.FILE_TOO_LARGE: "The file is larger than the allowed size.",
    ErrorCode.FILE_CORRUPT: "The file could not be read.",
    ErrorCode.FILE_PROTECTED: "The file is password-protected or encrypted.",
    ErrorCode.NO_QUESTIONS_FOUND: "No questions were found in the file.",
    ErrorCode.LLM_UNAVAILABLE: "The language model is not available.",
    ErrorCode.LLM_QUOTA_EXCEEDED: "The language model quota is exhausted.",
    ErrorCode.TIMEOUT: "The job took too long.",
    ErrorCode.INTERNAL: "The job failed.",
    ErrorCode.SOURCE_TOO_SHORT: "The lecture material has too little text to generate questions from.",
    ErrorCode.SOURCE_SCANNED: "The lecture material is mostly images (a scan or pictures) whose text could not be read.",
    ErrorCode.FORMULA_MISMATCH: "No formula reproducing the original answer was found.",
    ErrorCode.NO_QUESTIONS_GENERATED: "No question passed the checks.",
    ErrorCode.TRANSLATION_FAILED: "No question could be translated safely.",
    ErrorCode.ESSAY_GRADING_FAILED: "No essay could be graded.",
}


class JobError(Exception):
    """A job failure with a contract error code. The message is generic and never contains input text."""

    def __init__(self, code: ErrorCode, message: str | None = None) -> None:
        super().__init__(code.value)
        self.code = code
        self.message = message or ERROR_MESSAGES[code]


@dataclass
class JobPayload:
    request: BaseModel
    file_bytes: bytes | None = None
    content_type: str | None = None


@dataclass(frozen=True)
class JobOutcome:
    result: dict[str, Any]
    model_used: str | None = None


@dataclass
class Job:
    job_id: UUID
    type: JobType
    payload: JobPayload | None
    status: JobStatus = JobStatus.QUEUED
    created_at: float = field(default_factory=time.monotonic)
    finished_at: float | None = None
    result: dict[str, Any] | None = None
    error: JobError | None = None
    model_used: str | None = None
    duration_ms: int | None = None
    callback_delivered: bool = False

    @property
    def is_finished(self) -> bool:
        return self.status in (JobStatus.COMPLETED, JobStatus.FAILED)

    def release_payload(self) -> None:
        """Drops the request and the uploaded bytes as soon as processing ends (success or failure)."""
        self.payload = None

    def envelope(self) -> dict[str, Any]:
        """Callback body, also returned by `GET /v1/jobs/{jobId}`; null members are omitted."""
        body: dict[str, Any] = {"jobId": str(self.job_id), "type": self.type.value, "status": self.status.value}
        if self.result is not None:
            body["result"] = self.result
        if self.error is not None:
            body["error"] = {"code": self.error.code.value, "message": self.error.message}
        if self.model_used is not None:
            body["modelUsed"] = self.model_used
        if self.duration_ms is not None:
            body["durationMs"] = self.duration_ms
        return body
