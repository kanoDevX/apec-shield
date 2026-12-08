"""AI prompt 06 §2–§3: translation invariants and glossary; calculated variants proven by the formula port."""

from __future__ import annotations

import json
import re
import uuid
from collections.abc import Sequence
from typing import Any

import pytest
from fastapi.testclient import TestClient
from hypothesis import given, settings
from hypothesis import strategies as st

from app.calculated.handler import CalculatedVariantsHandler
from app.jobs.contracts import CalculatedVariantsRequest, JobType, TranslationRequest
from app.jobs.model import ErrorCode, Job, JobError, JobPayload
from app.llm.fake import FakeLlmClient
from app.main import create_app
from app.translation import invariants
from app.translation.glossary import load, terms_in
from app.translation.handler import TranslationHandler, rebuild_key, segments_of
from tests.conftest import SignedClient, make_settings

# A tiny ru → kk "model": a word list (glossary terms first), everything else left as it is.
RU_KK = {
    "буровой раствор": "бұрғылау ерітіндісі",
    "бурового раствора": "бұрғылау ерітіндісінің",
    "плотность": "тығыздығы",
    "гидростатическое давление": "гидростатикалық қысым",
    "скважины": "ұңғыманың",
    "Определите": "Анықтаңыз",
    "на глубине": "тереңдікте",
    "при": "кезінде",
    "Что такое": "Не деген",
    "пористость": "кеуектілік",
    "Вода": "Су",
    "Нефть": "Мұнай",
    "Глина": "Саз",
    "Доля пор": "Кеуек үлесі",
}


def to_kazakh(text: str) -> str:
    for ru, kk in sorted(RU_KK.items(), key=lambda kv: -len(kv[0])):
        text = text.replace(ru, kk)
    return text


def translator(break_ref: str | None = None, breaks: int = 99) -> Any:
    state = {"broken": 0}

    def answer(task: str, messages: Sequence[dict[str, Any]]) -> dict[str, Any]:
        user = str(messages[1]["content"])
        payload = json.loads(user[user.index("<document>") + len("<document>") : user.rindex("</document>")].strip())
        items = []
        for item in payload["items"]:
            segments = [{"id": s["id"], "text": to_kazakh(s["text"])} for s in item["segments"]]
            if item["ref"] == break_ref and state["broken"] < breaks:
                state["broken"] += 1
                segments[0]["text"] = re.sub(r"\d+", "7", segments[0]["text"]).replace("{h}", "{depth}")
            items.append({"ref": item["ref"], "segments": segments})
        return {"items": items}

    return answer


def questions() -> list[dict[str, Any]]:
    return [
        {"clientRef": "q_1", "type": "SingleChoice", "text": "Что такое пористость?", "options": ["Доля пор", "Вода", "Нефть", "Глина"]},
        {
            "clientRef": "q_2",
            "type": "Calculated",
            "text": "Определите гидростатическое давление на глубине {h} м при плотность {rho} г/см3.",
            "answerKey": {
                "type": "calculated",
                "variables": [{"name": "h", "min": 500, "max": 4000, "step": 50, "decimals": 0}],
                "formula": "0.0981*rho*h",
                "tolerance": {"type": "relative", "value": 0.01},
                "unit": "bar",
            },
        },
        {
            "clientRef": "q_3",
            "type": "ShortAnswer",
            "text": "Что такое буровой раствор?",
            "answerKey": {"type": "shortAnswer", "accepted": ["буровой раствор", "глинистый раствор"]},
        },
        {
            "clientRef": "q_4",
            "type": "FillInTheBlanks",
            "text": "плотность бурового раствора 1,2 г/см3 и [[b1]].",
            "answerKey": {"type": "fillInTheBlanks", "blanks": [{"id": "b1", "accepted": ["Вода"]}]},
            "explanation": "Нефть легче, чем Вода.",
        },
    ]


def request(items: list[dict[str, Any]] | None = None) -> TranslationRequest:
    return TranslationRequest.model_validate(
        {"jobId": str(uuid.uuid4()), "sourceLanguage": "ru", "targetLanguage": "kk", "questions": items or questions()}
    )


def job(job_type: JobType, body: Any) -> Job:
    return Job(job_id=body.job_id, type=job_type, payload=JobPayload(request=body))


# ----- translation ------------------------------------------------------------------------------------------------


