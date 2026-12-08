"""Deterministic quality checks (AI prompt 07 §1): fast, free and explainable; they run before any LLM call.

Every check returns `Finding`s with the numbers that triggered it; `messages.py` turns them into teacher-language
text. Thresholds are constants here and documented in the README.
"""

from __future__ import annotations

import math
import re
import unicodedata
from collections import Counter
from collections.abc import Sequence
from dataclasses import dataclass, field
from decimal import Decimal
from typing import Any, Literal

from rapidfuzz import fuzz

from app.jobs.contracts import Difficulty, QualityReviewRequest, QuestionType, ReviewItemStats, ReviewQuestion

Severity = Literal["Low", "Medium", "High"]
SEVERITY_RANK: dict[str, int] = {"High": 0, "Medium": 1, "Low": 2}

DUPLICATE_SIMILARITY = 90  # rapidfuzz token_sort_ratio, 0–100
MIN_LEAK_ANSWER = 4  # characters; shorter answers ("Да", "5") appear everywhere
LONGEST_SHARE = 0.6
LONGEST_MIN_QUESTIONS = 5
POSITION_SHARE = 0.5
POSITION_MIN_QUESTIONS = 6
INTENDED_MIX = {Difficulty.EASY: 30, Difficulty.MEDIUM: 50, Difficulty.HARD: 20}  # the API's DifficultyMix.Default
MIX_TOLERANCE = 25  # percentage points
MIX_MIN_QUESTIONS = 10
STATS_MIN_ANSWERED = 20
P_HARD = Decimal("0.2")
P_EASY = Decimal("0.95")
D_LOW = Decimal("0.1")
READING_WPM = 130  # non-native readers of a technical text
SECONDS_PER_OPTION = 2
TIME_SHARE = 0.7

CHOICE = (QuestionType.SINGLE_CHOICE, QuestionType.MULTIPLE_CHOICE)


@dataclass
class Finding:
    code: str
    severity: Severity
    question: ReviewQuestion | None  # None for a test-wide finding
    values: dict[str, Any] = field(default_factory=dict)
    reasons: list[tuple[str, dict[str, Any]]] = field(default_factory=list)  # ITEM_STATS_POOR only


def normalize(text: str) -> str:
    text = unicodedata.normalize("NFKC", text).casefold()
    text = re.sub(r"<[^>]{0,200}>", " ", text)
    return re.sub(r"[^\w{}\[\]]+", " ", text).strip()


def letter(index: int) -> str:
    return chr(ord("A") + index) if index < 26 else str(index + 1)


def _correct(question: ReviewQuestion) -> list[int]:
    return [i for i, o in enumerate(question.options or []) if o.is_correct]


# ----- per pair / per question ----------------------------------------------------------------------------------------


def duplicates(questions: Sequence[ReviewQuestion]) -> list[Finding]:
    findings = []
    texts = [normalize(q.text) for q in questions]
    reported: set[int] = set()
    for j in range(len(questions)):
        for i in range(j):
            if j in reported or len(texts[i]) < 15 or len(texts[j]) < 15:
                continue
            similarity = fuzz.token_sort_ratio(texts[i], texts[j])
            if similarity >= DUPLICATE_SIMILARITY:
                reported.add(j)
                findings.append(
                    Finding("DUPLICATE_QUESTION", "Medium", questions[j], {"other": questions[i].position, "similarity": round(similarity)})
                )
    return findings


def _answers(question: ReviewQuestion) -> list[str]:
    if question.type in CHOICE:
        return [question.options[i].text for i in _correct(question)] if question.options else []
    key = question.answer_key or {}
    if question.type == QuestionType.SHORT_ANSWER and isinstance(key.get("accepted"), list):
        return [a for a in key["accepted"] if isinstance(a, str)]
    if question.type == QuestionType.FILL_IN_THE_BLANKS and isinstance(key.get("blanks"), list):
        return [a for b in key["blanks"] if isinstance(b, dict) for a in b.get("accepted") or [] if isinstance(a, str)]
    return []


