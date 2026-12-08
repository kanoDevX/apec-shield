"""AI prompt 04: attempt signals, risk score, cohort collusion, essay similarity, summaries and privacy."""

from __future__ import annotations

import json
import random
import uuid
from typing import Any

import pytest

from app.integrity.attempt import analyse_attempt
from app.integrity.cohort import analyse_cohort, poisson_tail
from app.integrity.essays import similarity_matrix
from app.integrity.handlers import AttemptAnalysisHandler, CohortAnalysisHandler
from app.integrity.model import Level
from app.integrity.summary import OPENING, TEMPLATES, attempt_template, cohort_template
from app.jobs.contracts import AttemptAnalysisRequest, CohortAnalysisRequest, JobType
from app.jobs.model import Job, JobPayload
from app.llm.errors import LlmQuotaExceededError
from app.llm.fake import FakeLlmClient
from scripts.calibrate import run as calibrate

MEDIAN = 40_000


def question(i: int, **overrides: Any) -> dict[str, Any]:
    body = {
        "questionRef": f"q_{i:03d}",
        "position": i,
        "type": "SingleChoice",
        "difficulty": "Medium",
        "wordCount": 40,
        "optionCount": 4,
        "points": 1,
        "isCorrect": True,
        "pointsAwarded": 1,
        "totalTimeMs": MEDIAN + (i % 5) * 6000 - 12_000,  # 28–52 s: ordinary variation
        "visitCount": 1,
        "answerChangeCount": 0,
        "answeredOffsetMs": i * 60_000,
    }
    body.update(overrides)
    if body["isCorrect"] is False:
        body["pointsAwarded"] = 0
    return body


def attempt(questions: list[dict[str, Any]], *, cohort: int = 30, correct_rate: float = 0.7, **extra: Any) -> AttemptAnalysisRequest:
    body = {
        "jobId": str(uuid.uuid4()),
        "attemptRef": "a_1",
        "testRef": "t_1",
        "language": "en",
        "status": "Submitted",
        "durationLimitSeconds": 3600,
        "usedSeconds": 1800,
        "questions": questions,
        "visits": [],
        "violations": [],
        "cohort": {
            "attemptsCount": cohort,
            "perQuestion": [
                {"questionRef": q["questionRef"], "medianTimeMs": MEDIAN, "p25TimeMs": 28_000, "p75TimeMs": 55_000, "correctRate": correct_rate}
                for q in questions
            ],
        },
    }
    body.update(extra)
    return AttemptAnalysisRequest.model_validate(body)


def codes(request: AttemptAnalysisRequest) -> dict[str, Any]:
    return {s.code: s for s in analyse_attempt(request).signals}


def honest(count: int = 12) -> list[dict[str, Any]]:
    return [question(i) for i in range(1, count + 1)]


# ----- attempt signals: positive and negative ---------------------------------------------------------------------------


def test_honest_attempt_has_no_signals():
    findings = analyse_attempt(attempt(honest()))
    assert findings.signals == [] and findings.score == 0 and findings.level == Level.LOW


def test_fast_correct_hard():
    questions = honest()
    questions[0].update(difficulty="Hard", totalTimeMs=4000)
    questions[1].update(difficulty="Hard", totalTimeMs=5000)
    signal = codes(attempt(questions))["FAST_CORRECT_HARD"]
    assert signal.weight == 30 and signal.question_refs == ["q_001", "q_002"]
    assert signal.evidence == {"count": 2, "timeMs": 4000, "expectedReadMs": 16000, "cohortMedianMs": MEDIAN}
    questions[0]["isCorrect"] = questions[1]["isCorrect"] = False
    assert "FAST_CORRECT_HARD" not in codes(attempt(questions)), "fast but wrong is not suspicious"


def test_fast_correct_hard_uses_cohort_correct_rate_and_caps_weight():
    questions = [question(i, totalTimeMs=3000) for i in range(1, 8)]
    signal = codes(attempt(questions, correct_rate=0.2))["FAST_CORRECT_HARD"]
    assert signal.weight == 40
    assert "FAST_CORRECT_HARD" not in codes(attempt(questions, correct_rate=0.9))


