"""Optional live smoke test against OpenRouter: `uv run pytest -m live` with OPENROUTER_API_KEY set.

Sends one tiny synthetic prompt (no personal data) to the first configured model. Skipped by default and in CI.
"""

from __future__ import annotations

import os

import pytest
from pydantic import BaseModel

from app.config import Settings
from app.llm.client import OpenRouterClient
from app.llm.prompts import system_message, user_message
from app.outbound import create_http_client

pytestmark = pytest.mark.live


class Capital(BaseModel):
    country: str
    capital: str


@pytest.mark.skipif(not os.environ.get("OPENROUTER_API_KEY"), reason="OPENROUTER_API_KEY is not set")
async def test_live_structured_answer():
    settings = Settings()  # type: ignore[call-arg]  # reads the real environment
    async with create_http_client(settings) as http:
        client = OpenRouterClient(settings, http)
        await client.refresh_models()
        result = await client.complete_json(
            "smoke",
            [system_message("Answer in JSON."), user_message("What is the capital of Kazakhstan?")],
            Capital,
            max_tokens=200,
        )
    assert "astana" in result.data.capital.lower()


@pytest.mark.skipif(not os.environ.get("OPENROUTER_API_KEY"), reason="OPENROUTER_API_KEY is not set")
async def test_live_import_of_the_bold_answers_fixture():
    """Real model on a golden fixture: ≥ 95 % found, ≥ 90 % typed, marked answers exact."""
    from tests.test_import import FIXTURES, load, run_import, score

    settings = Settings()  # type: ignore[call-arg]
    async with create_http_client(settings) as http:
        client = OpenRouterClient(settings, http)
        await client.refresh_models()
        result = await run_import((FIXTURES / "bold_answers_ru.docx").read_bytes(), "bold_answers_ru.docx", client)  # type: ignore[arg-type]
    found, typed, answered = score(result, load("bold_answers_ru.expected.json"))
    assert found >= 0.95 and typed >= 0.9 and answered == 1.0
