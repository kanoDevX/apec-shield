"""AI prompt 06 §1: question generation from a lecture — segmentation, plan, budget, verification, quotes."""

from __future__ import annotations

import json
import math
import re
import uuid
from collections import Counter
from collections.abc import Sequence
from typing import Any

import pytest
from fastapi.testclient import TestClient

from app.generation.handler import (
    BATCH_SIZE,
    Plan,
    PlannedPassage,
    QuestionGenerationHandler,
    assign,
    largest_remainder,
    slots_for,
)
from app.generation.segment import segment
from app.generation.segment import testability as score_of
from app.importer.document import Block, DocumentModel, Page
from app.jobs.contracts import Difficulty, DifficultyMix, GenerationMeta, QuestionType
from app.jobs.model import ErrorCode, JobError
from app.llm.fake import FakeLlmClient
from app.main import create_app
from tests.conftest import SignedClient, make_settings

TOPICS = [
    "Буровые растворы",
    "Гидростатическое давление",
    "Поглощение бурового раствора",
    "Обсадные колонны",
    "Цементирование скважин",
    "Буровые долота",
    "Превенторы и выбросы",
    "Пористость и проницаемость",
    "Режимы бурения",
    "Осложнения при бурении",
]


STEMS = ["Как изменяется", "От чего зависит", "Зачем контролируют", "Чем опасно нарушение режима для", "Кто отвечает за", "Где фиксируют"]
OBJECTS = [
    "плотность раствора",
    "давление на забое",
    "вязкость жидкости",
    "работу превентора",
    "крепление ствола",
    "износ долота",
    "цементный камень",
]


def lecture(pages: int = 10) -> DocumentModel:
    """A synthetic 10-page Russian drilling lecture: a heading and six fact-rich paragraphs per page."""
    document = DocumentModel()
    for i in range(pages):
        topic = TOPICS[i % len(TOPICS)]
        blocks = [Block(f"{i + 1}. {topic}", bold=True)]
        for j in range(6):
            depth = 1000 + 150 * i + 25 * j
            density = 1.05 + 0.03 * i + 0.01 * j
            blocks.append(
                Block(
                    f"Раздел {i + 1}.{j + 1}: {topic.lower()} — это важная часть технологии бурения на глубине {depth} м. "
                    f"При плотности раствора {density:.2f} г/см3 давление растёт, поэтому контролируют параметры каждые {10 + j} минут. "
                    f"Сначала проверяют оборудование, затем измеряют вязкость, после этого записывают результаты в журнал номер {i * 10 + j}. "
                    f"Нарушение режима приводит к осложнениям, которые устраняют за {2 + j} часа работы бригады."
                )
            )
        document.pages.append(Page(number=i + 1, blocks=blocks))
    return document


def meta(count: int = 20, types: list[QuestionType] | None = None, mix: tuple[int, int, int] = (30, 50, 20)) -> GenerationMeta:
    return GenerationMeta(
        job_id=uuid.uuid4(),
        language="ru",
        count=count,
        types=types or [QuestionType.SINGLE_CHOICE, QuestionType.TRUE_FALSE, QuestionType.SHORT_ANSWER],
        difficulty_mix=DifficultyMix(easy=mix[0], medium=mix[1], hard=mix[2]),
        topic_hint=None,
        file_name="lecture.docx",
    )


