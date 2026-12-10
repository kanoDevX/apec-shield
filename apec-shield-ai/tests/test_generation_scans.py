"""Scanned lecture material: page images are read by the vision model before generation; without one (or when the
text sits in pictures) the job fails with SOURCE_SCANNED instead of the misleading SOURCE_TOO_SHORT."""

from __future__ import annotations

from collections.abc import Sequence
from typing import Any

import pytest

from app.generation.handler import QuestionGenerationHandler
from app.importer.document import Block, DocumentModel, Page, PageImage
from app.jobs.model import ErrorCode, JobError
from app.llm.fake import FakeLlmClient
from tests.conftest import make_settings
from tests.test_generation import Scenario, lecture, meta

VISION = {"openrouter_vision_models": ["v/vision:free"]}


def scanned(pages: int = 3) -> tuple[DocumentModel, dict[int, str]]:
    """A scan: every page is an image with no text layer; returns the text each page really shows."""
    source = lecture(pages)
    truth = {page.number: "\n".join(block.text for block in page.blocks) for page in source.pages}
    document = DocumentModel(
        pages=[Page(number, []) for number in truth],
        images=[PageImage(number, b"\x89PNG fake page " + bytes([number])) for number in truth],
        page_count=pages,
    )
    return document, truth


class ScanReader:
    """Answers OCR calls with the page text (found by the page number in the image bytes), the rest like `Scenario`."""

    def __init__(self, truth: dict[int, str]) -> None:
        self.truth, self.scenario, self.pages_read = truth, Scenario(), 0

    def __call__(self, task: str, messages: Sequence[dict[str, Any]]) -> dict[str, Any]:
        if task == "question-generation-ocr":
            self.pages_read += 1
            return {"text": self.truth[self.pages_read]}
        return self.scenario(task, messages)


async def test_scanned_pages_are_transcribed_then_used_for_generation():
    document, truth = scanned(3)
    reader = ScanReader(truth)
    llm = FakeLlmClient([reader])

    outcome = await QuestionGenerationHandler(make_settings(**VISION), llm).process(document, meta(count=5))

    ocr_calls = [c for c in llm.calls if c.task == "question-generation-ocr"]
    assert len(ocr_calls) == 3 and all(c.vision for c in ocr_calls)
    assert "image_url" in str(ocr_calls[0].messages[1]["content"])
    assert len(outcome.result["questions"]) == 5
    assert "SCANNED_PDF_OCR_USED" in outcome.result["warnings"]
    assert document.images == [], "the page images are not kept after reading"


async def test_scan_without_a_vision_model_is_source_scanned_and_costs_nothing():
    document, _ = scanned(2)
    llm = FakeLlmClient([])
    with pytest.raises(JobError) as error:
        await QuestionGenerationHandler(make_settings(openrouter_vision_models=[]), llm).process(document, meta())
    assert error.value.code == ErrorCode.SOURCE_SCANNED
    assert llm.calls == []


async def test_slides_whose_text_is_in_pictures_are_source_scanned():
    document = DocumentModel(pages=[Page(1, [Block("Лекция 3", bold=True)])], page_count=1)
    document.warn("IMAGE_REFERENCED_NOT_IMPORTED")
    with pytest.raises(JobError) as error:
        await QuestionGenerationHandler(make_settings(**VISION), FakeLlmClient([])).process(document, meta())
    assert error.value.code == ErrorCode.SOURCE_SCANNED


async def test_short_text_without_pictures_is_still_source_too_short():
    document = DocumentModel(pages=[Page(1, [Block("Короткая заметка.")])], page_count=1)
    with pytest.raises(JobError) as error:
        await QuestionGenerationHandler(make_settings(**VISION), FakeLlmClient([])).process(document, meta())
    assert error.value.code == ErrorCode.SOURCE_TOO_SHORT
