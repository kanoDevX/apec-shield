"""AI prompt 05 §1: malformed and random files never crash a parser; they end in a documented error code. Also checks
that the committed contract schemas match the models."""

from __future__ import annotations

import logging
import queue
import subprocess
import sys
from pathlib import Path

import pytest
from hypothesis import HealthCheck, given, settings
from hypothesis import strategies as st

from app.importer.detect import detect_kind
from app.importer.document import DocumentModel
from app.importer.extract import extract_document
from app.jobs.isolation import _child, run_isolated
from app.jobs.model import ErrorCode, JobError

FIXTURES = Path(__file__).parent / "fixtures" / "import"
ROOT = Path(__file__).resolve().parents[1]
SEEDS = {"docx": "mixed_types_ru.docx", "pdf": "text_ru.pdf", "xlsx": "bank_ru.xlsx", "csv": "bank_en.csv", "txt": "cp1251_ru.txt"}
ALLOWED = {ErrorCode.FILE_CORRUPT, ErrorCode.FILE_UNSUPPORTED, ErrorCode.FILE_PROTECTED, ErrorCode.FILE_TOO_LARGE, ErrorCode.NO_QUESTIONS_FOUND}
FUZZ = settings(max_examples=40, deadline=None, suppress_health_check=[HealthCheck.function_scoped_fixture, HealthCheck.too_slow])


def _parse(tmp_path: Path, kind: str, data: bytes) -> DocumentModel | ErrorCode:
    """What the worker would do with these bytes: detect, then extract. Anything but JobError fails the test."""
    try:
        detected = detect_kind(data, f"upload.{kind}")
        path = tmp_path / f"upload.{detected.value}"
        path.write_bytes(data)
        return extract_document(str(path), detected.value)
    except JobError as error:
        return error.code


@st.composite
def mutated(draw: st.DrawFn, kind: str) -> bytes:
    data = bytearray((FIXTURES / SEEDS[kind]).read_bytes())
    action = draw(st.sampled_from(["truncate", "flip", "splice"]))
    if action == "truncate":
        return bytes(data[: draw(st.integers(0, len(data) - 1))])
    if action == "flip":
        for _ in range(draw(st.integers(1, 16))):
            data[draw(st.integers(0, len(data) - 1))] ^= draw(st.integers(1, 255))
        return bytes(data)
    start = draw(st.integers(0, len(data) - 1))
    return bytes(data[:start] + draw(st.binary(min_size=1, max_size=256)) + data[start:])


@pytest.mark.parametrize("kind", sorted(SEEDS))
def test_mutated_files_end_in_a_document_or_an_error_code(kind, tmp_path):
    @FUZZ
    @given(data=mutated(kind))
    def check(data: bytes) -> None:
        outcome = _parse(tmp_path, kind, data)
        assert isinstance(outcome, DocumentModel) or outcome in ALLOWED

    check()


@FUZZ
@given(data=st.binary(max_size=4096), kind=st.sampled_from(sorted(SEEDS)))
def test_random_bytes_end_in_an_error_code(data, kind, tmp_path):
    outcome = _parse(tmp_path, kind, data)
    assert isinstance(outcome, DocumentModel) or outcome in ALLOWED


@FUZZ
@given(text=st.text(max_size=3000))
def test_arbitrary_text_and_csv_never_crash(text, tmp_path):
    for kind, encoding in (("txt", "utf-8"), ("csv", "utf-8"), ("txt", "utf-16")):
        outcome = _parse(tmp_path, kind, text.encode(encoding))
        assert isinstance(outcome, DocumentModel) or outcome in ALLOWED


async def test_a_corrupt_docx_through_the_isolated_worker_is_file_corrupt(tmp_path):
    data = (FIXTURES / SEEDS["docx"]).read_bytes()
    path = tmp_path / "upload.docx"
    path.write_bytes(data[:200] + b"\x00" * 64 + data[264:])
    with pytest.raises(JobError) as error:
        await run_isolated(extract_document, str(path), "docx", timeout=60)
    assert error.value.code in ALLOWED


def test_committed_contract_schemas_match_the_models():
    result = subprocess.run([sys.executable, "scripts/export_schemas.py", "--check"], cwd=ROOT, capture_output=True, text=True, check=False)
    assert result.returncode == 0, f"run `uv run python scripts/export_schemas.py`: {result.stderr}"


def test_parser_warnings_are_silenced_in_the_isolated_child(tmp_path, caplog):
    """pypdf logs bytes of a malformed PDF in its warnings; the child process must not emit them."""
    data = bytearray((FIXTURES / SEEDS["pdf"]).read_bytes())
    data[data.find(b"/MediaBox") + 12] = 0xC8
    path = tmp_path / "upload.pdf"
    path.write_bytes(bytes(data[:-200]))
    results: queue.Queue[tuple[str, object]] = queue.Queue()
    caplog.set_level(logging.DEBUG)
    try:
        _child(extract_document, (str(path), "pdf"), results)  # in-process, so the log records can be inspected
    finally:
        logging.disable(logging.NOTSET)
    assert results.get_nowait()[0] in ("ok", "job_error")
    assert not [r for r in caplog.records if r.name.startswith(("pypdf", "pdfminer", "pdfplumber"))]
