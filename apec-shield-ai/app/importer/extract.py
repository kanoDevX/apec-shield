"""File → `DocumentModel`. Runs in an isolated child process (see `app.jobs.isolation`).

Every function here treats the file as hostile: size and page limits, zip-bomb and XML checks first, and only type
names (never messages, which may quote content) leave the process on failure.
"""

from __future__ import annotations

import csv
import io
from pathlib import Path
from typing import Any, ClassVar

from docx.document import Document as DocxDocument
from docx.text.paragraph import Paragraph
from docx.text.run import Run
from PIL.Image import Image

from app.importer.document import Block, DocumentModel, Page, PageImage
from app.importer.safety import MAX_PDF_PAGES, check_office_zip, configure_pillow
from app.importer.slides import extract_pptx
from app.jobs.model import ErrorCode, JobError

MAX_CHARACTERS = 400_000
MAX_SHEETS = 20
MAX_ROWS = 5_000
MAX_COLUMNS = 30
MAX_OCR_PAGES = 10
SCANNED_PAGE_MAX_CHARS = 20
IMAGE_MAX_SIDE = 2048


def extract_document(path: str, kind: str) -> DocumentModel:
    extractors = {
        "docx": _docx,
        "pptx": extract_pptx,
        "pdf": _pdf,
        "xlsx": _xlsx,
        "csv": _csv,
        "txt": _txt,
        "png": _image,
        "jpg": _image,
    }
    extractor = extractors.get(kind)
    if extractor is None:
        raise JobError(ErrorCode.FILE_UNSUPPORTED)
    try:
        document = extractor(path)
    except JobError:
        raise
    except MemoryError:
        raise JobError(ErrorCode.FILE_TOO_LARGE) from None
    except Exception:  # noqa: BLE001 — any parser failure on a malformed file is FILE_CORRUPT; the message may quote content
        raise JobError(ErrorCode.FILE_CORRUPT) from None
    _limit(document)
    if not document.characters and not document.images:
        raise JobError(ErrorCode.NO_QUESTIONS_FOUND)
    return document


def _limit(document: DocumentModel) -> None:
    total = 0
    for page_index, page in enumerate(document.pages):
        for block_index, block in enumerate(page.blocks):
            total += len(block.text)
            if total > MAX_CHARACTERS:
                page.blocks = page.blocks[:block_index]
                document.pages = document.pages[: page_index + 1]
                document.warn("TRUNCATED_INPUT")
                return


# ----- text ---------------------------------------------------------------------------------------------------------


def decode_text(raw: bytes) -> str:
    """UTF-8 (with or without BOM), UTF-16 with BOM, otherwise the best guess (CP1251 for old Russian files)."""
    if raw.startswith((b"\xff\xfe", b"\xfe\xff")):
        return raw.decode("utf-16")
    try:
        return raw.decode("utf-8-sig")
    except UnicodeDecodeError:
        pass
    from charset_normalizer import from_bytes

    best = from_bytes(raw[:200_000], cp_isolation=["cp1251", "koi8_r", "cp1252", "utf_16"]).best()
    if best is None:
        raise JobError(ErrorCode.FILE_CORRUPT)
    return raw.decode(best.encoding, errors="replace")


def _txt(path: str) -> DocumentModel:
    text = decode_text(Path(path).read_bytes()).replace("\r\n", "\n").replace("\r", "\n")
    page = Page(1, [Block(line) for line in text.split("\n")])
    return DocumentModel(pages=[page], page_count=1)


def _csv(path: str) -> DocumentModel:
    text = decode_text(Path(path).read_bytes())
    try:
        dialect = csv.Sniffer().sniff(text[:8192], delimiters=",;\t")
    except csv.Error:
        dialect = csv.excel
    rows = []
    for index, row in enumerate(csv.reader(io.StringIO(text), dialect)):
        if index >= MAX_ROWS:
            break
        rows.append([cell.strip() for cell in row[:MAX_COLUMNS]])
    return _from_sheets([rows])


def _from_sheets(sheets: list[list[list[str]]]) -> DocumentModel:
    pages = []
    for number, rows in enumerate(sheets, start=1):
        blocks = [Block("| " + " | ".join(row) + " |", is_table=True) for row in rows if any(row)]
        pages.append(Page(number, blocks))
    return DocumentModel(pages=pages, sheets=sheets, page_count=len(sheets))


# ----- spreadsheets ---------------------------------------------------------------------------------------------------


def _xlsx(path: str) -> DocumentModel:
    check_office_zip(path, "xl/workbook.xml")
    from openpyxl import load_workbook  # uses defusedxml when it is installed

    workbook = load_workbook(path, read_only=True, data_only=True)
    try:
        sheets = []
        for sheet in workbook.worksheets[:MAX_SHEETS]:
            rows = []
            for index, row in enumerate(sheet.iter_rows(values_only=True)):
                if index >= MAX_ROWS:
                    break
                rows.append([_cell(value) for value in row[:MAX_COLUMNS]])
            while rows and not any(rows[-1]):
                rows.pop()
            sheets.append(rows)
    finally:
        workbook.close()
    return _from_sheets(sheets)


