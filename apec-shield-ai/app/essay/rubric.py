"""Rubric → criteria with points. The API stores the rubric as free text (`EssayKey.Rubric`), so lines such as

    - Explains the cause — 4
    2) Uses correct units (2 points)
    Вывод: 3 балла

are read as criteria. Their points are scaled to `maxPoints` when they do not add up to it. A rubric without such
lines (or none at all) becomes one criterion worth `maxPoints`, and its text is still given to the model as guidance.
"""

from __future__ import annotations

import re
from dataclasses import dataclass
from decimal import ROUND_HALF_UP, Decimal

MAX_CRITERIA = 20
LINE = re.compile(
    r"^\s*(?:[-*•]|\d{1,2}[.)])?\s*(?P<name>[^\n]{2,200}?)\s*(?:[—–:-]|\()\s*(?P<points>\d{1,4}(?:[.,]\d{1,2})?)\s*"
    r"(?:points?|pts?|marks?|балл\w*|б\.?|ұпай\w*)?\s*\)?\s*\.?\s*$",
    re.IGNORECASE,
)
OVERALL = {"en": "Overall answer", "ru": "Ответ в целом", "kk": "Жауап тұтасымен"}


@dataclass(frozen=True)
class Criterion:
    name: str
    points: Decimal


def half(value: Decimal) -> Decimal:
    return (value * 2).quantize(Decimal(1), rounding=ROUND_HALF_UP) / 2


def parse(rubric: str | None, max_points: Decimal, language: str) -> list[Criterion]:
    criteria: list[Criterion] = []
    for line in (rubric or "").splitlines():
        match = LINE.match(line)
        if match:
            points = Decimal(match["points"].replace(",", "."))
            if points > 0:
                criteria.append(Criterion(match["name"].strip(" -—–:"), points))
    criteria = criteria[:MAX_CRITERIA]
    total = sum((c.points for c in criteria), Decimal(0))
    if not criteria:
        return [Criterion(OVERALL[language], max_points)]
    if total != max_points:
        criteria = [Criterion(c.name, c.points * max_points / total) for c in criteria]
    return criteria
