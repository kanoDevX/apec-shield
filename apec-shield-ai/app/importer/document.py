"""Normalised document model shared by every extractor (AI prompt 03 §2).

Extractors run in a child process, so everything here is a plain picklable dataclass. `to_markup()` renders the
compact marked-up text given to the LLM and to the deterministic hint parser: `**bold**`, `==highlight==`,
`- list item`, `| table | row |` and `[PAGE n]` page markers.
"""

from __future__ import annotations

from dataclasses import dataclass, field


@dataclass
class Block:
    text: str
    bold: bool = False
    italic: bool = False
    underline: bool = False
    highlighted: bool = False
    list_level: int | None = None
    list_label: str | None = None  # e.g. "1." or "a)" when Word numbering produced it
    is_table: bool = False

    def markup(self) -> str:
        text = self.text.strip()
        if not text:
            return ""
        if self.bold:
            text = f"**{text}**"
        if self.highlighted:
            text = f"=={text}=="
        if self.list_label:
            text = f"{self.list_label} {text}"
        elif self.list_level is not None:
            text = f"{'  ' * self.list_level}- {text}"
        return text


@dataclass
class Page:
    number: int
    blocks: list[Block] = field(default_factory=list)


@dataclass
class PageImage:
    """A page or picture that has to be transcribed by a vision model (scanned PDF page or uploaded image)."""

    page: int
    png: bytes


@dataclass
class DocumentModel:
    pages: list[Page] = field(default_factory=list)
    warnings: list[str] = field(default_factory=list)
    images: list[PageImage] = field(default_factory=list)
    sheets: list[list[list[str]]] = field(default_factory=list)  # XLSX/CSV rows, for the tabular fast path
    page_count: int = 0

    def warn(self, code: str) -> None:
        if code not in self.warnings:
            self.warnings.append(code)

    def to_markup(self) -> str:
        parts: list[str] = []
        for page in self.pages:
            lines = [line for line in (block.markup() for block in page.blocks) if line]
            if lines:
                parts.append(f"[PAGE {page.number}]")
                parts.extend(lines)
        return "\n".join(parts)

    @property
    def characters(self) -> int:
        return sum(len(block.text) for page in self.pages for block in page.blocks)
