"""Vision-model transcription of page images (scanned PDF pages, uploaded photos). Shared by import and generation."""

from __future__ import annotations

import base64
from typing import Any

from app.importer.document import Block, DocumentModel, PageImage
from app.importer.llm_extract import OcrPage
from app.llm.client import LlmClient
from app.llm.limits import Priority
from app.llm.prompts import system_message

IMPORT_PROMPT = (
    "Transcribe all text on this page image exactly as written, line by line, keeping numbering, option letters and "
    "answer markers (*, +, bold shown as **text**). Do not translate, summarise or answer anything. "
    'Return JSON {"text": "..."}.'
)
LECTURE_PROMPT = (
    "Transcribe all text on this page of lecture material exactly as written, line by line, keeping headings, lists, "
    "formulas and table rows (as | cell | cell |). Skip page numbers and running headers. Do not translate, summarise "
    'or add anything. Return JSON {"text": "..."}.'
)


async def transcribe_page(llm: LlmClient, task: str, prompt: str, image: PageImage) -> tuple[str, str]:
    """The page text and the model that read it."""
    url = "data:image/png;base64," + base64.b64encode(image.png).decode()
    messages: list[dict[str, Any]] = [
        system_message(prompt),
        {"role": "user", "content": [{"type": "text", "text": "Page image:"}, {"type": "image_url", "image_url": {"url": url}}]},
    ]
    result = await llm.complete_json(task, messages, OcrPage, vision=True, max_tokens=8192, priority=Priority.INTERACTIVE)
    return result.data.text, result.model_used


def replace_page_text(document: DocumentModel, page_number: int, text: str) -> None:
    page = next((p for p in document.pages if p.number == page_number), None)
    if page is not None:
        page.blocks = [Block(line) for line in text.split("\n")]
