"""Question-import job (AI prompts 01 §4 and 03): intake checks → isolated extraction → tabular fast path or
OCR + hints + LLM extraction → deterministic post-validation → the §12.4 draft.

The uploaded bytes live in memory only until they are written to a private temporary directory; the directory is
removed in `finally`, whatever happens. Nothing from the document is ever logged: only kinds, counts and codes.
"""

from __future__ import annotations

import base64
import os
import shutil
import tempfile
from dataclasses import dataclass, field
from pathlib import Path
from typing import Any

from app.config import Settings
from app.importer.detect import FileKind, detect_kind
from app.importer.document import Block, DocumentModel
from app.importer.draft import Candidate, detect_language, finalize
from app.importer.extract import extract_document
from app.importer.hints import Hints, parse_hints
from app.importer.llm_extract import (
    MAX_LLM_CALLS,
    Chunk,
    LlmExtraction,
    OcrPage,
    build_messages,
    cross_check,
    hints_summary,
    make_chunks,
    match_hint,
    merge,
    ordering_from_hint,
    to_candidate,
)
from app.importer.tabular import map_tabular
from app.jobs.contracts import ImportMeta
from app.jobs.isolation import run_isolated
from app.jobs.model import ErrorCode, Job, JobError, JobOutcome
from app.llm.client import LlmClient
from app.llm.errors import LlmError
from app.llm.limits import Priority
from app.llm.prompts import system_message
from app.logging import get_logger

log = get_logger("importer")

TASK = "question-import"
OCR_PROMPT = (
    "Transcribe all text on this page image exactly as written, line by line, keeping numbering, option letters and "
    "answer markers (*, +, bold shown as **text**). Do not translate, summarise or answer anything. "
    'Return JSON {"text": "..."}.'
)
COUNT_TOLERANCE = 0.95


@dataclass
class _Run:
    """Per-job LLM accounting: at most MAX_LLM_CALLS calls; the first model used is reported."""

    calls: int = 0
    model: str | None = None
    warnings: list[str] = field(default_factory=list)

    def warn(self, code: str) -> None:
        if code not in self.warnings:
            self.warnings.append(code)

    @property
    def exhausted(self) -> bool:
        return self.calls >= MAX_LLM_CALLS


