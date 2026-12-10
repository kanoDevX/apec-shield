"""Builds small but structurally real .pptx packages for tests (no PowerPoint library needed)."""

from __future__ import annotations

import io
import zipfile
from xml.sax.saxutils import escape

_NS = (
    'xmlns:p="http://schemas.openxmlformats.org/presentationml/2006/main" '
    'xmlns:a="http://schemas.openxmlformats.org/drawingml/2006/main" '
    'xmlns:r="http://schemas.openxmlformats.org/officeDocument/2006/relationships"'
)
_RELS = "http://schemas.openxmlformats.org/package/2006/relationships"
_DOC_REL = "http://schemas.openxmlformats.org/officeDocument/2006/relationships"


def _shape(text_paragraphs: list[str], placeholder: str | None = None, levels: list[int] | None = None) -> str:
    ph = "" if placeholder is None else (f'<p:ph type="{placeholder}"/>' if placeholder != "body" else '<p:ph idx="1"/>')
    paragraphs = "".join(
        f"<a:p>{'' if not levels else f'<a:pPr lvl="{levels[i]}"/>'}<a:r><a:t>{escape(t)}</a:t></a:r></a:p>" for i, t in enumerate(text_paragraphs)
    )
    return f'<p:sp><p:nvSpPr><p:cNvPr id="2" name="s"/><p:cNvSpPr/><p:nvPr>{ph}</p:nvPr></p:nvSpPr><p:txBody>{paragraphs}</p:txBody></p:sp>'


def _table(rows: list[list[str]]) -> str:
    body = "".join(
        "<a:tr>" + "".join(f"<a:tc><a:txBody><a:p><a:r><a:t>{escape(c)}</a:t></a:r></a:p></a:txBody></a:tc>" for c in row) + "</a:tr>" for row in rows
    )
    return f"<p:graphicFrame><a:graphic><a:graphicData><a:tbl>{body}</a:tbl></a:graphicData></a:graphic></p:graphicFrame>"


def slide_xml(
    title: str,
    bullets: list[str],
    *,
    levels: list[int] | None = None,
    table: list[list[str]] | None = None,
    picture: bool = False,
    hidden: bool = False,
) -> str:
    shapes = _shape([title], "title") + _shape(bullets, "body", levels) + (_table(table) if table else "")
    if picture:
        shapes += '<p:pic><p:nvPicPr><p:cNvPr id="9" name="img"/><p:cNvPicPr/><p:nvPr/></p:nvPicPr></p:pic>'
    show = ' show="0"' if hidden else ""
    return f'<?xml version="1.0" encoding="UTF-8"?><p:sld {_NS}{show}><p:cSld><p:spTree>{shapes}</p:spTree></p:cSld></p:sld>'


def notes_xml(text: str) -> str:
    return (
        f'<?xml version="1.0" encoding="UTF-8"?><p:notes {_NS}><p:cSld><p:spTree>'
        + _shape(["slide image"], "sldImg")
        + _shape([text], "body")
        + _shape(["7"], "sldNum")
        + "</p:spTree></p:cSld></p:notes>"
    )


def build_pptx(
    slides: list[str], notes: dict[int, str] | None = None, *, order: list[int] | None = None, extra: dict[str, bytes] | None = None
) -> bytes:
    """`slides[i]` is stored as slide{i+1}.xml; `order` lists the stored indexes in presentation order."""
    notes = notes or {}
    order = order if order is not None else list(range(len(slides)))
    buffer = io.BytesIO()
    with zipfile.ZipFile(buffer, "w", zipfile.ZIP_DEFLATED) as archive:
        archive.writestr(
            "[Content_Types].xml",
            '<?xml version="1.0"?><Types xmlns="http://schemas.openxmlformats.org/package/2006/content-types">'
            '<Override PartName="/ppt/presentation.xml" ContentType="application/vnd.openxmlformats-officedocument.presentationml.presentation.main+xml"/></Types>',
        )
        ids = "".join(f'<p:sldId id="{256 + n}" r:id="rId{i + 1}"/>' for n, i in enumerate(order))
        archive.writestr("ppt/presentation.xml", f'<?xml version="1.0"?><p:presentation {_NS}><p:sldIdLst>{ids}</p:sldIdLst></p:presentation>')
        rels = "".join(f'<Relationship Id="rId{i + 1}" Type="{_DOC_REL}/slide" Target="slides/slide{i + 1}.xml"/>' for i in range(len(slides)))
        archive.writestr("ppt/_rels/presentation.xml.rels", f'<?xml version="1.0"?><Relationships xmlns="{_RELS}">{rels}</Relationships>')
        for i, xml in enumerate(slides):
            archive.writestr(f"ppt/slides/slide{i + 1}.xml", xml)
            if i in notes:
                archive.writestr(f"ppt/notesSlides/notesSlide{i + 1}.xml", notes_xml(notes[i]))
                archive.writestr(
                    f"ppt/slides/_rels/slide{i + 1}.xml.rels",
                    f'<?xml version="1.0"?><Relationships xmlns="{_RELS}"><Relationship Id="rId1" Type="{_DOC_REL}/notesSlide" Target="../notesSlides/notesSlide{i + 1}.xml"/></Relationships>',
                )
        for name, data in (extra or {}).items():
            archive.writestr(name, data)
    return buffer.getvalue()
