"""AI prompt 07 §1: deterministic quality checks (each code positive and negative) and the review job's budget."""

from __future__ import annotations

import json
import uuid
from collections.abc import Sequence
from typing import Any

import pytest
from fastapi.testclient import TestClient

from app.jobs.contracts import JobType, QualityReviewRequest, ReviewItemStats, ReviewQuestion
from app.jobs.model import Job, JobPayload
from app.llm.errors import LlmUnavailableError
from app.llm.fake import FakeLlmClient
from app.main import create_app
from app.review import checks
from app.review.handler import QualityReviewHandler, batches
from tests.conftest import SignedClient, make_settings

TOPICS = [
    "porosity of a sandstone reservoir",
    "permeability measured in millidarcy",
    "hydrostatic pressure at the bottom of a well",
    "purpose of a blowout preventer",
    "function of the drilling mud",
    "casing cementing operation",
    "water cut of a producing well",
    "gas lift artificial method",
    "viscosity of heavy crude oil",
    "formation volume factor of oil",
]


def question(position: int, text: str, options: Sequence[tuple[str, bool]] | None = None, **extra: Any) -> dict[str, Any]:
    body: dict[str, Any] = {
        "questionRef": f"q_{position}",
        "position": position,
        "type": "SingleChoice" if options else "ShortAnswer",
        "text": text,
        "points": 1,
        "difficulty": "Medium",
    }
    if options:
        body["options"] = [{"text": t, "isCorrect": c} for t, c in options]
    return body | extra


def rq(questions: list[dict[str, Any]], **extra: Any) -> QualityReviewRequest:
    body = {"jobId": str(uuid.uuid4()), "language": "en", "testLanguage": "en", "durationMinutes": 60, "questions": questions}
    return QualityReviewRequest.model_validate(body | extra)


def q(*args: Any, **kwargs: Any) -> ReviewQuestion:
    return ReviewQuestion.model_validate(question(*args, **kwargs))


def codes(request: QualityReviewRequest) -> list[str]:
    return [f.code for f in checks.run_all(request)]


def choice(position: int, key: int, lengths: Sequence[int] = (8, 8, 8, 8)) -> dict[str, Any]:
    options = [("x" * n + f" {position}{i}", i == key) for i, n in enumerate(lengths)]
    return question(position, f"Question about the {TOPICS[position % len(TOPICS)]} number {position}?", options)


# ----- per-question checks --------------------------------------------------------------------------------------------


def test_duplicate_question():
    a = question(1, "What is the porosity of a sandstone reservoir?")
    b = question(2, "What is the porosity of the sandstone reservoir ?")
    c = question(3, "Which unit is used for the permeability of rock?")
    found = checks.duplicates([ReviewQuestion.model_validate(x) for x in (a, b, c)])
    assert [(f.question.position if f.question else 0, f.values["other"]) for f in found] == [(2, 1)]
    assert checks.duplicates([ReviewQuestion.model_validate(x) for x in (a, c)]) == []


def test_answer_leak():
    q1 = question(1, "Which device closes the well during a kick?", [("Blowout preventer", True), ("Mud pump", False), ("Kelly", False)])
    q2 = question(2, "Why must the blowout preventer be tested before drilling?")
    q3 = question(3, "Which pump circulates the drilling mud?")
    found = checks.answer_leaks([ReviewQuestion.model_validate(x) for x in (q1, q2, q3)])
    assert [(f.code, f.question.position if f.question else 0, f.values["other"]) for f in found] == [("ANSWER_LEAK", 1, 2)]
    assert checks.answer_leaks([ReviewQuestion.model_validate(x) for x in (q1, q3)]) == []


def test_short_answer_and_blank_keys_also_leak():
    short = question(1, "Name the rock property for pore volume share.", answerKey={"type": "shortAnswer", "accepted": ["porosity"]})
    other = question(2, "How does porosity change with compaction?")
    assert [f.code for f in checks.answer_leaks([ReviewQuestion.model_validate(short), ReviewQuestion.model_validate(other)])] == ["ANSWER_LEAK"]


def test_absolute_words():
    positive = q(1, "How does pressure change with depth?", [("It usually increases", True), ("It never changes", False), ("It always falls", False)])
    plain = q(2, "How does pressure change with depth?", [("It increases", True), ("It never changes", False), ("It falls", False)])
    assert checks.absolute_words(positive) is not None
    assert checks.absolute_words(plain) is None


@pytest.mark.parametrize(
    ("text", "flagged"),
    [
        ("Which of these is not a drilling fluid?", True),
        ("Что из перечисленного не является буровым раствором?", True),
        ("Төмендегілердің қайсысы бұрғылау ерітіндісі емес?", True),
        ("Which of these is NOT a drilling fluid?", False),
        ("Что из перечисленного НЕ является буровым раствором?", False),
        ("Which of these is **not** a drilling fluid?", False),
        ("Which of these is a drilling fluid?", False),
    ],
)
def test_negative_stem(text, flagged):
    found = checks.negative_stem(q(1, text, [("Water-based mud", True), ("Oil-based mud", False), ("Sand", False)]))
    assert (found is not None) == flagged