class QuestionImportHandler:
    def __init__(self, settings: Settings, llm: LlmClient) -> None:
        self._settings = settings
        self._llm = llm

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
            document: DocumentModel = await run_isolated(extract_document, str(path), kind.value, timeout=self._settings.parse_timeout_seconds)
        finally:
            shutil.rmtree(workdir, ignore_errors=True)

        log.info(
            "import.extracted",
            job_id=str(meta.job_id),
            file_kind=kind.value,
            pages=document.page_count,
            characters=document.characters,
            images=len(document.images),
        )
        return await self.process(document, kind, meta)

    async def process(self, document: DocumentModel, kind: FileKind, meta: ImportMeta) -> JobOutcome:
        if document.sheets:
            tabular = map_tabular(document.sheets)
            if tabular is not None:
                log.info("import.tabular", job_id=str(meta.job_id), questions=len(tabular))
                return self._outcome(tabular, document, meta, chunks=0, run=_Run(), language=None)
        run = _Run()
        if document.images:
            await self._ocr(document, kind, meta, run)
        markup = document.to_markup()
        if not markup.strip():
            raise JobError(ErrorCode.NO_QUESTIONS_FOUND)
        hints = parse_hints(markup)
        chunks = make_chunks(markup, hints)
        candidates, language = await self._extract(chunks, hints, meta, run)
        candidates = merge(candidates)
        candidates = await self._recover_missing(candidates, markup, hints, meta, run)
        for candidate in candidates:
            hint = match_hint(candidate, hints)
            ordering_from_hint(candidate, hint)
            cross_check(candidate, hint, meta.suggest_answers)
        return self._outcome(candidates, document, meta, chunks=len(chunks), run=run, language=language or detect_language(markup))

    # ----- LLM steps --------------------------------------------------------------------------------------------------

    async def _ocr(self, document: DocumentModel, kind: FileKind, meta: ImportMeta, run: _Run) -> None:
        if not self._settings.openrouter_vision_models:
            if kind in (FileKind.PNG, FileKind.JPEG):
                raise JobError(ErrorCode.FILE_UNSUPPORTED, "Images need a vision model (OPENROUTER_VISION_MODELS).")
            document.warn("TRUNCATED_INPUT")  # scanned pages are skipped
            return
        for image in document.images:
            if run.exhausted:
                run.warn("TRUNCATED_INPUT")
                break
            url = "data:image/png;base64," + base64.b64encode(image.png).decode()
            messages: list[dict[str, Any]] = [
                system_message(OCR_PROMPT),
                {"role": "user", "content": [{"type": "text", "text": "Page image:"}, {"type": "image_url", "image_url": {"url": url}}]},
            ]
            run.calls += 1
            result = await self._llm.complete_json(
                "question-import-ocr", messages, OcrPage, vision=True, max_tokens=8192, priority=Priority.INTERACTIVE
            )
            run.model = run.model or result.model_used
            page = next((p for p in document.pages if p.number == image.page), None)
            if page is not None:
                page.blocks = [Block(line) for line in result.data.text.split("\n")]
        document.images = []
        if kind == FileKind.PDF:
            document.warn("SCANNED_PDF_OCR_USED")
        log.info("import.ocr", job_id=str(meta.job_id), pages=run.calls)

    async def _extract(self, chunks: list[Chunk], hints: Hints, meta: ImportMeta, run: _Run) -> tuple[list[Candidate], str | None]:
        candidates: list[Candidate] = []
        languages: list[str] = []
        for chunk in chunks:
            if run.exhausted:
                run.warn("TRUNCATED_INPUT")
                break
            extraction = await self._call(chunk, hints, meta, run, partial=bool(candidates))
            if extraction is None:
                break
            if extraction.detected_language:
                languages.append(extraction.detected_language)
            candidates.extend(to_candidate(q) for q in extraction.questions)
        language = max(set(languages), key=languages.count) if languages else None
        return candidates, language

    async def _call(self, chunk: Chunk, hints: Hints, meta: ImportMeta, run: _Run, *, partial: bool) -> LlmExtraction | None:
        messages = build_messages(chunk.text, hints_summary(hints, chunk.numbers), meta.suggest_answers, meta.target_test_language)
        run.calls += 1
        try:
            result = await self._llm.complete_json(TASK, messages, LlmExtraction, max_tokens=8192, priority=Priority.INTERACTIVE)
        except LlmError:
            if not partial:
                raise  # nothing extracted yet: the job fails with LLM_UNAVAILABLE / LLM_QUOTA_EXCEEDED
            run.warn("TRUNCATED_INPUT")  # keep what the earlier chunks produced
            return None
        run.model = run.model or result.model_used
        return result.data

    async def _recover_missing(self, candidates: list[Candidate], markup: str, hints: Hints, meta: ImportMeta, run: _Run) -> list[Candidate]:
        """Fewer questions than the numbering shows → re-run the missing ones once, then warn."""
        expected = hints.expected_count
        if not expected or len(candidates) >= expected * COUNT_TOLERANCE:
            return candidates
        found = {id(hint) for c in candidates if (hint := match_hint(c, hints)) is not None}
        missing = Hints(questions=[q for q in hints.questions if id(q) not in found], key_lines=hints.key_lines)
        if missing.questions and not run.exhausted:
            lines = markup.split("\n")
            starts = {q.line for q in hints.questions}
            parts = []
            for question in missing.questions:
                end = next((i for i in range(question.line + 1, len(lines)) if i in starts), len(lines))
                parts.append("\n".join(lines[question.line : end]))
            key = "\n".join(lines[i] for i in hints.key_lines)
            chunk = Chunk("\n".join([*parts, key]).strip(), [q.number for q in missing.questions if q.number is not None])
            extraction = await self._call(chunk, missing, meta, run, partial=True)
            if extraction is not None:
                candidates = merge([*candidates, *(to_candidate(q) for q in extraction.questions)])
                candidates.sort(key=lambda c: _position(c, hints))
        if len(candidates) < expected * COUNT_TOLERANCE:
            run.warn("TRUNCATED_INPUT")
        return candidates

    # ----- result -------------------------------------------------------------------------------------------------------

    def _outcome(
        self,
        candidates: list[Candidate],
        document: DocumentModel,
        meta: ImportMeta,
        *,
        chunks: int,
        run: _Run,
        language: str | None,
    ) -> JobOutcome:
        questions: list[dict[str, Any]] = []
        for candidate in candidates:
            question = finalize(candidate, len(questions) + 1, meta.default_points, meta.suggest_answers)
            if question is not None:
                questions.append(question)
        if not questions:
            raise JobError(ErrorCode.NO_QUESTIONS_FOUND)
        warnings = list(dict.fromkeys([*document.warnings, *run.warnings]))
        text = document.to_markup()
        result: dict[str, Any] = {
            "detectedLanguage": language or detect_language(text),
            "questions": questions[:500],
            "stats": {
                "pages": document.page_count,
                "characters": document.characters,
                "questionsFound": len(questions),
                "chunks": chunks,
            },
        }
        if warnings:
            result["warnings"] = warnings
        log.info(
            "import.finished",
            job_id=str(meta.job_id),
            questions=len(questions),
            llm_calls=run.calls,
            chunks=chunks,
            warnings=warnings,
        )
        return JobOutcome(result=result, model_used=run.model)


def _position(candidate: Candidate, hints: Hints) -> int:
    hint = match_hint(candidate, hints)
    return hint.line if hint is not None else 1_000_000