def test_fast_answers_overall():
    questions = [question(i, totalTimeMs=10_000 if i <= 5 else MEDIAN) for i in range(1, 11)]
    signal = codes(attempt(questions))["FAST_ANSWERS_OVERALL"]
    assert signal.evidence == {"fastCount": 5, "answeredCount": 10, "fastRate": 0.5}
    questions = [question(i, totalTimeMs=10_000 if i <= 3 else MEDIAN) for i in range(1, 11)]
    assert "FAST_ANSWERS_OVERALL" not in codes(attempt(questions))


def test_perfect_score_fast():
    questions = [question(i, totalTimeMs=10_000 + i * 500) for i in range(1, 11)]
    signal = codes(attempt(questions))["PERFECT_SCORE_FAST"]
    assert signal.evidence["scoreRate"] == 1.0 and signal.evidence["timeRatio"] < 0.35
    for q in questions[:2]:
        q.update(isCorrect=False, pointsAwarded=0)  # 80 %: not "perfect"
    assert "PERFECT_SCORE_FAST" not in codes(attempt(questions))


def test_idle_then_correct():
    questions = honest()
    for q in questions[:3]:
        q.update(difficulty="Hard", totalTimeMs=200_000)
    signal = codes(attempt(questions))["IDLE_THEN_CORRECT"]
    assert signal.evidence["count"] == 3 and signal.weight == 20
    for q in questions[:3]:
        q["visitCount"] = 2  # revisited: thinking, not a single look-up pause
    assert "IDLE_THEN_CORRECT" not in codes(attempt(questions))


def test_uniform_timing():
    questions = [question(i, totalTimeMs=30_000 + (i % 2) * 500) for i in range(1, 13)]
    signal = codes(attempt(questions))["UNIFORM_TIMING"]
    assert signal.evidence["cv"] < 0.08 and signal.weight == 20
    assert "UNIFORM_TIMING" not in codes(attempt(honest()))
    assert "UNIFORM_TIMING" not in codes(attempt(questions[:9])), "needs at least 10 questions"


def test_answer_changes_to_correct():
    questions = honest()
    for q in questions[:3]:
        q.update(difficulty="Hard", answerChangeCount=2)
    assert codes(attempt(questions))["ANSWER_CHANGES_TO_CORRECT"].evidence == {"questions": 3, "changes": 6}
    questions[2]["isCorrect"] = False
    assert "ANSWER_CHANGES_TO_CORRECT" not in codes(attempt(questions))


def test_skip_pattern():
    questions = honest(6)
    visits = []
    for q in questions[:3]:
        ref = q["questionRef"]
        visits += [
            {"questionRef": ref, "enteredOffsetMs": 1000, "leftOffsetMs": 2200},
            {"questionRef": ref, "enteredOffsetMs": 500_000, "leftOffsetMs": 505_000},
        ]
    assert codes(attempt(questions, visits=visits))["SKIP_PATTERN"].evidence == {"questions": 3}
    assert "SKIP_PATTERN" not in codes(attempt(questions, visits=visits[:4]))


def test_violations_present_and_level():
    violations = [{"type": "MultipleSessions", "offsetMs": 70_000, "action": "Terminated"}]
    findings = analyse_attempt(attempt(honest(), violations=violations, status="TerminatedViolation"))
    signal = findings.signals[0]
    assert signal.code == "VIOLATIONS_PRESENT" and signal.weight == 30 and signal.as_json()["severity"] == "High"
    assert signal.evidence == {"terminatingCount": 1, "terminated": True, "firstOffsetMs": 70_000, "type": "MultipleSessions"}
    logged = [{"type": "TabHidden", "offsetMs": 70_000, "action": "Logged"}]
    assert "VIOLATIONS_PRESENT" not in codes(attempt(honest(), violations=logged))


def test_brief_focus_losses_weighted_by_clustering():
    questions = honest()
    clustered = [{"type": "BriefFocusLoss", "offsetMs": q["answeredOffsetMs"] - 5000, "durationMs": 700, "action": "Logged"} for q in questions[:4]]
    signal = codes(attempt(questions, violations=clustered))["BRIEF_FOCUS_LOSSES"]
    assert signal.weight == 15 and signal.evidence == {"count": 4, "beforeCorrectAnswer": 4, "totalDurationMs": 2800}
    spread = [{"type": "BriefFocusLoss", "offsetMs": q["answeredOffsetMs"] + 20_000, "durationMs": 700, "action": "Logged"} for q in questions[:3]]
    assert codes(attempt(questions, violations=spread))["BRIEF_FOCUS_LOSSES"].weight == 5
    assert "BRIEF_FOCUS_LOSSES" not in codes(attempt(questions, violations=spread[:2]))


