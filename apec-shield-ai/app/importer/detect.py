"""File type from the first bytes (magic numbers), cross-checked with the extension. Never trusts the client's
content type."""

from __future__ import annotations

from enum import StrEnum
from pathlib import PurePath

from app.jobs.model import ErrorCode, JobError


class FileKind(StrEnum):
    PDF = "pdf"
    DOCX = "docx"
    XLSX = "xlsx"
    TXT = "txt"
    PNG = "png"
    JPEG = "jpg"


_EXTENSIONS: dict[str, FileKind] = {
    ".pdf": FileKind.PDF,
    ".docx": FileKind.DOCX,
    ".xlsx": FileKind.XLSX,
    ".txt": FileKind.TXT,
    ".png": FileKind.PNG,
    ".jpg": FileKind.JPEG,
    ".jpeg": FileKind.JPEG,
}


def detect_kind(data: bytes, file_name: str) -> FileKind:
    expected = _EXTENSIONS.get(PurePath(file_name).suffix.lower())
    if expected is None:
        raise JobError(ErrorCode.FILE_UNSUPPORTED)
    head = data[:8]
    if head.startswith(b"%PDF-"):
        actual = FileKind.PDF
    elif head.startswith(b"PK\x03\x04"):
        actual = expected if expected in (FileKind.DOCX, FileKind.XLSX) else None
    elif head.startswith(b"\x89PNG\r\n\x1a\n"):
        actual = FileKind.PNG
    elif head.startswith(b"\xff\xd8\xff"):
        actual = FileKind.JPEG
    elif head.startswith(b"\xd0\xcf\x11\xe0"):  # legacy OLE (.doc/.xls) or an encrypted Office file
        raise JobError(ErrorCode.FILE_PROTECTED if expected in (FileKind.DOCX, FileKind.XLSX) else ErrorCode.FILE_UNSUPPORTED)
    else:
        actual = FileKind.TXT if expected is FileKind.TXT and _is_text(data) else None
    if actual is None or actual is not expected:
        raise JobError(ErrorCode.FILE_UNSUPPORTED)
    return actual


def _is_text(data: bytes) -> bool:
    sample = data[:4096]
    if b"\x00" in sample:
        return False
    try:
        sample.decode("utf-8")
    except UnicodeDecodeError as error:
        return error.start >= len(sample) - 4  # a multi-byte character cut at the sample boundary
    return True
