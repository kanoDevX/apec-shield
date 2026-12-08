"""Defence-in-depth checks of untrusted files before any parser touches them (AI prompt 03 §1).

The API already validated the upload; these checks assume it did not. They run inside the isolated child process.
"""

from __future__ import annotations

import zipfile

from app.jobs.model import ErrorCode, JobError

MAX_ZIP_ENTRIES = 2_000
MAX_ZIP_ENTRY_BYTES = 50 * 1024 * 1024
MAX_ZIP_TOTAL_BYTES = 150 * 1024 * 1024
MAX_ZIP_RATIO = 100  # uncompressed / compressed per entry (bigger entries only)
MAX_PDF_PAGES = 50
MAX_IMAGE_PIXELS = 40_000_000

_MACRO_OR_OLE = ("vbaproject.bin", "/embeddings/", "oleobject", "activex/", "vbadata.xml")


def check_office_zip(path: str, main_part: str) -> None:
    """Zip-bomb limits, required main part, no macros or OLE embeddings, no encryption."""
    try:
        archive = zipfile.ZipFile(path)
    except (zipfile.BadZipFile, OSError):
        raise JobError(ErrorCode.FILE_CORRUPT) from None
    with archive:
        entries = archive.infolist()
        if len(entries) > MAX_ZIP_ENTRIES:
            raise JobError(ErrorCode.FILE_TOO_LARGE)
        total = 0
        names = set()
        for entry in entries:
            name = entry.filename.replace("\\", "/").lower()
            names.add(name)
            if entry.flag_bits & 0x1:
                raise JobError(ErrorCode.FILE_PROTECTED)
            if name.startswith("/") or ".." in name.split("/"):
                raise JobError(ErrorCode.FILE_CORRUPT)
            if any(marker in name for marker in _MACRO_OR_OLE):
                raise JobError(ErrorCode.FILE_UNSUPPORTED)
            total += entry.file_size
            ratio = entry.file_size / max(entry.compress_size, 1)
            if entry.file_size > MAX_ZIP_ENTRY_BYTES or total > MAX_ZIP_TOTAL_BYTES or (
                entry.file_size > 1024 * 1024 and ratio > MAX_ZIP_RATIO
            ):
                raise JobError(ErrorCode.FILE_TOO_LARGE)
        if main_part not in names:
            raise JobError(ErrorCode.FILE_CORRUPT)
        for entry in entries:
            if entry.filename.lower().endswith((".xml", ".rels")):
                _check_xml(archive.read(entry))


def _check_xml(data: bytes) -> None:
    """Office XML never needs a DTD: any DTD or entity declaration is rejected (XXE, billion laughs)."""
    from defusedxml import DefusedXmlException
    from defusedxml.ElementTree import fromstring

    try:
        fromstring(data, forbid_dtd=True, forbid_entities=True, forbid_external=True)
    except DefusedXmlException:
        raise JobError(ErrorCode.FILE_UNSUPPORTED) from None
    except Exception:  # malformed XML: the type only, never the content
        raise JobError(ErrorCode.FILE_CORRUPT) from None


def configure_pillow() -> None:
    import warnings

    from PIL import Image

    Image.MAX_IMAGE_PIXELS = MAX_IMAGE_PIXELS  # bigger images raise DecompressionBombError
    warnings.simplefilter("error", Image.DecompressionBombWarning)  # the "between 1x and 2x" zone fails too