def test_network_changed():
    change = [{"type": "NetworkChanged", "offsetMs": 90_000, "action": "Logged"}]
    assert codes(attempt(honest(), violations=change))["NETWORK_CHANGED"].weight == 5
    assert "NETWORK_CHANGED" not in codes(attempt(honest()))


def test_small_cohort_uses_absolute_thresholds_and_is_capped_below_high():
    questions = [question(i, difficulty="Hard", totalTimeMs=2500 + i * 10) for i in range(1, 13)]
    small = analyse_attempt(attempt(questions, cohort=3))
    assert small.small_cohort and small.score <= 59 and small.level == Level.MEDIUM
    assert small.signals[0].evidence.get("absoluteOnly") is True
    full = analyse_attempt(attempt(questions, cohort=30))
    assert full.score > 59 and full.level == Level.HIGH
    violations = [{"type": "MultipleSessions", "offsetMs": 70_000, "action": "Terminated"}]
    assert analyse_attempt(attempt(questions, cohort=3, violations=violations)).level == Level.HIGH


def test_signals_are_sorted_and_score_bounded():
    questions = [question(i, difficulty="Hard", totalTimeMs=3000) for i in range(1, 13)]
    violations = [{"type": "MultipleSessions", "offsetMs": 1, "action": "Terminated"}] + [
        {"type": "NetworkChanged", "offsetMs": 2, "action": "Logged"}
    ]
    findings = analyse_attempt(attempt(questions, violations=violations))
    weights = [s.weight for s in findings.signals]
    assert weights == sorted(weights, reverse=True) and findings.score == 100


# ----- calibration ------------------------------------------------------------------------------------------------------------


def test_calibration_meets_the_documented_targets():
    report = calibrate(honest_count=400, cheater_count=150, seed=7)
    assert report["full:honest"]["High"] < 0.02 and report["small:honest"]["High"] < 0.02
    assert report["full:honest"]["Medium"] + report["full:honest"]["High"] < 0.02
    assert report["full:leaked_key"]["Low"] < 0.05
    assert report["full:scripted"]["Low"] < 0.05
    assert report["full:lookup"]["Low"] < 0.8


# ----- cohort collusion -------------------------------------------------------------------------------------------------------


def cohort_request(attempts: list[dict[str, Any]], essays: list[dict[str, Any]] | None = None) -> CohortAnalysisRequest:
    return CohortAnalysisRequest.model_validate(
        {"jobId": str(uuid.uuid4()), "testRef": "t_1", "language": "ru", "attempts": attempts, "essays": essays or []}
    )


def random_class(rng: random.Random, size: int = 30, questions: int = 20) -> list[dict[str, Any]]:
    """Independent students: correct with p = 0.6, otherwise one of three wrong options (one popular)."""
    attempts = []
    for s in range(size):
        start = 1_700_000_000_000 + rng.randint(0, 120_000)
        clock = start
        answers = []
        for q in range(questions):
            clock += rng.randint(20_000, 90_000)
            correct = rng.random() < 0.6
            token = "ok" if correct else rng.choices(["w1", "w2", "w3"], [0.6, 0.25, 0.15])[0]
            answers.append({"questionRef": f"q_{q:03d}", "answerToken": f"{q}-{token}", "isCorrect": correct, "answeredAtEpochMs": clock})
        attempts.append({"attemptRef": f"a_{s:03d}", "startedAtEpochMs": start, "answers": answers})
    return attempts


def test_popular_wrong_answers_are_no_evidence():
    attempts = random_class(random.Random(8))
    for q in range(8):
        for student in attempts[:2]:
            student["answers"][q].update(answerToken=f"{q}-w1", isCorrect=False)  # the class's usual mistake
    pair = next((p for p in analyse_cohort(cohort_request(attempts)) if {p.a, p.b} == {"a_000", "a_001"}), None)
    assert pair is None or pair.level == Level.LOW


