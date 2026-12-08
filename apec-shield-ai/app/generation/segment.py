"""Splits lecture material into topical passages and scores how testable each one is (AI prompt 06 §1.2).

Passages follow the document: a heading (a bold or short line without a final full stop) starts a new passage once
the current one has enough text. Passages target 2 500–5 000 characters (≈ 800–1 500 tokens of Russian or Kazakh
text). The score counts what makes good questions — definitions, numbers with units, processes, cause and effect —
per 1 000 characters, in en/ru/kk. It is a cheap heuristic that only ranks passages; the model plans with it.
"""

from __future__ import annotations

import re
from dataclasses import dataclass

from app.importer.document import DocumentModel

MIN_USABLE_CHARS = 500
TARGET_MIN = 2500
TARGET_MAX = 5000
HEADING_MAX = 90

_DEFINITION = re.compile(
    r"(—|-)\s*это\b|\bназывается\b|\bназывают\b|\bпонимают\b|\bis (?:called|defined as|known as)\b|\brefers to\b|"
    r"деп аталады|дегеніміз|\bmeans\b|\bозначает\b",
    re.IGNORECASE,
)
_NUMBER_UNIT = re.compile(
    r"\d+(?:[.,]\d+)?\s*(?:%|°C|м|мм|см|км|m|mm|cm|km|ft|МПа|MPa|кПа|kPa|бар|bar|атм|psi|г/см|g/cm|кг|kg|т|т/сут|м3|м³|m3|"
    r"сП|cP|мД|mD|мкм|л/с|l/s|об/мин|rpm)",
    re.IGNORECASE,
)
_PROCESS = re.compile(
    r"\b(?:сначала|затем|после этого|далее|на первом этапе|first|then|next|finally|step|этап|стади|алдымен|содан кейін|кезең)\w*",
    re.IGNORECASE,
)
_CAUSE = re.compile(
    r"\b(?:потому что|поэтому|приводит к|вызывает|в результате|из-за|because|therefore|leads to|causes|results in|due to|"
    r"себебі|сондықтан|әкеледі|нәтижесінде)\b",
    re.IGNORECASE,
)
_LETTER = re.compile(r"[^\W\d_]", re.UNICODE)


@dataclass
class Passage:
    index: int
    text: str
    first_page: int
    heading: str | None
    score: float = 0.0

    @property
    def preview(self) -> str:
        return self.text[:300]


def usable_characters(text: str) -> int:
    return len(_LETTER.findall(text))


def testability(text: str) -> float:
    hits = 3 * len(_DEFINITION.findall(text)) + 2 * len(_NUMBER_UNIT.findall(text)) + len(_PROCESS.findall(text)) + 2 * len(_CAUSE.findall(text))
    return round(1000 * hits / max(len(text), 1), 2)


def _is_heading(text: str, bold: bool) -> bool:
    stripped = text.strip()
    return 0 < len(stripped) <= HEADING_MAX and not stripped.endswith((".", ":", ";", ",")) and (bold or stripped[:1].isupper())


def segment(document: DocumentModel) -> list[Passage]:
    lines: list[tuple[str, bool, int]] = []
    for number, page in enumerate(document.pages, 1):
        for block in page.blocks:
            text = re.sub(r"\s+", " ", block.text).strip()
            if text:
                lines.append((text, block.bold, number))
    passages: list[Passage] = []
    buffer: list[str] = []
    heading: str | None = None
    first_page = 1

    def flush() -> None:
        nonlocal buffer
        text = "\n".join(buffer).strip()
        if text:
            passages.append(Passage(len(passages), text, first_page, heading))
        buffer = []

    for text, bold, page_number in lines:
        size = sum(len(b) + 1 for b in buffer)
        heading_line = _is_heading(text, bold) and len(text.split()) <= 12
        if buffer and ((heading_line and size >= TARGET_MIN) or size + len(text) > TARGET_MAX):
            flush()
        if not buffer:
            first_page = page_number
            heading = text if heading_line else heading
        buffer.append(text)
    flush()
    # A short tail joins the previous passage instead of standing alone.
    if len(passages) > 1 and len(passages[-1].text) < TARGET_MIN // 3:
        tail = passages.pop()
        passages[-1].text += "\n" + tail.text
    for passage in passages:
        passage.score = testability(passage.text)
    return passages
