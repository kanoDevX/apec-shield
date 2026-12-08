"""Request rate limiter and daily budget for OpenRouter (AI prompt 02 §3).

`RateLimiter` is a sliding-window limiter: at most `rpm` grants in any `window_seconds` window, shared by every worker
of the process. Waiters are served by priority (teacher-facing imports before background summaries), then FIFO.
"""

from __future__ import annotations

import asyncio
import heapq
import itertools
import time
from collections import deque
from collections.abc import Callable
from datetime import UTC, date, datetime
from enum import IntEnum

from app.llm.errors import LlmQuotaExceededError


class Priority(IntEnum):
    INTERACTIVE = 0  # a teacher is waiting (question import, generation)
    BACKGROUND = 1  # integrity summaries, reviews


class RateLimiter:
    def __init__(self, rpm: int, window_seconds: float = 60.0, clock: Callable[[], float] = time.monotonic) -> None:
        if rpm < 1:
            raise ValueError("rpm must be at least 1")
        self._rpm = rpm
        self._window = window_seconds
        self._clock = clock
        self._grants: deque[float] = deque()
        self._waiting: list[tuple[int, int]] = []
        self._sequence = itertools.count()
        self._condition = asyncio.Condition()

    @property
    def waiting(self) -> int:
        return len(self._waiting)

    async def acquire(self, priority: Priority = Priority.BACKGROUND) -> None:
        entry = (int(priority), next(self._sequence))
        async with self._condition:
            heapq.heappush(self._waiting, entry)
            try:
                while True:
                    now = self._clock()
                    while self._grants and self._grants[0] + self._window <= now:
                        self._grants.popleft()
                    if self._waiting[0] == entry and len(self._grants) < self._rpm:
                        heapq.heappop(self._waiting)
                        self._grants.append(now)
                        self._condition.notify_all()
                        return
                    timeout = self._grants[0] + self._window - now if len(self._grants) >= self._rpm else None
                    try:
                        await asyncio.wait_for(self._condition.wait(), timeout)
                    except TimeoutError:
                        pass
            except BaseException:
                if entry in self._waiting:
                    self._waiting.remove(entry)
                    heapq.heapify(self._waiting)
                    self._condition.notify_all()
                raise


class DailyBudget:
    """Counts requests sent to OpenRouter per UTC day; refuses once `limit` is reached."""

    def __init__(self, limit: int, today: Callable[[], date] = lambda: datetime.now(UTC).date()) -> None:
        self._limit = limit
        self._today = today
        self._day = today()
        self._used = 0
        self._exhausted_upstream = False

    def _roll(self) -> None:
        current = self._today()
        if current != self._day:
            self._day, self._used, self._exhausted_upstream = current, 0, False

    @property
    def used(self) -> int:
        self._roll()
        return self._used

    @property
    def limit(self) -> int:
        return self._limit

    @property
    def exhausted(self) -> bool:
        self._roll()
        return self._exhausted_upstream or self._used >= self._limit

    def consume(self) -> None:
        if self.exhausted:
            raise LlmQuotaExceededError("daily request budget used up")
        self._used += 1

    def mark_exhausted_upstream(self) -> None:
        """OpenRouter said the free-model daily limit is reached: stop until the next UTC day."""
        self._roll()
        self._exhausted_upstream = True
