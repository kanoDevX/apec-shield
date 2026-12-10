"""PowerPoint lectures: detection, text extraction (order, titles, bullets, tables, notes, hidden slides), hostile
packages and question generation from slides."""

from __future__ import annotations

from pathlib import Path

import pytest
from fastapi.testclient import TestClient

from app.importer.detect import FileKind, detect_kind
from app.importer.extract import extract_document
from app.jobs.model import ErrorCode, JobError
from app.llm.fake import FakeLlmClient
from app.main import create_app
from tests.conftest import SignedClient, make_settings
from tests.pptx_builder import build_pptx, slide_xml
from tests.test_generation import Scenario, lecture, meta


def _extract(tmp_path: Path, data: bytes, name: str = "lecture.pptx"):
    kind = detect_kind(data, name)
    path = tmp_path / f"upload.{kind.value}"
    path.write_bytes(data)
    return extract_document(str(path), kind.value)


def test_slides_are_read_in_presentation_order_with_titles_bullets_tables_and_notes(tmp_path):
    data = build_pptx(
        [
            slide_xml("Пористость", ["Пористость — доля объёма пор.", "Открытая пористость"], levels=[0, 1], picture=True),
            slide_xml("Черновик", ["Не показывать"], hidden=True),
            slide_xml("Проницаемость", ["Измеряется в дарси."], table=[["Порода", "Пористость, %"], ["Песчаник", "15–25"]]),
        ],
        notes={0: "Пористость зависит от сортировки зёрен."},
        order=[2, 0, 1],
    )

    document = _extract(tmp_path, data)

    assert detect_kind(data, "LECTURE.PPTX") is FileKind.PPTX
    assert [page.number for page in document.pages] == [1, 2], "the hidden slide is skipped"
    first, second = document.pages
    assert first.blocks[0].text == "Проницаемость" and first.blocks[0].bold
    assert "| Песчаник | 15–25 |" in [b.text for b in first.blocks if b.is_table]
    assert [(b.text, b.list_level) for b in second.blocks[1:3]] == [("Пористость — доля объёма пор.", 0), ("Открытая пористость", 1)]
    assert second.blocks[-1].text == "Пористость зависит от сортировки зёрен." and second.blocks[-1].italic
    texts = [b.text for page in document.pages for b in page.blocks]
    assert "slide image" not in texts and "7" not in texts, "only the notes body is kept"
    assert "Не показывать" not in texts
    assert "IMAGE_REFERENCED_NOT_IMPORTED" in document.warnings
    assert "[PAGE 1]\n**Проницаемость**" in document.to_markup()


@pytest.mark.parametrize(
    ("data", "name", "code"),
    [
        (build_pptx([slide_xml("A", ["b"])], extra={"ppt/vbaProject.bin": b"macro"}), "macro.pptx", ErrorCode.FILE_UNSUPPORTED),
        (build_pptx([slide_xml("A", ["b"])], extra={"ppt/media/bomb.bin": b"\0" * 20_000_000}), "bomb.pptx", ErrorCode.FILE_TOO_LARGE),
        (build_pptx([slide_xml("A", ["b"])]), "lecture.docx", ErrorCode.FILE_CORRUPT),
        (b"\xd0\xcf\x11\xe0" + b"\0" * 100, "old.pptx", ErrorCode.FILE_PROTECTED),
        (b"PK\x03\x04" + b"\0" * 100, "broken.pptx", ErrorCode.FILE_CORRUPT),
    ],
)
def test_hostile_or_mislabelled_presentations_fail_cleanly(tmp_path, data, name, code):
    with pytest.raises(JobError) as error:
        _extract(tmp_path, data, name)
    assert error.value.code == code


def test_questions_are_generated_from_a_presentation(app_overrides, recorder):
    slides = [slide_xml(f"Тема {page.number}", [block.text for block in page.blocks]) for page in lecture(3).pages]
    app_overrides.llm = FakeLlmClient([Scenario()])
    with TestClient(create_app(make_settings(), app_overrides)) as client:
        signed = SignedClient(client)
        body = meta(count=5).model_dump(by_alias=True, mode="json") | {"fileName": "lecture.pptx"}
        assert signed.post_multipart("/v1/jobs/question-generation", body, "lecture.pptx", build_pptx(slides)).status_code == 202
        finished = signed.wait_finished(body["jobId"])
    assert finished["status"] == "Completed", finished
    assert len(finished["result"]["questions"]) == 5