async def test_ru_to_kk_keeps_placeholders_numbers_option_order_and_original_answers():
    llm = FakeLlmClient([translator()])
    outcome = await TranslationHandler(llm).__call__(job(JobType.TRANSLATION, request()))
    result = {q["clientRef"]: q for q in outcome.result["questions"]}

    assert [o["text"] for o in result["q_1"]["options"]] == ["Кеуек үлесі", "Су", "Мұнай", "Саз"], "same count and order"
    assert "{h}" in result["q_2"]["text"] and "{rho}" in result["q_2"]["text"]
    assert result["q_2"]["answerKey"] == questions()[1]["answerKey"], "a calculated key is never touched"
    assert result["q_3"]["answerKey"]["accepted"] == ["бұрғылау ерітіндісі", "глинистый раствор", "буровой раствор"]
    assert "1,2" in result["q_4"]["text"] and "[[b1]]" in result["q_4"]["text"]
    assert result["q_4"]["answerKey"]["blanks"][0]["accepted"] == ["Су", "Вода"]
    assert all("GLOSSARY_TERM_MISSING" not in q.get("warnings", []) for q in result.values())
    assert outcome.result["detectedLanguage"] == "kk" and len(llm.calls) == 1
    prompt = llm.calls[0].messages[0]["content"]
    assert "буровой раствор → бұрғылау ерітіндісі" in prompt and "пористость → кеуектілік" in prompt


async def test_a_broken_item_is_repaired_once_then_left_out():
    repaired = await TranslationHandler(FakeLlmClient([translator("q_2", breaks=1)])).__call__(job(JobType.TRANSLATION, request()))
    assert {q["clientRef"] for q in repaired.result["questions"]} == {"q_1", "q_2", "q_3", "q_4"}

    llm = FakeLlmClient([translator("q_2")])
    outcome = await TranslationHandler(llm).__call__(job(JobType.TRANSLATION, request()))
    assert {q["clientRef"] for q in outcome.result["questions"]} == {"q_1", "q_3", "q_4"}
    assert len(llm.calls) == 2 and "PLACEHOLDERS_CHANGED" in llm.calls[1].messages[-1]["content"]


async def test_nothing_translatable_fails_the_job():
    with pytest.raises(JobError) as error:
        await TranslationHandler(FakeLlmClient([{"items": []}])).__call__(job(JobType.TRANSLATION, request()))
    assert error.value.code == ErrorCode.TRANSLATION_FAILED


async def test_missing_glossary_term_is_a_warning():
    items = [{"clientRef": "q_9", "type": "Essay", "text": "Опишите свойства бурового раствора."}]
    llm = FakeLlmClient([{"items": [{"ref": "q_9", "segments": [{"id": "text", "text": "Сұйықтықтың қасиеттерін сипаттаңыз."}]}]}])
    outcome = await TranslationHandler(llm).__call__(job(JobType.TRANSLATION, request(items)))
    assert outcome.result["questions"][0]["warnings"] == ["GLOSSARY_TERM_MISSING"]


def test_glossary_covers_the_required_terms_in_three_languages():
    forms = {t.forms["en"]: t.forms for t in load()}
    assert forms["drilling mud"] == {"en": "drilling mud", "ru": "буровой раствор", "kk": "бұрғылау ерітіндісі"}
    assert forms["porosity"]["kk"] == "кеуектілік" and forms["blowout preventer"]["ru"] == "превентор"
    found = [t.forms["en"] for t in terms_in("Превентор закрывают при выбросе; плотность бурового раствора повышают.", "ru")]
    assert "blowout preventer" in found and "drilling mud" in found and "density" in found


TEXT = st.text(alphabet=st.sampled_from(list("абвгде жзийк АБВ ұқғ xyz ,.")), max_size=40)


@settings(max_examples=80, deadline=None)
@given(
    parts=st.lists(st.tuples(TEXT, st.sampled_from(["{h}", "{rho}", "[[b1]]", "2500", "1,2", "0.433", "H2S", "psi/ft", ""])), max_size=8),
)
def test_invariants_accept_faithful_text_and_catch_changed_numbers_and_markers(parts):
    source = "".join(a + " " + b + " " for a, b in parts).strip() or "текст"
    assert invariants.problems(source, to_kazakh(source)) == []
    assert "NUMBERS_CHANGED" in invariants.problems(source + " 42", to_kazakh(source) + " 43")
    if "{h}" in source:
        assert "PLACEHOLDERS_CHANGED" in invariants.problems(source, source.replace("{h}", "{H}"))


@settings(max_examples=50, deadline=None)
@given(options=st.lists(st.text(min_size=1, max_size=20).filter(str.strip), min_size=2, max_size=8))
def test_option_count_and_order_survive_by_construction(options):
    from app.jobs.contracts import TranslationQuestion

    question = TranslationQuestion.model_validate({"clientRef": "q_1", "type": "MultipleChoice", "text": "T", "options": options})
    segments = segments_of(question)
    translated = {k: f"<{k}>" + v for k, v in segments.items()}
    rebuilt = [translated[f"o{i}"] for i in range(len(options))]
    assert [r.split(">", 1)[1] for r in rebuilt] == options
    assert rebuild_key(question, translated) is None