def answer_leaks(questions: Sequence[ReviewQuestion]) -> list[Finding]:
    """The correct answer of question A is written in the stem of question B (a student reads it there)."""
    findings = []
    stems = [f" {normalize(q.text)} " for q in questions]
    for question in questions:
        answers = {normalize(a) for a in _answers(question)}
        answers = {a for a in answers if len(a) >= MIN_LEAK_ANSWER and not a.isdigit()}
        for other, stem in zip(questions, stems, strict=True):
            if other is question:
                continue
            if any(f" {answer} " in stem and answer not in normalize(question.text) for answer in answers):
                findings.append(Finding("ANSWER_LEAK", "High", question, {"other": other.position}))
                break
    return findings


ABSOLUTE = re.compile(r"\b(always|never|всегда|никогда|әрқашан|ешқашан)\b", re.IGNORECASE)
QUALIFIER = re.compile(
    r"\b(usually|often|may|might|sometimes|generally|typically|обычно|часто|может|могут|иногда|как правило|в основном|әдетте|жиі|мүмкін|кейде)\b",
    re.IGNORECASE,
)


def absolute_words(question: ReviewQuestion) -> Finding | None:
    correct = set(_correct(question))
    options = question.options or []
    if question.type not in CHOICE or not correct or len(options) < 3:
        return None
    key_qualified = any(QUALIFIER.search(options[i].text) for i in correct)
    absolute_distractors = sum(1 for i, o in enumerate(options) if i not in correct and ABSOLUTE.search(o.text))
    if key_qualified and absolute_distractors:
        return Finding("ABSOLUTE_WORDS", "Low", question, {"distractors": absolute_distractors})
    return None


NEGATION = re.compile(r"(?<![\w*])(not|except|не|кроме|за исключением|емес)(?![\w*])", re.IGNORECASE)
EMPHASIS = re.compile(r"\*\*|__|<\s*(b|strong|u|em)\b", re.IGNORECASE)


def negative_stem(question: ReviewQuestion) -> Finding | None:
    """A negation in a choice stem that is neither in capitals (NOT, НЕ, ЕМЕС) nor marked up."""
    if question.type not in CHOICE:
        return None
    for match in NEGATION.finditer(question.text):
        word = match.group(1)
        if word.isupper() and len(word) > 1:
            continue
        window = question.text[max(0, match.start() - 8) : match.end() + 8]
        if EMPHASIS.search(window):
            continue
        return Finding("NEGATIVE_STEM", "Low", question, {})
    return None


ALL_NONE = re.compile(
    r"(all|none) of the (above|options)|all are correct|"
    r"вс[её] (вышеперечисленн|перечисленн)|ничего из (вышеперечисленн|перечисленн)|ни один из (вариантов|перечисленн)|все ответы верны|"
    r"жоғарыдағы(лар)?дың (барлығы|бәрі|ешқайсысы)|барлық жауап дұрыс",
    re.IGNORECASE,
)


def all_none_of_above(question: ReviewQuestion) -> Finding | None:
    if question.type in CHOICE and any(ALL_NONE.search(o.text) for o in question.options or []):
        return Finding("ALL_NONE_OF_ABOVE", "Low", question, {})
    return None


# ----- test-wide ------------------------------------------------------------------------------------------------------


def longest_option_correct(questions: Sequence[ReviewQuestion]) -> Finding | None:
    eligible = [q for q in questions if q.type == QuestionType.SINGLE_CHOICE and q.options and len(q.options) >= 3 and len(_correct(q)) == 1]
    if len(eligible) < LONGEST_MIN_QUESTIONS:
        return None
    longest = 0
    for q in eligible:
        lengths = [len(o.text.strip()) for o in q.options or []]
        key = _correct(q)[0]
        if lengths[key] > max(length for i, length in enumerate(lengths) if i != key):
            longest += 1
    share = longest / len(eligible)
    if share > LONGEST_SHARE:
        return Finding("LONGEST_OPTION_CORRECT", "Medium", None, {"count": longest, "total": len(eligible), "share": round(100 * share)})
    return None


def position_bias(questions: Sequence[ReviewQuestion], shuffle_options: bool | None) -> Finding | None:
    """Skipped when the options are shuffled for every student; Low when the API did not say."""
    if shuffle_options:
        return None
    positions = [
        _correct(q)[0] for q in questions if q.type == QuestionType.SINGLE_CHOICE and q.options and len(q.options) >= 3 and len(_correct(q)) == 1
    ]
    if len(positions) < POSITION_MIN_QUESTIONS:
        return None
    position, count = Counter(positions).most_common(1)[0]
    share = count / len(positions)
    if share > POSITION_SHARE:
        severity: Severity = "Medium" if shuffle_options is False else "Low"
        return Finding(
            "POSITION_BIAS", severity, None, {"letter": letter(position), "count": count, "total": len(positions), "share": round(100 * share)}
        )
    return None


