"""Question candidates → the §12.4 draft, enforcing the type rules of spec §5 (AI prompt 03 §5).

Both paths (deterministic tabular mapping and LLM extraction) produce `Candidate`s; `finalize()` is the single place
that turns them into the JSON the API stores. The draft must pass the API's `SaveQuestionRequestValidator` when the
teacher clicks "Insert", so answer keys carry the API's `type` discriminator (`trueFalse`, `shortAnswer`, …) and
TrueFalse questions have no options (the API keeps the value in the key).
"""

from __future__ import annotations

import math
import re
from dataclasses import dataclass, field
from decimal import ROUND_HALF_UP, Decimal
from typing import Any

from app.jobs.contracts import Difficulty, QuestionType

MAX_TEXT = 5000
MAX_OPTION = 1000
MAX_OPTIONS = 10
MIN_OPTIONS = 2
MAX_ACCEPTED = 20
MAX_SHORT_ANSWER = 200
MAX_EXPLANATION = 2000
ESSAY_MAX_WORDS = 300
LOW_CONFIDENCE = 0.5
SUGGESTED_CONFIDENCE_CAP = 0.7

CHOICE_TYPES = (QuestionType.SINGLE_CHOICE, QuestionType.MULTIPLE_CHOICE)
_TAG = re.compile(r"<[^>]{0,200}>")
_MARKUP = re.compile(r"\*\*|==")
_SPACES = re.compile(r"[ \t ]+")
_BLANK_GAP = re.compile(r"_{3,}|\.{3,}|…")
_BLANK_TOKEN = re.compile(r"\[\[([A-Za-z0-9_-]{1,20})\]\]")


@dataclass
class Candidate:
    type: QuestionType
    text: str
    options: list[tuple[str, bool]] = field(default_factory=list)
    true_false: bool | None = None
    accepted: list[str] = field(default_factory=list)
    numeric: tuple[float, float, str | None] | None = None  # value, tolerance, unit
    blanks: list[tuple[str, list[str]]] = field(default_factory=list)
    pairs: list[tuple[str, str]] = field(default_factory=list)
    answer_source: str = "Missing"
    confidence: float = 1.0
    explanation: str | None = None
    page: int | None = None
    points: float | None = None
    difficulty: Difficulty | None = None
    warnings: list[str] = field(default_factory=list)
    number: int | None = None

    def warn(self, code: str) -> None:
        if code not in self.warnings:
            self.warnings.append(code)

    @property
    def has_answer(self) -> bool:
        if self.type == QuestionType.ORDERING:
            return len(self.options) >= MIN_OPTIONS  # the options are listed in the correct order
        return bool(
            any(correct for _, correct in self.options)
            or self.true_false is not None
            or self.accepted
            or self.numeric is not None
            or any(accepted for _, accepted in self.blanks)
            or self.pairs
        )

    def clear_answers(self) -> None:
        self.options = [(text, False) for text, _ in self.options]
        self.true_false = None
        self.accepted = []
        self.numeric = None
        self.blanks = [(blank_id, []) for blank_id, _ in self.blanks]


def clean(text: str | None, limit: int) -> str:
    """Plain text: no HTML tags, no markup markers, collapsed spaces, bounded length (the API sanitises again)."""
    if not text:
        return ""
    value = _MARKUP.sub("", _TAG.sub("", text))
    value = "\n".join(_SPACES.sub(" ", line).strip() for line in value.replace("\r", "").split("\n"))
    return re.sub(r"\n{3,}", "\n\n", value).strip()[:limit]


def parse_number(value: str | float | int | None) -> float | None:
    if value is None:
        return None
    if isinstance(value, (int, float)):
        return float(value) if math.isfinite(value) else None
    text = value.strip().replace("−", "-").replace(" ", "").replace(" ", "")
    match = re.fullmatch(r"[-+]?\d+(?:[.,]\d+)?(?:[eE][-+]?\d+)?", text)
    return float(match.group(0).replace(",", ".")) if match else None


def points_of(value: float | None, default: Decimal) -> float:
    """0.5–100 in steps of 0.5, as the API's question validator requires."""
    raw = Decimal(str(value)) if value is not None and value > 0 else default
    rounded = (raw * 2).quantize(Decimal(1), rounding=ROUND_HALF_UP) / 2
    return float(min(max(rounded, Decimal("0.5")), Decimal(100)))


