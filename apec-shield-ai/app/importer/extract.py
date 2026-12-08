"""Text extraction from an uploaded file; runs in an isolated child process (see `app.jobs.isolation`).

AI prompt 01 reads plain text; prompt 03 adds PDF, DOCX, XLSX and images.
"""

from __future__ import annotations

from dataclasses import dataclass, field

from app.jobs.model import ErrorCode, JobError

MAX_CHARACTERS = 400_000


@dataclass(frozen=True)
class ExtractedDocument:
    text: str
    pages: int = 1
    warnings: list[str] = field(default_factory=list)
    page_offsets: list[int] = field(default_factory=list)


def extract_document(path: str, kind: str) -> ExtractedDocument:
    if kind == "txt":
        return _extract_text(path)
    raise JobError(ErrorCode.FILE_UNSUPPORTED)


def _extract_text(path: str) -> ExtractedDocument:
    with open(path, "rb") as handle:
        raw = handle.read()
    text = raw.decode("utf-8-sig", errors="replace").replace("\r\n", "\n")
    warnings = []
    if len(text) > MAX_CHARACTERS:
        text, warnings = text[:MAX_CHARACTERS], ["TRUNCATED_INPUT"]
    if not text.strip():
        raise JobError(ErrorCode.NO_QUESTIONS_FOUND)
    return ExtractedDocument(text=text, pages=1, warnings=warnings, page_offsets=[0])