class Scenario:
    """A scripted model: plans evenly, writes the requested questions with real quotes, verifies blind.

    The first `ambiguous_choices` SingleChoice questions get two defensible options in verification; `fake_quote` ones quote text that is not
    in the lecture; `unanswerable` ones are declared not answerable by the verifier."""

    def __init__(self, ambiguous_choices: int = 0, fake_quote: frozenset[int] = frozenset(), unanswerable: frozenset[int] = frozenset()) -> None:
        self.ambiguous_choices, self.fake_quote, self.unanswerable = ambiguous_choices, fake_quote, unanswerable
        self.ambiguous: set[int] = set()
        self.generated = 0

    def __call__(self, task: str, messages: Sequence[dict[str, Any]]) -> dict[str, Any]:
        user = str(messages[1]["content"])
        if task == "question-generation-plan":
            listing = json.loads(user[user.index("[") : user.rindex("]") + 1])
            shares = largest_remainder(20, [1.0] * len(listing))
            return {"allocations": [{"passage": p["passage"], "questions": n} for p, n in zip(listing, shares, strict=True)]}
        if task == "question-generation":
            return {"questions": self._generate(user)}
        return {"answers": self._verify(user)}

    def _generate(self, user: str) -> list[dict[str, Any]]:
        passages = dict(re.findall(r"\[PASSAGE (\d+)\]\n(.*?)(?=\n\n\[PASSAGE|\n</document>|$)", user, flags=re.S))
        questions = []
        for index, wanted in re.findall(r"Passage (\d+): (.+)", user):
            sentences = [s.strip() for s in re.split(r"(?<=\.)\s+", passages[index]) if len(s.strip()) > 40]
            for n_text, kind, difficulty in re.findall(r"(\d+) × (\w+) (\w+)", wanted):
                for _ in range(int(n_text)):
                    self.generated += 1
                    number = self.generated
                    quote = sentences[number % len(sentences)]
                    if number in self.fake_quote:
                        quote = "Этой фразы нет в лекции, она выдумана моделью целиком."
                    q: dict[str, Any] = {
                        "passage": int(index),
                        "type": kind,
                        "difficulty": difficulty,
                        "bloomLevel": {"Easy": "Remember", "Medium": "Apply", "Hard": "Analyse"}[difficulty],
                        "text": f"Вопрос {number}. {STEMS[number % len(STEMS)]} {OBJECTS[(number // len(STEMS)) % len(OBJECTS)]}?",
                        "explanation": "Следует из текста лекции.",
                        "sourceQuote": quote,
                    }
                    if kind == "SingleChoice" and len(self.ambiguous) < self.ambiguous_choices:
                        self.ambiguous.add(number)
                    if kind == "SingleChoice":
                        q["options"] = [{"text": f"Вариант {k} к вопросу {number}", "isCorrect": k == 0} for k in range(4)]
                    elif kind == "TrueFalse":
                        q["trueFalseValue"] = True
                    elif kind == "ShortAnswer":
                        q["acceptedAnswers"] = [f"ответ {number}"]
                    questions.append(q)
        return questions

    def _verify(self, user: str) -> list[dict[str, Any]]:
        items = json.loads(user[user.rindex("<document>") + len("<document>") : user.rindex("</document>")].strip())
        answers = []
        for item in items:
            number = int(re.search(r"Вопрос (\d+)", item["text"]).group(1))  # type: ignore[union-attr]
            answer: dict[str, Any] = {"id": item["id"], "answerable": number not in self.unanswerable}
            if item["type"] == "SingleChoice":
                answer["chosenOptions"] = [0, 1] if number in self.ambiguous else [0]
            elif item["type"] == "TrueFalse":
                answer["trueFalseValue"] = True
            elif item["type"] == "ShortAnswer":
                answer["answer"] = f"ответ {number}"
            answers.append(answer)
        return answers


# ----- segmentation and planning ----------------------------------------------------------------------------------


def test_lecture_is_segmented_into_scored_passages_of_the_target_size():
    passages = segment(lecture())
    assert 4 <= len(passages) <= 12
    assert all(len(p.text) <= 5200 for p in passages)
    assert all(p.score > 0 for p in passages)
    assert score_of("Пористость — это доля пор. Поэтому глубина 2500 м важна.") > score_of("Добрый день, коллеги. Начнём лекцию.")


def test_slots_follow_the_mix_and_types_exactly():
    slots = slots_for(20, [QuestionType.SINGLE_CHOICE, QuestionType.TRUE_FALSE], DifficultyMix(easy=30, medium=50, hard=20))
    assert Counter(s.difficulty for s in slots) == {Difficulty.EASY: 6, Difficulty.MEDIUM: 10, Difficulty.HARD: 4}
    assert Counter(s.type for s in slots) == {QuestionType.SINGLE_CHOICE: 10, QuestionType.TRUE_FALSE: 10}
    assert largest_remainder(7, [0, 0, 0]) == [3, 2, 2]


@pytest.mark.parametrize("count", [1, 9, 10, 11, 20, 35, 50])
def test_batches_respect_the_budget(count):
    passages = segment(lecture())
    slots = slots_for(count, [QuestionType.SINGLE_CHOICE], DifficultyMix(easy=1, medium=1, hard=1))
    batches = assign(slots, passages, Plan(allocations=[PlannedPassage(passage=p.index, questions=3) for p in passages]))
    assert len(batches) <= math.ceil(count / BATCH_SIZE)
    assert all(sum(len(s) for _, s in b) <= BATCH_SIZE for b in batches)
    assert sum(len(s) for b in batches for _, s in b) == count


# ----- the whole job ------------------------------------------------------------------------------------------------