def test_random_class_has_no_flagged_pairs():
    for seed in range(5):
        pairs = analyse_cohort(cohort_request(random_class(random.Random(seed))))
        assert all(p.level == Level.LOW for p in pairs), [p.evidence for p in pairs]


def test_six_shared_rare_wrong_answers_are_high():
    rng = random.Random(1)
    attempts = random_class(rng)
    a, b = attempts[3], attempts[17]
    for q in range(6):
        for student in (a, b):
            student["answers"][q].update(answerToken=f"{q}-rare", isCorrect=False)
    pairs = analyse_cohort(cohort_request(attempts))
    top = pairs[0]
    assert {top.a, top.b} == {"a_003", "a_017"} and top.level == Level.HIGH
    assert top.evidence["sharedRareWrong"] >= 6 and top.evidence["pValue"] < 0.001
    assert all({p.a, p.b} == {"a_003", "a_017"} or p.level == Level.LOW for p in pairs)


def test_answer_synchronisation_is_flagged_against_the_class():
    rng = random.Random(2)
    attempts = random_class(rng)
    leader, follower = attempts[0], attempts[1]
    for mine, theirs in zip(follower["answers"], leader["answers"], strict=True):
        mine["answeredAtEpochMs"] = theirs["answeredAtEpochMs"] + rng.randint(-4000, 4000)
    pair = next(p for p in analyse_cohort(cohort_request(attempts)) if {p.a, p.b} == {"a_000", "a_001"})
    assert pair.level in (Level.MEDIUM, Level.HIGH) and pair.sync_score == 1.0 and pair.evidence["syncPValue"] < 0.0001


def test_poisson_tail():
    assert poisson_tail(0, 1) == 1.0 and poisson_tail(3, 0) == 0.0
    assert abs(poisson_tail(2, 1.0) - (1 - 2 / 2.718281828459045)) < 1e-9


ESSAY = (
    "Поглощение бурового раствора происходит когда давление в скважине превышает давление гидроразрыва пласта или "
    "когда бурение ведётся в трещиноватых и кавернозных породах. Для предотвращения снижают плотность раствора, "
    "добавляют наполнители и контролируют скорость спуска инструмента, чтобы не создавать гидроудар."
)
PARAPHRASE = ESSAY.replace("происходит", "возникает").replace("снижают", "уменьшают").replace("добавляют", "вводят")
OTHER = (
    "Главная причина поглощений это высокая репрессия на пласт. Если плотность раствора слишком большая, жидкость "
    "уходит в пласт через поры и трещины. Нужно правильно подбирать параметры раствора, использовать кольматанты и "
    "следить за давлением на насосах во время циркуляции, а также вовремя замечать потерю объёма в ёмкостях."
)


def test_essay_similarity_flags_light_paraphrase_only():
    matrix = similarity_matrix([ESSAY, PARAPHRASE, OTHER])
    assert matrix[0, 1] >= 0.85 and matrix[0, 2] < 0.5 and matrix[1, 2] < 0.5


def test_essay_pairs_in_cohort_and_short_answers_ignored():
    attempts = random_class(random.Random(3), size=6)
    essays = [
        {"attemptRef": "a_000", "questionRef": "q_e", "text": ESSAY},
        {"attemptRef": "a_001", "questionRef": "q_e", "text": PARAPHRASE},
        {"attemptRef": "a_002", "questionRef": "q_e", "text": OTHER},
        {"attemptRef": "a_003", "questionRef": "q_s", "text": "Закон Дарси"},
        {"attemptRef": "a_004", "questionRef": "q_s", "text": "Закон Дарси"},
    ]
    pairs = analyse_cohort(cohort_request(attempts, essays))
    flagged = [p for p in pairs if p.essay_similarity is not None and p.essay_similarity >= 0.85]
    assert [{p.a, p.b} for p in flagged] == [{"a_000", "a_001"}] and flagged[0].level == Level.HIGH


def test_prompt_text_copied_by_everyone_is_not_similarity():
    prompt = "Опишите причины поглощения бурового раствора и меры по их предотвращению в условиях месторождения. "
    rng = random.Random(4)
    words = OTHER.split() + ESSAY.split()
    texts = [prompt + " ".join(rng.sample(words, 35)) for _ in range(6)]
    matrix = similarity_matrix(texts)
    assert matrix.max() < 0.85


