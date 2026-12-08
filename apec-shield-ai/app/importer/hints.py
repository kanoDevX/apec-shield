"""Deterministic pre-processing of the marked-up document (AI prompt 03 §3).

It finds numbered questions, their options and correct-answer markers (bold/highlight, `*`/`+`, "(правильный)",
"Ответ: B", an answer key at the end). The result helps the LLM (expected count, chunk boundaries) and verifies it:
a marker found here always wins over the model, and a model that "marks" answers the document does not mark is
corrected. Nothing here calls the network.
"""

from __future__ import annotations

import re
from dataclasses import dataclass, field

_PAGE = re.compile(r"^\[PAGE (\d+)\]$")
_DECOR = re.compile(r"^(?:\*\*|==)+|(?:\*\*|==)+$")
_QUESTION_WORD = re.compile(
    r"^(?:вопрос|сұрақ|question|задание|тапсырма)\s*№?\s*(\d{1,3})\s*[.):\-–]?\s*(.*)$", re.IGNORECASE
)
_QUESTION_NUMBER = re.compile(r"^№\s*(\d{1,3})\s*[.):\-–]?\s*(.*)$|^(\d{1,3})\s*([.)])\s+(.+)$")
_OPTION_LETTER = re.compile(r"^([A-Ja-jА-Иа-иӘәІі])\s*[).]\s*(.+)$")
_BULLET = re.compile(r"^(?:[-•–]|\*(?!\*))\s+(.+)$")
_MARK_PREFIX = re.compile(r"^(?:\*(?!\*)|\+)\s*")
_MARK_SUFFIX = re.compile(r"\s*(?:\*(?!\*)|\+)$")
_MARK_WORD = re.compile(r"\s*\((?:правильн\w*|верн\w*|дұрыс|correct|right|true)\)\s*$", re.IGNORECASE)
_ANSWER_LINE = re.compile(
    r"^(?:правильный ответ|ответ|верный ответ|дұрыс жауап|жауабы|жауап|correct answer|answer|key)\s*[:\-–]\s*(.+)$",
    re.IGNORECASE,
)
_KEY_HEADING = re.compile(
    r"^(?:ключи?(?: ответов| к тесту)?|ответы(?: к тесту)?|жауаптар|жауап кілті|кілт|answer key|answers|key)\s*:?\s*$",
    re.IGNORECASE,
)
_KEY_PAIR = re.compile(r"(\d{1,3})\s*[-–—.:)=]\s*([A-Ja-jА-Иа-иӘә](?:\s*[,+]\s*[A-Ja-jА-Иа-иӘә])*)(?![\w])")
_TABLE_KEY = re.compile(r"^\|\s*(\d{1,3})\s*\|\s*([A-Ja-jА-Иа-и](?:\s*,\s*[A-Ja-jА-Иа-и])*)\s*\|$")
_TRUE_FALSE = re.compile(r"верно|неверно|true|false|дұрыс|бұрыс|правда|ложь", re.IGNORECASE)
_TF_PROMPT = re.compile(r"верно\s*/\s*неверно|true\s*/\s*false|true or false|дұрыс\s*/\s*бұрыс|дұрыс па", re.IGNORECASE)
_BLANK = re.compile(r"_{3,}|\.{3,}|…")
_MATCHING = re.compile(r"сопостав|соответств|сәйкестендір|сәйкес|match", re.IGNORECASE)
_ORDERING = re.compile(r"расположите|по порядку|последовательност|ретімен|реттілік|put in order|in the correct order|arrange", re.IGNORECASE)

LATIN = "abcdefghij"
CYRILLIC = "абвгдежзик"


@dataclass
class OptionHint:
    label: str
    text: str
    marked: bool


@dataclass
class QuestionHint:
    number: int | None
    line: int  # index of the first line in the markup
    page: int | None
    text: str
    options: list[OptionHint] = field(default_factory=list)
    answer: str | None = None  # "Ответ: …" text, or the key-table letters
    kind: str | None = None  # TrueFalse | FillInTheBlanks | Matching | Ordering

    @property
    def marked_indices(self) -> list[int]:
        """Option indices the document marks as correct (formatting, symbols or an answer letter)."""
        marked = [i for i, option in enumerate(self.options) if option.marked]
        if 0 < len(marked) < len(self.options):
            return marked
        if self.answer:
            return label_indices(self.answer, [o.label for o in self.options]) or []
        return []

    @property
    def has_marker(self) -> bool:
        return bool(self.marked_indices) or bool(self.answer)


@dataclass
class Hints:
    questions: list[QuestionHint] = field(default_factory=list)
    key_lines: list[int] = field(default_factory=list)  # lines of the answer-key section

    @property
    def expected_count(self) -> int:
        return len(self.questions)

    def by_number(self, number: int | None) -> QuestionHint | None:
        if number is None:
            return None
        return next((q for q in self.questions if q.number == number), None)


def strip_decor(line: str) -> tuple[str, bool]:
    """Removes whole-line bold/highlight markup; True when the line was emphasised."""
    stripped = _DECOR.sub("", line.strip()).strip()
    return stripped, stripped != line.strip() and bool(stripped)