async def test_twenty_questions_from_a_ten_page_lecture_with_ambiguous_items_removed():
    scenario = Scenario(ambiguous_choices=2)
    llm = FakeLlmClient([scenario])
    outcome = await QuestionGenerationHandler(make_settings(), llm).process(lecture(), meta())

    questions = outcome.result["questions"]
    assert 18 <= len(questions) <= 20
    assert len(scenario.ambiguous) == 2 and len(questions) == 18
    assert not [q for q in questions if any(q["text"].startswith(f"Вопрос {n}.") for n in scenario.ambiguous)], "ambiguous items dropped"
    source = " ".join(b.text for p in lecture().pages for b in p.blocks)
    assert all(q["sourceQuote"] in source and len(q["sourceQuote"]) <= 300 for q in questions), "verbatim quotes"
    assert all(q["answerSource"] == "AiSuggested" and q["bloomLevel"] for q in questions)
    assert [q["clientRef"] for q in questions] == [f"g{i}" for i in range(1, len(questions) + 1)]
    assert outcome.result["warnings"] == ["FEWER_QUESTIONS_THAN_REQUESTED"]

    tasks = Counter(call.task for call in llm.calls)
    assert sum(tasks.values()) <= 2 + math.ceil(20 / 10) * 2
    assert tasks["question-generation-plan"] == 1
    verify_calls = [c for c in llm.calls if c.task == "question-generation-verify"]
    assert verify_calls and all(c.avoid_model == "fake/model:free" for c in verify_calls), "verification prefers another model"


async def test_quotes_not_in_the_source_are_flagged_and_unanswerable_items_dropped():
    scenario = Scenario(fake_quote=frozenset({2}), unanswerable=frozenset({5}))
    outcome = await QuestionGenerationHandler(make_settings(), FakeLlmClient([scenario])).process(lecture(), meta(count=10))
    questions = {re.search(r"Вопрос (\d+)", q["text"]).group(1): q for q in outcome.result["questions"]}  # type: ignore[union-attr]
    assert "5" not in questions
    assert "QUOTE_NOT_FOUND" in questions["2"]["warnings"] and questions["2"]["confidence"] <= 0.4


async def test_forbidden_distractors_and_two_correct_options_are_dropped():
    def answers(task: str, messages: Sequence[dict[str, Any]]) -> dict[str, Any]:
        if task == "question-generation":
            base = {"passage": 0, "type": "SingleChoice", "difficulty": "Easy", "bloomLevel": "Remember", "sourceQuote": "x" * 20}
            return {
                "questions": [
                    {
                        **base,
                        "text": "Что такое буровой раствор?",
                        "options": [{"text": "Все вышеперечисленные", "isCorrect": True}, {"text": "Вода", "isCorrect": False}],
                    },
                    {**base, "text": "Что такое плотность?", "options": [{"text": "Масса", "isCorrect": True}, {"text": "Объём", "isCorrect": True}]},
                ]
            }
        return {"answers": [{"id": "g1", "answerable": True, "chosenOptions": [0]}, {"id": "g2", "answerable": True, "chosenOptions": [0]}]}

    with pytest.raises(JobError) as error:
        await QuestionGenerationHandler(make_settings(), FakeLlmClient([answers])).process(
            lecture(1), meta(count=2, types=[QuestionType.SINGLE_CHOICE])
        )
    assert error.value.code == ErrorCode.NO_QUESTIONS_GENERATED


async def test_too_little_text_is_source_too_short():
    short = DocumentModel(pages=[Page(number=1, blocks=[Block("Бурение — это процесс. " * 10)])])
    llm = FakeLlmClient([])
    with pytest.raises(JobError) as error:
        await QuestionGenerationHandler(make_settings(), llm).process(short, meta())
    assert error.value.code == ErrorCode.SOURCE_TOO_SHORT and llm.calls == []


def test_generation_endpoint_accepts_multipart_and_completes(app_overrides, recorder):
    from docx import Document

    document = Document()
    for page in lecture(3).pages:
        for block in page.blocks:
            document.add_paragraph(block.text)
    import io

    buffer = io.BytesIO()
    document.save(buffer)
    app_overrides.llm = FakeLlmClient([Scenario()])
    with TestClient(create_app(make_settings(), app_overrides)) as client:
        signed = SignedClient(client)
        body = meta(count=5).model_dump(by_alias=True, mode="json")
        assert signed.post_multipart("/v1/jobs/question-generation", body, "lecture.docx", buffer.getvalue()).status_code == 202
        finished = signed.wait_finished(body["jobId"])
    assert finished["status"] == "Completed", finished
    assert finished["type"] == "QuestionGeneration" and len(finished["result"]["questions"]) == 5
