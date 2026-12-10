"""`FakeLlmClient`: the `LlmClient` interface with canned answers, for handler unit tests."""

from __future__ import annotations

from collections import deque
from collections.abc import Callable, Sequence
from dataclasses import dataclass, field
from typing import Any

from pydantic import BaseModel

from app.llm.client import LlmResult, Message, validate_output
from app.llm.errors import LlmError
from app.llm.limits import Priority

Answer = str | dict[str, Any] | LlmError | Callable[[str, Sequence[Message]], "str | dict[str, Any]"]


@dataclass
class FakeCall:
    task: str
    messages: list[Message]
    schema: type[BaseModel]
    vision: bool
    priority: Priority
    avoid_model: str | None = None
    temperature: float = 0.1


@dataclass
class FakeLlmClient:
    """Answers are consumed in order (the last one repeats). An `LlmError` answer is raised."""

    answers: list[Answer] = field(default_factory=list)
    model: str = "fake/model:free"
    calls: list[FakeCall] = field(default_factory=list)

    def __post_init__(self) -> None:
        self._queue: deque[Answer] = deque(self.answers)

    def add(self, *answers: Answer) -> None:
        self._queue.extend(answers)

    async def complete_json[T: BaseModel](
        self,
        task: str,
        messages: Sequence[Message],
        schema: type[T],
        *,
        vision: bool = False,
        max_tokens: int = 4096,
        temperature: float = 0.1,
        priority: Priority = Priority.BACKGROUND,
        avoid_model: str | None = None,
    ) -> LlmResult[T]:
        self.calls.append(FakeCall(task, list(messages), schema, vision, priority, avoid_model, temperature))
        if not self._queue:
            raise AssertionError("FakeLlmClient has no answer left")
        answer = self._queue.popleft() if len(self._queue) > 1 else self._queue[0]
        if isinstance(answer, LlmError):
            raise answer
        if callable(answer):
            answer = answer(task, messages)
        text = answer if isinstance(answer, str) else _dumps(answer)
        return LlmResult(validate_output(text, schema), self.model, 0, 0, 1)

    def status(self) -> dict[str, Any]:
        return {
            "openrouter": "ok",
            "requestsToday": len(self.calls),
            "budget": 0,
            "degraded": False,
            "models": ["fake/model"],
            "coolingDown": [],
        }


def _dumps(value: dict[str, Any]) -> str:
    import orjson

    return orjson.dumps(value).decode()
