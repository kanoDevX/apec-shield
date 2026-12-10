"""PowerPoint (.pptx) → `DocumentModel`: one page per visible slide, in presentation order.

Read with the standard zip reader and defusedxml after `check_office_zip` (limits, no macros, no DTDs), so no extra
parser library is needed. Kept per slide: titles (as bold), body paragraphs with their outline level, table rows and
the speaker notes, which often carry most of a lecture's text. Pictures are counted, not transcribed.
"""

from __future__ import annotations

import posixpath
import zipfile
from collections.abc import Iterator
from xml.etree.ElementTree import Element

from defusedxml.ElementTree import fromstring

from app.importer.document import Block, DocumentModel, Page
from app.importer.safety import check_office_zip

MAX_SLIDES = 300

_P = "{http://schemas.openxmlformats.org/presentationml/2006/main}"
_A = "{http://schemas.openxmlformats.org/drawingml/2006/main}"
_R = "{http://schemas.openxmlformats.org/officeDocument/2006/relationships}"
_PKG = "{http://schemas.openxmlformats.org/package/2006/relationships}"
_SLIDE_REL = "/relationships/slide"
_NOTES_REL = "/relationships/notesSlide"
_TITLES = {"title", "ctrTitle"}
_OUTLINE = {"body", "obj"}


def extract_pptx(path: str) -> DocumentModel:
    check_office_zip(path, "ppt/presentation.xml")
    with zipfile.ZipFile(path) as archive:
        package = _Package(archive)
        slides = package.slides()
        model = DocumentModel(page_count=len(slides))
        if len(slides) > MAX_SLIDES:
            slides = slides[:MAX_SLIDES]
            model.warn("TRUNCATED_INPUT")
        number = 0
        for part in slides:
            slide = package.xml(part)
            if slide is None or slide.get("show") == "0":  # hidden slides are not part of the lecture
                continue
            number += 1
            blocks = list(_shape_blocks(slide))
            if any(True for _ in slide.iter(f"{_P}pic")):
                model.warn("IMAGE_REFERENCED_NOT_IMPORTED")
            notes_part = package.related(part, _NOTES_REL)
            notes = package.xml(notes_part) if notes_part else None
            if notes is not None:
                blocks.extend(Block(text, italic=True) for text in _notes_paragraphs(notes))
            model.pages.append(Page(number, blocks))
    return model


class _Package:
    def __init__(self, archive: zipfile.ZipFile) -> None:
        self._archive = archive
        self._names = {info.filename.lower(): info.filename for info in archive.infolist()}

    def xml(self, part: str) -> Element | None:
        name = self._names.get(part.lower())
        if name is None:
            return None
        element: Element = fromstring(self._archive.read(name), forbid_dtd=True, forbid_entities=True, forbid_external=True)
        return element

    def _relationships(self, part: str) -> dict[str, tuple[str, str]]:
        """Relationship id → (type, target part) for `part`, targets resolved against its folder."""
        folder, name = posixpath.split(part)
        rels = self.xml(posixpath.join(folder, "_rels", f"{name}.rels"))
        result: dict[str, tuple[str, str]] = {}
        if rels is None:
            return result
        for rel in rels.iter(f"{_PKG}Relationship"):
            target = rel.get("Target") or ""
            if rel.get("TargetMode") == "External" or not target:
                continue
            resolved = target.lstrip("/") if target.startswith("/") else posixpath.normpath(posixpath.join(folder, target))
            result[rel.get("Id") or ""] = (rel.get("Type") or "", resolved)
        return result

    def slides(self) -> list[str]:
        presentation = self.xml("ppt/presentation.xml")
        if presentation is None:
            return []
        rels = self._relationships("ppt/presentation.xml")
        parts = []
        for slide_id in presentation.iter(f"{_P}sldId"):
            kind, target = rels.get(slide_id.get(f"{_R}id") or "", ("", ""))
            if kind.endswith(_SLIDE_REL):
                parts.append(target)
        return parts

    def related(self, part: str, kind: str) -> str | None:
        return next((target for rel_kind, target in self._relationships(part).values() if rel_kind.endswith(kind)), None)


def _paragraph_text(paragraph: Element) -> str:
    pieces = []
    for node in paragraph.iter():
        if node.tag == f"{_A}t" and node.text:
            pieces.append(node.text)
        elif node.tag == f"{_A}br":
            pieces.append("\n")
    return " ".join("".join(pieces).split())


def _placeholder(shape: Element) -> str | None:
    placeholder = shape.find(f"{_P}nvSpPr/{_P}nvPr/{_P}ph")
    return None if placeholder is None else placeholder.get("type", "body")


def _shape_blocks(slide: Element) -> Iterator[Block]:
    """Text shapes and tables in document (z) order; groups are walked through `iter`."""
    for node in slide.iter():
        if node.tag == f"{_P}sp":
            placeholder = _placeholder(node)
            title = placeholder in _TITLES
            outline = placeholder in _OUTLINE  # body placeholders are bulleted by the layout, plain text boxes are not
            body = node.find(f"{_P}txBody")
            if body is None:
                continue
            for paragraph in body.iter(f"{_A}p"):
                text = _paragraph_text(paragraph)
                if not text:
                    continue
                properties = paragraph.find(f"{_A}pPr")
                bullet = outline and (properties is None or properties.find(f"{_A}buNone") is None)
                level = int(properties.get("lvl", "0")) if bullet and properties is not None else (0 if bullet else None)
                yield Block(text, bold=title, list_level=level)
        elif node.tag == f"{_A}tbl":
            for row in node.iter(f"{_A}tr"):
                cells = [" ".join(_paragraph_text(p) for p in cell.iter(f"{_A}p")).strip() for cell in row.iter(f"{_A}tc")]
                if any(cells):
                    yield Block("| " + " | ".join(cells) + " |", is_table=True)


def _notes_paragraphs(notes: Element) -> Iterator[str]:
    """Only the notes body: not the slide thumbnail, number or header placeholders."""
    for shape in notes.iter(f"{_P}sp"):
        if _placeholder(shape) != "body":
            continue
        body = shape.find(f"{_P}txBody")
        for paragraph in body.iter(f"{_A}p") if body is not None else ():
            if text := _paragraph_text(paragraph):
                yield text