@pytest.mark.parametrize(
    ("option", "flagged"), [("All of the above", True), ("Все перечисленное", True), ("Жоғарыдағылардың барлығы", True), ("Sandstone", False)]
)
def test_all_none_of_above(option, flagged):
    found = checks.all_none_of_above(q(1, "Which rock is a reservoir?", [("Limestone", True), ("Shale", False), (option, False)]))
    assert (found is not None) == flagged


# ----- test-wide checks -----------------------------------------------------------------------------------------------


def test_longest_option_correct():
    longest = [ReviewQuestion.model_validate(choice(i, key=i % 4, lengths=[30 if j == i % 4 else 8 for j in range(4)])) for i in range(1, 7)]
    shortest = [ReviewQuestion.model_validate(choice(i, key=i % 4, lengths=[3 if j == i % 4 else 8 for j in range(4)])) for i in range(1, 7)]
    found = checks.longest_option_correct(longest)
    assert found is not None and found.values == {"count": 6, "total": 6, "share": 100}
    assert checks.longest_option_correct(shortest) is None
    assert checks.longest_option_correct(longest[:4]) is None, "too few questions to call it a pattern"


def test_position_bias():
    same = [ReviewQuestion.model_validate(choice(i, key=0)) for i in range(1, 8)]
    spread = [ReviewQuestion.model_validate(choice(i, key=i % 4)) for i in range(1, 8)]
    unshuffled = checks.position_bias(same, False)
    assert unshuffled is not None and unshuffled.severity == "Medium" and unshuffled.values["letter"] == "A"
    unknown = checks.position_bias(same, None)
    assert unknown is not None and unknown.severity == "Low"
    assert checks.position_bias(same, True) is None, "shuffled options cannot be biased"
    assert checks.position_bias(spread, False) is None


def test_difficulty_imbalance():
    all_medium = [q(i, f"Question {i}?") for i in range(1, 11)]
    mixed = [q(i, f"Question {i}?", difficulty=d) for i, d in enumerate(["Easy"] * 3 + ["Medium"] * 5 + ["Hard"] * 2, start=1)]
    found = checks.difficulty_imbalance(all_medium)
    assert found is not None and found.values == {"easy": 0, "medium": 100, "hard": 0}
    assert checks.difficulty_imbalance(mixed) is None
    assert checks.difficulty_imbalance(all_medium[:9]) is None


def test_too_long_for_time():
    long = [q(i, " ".join(["word"] * 300)) for i in range(1, 6)]  # 1500 words ≈ 11.5 min of reading
    found = checks.too_long_for_time(long, 10)
    assert found is not None and found.values["reading"] == 12 and found.values["duration"] == 10
    assert checks.too_long_for_time(long, 60) is None
    assert checks.too_long_for_time(long, 0) is None, "no time limit"


def stats(**values: Any) -> ReviewItemStats:
    return ReviewItemStats.model_validate({"questionRef": "q_1", "served": 40, "answered": 40} | values)


def test_item_statistics_in_plain_language():
    item = q(1, "Which device closes the well?", [("BOP", True), ("Pump", False), ("Kelly", False)])
    distractor = checks.item_stats(item, stats(difficulty=0.3, discrimination=0.3, optionCounts=[12, 25, 3]))
    assert distractor is not None and distractor.severity == "High"
    assert distractor.reasons == [("DISTRACTOR_OVER_KEY", {"letter": "B", "chosen": 25, "key": 12})]

    hard = checks.item_stats(item, stats(difficulty=0.1, discrimination=0.3))
    assert hard is not None and hard.severity == "Medium" and hard.reasons[0][0] == "TOO_HARD"
    negative = checks.item_stats(item, stats(difficulty=0.5, discrimination=-0.2))
    assert negative is not None and negative.severity == "High"
    easy = checks.item_stats(item, stats(difficulty=0.97, discrimination=0.05))
    assert easy is not None and [r for r, _ in easy.reasons] == ["TOO_EASY", "LOW_DISCRIMINATION"]

    assert checks.item_stats(item, stats(difficulty=0.6, discrimination=0.4, optionCounts=[24, 10, 6])) is None
    assert checks.item_stats(item, stats(answered=10, difficulty=0.05)) is None, "too few answers to judge"


def test_messages_are_in_the_teacher_language():
    request = rq([choice(1, 0), question(2, "Question about the " + TOPICS[1] + " number 1?")], language="ru")
    item = request.questions[0]
    finding = checks.item_stats(item, stats(difficulty=0.3, discrimination=0.3, optionCounts=[5, 30, 5, 0]))
    assert finding is not None
    from app.review.handler import to_issue

    issue = to_issue(finding, "ru")
    assert issue.message.startswith("Вопрос 1: вариант B выбирали чаще правильного (30 против 5)")
    assert issue.question_ref == "q_1" and issue.suggestion and "ключ" in issue.suggestion