def _cell(value: object) -> str:
    if value is None:
        return ""
    if isinstance(value, float) and value.is_integer():
        return str(int(value))
    return str(value).strip()


# ----- Word -----------------------------------------------------------------------------------------------------------


def _docx(path: str) -> DocumentModel:
    check_office_zip(path, "word/document.xml")
    import docx
    from docx.table import Table

    document = docx.Document(path)
    numbering = _Numbering(document)
    blocks: list[Block] = []
    model = DocumentModel(page_count=1)
    images = 0
    for item in document.iter_inner_content():
        if isinstance(item, Table):
            for row in item.rows:
                cells = [" ".join(p.text.strip() for p in cell.paragraphs).strip() for cell in row.cells]
                blocks.append(Block("| " + " | ".join(_dedupe_merged(cells)) + " |", is_table=True))
            continue
        block, pictures = _paragraph(item, numbering)
        for _ in range(pictures):
            images += 1
            blocks.append(Block(f"[IMAGE {images}]"))
            model.warn("IMAGE_REFERENCED_NOT_IMPORTED")
        if block is not None:
            blocks.append(block)
    model.pages = [Page(1, blocks)]
    return model


def _dedupe_merged(cells: list[str]) -> list[str]:
    """Merged cells repeat their text in python-docx: keep one copy."""
    result: list[str] = []
    for cell in cells:
        if not result or cell != result[-1] or not cell:
            result.append(cell)
    return result


def _paragraph(paragraph: Paragraph, numbering: _Numbering) -> tuple[Block | None, int]:
    from docx.oxml.ns import qn

    pictures = len(paragraph._p.findall(".//" + qn("w:drawing"))) + len(paragraph._p.findall(".//" + qn("w:pict")))
    runs = [run for run in paragraph.runs if run.text]
    text_runs = [run for run in runs if run.text.strip()]
    if not text_runs:
        return None, pictures

    def bold(run: Run) -> bool:
        return bool(run.bold) or (run.bold is None and bool(paragraph.style is not None and paragraph.style.font.bold))

    def highlighted(run: Run) -> bool:
        return run.font.highlight_color is not None

    all_bold = all(bold(r) for r in text_runs)
    all_highlight = all(highlighted(r) for r in text_runs)
    parts = []
    for run in runs:
        piece = run.text
        if piece.strip():
            if bold(run) and not all_bold:
                piece = f"**{piece.strip()}** "
            if highlighted(run) and not all_highlight:
                piece = f"=={piece.strip()}== "
        parts.append(piece)
    level, label = numbering.label(paragraph)
    block = Block(
        text="".join(parts).strip(),
        bold=all_bold,
        italic=all(bool(r.italic) for r in text_runs),
        underline=all(bool(r.underline) for r in text_runs),
        highlighted=all_highlight,
        list_level=level,
        list_label=label,
    )
    return block, pictures


class _Numbering:
    """Renders Word's automatic list numbers ("1.", "a)", "А)") that python-docx does not expose."""

    _ROMAN: ClassVar[list[tuple[int, str]]] = [
        (1000, "m"),
        (900, "cm"),
        (500, "d"),
        (400, "cd"),
        (100, "c"),
        (90, "xc"),
        (50, "l"),
        (40, "xl"),
        (10, "x"),
        (9, "ix"),
        (5, "v"),
        (4, "iv"),
        (1, "i"),
    ]
    _RUSSIAN = "абвгдежзиклмнопрстуфхцчшщэюя"

    def __init__(self, document: DocxDocument) -> None:
        from docx.oxml.ns import qn

        self._qn = qn
        self._levels: dict[tuple[str, int], tuple[str, str, int]] = {}
        self._counters: dict[tuple[str, int], int] = {}
        try:
            root = document.part.numbering_part.element
        except (KeyError, NotImplementedError, AttributeError):
            return
        abstract: dict[str, dict[int, tuple[str, str, int]]] = {}
        for node in root.findall(qn("w:abstractNum")):
            levels = {}
            for lvl in node.findall(qn("w:lvl")):
                fmt = lvl.find(qn("w:numFmt"))
                text = lvl.find(qn("w:lvlText"))
                start = lvl.find(qn("w:start"))
                levels[int(lvl.get(qn("w:ilvl"), "0"))] = (
                    fmt.get(qn("w:val"), "decimal") if fmt is not None else "decimal",
                    text.get(qn("w:val"), "%1.") if text is not None else "%1.",
                    int(start.get(qn("w:val"), "1")) if start is not None else 1,
                )
            abstract[node.get(qn("w:abstractNumId"), "")] = levels
        for num in root.findall(qn("w:num")):
            ref = num.find(qn("w:abstractNumId"))
            if ref is None:
                continue
            for ilvl, definition in abstract.get(ref.get(qn("w:val"), ""), {}).items():
                self._levels[(num.get(qn("w:numId"), ""), ilvl)] = definition

    def label(self, paragraph: Paragraph) -> tuple[int | None, str | None]:
        qn = self._qn
        ppr = paragraph._p.pPr
        numpr = ppr.find(qn("w:numPr")) if ppr is not None else None
        style, depth = paragraph.style, 0
        while numpr is None and style is not None and depth < 10:  # numbering inherited from a style ("List Number")
            style_ppr = style.element.pPr
            numpr = style_ppr.find(qn("w:numPr")) if style_ppr is not None else None
            style, depth = style.base_style, depth + 1
        if numpr is None:
            return None, None
        num_id_node, ilvl_node = numpr.find(qn("w:numId")), numpr.find(qn("w:ilvl"))
        num_id = num_id_node.get(qn("w:val"), "") if num_id_node is not None else ""
        level = int(ilvl_node.get(qn("w:val"), "0")) if ilvl_node is not None else 0
        definition = self._levels.get((num_id, level))
        if definition is None or num_id == "0":
            return level, None
        for key in [k for k in self._counters if k[0] == num_id and k[1] > level]:
            del self._counters[key]  # a higher level restarts the deeper ones
        fmt, template, start = definition
        value = self._counters.get((num_id, level), start - 1) + 1
        self._counters[(num_id, level)] = value
        if fmt in ("bullet", "none"):
            return level, None
        return level, template.replace(f"%{level + 1}", self._format(value, fmt))

    def _format(self, value: int, fmt: str) -> str:
        if fmt == "lowerLetter":
            return chr(ord("a") + (value - 1) % 26)
        if fmt == "upperLetter":
            return chr(ord("A") + (value - 1) % 26)
        if fmt in ("russianLower", "russianUpper"):
            letter = self._RUSSIAN[(value - 1) % len(self._RUSSIAN)]
            return letter.upper() if fmt == "russianUpper" else letter
        if fmt in ("lowerRoman", "upperRoman"):
            roman, rest = "", value
            for number, symbol in self._ROMAN:
                while rest >= number:
                    roman, rest = roman + symbol, rest - number
            return roman.upper() if fmt == "upperRoman" else roman
        return str(value)