def finalize(candidate: Candidate, index: int, default_points: Decimal, suggest_answers: bool) -> dict[str, Any] | None:
    """The §12.4 question, or None when nothing usable is left (empty text)."""
    candidate.text = clean(candidate.text, MAX_TEXT)
    if not candidate.text:
        return None
    _answer_policy(candidate, suggest_answers)
    options, key = _type_rules(candidate)
    if candidate.answer_source == "Missing" and candidate.type != QuestionType.ESSAY:
        candidate.warn("CORRECT_ANSWER_MISSING")
    if candidate.answer_source == "AiSuggested":
        candidate.confidence = min(candidate.confidence, SUGGESTED_CONFIDENCE_CAP)
    confidence = round(min(max(candidate.confidence, 0.0), 1.0), 2)
    if confidence < LOW_CONFIDENCE:
        candidate.warn("LOW_CONFIDENCE")
    question: dict[str, Any] = {
        "clientRef": f"q{index}",
        "type": candidate.type.value,
        "text": candidate.text,
        "points": points_of(candidate.points, default_points),
        "difficulty": (candidate.difficulty or Difficulty.MEDIUM).value,
        "answerSource": candidate.answer_source,
        "confidence": confidence,
    }
    if options is not None:
        question["options"] = options
    if key is not None:
        question["answerKey"] = key
    explanation = clean(candidate.explanation, MAX_EXPLANATION)
    if explanation:
        question["explanation"] = explanation
    if candidate.warnings:
        question["warnings"] = candidate.warnings[:20]
    if candidate.page is not None and 1 <= candidate.page <= 10_000:
        question["sourcePage"] = candidate.page
    return question


def _answer_policy(candidate: Candidate, suggest_answers: bool) -> None:
    if candidate.answer_source not in ("Marked", "AiSuggested", "Missing"):
        candidate.answer_source = "Missing"
    if candidate.answer_source == "AiSuggested" and not suggest_answers:
        candidate.answer_source = "Missing"  # never invent answers the teacher did not ask for
    if candidate.answer_source == "Missing" or not candidate.has_answer:
        candidate.clear_answers()
        candidate.answer_source = "Missing"


def _type_rules(c: Candidate) -> tuple[list[dict[str, Any]] | None, dict[str, Any] | None]:
    if c.type in CHOICE_TYPES or c.type == QuestionType.ORDERING:
        return _choice(c), None
    if c.type == QuestionType.TRUE_FALSE:
        return None, _true_false(c)
    if c.type == QuestionType.SHORT_ANSWER:
        return None, _short_answer(c)
    if c.type == QuestionType.NUMERIC:
        return None, _numeric(c)
    if c.type == QuestionType.FILL_IN_THE_BLANKS:
        return None, _blanks(c)
    if c.type == QuestionType.MATCHING:
        return None, _matching(c)
    c.type = QuestionType.ESSAY
    c.answer_source = "Missing"
    return None, {"type": "essay", "maxWords": ESSAY_MAX_WORDS}


def _choice(c: Candidate) -> list[dict[str, Any]]:
    options = [(clean(text, MAX_OPTION), correct) for text, correct in c.options]
    options = [(text, correct) for text, correct in options if text]
    if len(options) > MAX_OPTIONS:
        options = options[:MAX_OPTIONS]
        c.warn("OPTIONS_INCOMPLETE")
    if len(options) < MIN_OPTIONS:
        c.warn("OPTIONS_INCOMPLETE")
        c.confidence = min(c.confidence, 0.4)
    if c.type == QuestionType.ORDERING:
        # The listed order is the correct order (the API stores it as OrderIndex); nothing is "correct" per option.
        return [{"text": text, "isCorrect": False} for text, _ in options]
    correct = sum(1 for _, is_correct in options if is_correct)
    if c.type == QuestionType.SINGLE_CHOICE and correct > 1:
        c.type = QuestionType.MULTIPLE_CHOICE
        c.warn("AMBIGUOUS_TYPE")
        c.confidence *= 0.8
    if correct == 0 and c.answer_source != "Missing":
        c.answer_source = "Missing"
    return [{"text": text, "isCorrect": is_correct} for text, is_correct in options]