# ----- the job ----------------------------------------------------------------------------------------------------------


def thirty_questions() -> list[dict[str, Any]]:
    items = [choice(i, key=i % 4) for i in range(1, 29)]
    items.append(question(29, "Which of these is not a reservoir rock?", [("Sandstone", False), ("Granite", True), ("Limestone", False)]))
    items.append(question(30, "Which of these is not a reservoir rock ?", [("Sandstone", False), ("Granite", True), ("Limestone", False)]))
    return items


def reviewer(task: str, messages: Sequence[dict[str, Any]]) -> dict[str, Any]:
    if task == "quality-review-summary":
        return {"summary": "Two near-identical questions; fix question 30 first."}
    user = str(messages[-1]["content"])
    payload = json.loads(user[user.index("<document>") + len("<document>") : user.rindex("</document>")])
    refs = [item["questionRef"] for item in payload["questions"]]
    issues = [
        {"questionRef": refs[0], "code": "AMBIGUOUS", "severity": "Medium", "message": "Two readings.", "suggestion": "Say which depth."},
        {"questionRef": refs[0], "code": "AMBIGUOUS", "severity": "Low", "message": "Repeated."},
        {"questionRef": "q_999", "code": "FACTUAL_DOUBT", "severity": "High", "message": "Not in this batch."},
    ]
    if "q_29" in refs:
        issues.append({"questionRef": "q_29", "code": "FACTUAL_DOUBT", "severity": "High", "message": "Granite can be fractured reservoir rock."})
    return {"issues": issues}


def job(request: QualityReviewRequest) -> Job:
    return Job(job_id=request.job_id, type=JobType.QUALITY_REVIEW, payload=JobPayload(request=request))


async def test_thirty_questions_are_reviewed_within_four_calls():
    llm = FakeLlmClient([reviewer])
    request = rq(thirty_questions(), shuffleOptions=False)
    outcome = await QualityReviewHandler(llm).__call__(job(request))
    issues = outcome.result["issues"]

    assert len(llm.calls) <= 4 and [c.task for c in llm.calls].count("quality-review") == 2
    assert outcome.result["summary"] == "Two near-identical questions; fix question 30 first."
    assert {"DUPLICATE_QUESTION", "NEGATIVE_STEM", "AMBIGUOUS", "FACTUAL_DOUBT"} <= {i["code"] for i in issues}
    assert not any(i.get("questionRef") == "q_999" for i in issues), "refs outside the batch are dropped"
    assert sum(1 for i in issues if i["code"] == "AMBIGUOUS" and i["questionRef"] == "q_1") == 1
    ranks = [{"High": 0, "Medium": 1, "Low": 2}[i["severity"]] for i in issues]
    assert ranks == sorted(ranks) and len(issues) <= 50
    summary_facts = str(llm.calls[-1].messages[-1]["content"])
    assert "Question about the" not in summary_facts, "the summary call gets findings, not question text"


def test_batches_never_exceed_the_budget():
    for n in (1, 15, 16, 30, 45, 46, 200, 1000):
        items = [ReviewQuestion.model_validate(question(i, f"Question {i} about rock?")) for i in range(1, n + 1)]
        parts = batches(items)
        assert 1 <= len(parts) <= 3 and sum(len(p) for p in parts) == n


async def test_without_the_model_the_deterministic_review_still_arrives():
    llm = FakeLlmClient([LlmUnavailableError("down")])
    outcome = await QualityReviewHandler(llm).__call__(job(rq(thirty_questions(), language="kk")))
    assert {i["code"] for i in outcome.result["issues"]} >= {"DUPLICATE_QUESTION", "NEGATIVE_STEM"}
    assert outcome.result["summary"].startswith("Тексерілген сұрақтар: 30.") and len(llm.calls) == 1
    assert outcome.model_used is None


async def test_a_clean_test_gets_a_clean_summary_without_rewrites():
    llm = FakeLlmClient([{"issues": []}, LlmUnavailableError("down")])
    request = rq([choice(1, 0), choice(2, 1), choice(3, 2)], shuffleOptions=True)
    outcome = await QualityReviewHandler(llm).__call__(job(request))
    assert outcome.result == {"issues": [], "summary": "3 questions reviewed: no problems found."}


def test_quality_review_endpoint(app_overrides, recorder):
    app_overrides.llm = FakeLlmClient([reviewer])
    with TestClient(create_app(make_settings(), app_overrides)) as client:
        signed = SignedClient(client)
        body = rq(thirty_questions()).model_dump(by_alias=True, mode="json", exclude_none=True)
        assert signed.post_json("/v1/jobs/quality-review", body).status_code == 202
        finished = signed.wait_finished(body["jobId"])
    assert finished["status"] == "Completed" and finished["type"] == "QualityReview", finished