def difficulty_imbalance(questions: Sequence[ReviewQuestion]) -> Finding | None:
    if len(questions) < MIX_MIN_QUESTIONS:
        return None
    counts = Counter(q.difficulty for q in questions)
    shares = {d: round(100 * counts[d] / len(questions)) for d in INTENDED_MIX}
    if any(abs(shares[d] - INTENDED_MIX[d]) > MIX_TOLERANCE for d in INTENDED_MIX) or len(counts) == 1:
        return Finding(
            "DIFFICULTY_IMBALANCE",
            "Low",
            None,
            {"easy": shares[Difficulty.EASY], "medium": shares[Difficulty.MEDIUM], "hard": shares[Difficulty.HARD]},
        )
    return None


def reading_minutes(questions: Sequence[ReviewQuestion]) -> float:
    words = 0
    options = 0
    for q in questions:
        words += len(normalize(q.text).split())
        for option in q.options or []:
            words += len(normalize(option.text).split())
            options += 1
    return words / READING_WPM + options * SECONDS_PER_OPTION / 60


def too_long_for_time(questions: Sequence[ReviewQuestion], duration_minutes: int) -> Finding | None:
    if duration_minutes <= 0:
        return None
    reading = reading_minutes(questions)
    if reading > TIME_SHARE * duration_minutes:
        return Finding(
            "TOO_LONG_FOR_TIME",
            "Medium",
            None,
            {"reading": math.ceil(reading), "duration": duration_minutes, "share": round(100 * reading / duration_minutes)},
        )
    return None


def item_stats(question: ReviewQuestion, stats: ReviewItemStats) -> Finding | None:
    """Plain-language reading of p, D and the option counts; needs at least 20 answers to say anything."""
    if stats.answered < STATS_MIN_ANSWERED:
        return None
    reasons: list[tuple[str, dict[str, Any]]] = []
    severity: Severity = "Low"
    if stats.difficulty is not None and stats.difficulty < P_HARD:
        reasons.append(("TOO_HARD", {"p": round(100 * stats.difficulty)}))
        severity = "Medium"
    if stats.difficulty is not None and stats.difficulty > P_EASY:
        reasons.append(("TOO_EASY", {"p": round(100 * stats.difficulty)}))
    if stats.discrimination is not None and stats.discrimination < 0:
        reasons.append(("NEGATIVE_DISCRIMINATION", {"d": f"{stats.discrimination:.2f}"}))
        severity = "High"
    elif stats.discrimination is not None and stats.discrimination < D_LOW:
        reasons.append(("LOW_DISCRIMINATION", {"d": f"{stats.discrimination:.2f}"}))
        severity = "Medium" if severity == "Low" else severity
    correct = _correct(question)
    counts = stats.option_counts or []
    if question.type == QuestionType.SINGLE_CHOICE and len(correct) == 1 and len(counts) == len(question.options or []) and counts:
        key_count = counts[correct[0]]
        best = max((i for i in range(len(counts)) if i != correct[0]), key=lambda i: counts[i], default=None)
        if best is not None and counts[best] > key_count:
            reasons.append(("DISTRACTOR_OVER_KEY", {"letter": letter(best), "chosen": counts[best], "key": key_count}))
            severity = "High"
    if not reasons:
        return None
    return Finding("ITEM_STATS_POOR", severity, question, reasons=reasons)


def run_all(request: QualityReviewRequest) -> list[Finding]:
    questions = sorted(request.questions, key=lambda q: q.position)
    findings: list[Finding] = []
    findings += duplicates(questions)
    findings += answer_leaks(questions)
    for question in questions:
        for check in (absolute_words, negative_stem, all_none_of_above):
            if found := check(question):
                findings.append(found)
    stats = {s.question_ref: s for s in request.item_stats or []}
    for question in questions:
        if question.question_ref in stats and (found := item_stats(question, stats[question.question_ref])):
            findings.append(found)
    for test_wide in (
        longest_option_correct(questions),
        position_bias(questions, request.shuffle_options),
        difficulty_imbalance(questions),
        too_long_for_time(questions, request.duration_minutes),
    ):
        if test_wide:
            findings.append(test_wide)
    return findings
