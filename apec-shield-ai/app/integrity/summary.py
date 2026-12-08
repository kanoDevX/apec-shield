"""Human explanation of the computed signals (AI prompt 04 §3).

The LLM sees only signal codes, weights, evidence numbers, the score, the level and the language: no refs, no
answers, no essays. Whatever happens (quota, errors, disabled) a template in en/ru/kk is used instead, and the
numbers are the same either way. Wording is neutral: a hint to review, never a verdict.
"""

from __future__ import annotations

from collections.abc import Sequence
from typing import Any

from pydantic import BaseModel, ConfigDict, Field

from app.integrity.cohort import Pair
from app.integrity.model import Level, Signal
from app.llm.client import LlmClient
from app.llm.errors import LlmError
from app.llm.limits import Priority
from app.llm.prompts import system_message, user_message
from app.logging import get_logger

log = get_logger("integrity.summary")

MAX_SUMMARY = 600


class SummaryOutput(BaseModel):
    model_config = ConfigDict(extra="forbid")
    summary: str = Field(min_length=1, max_length=MAX_SUMMARY)


TEMPLATES: dict[str, dict[str, str]] = {
    "FAST_CORRECT_HARD": {
        "en": "{count} hard question(s) were answered correctly unusually fast (fastest {timeMs} ms).",
        "ru": "Сложные вопросы с необычно быстрым верным ответом: {count} (самый быстрый — {timeMs} мс).",
        "kk": "Әдеттен тыс жылдам дұрыс жауап берілген күрделі сұрақтар: {count} (ең жылдамы — {timeMs} мс).",
    },
    "FAST_ANSWERS_OVERALL": {
        "en": "{fastCount} of {answeredCount} answers were given faster than the expected reading time.",
        "ru": "Ответы быстрее ожидаемого времени чтения: {fastCount} из {answeredCount}.",
        "kk": "Күтілетін оқу уақытынан жылдам жауаптар: {answeredCount} ішінен {fastCount}.",
    },
    "PERFECT_SCORE_FAST": {
        "en": "A score of {scoreRate} was reached in {timeRatio} of the usual total time.",
        "ru": "Результат {scoreRate} получен за {timeRatio} от обычного общего времени.",
        "kk": "{scoreRate} нәтижесі әдеттегі жалпы уақыттың {timeRatio} бөлігінде алынды.",
    },
    "IDLE_THEN_CORRECT": {
        "en": "{count} hard question(s) had one long pause (up to {longestMs} ms) followed by a correct answer.",
        "ru": "Сложные вопросы с одной длинной паузой (до {longestMs} мс) и затем верным ответом: {count}.",
        "kk": "Бір ұзақ үзілістен (ең көбі {longestMs} мс) кейін дұрыс жауап берілген күрделі сұрақтар: {count}.",
    },
    "UNIFORM_TIMING": {
        "en": "The time per question was unusually even across {questions} questions (variation {cv}).",
        "ru": "Время на вопрос было необычно ровным (вопросов: {questions}, вариация {cv}).",
        "kk": "Бір сұраққа кеткен уақыт әдеттен тыс біркелкі болды (сұрақтар: {questions}, ауытқу {cv}).",
    },
    "ANSWER_CHANGES_TO_CORRECT": {
        "en": "Answers on {questions} hard question(s) were changed and ended correct.",
        "ru": "Сложные вопросы, где ответ изменили и он стал верным: {questions}.",
        "kk": "Жауабы өзгертіліп, дұрыс болған күрделі сұрақтар: {questions}.",
    },
    "SKIP_PATTERN": {
        "en": "{questions} question(s) were opened briefly, then answered quickly and correctly later.",
        "ru": "Вопросы, открытые ненадолго и позже быстро решённые верно: {questions}.",
        "kk": "Қысқа ашылып, кейін жылдам әрі дұрыс шешілген сұрақтар: {questions}.",
    },
    "VIOLATIONS_PRESENT": {
        "en": "The attempt has {terminatingCount} terminating rule violation(s).",
        "ru": "Нарушения правил, завершающие попытку: {terminatingCount}.",
        "kk": "Әрекетті аяқтайтын ереже бұзушылықтар: {terminatingCount}.",
    },
    "BRIEF_FOCUS_LOSSES": {
        "en": "The exam window briefly lost focus {count} time(s), {beforeCorrectAnswer} shortly before a correct answer.",
        "ru": "Кратковременные потери фокуса окна: {count}, из них незадолго до верного ответа: {beforeCorrectAnswer}.",
        "kk": "Терезе фокусын қысқа жоғалту: {count}, оның ішінде дұрыс жауаптың алдында: {beforeCorrectAnswer}.",
    },
    "NETWORK_CHANGED": {
        "en": "The network connection changed {count} time(s) during the attempt.",
        "ru": "Смена сетевого подключения во время попытки: {count}.",
        "kk": "Әрекет кезінде желі қосылымының өзгеруі: {count}.",
    },
}