# ----- summaries ------------------------------------------------------------------------------------------------------------


@pytest.mark.parametrize("language", ["en", "ru", "kk"])
def test_templates_exist_for_every_code_and_language(language):
    questions = [question(i, difficulty="Hard", totalTimeMs=3000) for i in range(1, 13)]
    findings = analyse_attempt(attempt(questions))
    text = attempt_template(findings.signals, findings.score, findings.level, language, False)
    assert "?" not in text.replace("?)", "") and len(text) <= 600 and str(findings.score) in text
    for code, by_language in TEMPLATES.items():
        assert by_language[language], code
    assert set(OPENING[language]) == set(Level)
    assert cohort_template([], language)


def _job(job_type: JobType, request) -> Job:
    return Job(job_id=request.job_id, type=job_type, payload=JobPayload(request=request))


async def test_attempt_summary_from_llm_receives_only_numbers():
    questions = [question(i, difficulty="Hard", totalTimeMs=3000) for i in range(1, 13)]
    request = attempt(questions)
    llm = FakeLlmClient([{"summary": "Several answers were unusually fast. Worth reviewing the timeline."}])
    outcome = await AttemptAnalysisHandler(llm)(_job(JobType.ATTEMPT_ANALYSIS, request))
    assert outcome.result["summarySource"] == "llm" and outcome.model_used == "fake/model:free"
    sent = json.dumps(llm.calls[0].messages, ensure_ascii=False)
    assert "q_001" not in sent and "a_1" not in sent and "FAST_CORRECT_HARD" in sent
    assert "English" in llm.calls[0].messages[0]["content"]


async def test_attempt_summary_falls_back_to_template_on_quota():
    request = attempt([question(i, difficulty="Hard", totalTimeMs=3000) for i in range(1, 13)])
    outcome = await AttemptAnalysisHandler(FakeLlmClient([LlmQuotaExceededError("q")]))(_job(JobType.ATTEMPT_ANALYSIS, request))
    without = await AttemptAnalysisHandler(None)(_job(JobType.ATTEMPT_ANALYSIS, request))
    assert outcome.result["summarySource"] == "template"
    assert {k: v for k, v in outcome.result.items() if k != "summary"} == {k: v for k, v in without.result.items() if k != "summary"}
    assert outcome.result["riskLevel"] == "High" and outcome.result["signals"][0]["questionRefs"]


async def test_cohort_job_never_sends_essays_answers_or_refs_to_the_llm():
    attempts = random_class(random.Random(5), size=8)
    for q in range(6):
        for student in (attempts[0], attempts[1]):
            student["answers"][q].update(answerToken=f"{q}-rare", isCorrect=False)
    essays = [
        {"attemptRef": "a_000", "questionRef": "q_e", "text": ESSAY},
        {"attemptRef": "a_001", "questionRef": "q_e", "text": PARAPHRASE},
    ]
    request = cohort_request(attempts, essays)
    llm = FakeLlmClient([{"summary": "Одна пара попыток заметно похожа. Стоит сравнить их."}])
    outcome = await CohortAnalysisHandler(llm)(_job(JobType.COHORT_ANALYSIS, request))

    sent = json.dumps([call.messages for call in llm.calls], ensure_ascii=False)
    assert "Поглощение" not in sent and "возникает" not in sent
    assert "-rare" not in sent and "a_000" not in sent and "q_e" not in sent
    assert outcome.result["summarySource"] == "llm" and outcome.result["pairs"][0]["level"] == "High"
    pair = outcome.result["pairs"][0]
    assert pair["essaySimilarity"] >= 0.85 and len(pair["evidence"]) <= 20


async def test_cohort_template_in_kazakh_without_llm():
    request = CohortAnalysisRequest.model_validate({**cohort_request(random_class(random.Random(6), size=5)).model_dump(by_alias=True, mode="json"), "language": "kk"})
    outcome = await CohortAnalysisHandler(None)(_job(JobType.COHORT_ANALYSIS, request))
    assert outcome.result["summarySource"] == "template" and outcome.result["summary"] == "Әдеттен тыс ұқсас әрекет жұптары табылмады."
