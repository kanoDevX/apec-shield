"""File type from the first bytes (magic numbers), cross-checked with the extension. Never trusts the client's
content type."""

from __future__ import annotations

from enum import StrEnum
from pathlib import PurePath

from app.jobs.model import ErrorCode, JobError


class FileKind(StrEnum):
    PDF = "pdf"
    DOCX = "docx"
    PPTX = "pptx"
    XLSX = "xlsx"
    TXT = "txt"
    CSV = "csv"
    PNG = "png"
    JPEG = "jpg"


_EXTENSIONS: dict[str, FileKind] = {
    ".pdf": FileKind.PDF,
    ".docx": FileKind.DOCX,
    ".pptx": FileKind.PPTX,
    ".xlsx": FileKind.XLSX,
    ".txt": FileKind.TXT,
    ".csv": FileKind.CSV,
    ".png": FileKind.PNG,
    ".jpg": FileKind.JPEG,
    ".jpeg": FileKind.JPEG,
}

_OFFICE = (FileKind.DOCX, FileKind.PPTX, FileKind.XLSX)


def detect_kind(data: bytes, file_name: str) -> FileKind:
    expected = _EXTENSIONS.get(PurePath(file_name).suffix.lower())
    if expected is None:
        raise JobError(ErrorCode.FILE_UNSUPPORTED)
    head = data[:8]
    actual: FileKind | None
    if head.startswith(b"%PDF-"):
        actual = FileKind.PDF
    elif head.startswith(b"PK\x03\x04"):
        actual = expected if expected in _OFFICE else None
    elif head.startswith(b"\x89PNG\r\n\x1a\n"):
        actual = FileKind.PNG
    elif head.startswith(b"\xff\xd8\xff"):
        actual = FileKind.JPEG
    elif head.startswith(b"\xd0\xcf\x11\xe0"):  # legacy OLE (.doc/.xls) or an encrypted Office file
        raise JobError(ErrorCode.FILE_PROTECTED if expected in _OFFICE else ErrorCode.FILE_UNSUPPORTED)
    else:
        actual = expected if expected in (FileKind.TXT, FileKind.CSV) and _is_text(data) else None
    if actual is None or actual is not expected:
        raise JobError(ErrorCode.FILE_UNSUPPORTED)
    return actual


def _is_text(data: bytes) -> bool:
    """UTF-16 with a BOM, or 8-bit text without NUL bytes (UTF-8 or a legacy code page such as CP1251)."""
    if data.startswith((b"\xff\xfe", b"\xfe\xff")):
        return len(data) % 2 == 0
    sample = data[:4096]
    if b"\x00" in sample:
        return False
    control = sum(1 for byte in sample if byte < 0x09 or 0x0E <= byte < 0x20)
    return control <= len(sample) // 100
