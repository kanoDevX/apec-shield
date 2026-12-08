"""Deterministic mapping of a tabular question bank (XLSX/CSV) — no LLM (AI prompt 03 §2).

A sheet is a question bank when one of its first rows is a header with a question column and either two or more
option columns or a correct-answer column, in English, Russian or Kazakh. Each later row becomes a question exactly
as written: nothing is guessed, a missing answer stays missing.
"""

from __future__ import annotations

import re
from dataclasses import dataclass, field

from app.importer.draft import Candidate, parse_number, truth_value
from app.jobs.contracts import Difficulty, QuestionType

HEADER_SCAN_ROWS = 5

_QUESTION = {"question", "question text", "вопрос", "текст вопроса", "вопросы", "сұрақ", "сұрақ мәтіні", "сұрақтар", "задание"}
_CORRECT = {
    "correct",
    "answer",
    "correct answer",
    "key",
    "right answer",
    "ответ",
    "правильный ответ",
    "правильный",
    "верный ответ",
    "ключ",
    "жауап",
    "дұрыс жауап",
    "жауабы",
    "дұрыс",
}
_POINTS = {"points", "score", "mark", "marks", "балл", "баллы", "баллов", "ұпай", "балл саны"}
_TYPE = {"type", "question type", "тип", "тип вопроса", "түрі", "сұрақ түрі"}
_DIFFICULTY = {"difficulty", "level", "сложность", "уровень", "күрделілігі", "деңгей", "қиындық"}
_EXPLANATION = {"explanation", "comment", "пояснение", "объяснение", "комментарий", "түсіндірме", "түсініктеме"}
_OPTION = re.compile(r"^(?:(?:option|variant|choice|вариант|ответ|нұсқа|жауап)\s*)?([a-jа-иәіA-JА-И]|10|[1-9])$", re.IGNORECASE)

_TYPES: dict[str, QuestionType] = {}
for _type, _names in {
    QuestionType.SINGLE_CHOICE: ("single", "single choice", "singlechoice", "один", "один ответ", "одиночный", "бір", "бір жауап"),
    QuestionType.MULTIPLE_CHOICE: ("multiple", "multiple choice", "multiplechoice", "несколько", "множественный", "көп", "бірнеше"),
    QuestionType.TRUE_FALSE: ("truefalse", "true/false", "true-false", "верно/неверно", "верно-неверно", "дұрыс/бұрыс", "да/нет"),
    QuestionType.SHORT_ANSWER: ("short", "short answer", "shortanswer", "краткий", "краткий ответ", "қысқа", "қысқа жауап"),
    QuestionType.NUMERIC: ("numeric", "number", "число", "числовой", "сандық", "сан"),
    QuestionType.FILL_IN_THE_BLANKS: ("fill", "fillintheblanks", "fill in the blanks", "пропуски", "заполните пропуски", "бос орын"),
    QuestionType.MATCHING: ("matching", "match", "сопоставление", "соответствие", "сәйкестендіру"),
    QuestionType.ORDERING: ("ordering", "order", "порядок", "последовательность", "рет", "реттілік"),
    QuestionType.ESSAY: ("essay", "open", "эссе", "открытый", "открытый вопрос", "ашық", "ашық сұрақ"),
}.items():
    for _name in _names:
        _TYPES[_name] = _type

_DIFFICULTIES = {
    **dict.fromkeys(("easy", "лёгкий", "легкий", "простой", "жеңіл", "оңай"), Difficulty.EASY),
    **dict.fromkeys(("medium", "средний", "орташа"), Difficulty.MEDIUM),
    **dict.fromkeys(("hard", "difficult", "сложный", "трудный", "қиын", "күрделі"), Difficulty.HARD),
}
_LETTERS_LATIN = "abcdefghij"
_LETTERS_CYRILLIC = "абвгдежзик"
_PAIR = re.compile(r"\s*(?:->|→|=|—|–| - )\s*")


@dataclass
class _Columns:
    question: int
    options: list[int] = field(default_factory=list)
    correct: int | None = None
    points: int | None = None
    type: int | None = None
    difficulty: int | None = None
    explanation: int | None = None


def _norm(cell: str) -> str:
    return re.sub(r"\s+", " ", re.sub(r"[*:.()№#]", " ", cell.lower())).strip()


def _header(row: list[str]) -> _Columns | None:
    columns: dict[str, int] = {}
    options: list[int] = []
    for index, cell in enumerate(row):
        name = _norm(cell)
        if not name:
            continue
        for key, names in (
            ("question", _QUESTION),
            ("correct", _CORRECT),
            ("points", _POINTS),
            ("type", _TYPE),
            ("difficulty", _DIFFICULTY),
            ("explanation", _EXPLANATION),
        ):
            if name in names and key not in columns:
                columns[key] = index
                break
        else:
            if _OPTION.match(name):
                options.append(index)
    if "question" not in columns or (len(options) < 2 and "correct" not in columns):
        return None
    return _Columns(options=options, **columns)


def map_tabular(sheets: list[list[list[str]]]) -> list[Candidate] | None:
    """Questions from every recognised sheet, or None when no sheet looks like a question bank."""
    found = False
    candidates: list[Candidate] = []
    for page, rows in enumerate(sheets, start=1):
        for header_index, row in enumerate(rows[:HEADER_SCAN_ROWS]):
            columns = _header(row)
            if columns is None:
                continue
            found = True
            for data in rows[header_index + 1 :]:
                candidate = _row(data, columns, page)
                if candidate is not None:
                    candidates.append(candidate)
            break
    return candidates if found else None