# ----- PDF ------------------------------------------------------------------------------------------------------------


def _pdf(path: str) -> DocumentModel:
    from pypdf import PdfReader
    from pypdf.errors import PdfReadError

    try:
        reader = PdfReader(path)
        if reader.is_encrypted:
            raise JobError(ErrorCode.FILE_PROTECTED)
        page_count = len(reader.pages)
    except PdfReadError:
        raise JobError(ErrorCode.FILE_CORRUPT) from None
    import pdfplumber

    configure_pillow()
    model = DocumentModel(page_count=page_count)
    if page_count > MAX_PDF_PAGES:
        model.warn("TRUNCATED_INPUT")
    with pdfplumber.open(path) as pdf:
        for number, page in enumerate(pdf.pages[:MAX_PDF_PAGES], start=1):
            blocks = [_pdf_line(line) for line in page.extract_text_lines(strip=True, return_chars=True)]
            blocks = [block for block in blocks if block.text]
            if sum(len(b.text) for b in blocks) < SCANNED_PAGE_MAX_CHARS:
                if len(model.images) < MAX_OCR_PAGES:
                    model.images.append(PageImage(number, _png(page.to_image(resolution=150).original)))
                else:
                    model.warn("TRUNCATED_INPUT")
                blocks = []
            model.pages.append(Page(number, blocks))
            page.close()
    return model


def _pdf_line(line: dict[str, Any]) -> Block:
    chars = [c for c in line.get("chars", []) if str(c.get("text", "")).strip()]
    heavy = sum(1 for c in chars if _is_bold_font(str(c.get("fontname", ""))))
    return Block(text=str(line.get("text", "")).strip(), bold=bool(chars) and heavy / len(chars) > 0.8)


def _is_bold_font(name: str) -> bool:
    lowered = name.lower()
    return any(marker in lowered for marker in ("bold", "black", "heavy", "semibold", ",b"))


# ----- images ---------------------------------------------------------------------------------------------------------


def _png(image: Image) -> bytes:
    """Re-encodes an image as a plain PNG (drops EXIF and other metadata), at most IMAGE_MAX_SIDE pixels wide/high."""
    image = image.convert("RGB")
    image.thumbnail((IMAGE_MAX_SIDE, IMAGE_MAX_SIDE))
    buffer = io.BytesIO()
    image.save(buffer, format="PNG", optimize=True)
    return buffer.getvalue()


def _image(path: str) -> DocumentModel:
    configure_pillow()
    from PIL import Image, UnidentifiedImageError

    try:
        with Image.open(path) as probe:
            probe.verify()
        with Image.open(path) as image:
            png = _png(image)
    except Image.DecompressionBombError:
        raise JobError(ErrorCode.FILE_TOO_LARGE) from None
    except (UnidentifiedImageError, OSError, SyntaxError):
        raise JobError(ErrorCode.FILE_CORRUPT) from None
    return DocumentModel(pages=[Page(1, [])], images=[PageImage(1, png)], page_count=1)