def label_indices(answer: str, labels: list[str]) -> list[int] | None:
    tokens = [t for t in re.split(r"[\s,;+/]+", answer.strip()) if t]
    if len(tokens) == 1 and re.fullmatch(r"[A-Ja-jА-Иа-и]{2,6}", tokens[0]):
        tokens = list(tokens[0])
    lowered = [label.lower() for label in labels]
    indices = []
    for token in tokens:
        token = token.strip(").").lower()
        if token in lowered:
            indices.append(lowered.index(token))
        elif len(token) == 1 and token in LATIN:
            indices.append(LATIN.index(token))
        elif len(token) == 1 and token in CYRILLIC:
            indices.append(CYRILLIC.index(token))
        elif token.isdigit():
            indices.append(int(token) - 1)
        else:
            return None
    valid = sorted({i for i in indices if 0 <= i < len(labels)})
    return valid if len(valid) == len(set(indices)) and valid else None


def parse_hints(markup: str) -> Hints:
    lines = markup.split("\n")
    hints = Hints()
    page: int | None = None
    current: QuestionHint | None = None
    key: dict[int, str] = {}
    in_key = False
    for index, raw in enumerate(lines):
        page_match = _PAGE.match(raw)
        if page_match:
            page = int(page_match.group(1))
            continue
        line, emphasised = strip_decor(raw)
        if not line:
            continue
        if _KEY_HEADING.match(line):
            in_key = True
            hints.key_lines.append(index)
            continue
        pairs = _key_pairs(line)
        if in_key or len(pairs) >= 3:
            if pairs:
                key.update(pairs)
                hints.key_lines.append(index)
                in_key = True
                continue
            if in_key and not _starts_question(line, current, hints):
                hints.key_lines.append(index)
                continue
            in_key = False
        started = _start_question(line, current, hints, index, page)
        if started is not None:
            current = started
            hints.questions.append(current)
            continue
        if current is None:
            continue
        _continue_question(current, line, emphasised)
    for question in hints.questions:
        if question.number in key and not question.answer:
            question.answer = key[question.number]
        question.kind = _kind(question)
    return hints


def _key_pairs(line: str) -> dict[int, str]:
    table = _TABLE_KEY.match(line)
    if table:
        return {int(table.group(1)): table.group(2)}
    return {int(m.group(1)): m.group(2) for m in _KEY_PAIR.finditer(line)}


def _starts_question(line: str, current: QuestionHint | None, hints: Hints) -> bool:
    return _QUESTION_WORD.match(line) is not None or _numbered(line, current, hints) is not None


def _numbered(line: str, current: QuestionHint | None, hints: Hints) -> tuple[int, str] | None:
    match = _QUESTION_NUMBER.match(line)
    if not match:
        return None
    if match.group(1):
        return int(match.group(1)), match.group(2)
    number, delimiter, text = int(match.group(3)), match.group(4), match.group(5)
    expected = (hints.questions[-1].number or 0) + 1 if hints.questions else None
    if delimiter == ")" and current is not None:
        numeric_options = all(o.label.isdigit() for o in current.options)
        if numeric_options and number == len(current.options) + 1:
            return None  # "1) 2) 3)" options of the current question
    if expected is not None and number != expected and not (number == 1 and expected > 1):
        return None
    return number, text


def _start_question(line: str, current: QuestionHint | None, hints: Hints, index: int, page: int | None) -> QuestionHint | None:
    match = _QUESTION_WORD.match(line)
    if match:
        return QuestionHint(int(match.group(1)), index, page, match.group(2).strip())
    numbered = _numbered(line, current, hints)
    if numbered is None:
        return None
    return QuestionHint(numbered[0], index, page, numbered[1].strip())


def _continue_question(current: QuestionHint, line: str, emphasised: bool) -> None:
    answer = _ANSWER_LINE.match(line)
    if answer:
        current.answer = answer.group(1).strip()
        return
    marked = emphasised
    body = line
    if _MARK_PREFIX.match(body) and not _BULLET.match(body):
        body, marked = _MARK_PREFIX.sub("", body, count=1), True
    letter = _OPTION_LETTER.match(body)
    bullet = _BULLET.match(body) if not letter else None
    numeric = re.match(r"^(\d{1,2})\)\s*(.+)$", body) if not (letter or bullet) else None
    match = letter or bullet or numeric
    if match is not None:
        label = match.group(1) if (letter or numeric) else str(len(current.options) + 1)
        text = match.group(2) if (letter or numeric) else match.group(1)
        text, inner = strip_decor(text)
        marked = marked or inner
        if _MARK_SUFFIX.search(text):
            text, marked = _MARK_SUFFIX.sub("", text), True
        if _MARK_WORD.search(text):
            text, marked = _MARK_WORD.sub("", text), True
        current.options.append(OptionHint(label, text.strip(), marked))
        return
    if not current.options:
        current.text = f"{current.text}\n{line}".strip()


def _kind(question: QuestionHint) -> str | None:
    text = question.text
    if _ORDERING.search(text):
        return "Ordering"
    if _MATCHING.search(text):
        return "Matching"
    if _BLANK.search(text):
        return "FillInTheBlanks"
    if len(question.options) == 2 and all(_TRUE_FALSE.fullmatch(o.text.strip(" .")) for o in question.options):
        return "TrueFalse"
    if not question.options and (
        _TF_PROMPT.search(text) or (question.answer and _TRUE_FALSE.fullmatch(question.answer.strip(" ."))) is not None
    ):
        return "TrueFalse"
    return None