def _cell(row: list[str], index: int | None) -> str:
    return row[index].strip() if index is not None and index < len(row) else ""


def _row(row: list[str], columns: _Columns, page: int) -> Candidate | None:
    text = _cell(row, columns.question)
    if not text:
        return None
    options = [_cell(row, i) for i in columns.options]
    options = [o for o in options if o]
    answer = _cell(row, columns.correct)
    declared = _TYPES.get(_norm(_cell(row, columns.type)).replace(" / ", "/"))
    candidate = Candidate(
        type=declared or _infer_type(text, options, answer),
        text=text,
        page=page,
        points=parse_number(_cell(row, columns.points)),
        difficulty=_DIFFICULTIES.get(_norm(_cell(row, columns.difficulty))),
        explanation=_cell(row, columns.explanation) or None,
        confidence=1.0,
    )
    _apply_answer(candidate, options, answer)
    candidate.answer_source = "Marked" if candidate.has_answer and answer else "Missing"
    return candidate


def _infer_type(text: str, options: list[str], answer: str) -> QuestionType:
    if options:
        labels = _choice_indices(answer, options)
        return QuestionType.MULTIPLE_CHOICE if labels is not None and len(labels) > 1 else QuestionType.SINGLE_CHOICE
    if re.search(r"_{3,}|\.{3,}|…", text):
        return QuestionType.FILL_IN_THE_BLANKS
    if answer and truth_value(answer) is not None:
        return QuestionType.TRUE_FALSE
    if answer and _numeric(answer) is not None:
        return QuestionType.NUMERIC
    return QuestionType.SHORT_ANSWER if answer else QuestionType.ESSAY


def _choice_indices(answer: str, options: list[str]) -> list[int] | None:
    """ "B", "A, C", "AC", "2", "1;3" or an option's exact text → option indices."""
    if not answer:
        return None
    lowered = [o.strip().lower() for o in options]
    if answer.strip().lower() in lowered:
        return [lowered.index(answer.strip().lower())]
    parts = [p for p in re.split(r"[\s,;/+]+", answer.strip()) if p]
    if len(parts) == 1 and re.fullmatch(r"[A-Ja-jА-Иа-и]{2,10}", parts[0]):
        parts = list(parts[0])
    indices = []
    for part in parts:
        token = part.strip(").").lower()
        if token.isdigit() and 1 <= int(token) <= len(options):
            indices.append(int(token) - 1)
        elif len(token) == 1 and token in _LETTERS_LATIN[: len(options)]:
            indices.append(_LETTERS_LATIN.index(token))
        elif len(token) == 1 and token in _LETTERS_CYRILLIC[: len(options)]:
            indices.append(_LETTERS_CYRILLIC.index(token))
        else:
            return None
    return sorted(set(indices)) or None


def _numeric(answer: str) -> tuple[float, float, str | None] | None:
    match = re.fullmatch(r"\s*([-+−]?\d+(?:[.,]\d+)?)\s*(?:(?:±|\+/-)\s*(\d+(?:[.,]\d+)?))?\s*([^\d\s].{0,19})?\s*", answer)
    if not match:
        return None
    value = parse_number(match.group(1))
    tolerance = parse_number(match.group(2)) or 0.0
    return (value, tolerance, (match.group(3) or "").strip() or None) if value is not None else None


def _apply_answer(c: Candidate, options: list[str], answer: str) -> None:
    if c.type in (QuestionType.SINGLE_CHOICE, QuestionType.MULTIPLE_CHOICE):
        correct = set(_choice_indices(answer, options) or [])
        c.options = [(text, i in correct) for i, text in enumerate(options)]
    elif c.type == QuestionType.ORDERING:
        order = _choice_indices(answer, options)
        if order is not None and len(order) == len(options) and answer:
            # The answer lists the options in the correct order ("C, A, B").
            sequence = [int(p) - 1 if p.isdigit() else _letter_index(p) for p in re.split(r"[\s,;/>-]+", answer) if p]
            if sorted(sequence) == list(range(len(options))):
                options = [options[i] for i in sequence]
        c.options = [(text, False) for text in options]
    elif c.type == QuestionType.TRUE_FALSE:
        c.true_false = truth_value(answer) if answer else None
    elif c.type == QuestionType.SHORT_ANSWER:
        c.accepted = [a.strip() for a in re.split(r"[;|]", answer) if a.strip()]
    elif c.type == QuestionType.NUMERIC:
        c.numeric = _numeric(answer) if answer else None
    elif c.type == QuestionType.FILL_IN_THE_BLANKS:
        gaps = len(re.findall(r"_{3,}|\.{3,}|…|\[\[b\d+\]\]", c.text))
        answers = [a.strip() for a in re.split(r"[;|]", answer) if a.strip()]
        if answers and len(answers) == gaps:
            c.blanks = [(f"b{i}", [a for a in value.split("/") if a.strip()]) for i, value in enumerate(answers, 1)]
    elif c.type == QuestionType.MATCHING:
        c.pairs = [tuple(_PAIR.split(o, maxsplit=1)) for o in options if len(_PAIR.split(o, maxsplit=1)) == 2]  # type: ignore[misc]


def _letter_index(token: str) -> int:
    token = token.strip(").").lower()
    if token in _LETTERS_LATIN:
        return _LETTERS_LATIN.index(token)
    return _LETTERS_CYRILLIC.index(token) if token in _LETTERS_CYRILLIC else -1