def test_translation_endpoint(app_overrides, recorder):
    app_overrides.llm = FakeLlmClient([translator()])
    with TestClient(create_app(make_settings(), app_overrides)) as client:
        signed = SignedClient(client)
        body = request().model_dump(by_alias=True, mode="json", exclude_none=True)
        assert signed.post_json("/v1/jobs/translation", body).status_code == 202
        finished = signed.wait_finished(body["jobId"])
    assert finished["status"] == "Completed" and finished["type"] == "Translation", finished


# ----- calculated variants ------------------------------------------------------------------------------------------

HYDROSTATIC: dict[str, Any] = {
    "text": "Определите гидростатическое давление (бар) на глубине {h} м при плотности бурового раствора {rho} г/см³.",
    "variables": [
        {"name": "h", "originalValue": 2500, "min": 500, "max": 4000, "step": 50, "decimals": 0, "unit": "м"},
        {"name": "rho", "originalValue": 1.2, "min": 1.0, "max": 2.2, "step": 0.01, "decimals": 2, "unit": "г/см³"},
    ],
    "formula": "0.0981 * rho * h",
    "tolerance": {"type": "relative", "value": 0.01},
    "answerDecimals": 1,
    "unit": "бар",
    "explanation": "P = 0,0981 · ρ · h.",
}


def calculated_request(value: str = "294.3") -> CalculatedVariantsRequest:
    return CalculatedVariantsRequest.model_validate(
        {
            "jobId": str(uuid.uuid4()),
            "language": "ru",
            "sourceQuestion": {
                "questionRef": "q_1",
                "text": "Определите гидростатическое давление (бар) на глубине 2500 м при плотности бурового раствора 1,2 г/см³.",
                "value": value,
                "tolerance": "0.5",
                "unit": "бар",
            },
        }
    )


async def test_hydrostatic_pressure_formula_reproduces_the_original_answer():
    llm = FakeLlmClient([HYDROSTATIC])
    outcome = await CalculatedVariantsHandler(llm, seed=1)(job(JobType.CALCULATED_VARIANTS, calculated_request()))
    key = outcome.result["answerKey"]
    assert key["type"] == "calculated" and key["formula"] == "0.0981 * rho * h"
    assert key["tolerance"] == {"type": "relative", "value": 0.01} and key["unit"] == "бар"
    assert [v["name"] for v in key["variables"]] == ["h", "rho"] and "originalValue" not in key["variables"][0]
    assert "{h}" in outcome.result["text"] and "{rho}" in outcome.result["text"] and len(llm.calls) == 1


async def test_a_wrong_formula_gets_one_repair_with_the_numbers():
    wrong = {**HYDROSTATIC, "formula": "0.098 * rho * h * 2"}
    llm = FakeLlmClient([wrong, HYDROSTATIC])
    outcome = await CalculatedVariantsHandler(llm, seed=1)(job(JobType.CALCULATED_VARIANTS, calculated_request()))
    assert outcome.result["answerKey"]["formula"] == "0.0981 * rho * h"
    assert "FORMULA_MISMATCH" in llm.calls[1].messages[-1]["content"] and "294.3" in llm.calls[1].messages[-1]["content"]


@pytest.mark.parametrize(
    ("proposal", "problem"),
    [
        ({**HYDROSTATIC, "formula": "0.0981 * rho * depth"}, "UNKNOWN_VARIABLE"),
        ({**HYDROSTATIC, "text": "Давление на глубине {h} м?"}, "{rho} is missing"),
        ({**HYDROSTATIC, "formula": "0.0981 * rho * h * sqrt(h - 1000) / sqrt(h - 1000)"}, "FORMULA_UNSTABLE"),
        ({**HYDROSTATIC, "variables": [{**HYDROSTATIC["variables"][0], "name": "pi"}, HYDROSTATIC["variables"][1]]}, "CALC_VARIABLE_NAME_INVALID"),
        (
            {**HYDROSTATIC, "variables": [{**HYDROSTATIC["variables"][0], "min": 3000}, HYDROSTATIC["variables"][1]]},
            "must contain its original value",
        ),
    ],
)
async def test_bad_proposals_are_rejected_with_formula_mismatch(proposal, problem):
    llm = FakeLlmClient([proposal])
    with pytest.raises(JobError) as error:
        await CalculatedVariantsHandler(llm, seed=1)(job(JobType.CALCULATED_VARIANTS, calculated_request()))
    assert error.value.code == ErrorCode.FORMULA_MISMATCH and len(llm.calls) == 2
    assert problem in llm.calls[1].messages[-1]["content"]


def test_calculated_endpoint(app_overrides, recorder):
    app_overrides.llm = FakeLlmClient([HYDROSTATIC])
    with TestClient(create_app(make_settings(), app_overrides)) as client:
        signed = SignedClient(client)
        body = calculated_request().model_dump(by_alias=True, mode="json", exclude_none=True)
        assert signed.post_json("/v1/jobs/calculated-variants", body).status_code == 202
        finished = signed.wait_finished(body["jobId"])
    assert finished["status"] == "Completed" and finished["result"]["answerKey"]["type"] == "calculated", finished
