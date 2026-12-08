"""Question-import job: intake checks, private temporary file, isolated extraction (AI prompt 01 §4; prompt 03 fills
in the document parsers and the question extraction).

The uploaded bytes live in memory only until they are written to a private temporary directory; the directory is
removed in `finally`, whatever happens. Nothing from the document is ever logged.
"""

from __future__ import annotations

import os
import shutil
import tempfile
from collections.abc import Awaitable, Callable
from pathlib import Path

from app.config import Settings
from app.importer.detect import detect_kind
from app.importer.extract import ExtractedDocument, extract_document
from app.jobs.contracts import ImportMeta
from app.jobs.isolation import run_isolated
from app.jobs.model import ErrorCode, Job, JobError, JobOutcome
from app.logging import get_logger

log = get_logger("importer")

QuestionExtractor = Callable[[ExtractedDocument, ImportMeta], Awaitable[JobOutcome]]


async def _no_extractor(_document: ExtractedDocument, _meta: ImportMeta) -> JobOutcome:
    raise JobError(ErrorCode.NO_QUESTIONS_FOUND)


class QuestionImportHandler:
    def __init__(self, settings: Settings, extractor: QuestionExtractor = _no_extractor) -> None:
        self._settings = settings
        self._extractor = extractor

    async def __call__(self, job: Job) -> JobOutcome:
        if job.payload is None or job.payload.file_bytes is None:
            raise JobError(ErrorCode.INTERNAL)
        meta = job.payload.request
        assert isinstance(meta, ImportMeta)
        data = job.payload.file_bytes
        job.payload.file_bytes = None  # from here on only the temporary file holds the document
        if len(data) > self._settings.max_upload_bytes:
            raise JobError(ErrorCode.FILE_TOO_LARGE)
        if not data:
            raise JobError(ErrorCode.FILE_CORRUPT)
        kind = detect_kind(data, meta.file_name)

        workdir = Path(tempfile.mkdtemp(prefix="apec-ai-"))
        try:
            os.chmod(workdir, 0o700)
            path = workdir / f"upload.{kind.value}"
            path.write_bytes(data)
            del data
            document: ExtractedDocument = await run_isolated(
                extract_document, str(path), kind.value, timeout=self._settings.parse_timeout_seconds
            )
        finally:
            shutil.rmtree(workdir, ignore_errors=True)

        log.info(
            "import.extracted",
            job_id=str(meta.job_id),
            file_kind=kind.value,
            pages=document.pages,
            characters=len(document.text),
        )
        return await self._extractor(document, meta)
