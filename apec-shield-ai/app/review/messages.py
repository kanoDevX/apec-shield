"""Teacher-language texts of the deterministic quality checks (en/ru/kk).

Each check fills `{placeholders}` with its own numbers; nothing here quotes question text, so a message is safe to
show and to log by code. `n` is the question's position in the test (1-based), never its ref.
"""

from __future__ import annotations

from typing import Any

MESSAGES: dict[str, dict[str, tuple[str, str]]] = {
    # code → language → (message, suggestion)
    "DUPLICATE_QUESTION": {
        "en": ("Question {n} is almost the same as question {other} ({similarity} % similar).", "Remove one of them or change what it asks."),
        "ru": ("Вопрос {n} почти совпадает с вопросом {other} (сходство {similarity} %).", "Удалите один из них или измените то, что он проверяет."),
        "kk": ("{n}-сұрақ {other}-сұраққа өте ұқсас (ұқсастығы {similarity} %).", "Олардың бірін алып тастаңыз немесе не тексеретінін өзгертіңіз."),
    },
    "ANSWER_LEAK": {
        "en": (
            "The text of question {other} contains the correct answer of question {n}.",
            "Rephrase question {other} so it does not give away the answer.",
        ),
        "ru": ("Текст вопроса {other} содержит правильный ответ на вопрос {n}.", "Переформулируйте вопрос {other}, чтобы он не подсказывал ответ."),
        "kk": ("{other}-сұрақтың мәтінінде {n}-сұрақтың дұрыс жауабы бар.", "{other}-сұрақты жауапты аңғартпайтындай етіп қайта жазыңыз."),
    },
    "LONGEST_OPTION_CORRECT": {
        "en": (
            "In {count} of {total} choice questions ({share} %) the correct option is the longest one.",
            "Make distractors as long and detailed as the correct option.",
        ),
        "ru": (
            "В {count} из {total} вопросов с выбором ({share} %) правильный вариант самый длинный.",
            "Сделайте неверные варианты такими же подробными, как правильный.",
        ),
        "kk": (
            "Таңдау сұрақтарының {total} ішінен {count} сұрақта ({share} %) дұрыс нұсқа ең ұзын.",
            "Қате нұсқаларды дұрыс нұсқадай толық етіп жазыңыз.",
        ),
    },
    "POSITION_BIAS": {
        "en": (
            "The correct answer is option {letter} in {count} of {total} questions ({share} %).",
            "Turn on option shuffling or vary the position of the correct option.",
        ),
        "ru": (
            "Правильный ответ — вариант {letter} в {count} из {total} вопросов ({share} %).",
            "Включите перемешивание вариантов или меняйте позицию правильного ответа.",
        ),
        "kk": (
            "{total} сұрақтың {count} сұрағында ({share} %) дұрыс жауап — {letter} нұсқасы.",
            "Нұсқаларды араластыруды қосыңыз немесе дұрыс жауаптың орнын өзгертіп отырыңыз.",
        ),
    },
    "ABSOLUTE_WORDS": {
        "en": (
            "In question {n} the wrong options use absolute words (always, never) while the correct one is qualified.",
            "Students learn to rule such options out; balance the wording.",
        ),
        "ru": (
            "В вопросе {n} неверные варианты содержат категоричные слова (всегда, никогда), а правильный — осторожную формулировку.",
            "Студенты легко отбрасывают такие варианты; выровняйте формулировки.",
        ),
        "kk": (
            "{n}-сұрақта қате нұсқаларда үзілді-кесілді сөздер (әрқашан, ешқашан) бар, ал дұрыс нұсқа сақ айтылған.",
            "Студенттер мұндай нұсқаларды оңай алып тастайды; тұжырымдарды теңестіріңіз.",
        ),
    },
    "NEGATIVE_STEM": {
        "en": (
            "Question {n} asks for the option that is NOT true, but the negation is not emphasised.",
            "Write the negation in capitals or bold (NOT), or ask positively.",
        ),
        "ru": (
            "В вопросе {n} нужно выбрать неверное утверждение, но отрицание не выделено.",
            "Выделите отрицание (НЕ) заглавными буквами или жирным либо сформулируйте вопрос утвердительно.",
        ),
        "kk": (
            "{n}-сұрақта дұрыс емес нұсқаны таңдау керек, бірақ болымсыздық ерекшеленбеген.",
            "Болымсыздықты (ЕМЕС) бас әріппен не қалың қаріппен жазыңыз немесе сұрақты болымды етіп қойыңыз.",
        ),
    },
    "ALL_NONE_OF_ABOVE": {
        "en": ('Question {n} has an "all of the above" or "none of the above" option.', "Replace it with a plausible distractor."),
        "ru": ("В вопросе {n} есть вариант «все перечисленное» или «ничего из перечисленного».", "Замените его правдоподобным неверным вариантом."),
        "kk": ("{n}-сұрақта «жоғарыдағылардың барлығы» немесе «ешқайсысы» нұсқасы бар.", "Оны сенімді қате нұсқамен ауыстырыңыз."),
    },
    "DIFFICULTY_IMBALANCE": {
        "en": (
            "Difficulty mix: easy {easy} %, medium {medium} %, hard {hard} % (usual: 30/50/20).",
            "Add questions of the missing difficulty or re-mark difficulty levels.",
        ),
        "ru": (
            "Распределение сложности: лёгкие {easy} %, средние {medium} %, сложные {hard} % (обычно 30/50/20).",
            "Добавьте вопросы недостающей сложности или пересмотрите уровни.",
        ),
        "kk": (
            "Күрделілік үлесі: жеңіл {easy} %, орташа {medium} %, қиын {hard} % (әдетте 30/50/20).",
            "Жетіспейтін күрделіліктегі сұрақтар қосыңыз немесе деңгейлерді қайта белгілеңіз.",
        ),
    },
    "ITEM_STATS_POOR": {
        "en": ("Question {n}: {reasons}.", "Check the answer key and the wording of question {n}."),
        "ru": ("Вопрос {n}: {reasons}.", "Проверьте ключ ответа и формулировку вопроса {n}."),
        "kk": ("{n}-сұрақ: {reasons}.", "{n}-сұрақтың жауап кілтін және мәтінін тексеріңіз."),
    },
    "TOO_LONG_FOR_TIME": {
        "en": (
            "Reading the test alone takes about {reading} min, {share} % of the {duration} min allowed.",
            "Shorten the texts, remove questions or give more time.",
        ),
        "ru": (
            "Только на чтение теста уходит около {reading} мин — {share} % от отведённых {duration} мин.",
            "Сократите тексты, уберите часть вопросов или увеличьте время.",
        ),
        "kk": (
            "Тестті оқудың өзіне шамамен {reading} мин кетеді — берілген {duration} минуттың {share} %.",
            "Мәтіндерді қысқартыңыз, сұрақтарды азайтыңыз немесе уақытты көбейтіңіз.",
        ),
    },
}