def _true_false(c: Candidate) -> dict[str, Any] | None:
    if c.true_false is None and c.options:
        marked = [text for text, correct in c.options if correct]
        if len(marked) == 1:
            c.true_false = truth_value(marked[0])
    if c.true_false is None:
        c.answer_source = "Missing"
        return None
    return {"type": "trueFalse", "value": c.true_false}


_TRUE = {"true", "верно", "правда", "да", "дұрыс", "иә", "t", "1", "yes", "правильно", "ақиқат"}
_FALSE = {"false", "неверно", "ложь", "нет", "бұрыс", "жоқ", "f", "0", "no", "неправильно", "жалған", "қате"}


def truth_value(text: str) -> bool | None:
    value = clean(text, 50).lower().strip(" .!")
    return True if value in _TRUE else False if value in _FALSE else None


def _short_answer(c: Candidate) -> dict[str, Any] | None:
    accepted: list[str] = []
    for answer in c.accepted:
        value = clean(answer, MAX_SHORT_ANSWER)
        if value and value.lower() not in (a.lower() for a in accepted):
            accepted.append(value)
    accepted = accepted[:MAX_ACCEPTED]
    if not accepted:
        c.answer_source = "Missing"
        return None
    return {"type": "shortAnswer", "accepted": accepted, "caseSensitive": False}


def _numeric(c: Candidate) -> dict[str, Any] | None:
    if c.numeric is None:
        c.answer_source = "Missing"
        return None
    value, tolerance, unit = c.numeric
    key: dict[str, Any] = {"type": "numeric", "value": value, "tolerance": abs(tolerance)}
    if unit and clean(unit, 20):
        key["unit"] = clean(unit, 20)
    return key


def _blanks(c: Candidate) -> dict[str, Any] | None:
    if not _BLANK_TOKEN.search(c.text):
        counter = iter(range(1, 100))
        c.text = _BLANK_GAP.sub(lambda _m: f"[[b{next(counter)}]]", c.text)
    in_text = _BLANK_TOKEN.findall(c.text)
    blanks = [
        (blank_id, [clean(a, MAX_SHORT_ANSWER) for a in accepted if clean(a, MAX_SHORT_ANSWER)][:MAX_ACCEPTED]) for blank_id, accepted in c.blanks
    ]
    if len(blanks) == len(in_text) and [b for b, _ in blanks] != in_text:
        blanks = [(token, accepted) for token, (_, accepted) in zip(in_text, blanks, strict=True)]  # renumber in order
    ids = [blank_id for blank_id, _ in blanks]
    if not in_text or len(set(in_text)) != len(in_text) or set(ids) != set(in_text):
        c.warn("AMBIGUOUS_TYPE")
        c.confidence = min(c.confidence, 0.4)
        c.answer_source = "Missing"
        return None
    if any(not accepted for _, accepted in blanks):
        c.answer_source = "Missing"
        return None
    return {"type": "fillInTheBlanks", "blanks": [{"id": i, "accepted": a} for i, a in blanks]}


def _matching(c: Candidate) -> dict[str, Any] | None:
    pairs: list[tuple[str, str]] = []
    seen: set[str] = set()
    for left, right in c.pairs:
        left, right = clean(left, MAX_OPTION), clean(right, MAX_OPTION)
        if left and right and left.lower() not in seen:
            seen.add(left.lower())
            pairs.append((left, right))
    if len(pairs) != len(c.pairs) and c.pairs:
        c.warn("POSSIBLE_DUPLICATE")
    pairs = pairs[:MAX_OPTIONS]
    if len(pairs) < MIN_OPTIONS:
        c.warn("OPTIONS_INCOMPLETE")
        c.answer_source = "Missing"
        return None
    return {"type": "matching", "pairs": [{"id": f"p{i}", "left": left, "right": right} for i, (left, right) in enumerate(pairs, 1)]}


def detect_language(text: str) -> str:
    """kk if Kazakh-specific letters appear, ru if mostly Cyrillic, otherwise en."""
    sample = text[:50_000]
    kazakh = sum(sample.count(ch) for ch in "әғқңөұүһіӘҒҚҢӨҰҮҺІ")
    cyrillic = sum(1 for ch in sample if "Ѐ" <= ch <= "ӿ")
    latin = sum(1 for ch in sample if "a" <= ch.lower() <= "z")
    if cyrillic and kazakh / max(cyrillic, 1) > 0.01:
        return "kk"
    return "ru" if cyrillic > latin else "en"