OPENING = {
    "en": {
        Level.LOW: "No notable timing patterns (risk {score}/100).",
        Level.MEDIUM: "Some patterns are worth a look (risk {score}/100).",
        Level.HIGH: "Several patterns stand out (risk {score}/100).",
    },
    "ru": {
        Level.LOW: "Заметных особенностей нет (риск {score}/100).",
        Level.MEDIUM: "Есть особенности, на которые стоит взглянуть (риск {score}/100).",
        Level.HIGH: "Выделяется несколько особенностей (риск {score}/100).",
    },
    "kk": {
        Level.LOW: "Елеулі ерекшеліктер жоқ (тәуекел {score}/100).",
        Level.MEDIUM: "Назар аударуға тұрарлық ерекшеліктер бар (тәуекел {score}/100).",
        Level.HIGH: "Бірнеше ерекшелік байқалады (тәуекел {score}/100).",
    },
}
CLOSING = {
    "en": "This is a hint, not a conclusion: please review the timeline.",
    "ru": "Это подсказка, а не вывод: пожалуйста, просмотрите хронологию.",
    "kk": "Бұл қорытынды емес, тек кеңес: хронологияны қарап шығыңыз.",
}
SMALL_COHORT = {
    "en": "The class is small, so only absolute thresholds were used.",
    "ru": "Группа небольшая, поэтому использованы только абсолютные пороги.",
    "kk": "Топ шағын, сондықтан тек абсолюттік шектер қолданылды.",
}
COHORT_TEMPLATE = {
    "en": "{high} pair(s) of attempts with strong and {medium} with moderate similarity of answers, timing or essays. This is a hint, not a conclusion: please compare the attempts.",
    "ru": "Пар попыток с сильным сходством ответов, времени или эссе: {high}, с умеренным: {medium}. Это подсказка, а не вывод: пожалуйста, сравните попытки.",
    "kk": "Жауаптары, уақыты немесе эсселері қатты ұқсас әрекет жұптары: {high}, орташа ұқсас: {medium}. Бұл қорытынды емес, тек кеңес: әрекеттерді салыстырыңыз.",
}
COHORT_NONE = {
    "en": "No pairs of attempts with unusual similarity were found.",
    "ru": "Пар попыток с необычным сходством не найдено.",
    "kk": "Әдеттен тыс ұқсас әрекет жұптары табылмады.",
}


class _Default(dict[str, object]):
    def __missing__(self, key: str) -> str:
        return "?"


def attempt_template(signals: Sequence[Signal], score: int, level: Level, language: str, small_cohort: bool) -> str:
    parts = [OPENING[language][level].format(score=score)]
    for signal in list(signals)[:3]:
        template = TEMPLATES.get(signal.code, {}).get(language)
        if template:
            parts.append(template.format_map(_Default(signal.evidence)))
    if small_cohort:
        parts.append(SMALL_COHORT[language])
    if signals:
        parts.append(CLOSING[language])
    return " ".join(parts)[:MAX_SUMMARY]


def cohort_template(pairs: Sequence[Pair], language: str) -> str:
    if not pairs:
        return COHORT_NONE[language]
    high = sum(1 for p in pairs if p.level == Level.HIGH)
    medium = sum(1 for p in pairs if p.level == Level.MEDIUM)
    return COHORT_TEMPLATE[language].format(high=high, medium=medium)[:MAX_SUMMARY]


LANGUAGE_NAMES = {"en": "English", "ru": "Russian", "kk": "Kazakh (Cyrillic script)"}

SYSTEM = (
    "You write a short, neutral note for a teacher about computed exam-integrity signals. 2–4 sentences, at most "
    '500 characters. Mention the 1–3 strongest signals with their numbers. Use neutral words such as "unusually '
    'fast" or "worth reviewing". Never say or imply that the student cheated: the signals are hints only. End by '
    'recommending a review of the timeline. Write in {language}. Return JSON {{"summary": "..."}}.'
)


async def llm_summary(llm: LlmClient | None, facts: dict[str, Any], language: str, template: str) -> tuple[str, str, str | None]:
    """(summary, source, model) — "llm" when the model answered, otherwise the template."""
    if llm is None:
        return template, "template", None
    messages = [
        system_message(SYSTEM.format(language=LANGUAGE_NAMES[language])),
        user_message(_facts_text(facts)),
    ]
    try:
        result = await llm.complete_json("integrity-summary", messages, SummaryOutput, max_tokens=400, temperature=0.2, priority=Priority.BACKGROUND)
    except LlmError as error:
        log.info("integrity.summary_template", reason=type(error).__name__)
        return template, "template", None
    return result.data.summary.strip()[:MAX_SUMMARY], "llm", result.model_used


def _facts_text(facts: dict[str, Any]) -> str:
    import json

    return "Computed signals (JSON):\n" + json.dumps(facts, ensure_ascii=False, separators=(",", ":"))