# ITEM_STATS_POOR reasons, joined with "; ".
REASONS: dict[str, dict[str, str]] = {
    "TOO_HARD": {
        "en": "only {p} % answered correctly — too hard or the key may be wrong",
        "ru": "правильно ответили лишь {p} % — слишком сложно или ключ ошибочен",
        "kk": "тек {p} % дұрыс жауап берді — тым қиын немесе кілт қате болуы мүмкін",
    },
    "TOO_EASY": {
        "en": "{p} % answered correctly — it hardly separates students",
        "ru": "правильно ответили {p} % — вопрос почти не различает студентов",
        "kk": "{p} % дұрыс жауап берді — сұрақ студенттерді ажыратпайды",
    },
    "LOW_DISCRIMINATION": {
        "en": "strong and weak students answer it about equally well (D = {d})",
        "ru": "сильные и слабые студенты отвечают примерно одинаково (D = {d})",
        "kk": "күшті және әлсіз студенттер шамамен бірдей жауап береді (D = {d})",
    },
    "NEGATIVE_DISCRIMINATION": {
        "en": "weaker students do better than strong ones (D = {d}) — check the key",
        "ru": "слабые студенты отвечают лучше сильных (D = {d}) — проверьте ключ",
        "kk": "әлсіз студенттер күштілерден жақсы жауап береді (D = {d}) — кілтті тексеріңіз",
    },
    "DISTRACTOR_OVER_KEY": {
        "en": "option {letter} was chosen more often than the correct answer ({chosen} vs {key}) — check the key",
        "ru": "вариант {letter} выбирали чаще правильного ({chosen} против {key}) — проверьте ключ",
        "kk": "{letter} нұсқасы дұрыс жауаптан жиі таңдалды ({chosen} / {key}) — кілтті тексеріңіз",
    },
}

SUMMARY: dict[str, str] = {
    "en": "{questions} questions reviewed: {issues} findings (high {high}, medium {medium}, low {low}).",
    "ru": "Проверено вопросов: {questions}. Замечаний: {issues} (высокий {high}, средний {medium}, низкий {low}).",
    "kk": "Тексерілген сұрақтар: {questions}. Ескертулер: {issues} (жоғары {high}, орташа {medium}, төмен {low}).",
}
SUMMARY_TOP: dict[str, str] = {
    "en": " Most frequent: {codes}.",
    "ru": " Чаще всего: {codes}.",
    "kk": " Жиі кездесетіні: {codes}.",
}
SUMMARY_CLEAN: dict[str, str] = {
    "en": "{questions} questions reviewed: no problems found.",
    "ru": "Проверено вопросов: {questions}. Замечаний нет.",
    "kk": "Тексерілген сұрақтар: {questions}. Ескерту жоқ.",
}


def message(code: str, language: str, **values: Any) -> tuple[str, str]:
    text, suggestion = MESSAGES[code][language]
    return text.format(**values), suggestion.format(**values)


def reason(code: str, language: str, **values: Any) -> str:
    return REASONS[code][language].format(**values)
