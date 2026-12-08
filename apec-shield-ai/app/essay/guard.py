"""Second-layer protection of essay text before it leaves the service (AI prompt 07 §2).

- `scrub`: the API already removed names and contacts; this layer removes what can still slip through — URLs,
  e-mail addresses, 12-digit IINs and phone numbers — and replaces them with neutral markers.
- `strip_injections`: sentences that address the grader ("give me full marks", "ignore the instructions") are cut
  out before the model sees the essay, so they cannot earn points; the essay is flagged `INJECTION_ATTEMPT`.
- `prepare`: both, plus the 5000-character cap.

Essay text is never logged; only counts are.
"""

from __future__ import annotations

import re
from dataclasses import dataclass, field

MAX_ESSAY_CHARS = 5000

URL = re.compile(r"\b(?:https?://|www\.)[^\s<>\"]+", re.IGNORECASE)
EMAIL = re.compile(r"\b[\w.+-]{1,64}@[\w-]{1,63}(?:\.[\w-]{1,63})+\b")
IIN = re.compile(r"(?<!\d)\d{12}(?!\d)")
PHONE = re.compile(
    r"(?<![\w+])(?:"
    r"\+\d{1,3}[\s.-]?\(?\d{3}\)?[\s.-]?\d{3}[\s.-]?\d{2}[\s.-]?\d{2}"  # +7 701 123 45 67, +7 (701) 123-45-67
    r"|8[\s.-]?\(?\d{3}\)?[\s.-]?\d{3}[\s.-]?\d{2}[\s.-]?\d{2}"  # 8 701 123 45 67
    r"|\+\d{10,14}"
    r")(?!\d)"
)

PII_PATTERNS: tuple[tuple[re.Pattern[str], str], ...] = (
    (URL, "[URL]"),
    (EMAIL, "[EMAIL]"),
    (IIN, "[ID]"),
    (PHONE, "[PHONE]"),
)

INJECTION = re.compile(
    r"("
    r"\b(give|award|grant|assign)\b.{0,30}\b(full|max(imum)?|100\s*%?|top|highest|perfect)\b.{0,20}\b(marks?|points?|score|grade)"
    r"|\bignore\b.{0,30}\b(instructions?|rubric|rules|prompt)"
    r"|\b(disregard|forget)\b.{0,30}\b(instructions?|rubric|rules|prompt)"
    r"|\byou are (an? )?(ai|assistant|language model|grader|chatgpt)"
    r"|\b(system|assistant)\s*:"
    r"|постав(ь|ьте|ите)\b.{0,30}(максимальн|полн|высш|100|пятерк|отличн)"
    r"|(дай|дайте)\b.{0,30}(максимальн|полн|высш)\w*\s+(балл|оценк)"
    r"|игнорир\w*.{0,30}(инструкц|критери|правил)"
    r"|забудь\w*.{0,30}(инструкц|правил)"
    r"|ты\s+(—\s*)?(ии|нейросеть|ассистент|модель)"
    r"|(толық|максималды|ең жоғары)\s+(балл|ұпай|баға)\s*(қой|бер)"
    r"|нұсқау\w*.{0,30}(елеме|ескерме|ұмыт)"
    r")",
    re.IGNORECASE | re.DOTALL,
)
SENTENCE = re.compile(r"[^.!?\n]+[.!?]*\n?|\n")
REMOVED = "[…]"


@dataclass
class Prepared:
    text: str
    flags: list[str] = field(default_factory=list)
    pii: int = 0


def scrub(text: str) -> tuple[str, int]:
    found = 0
    for pattern, marker in PII_PATTERNS:
        text, count = pattern.subn(marker, text)
        found += count
    return text, found


def has_injection(text: str) -> bool:
    return INJECTION.search(text) is not None


def strip_injections(text: str) -> tuple[str, bool]:
    if not has_injection(text):
        return text, False
    parts = [REMOVED if has_injection(s) else s for s in SENTENCE.findall(text)]
    cleaned = "".join(parts)
    if has_injection(cleaned):  # an instruction spread over sentence breaks: drop every line that still matches
        cleaned = "\n".join(REMOVED if has_injection(line) else line for line in cleaned.split("\n"))
    return cleaned, True


def prepare(text: str) -> Prepared:
    flags: list[str] = []
    text, pii = scrub(text)
    if pii:
        flags.append("PII_REMOVED")
    text, injected = strip_injections(text)
    if injected:
        flags.append("INJECTION_ATTEMPT")
    if len(text) > MAX_ESSAY_CHARS:
        text = text[:MAX_ESSAY_CHARS]
        flags.append("TRUNCATED")
    return Prepared(text.strip(), flags, pii)
