"""What a translation must never change (AI prompt 06 §2), checked deterministically per text segment:
placeholders `{var}` and blanks `[[b1]]`, numbers, Latin formula/unit tokens such as H2S or psi/ft, plain text (no
HTML). Option count and order cannot change: options travel as numbered segments and are put back by index."""

from __future__ import annotations

import re
from collections import Counter

PLACEHOLDER = re.compile(r"\{[A-Za-z_][A-Za-z0-9_]{0,15}\}")
BLANK = re.compile(r"\[\[[A-Za-z0-9_]{1,20}\]\]")
NUMBER = re.compile(r"(?<![\w.,])[-−]?\d+(?:[.,]\d+)?(?:[eE][-+]?\d+)?")
# Latin tokens with a digit or an operator inside: chemical formulas (H2S, CO2), units (psi/ft, g/cm3), expressions.
FORMULA_TOKEN = re.compile(r"\b(?=[A-Za-z0-9/^*=+]*[A-Za-z])(?=[A-Za-z0-9/^*=+]*[0-9/^*=+])[A-Za-z0-9/^*=+]{2,}\b")
HTML = re.compile(r"</?[A-Za-z][^>]*>")


def numbers(text: str) -> Counter[str]:
    return Counter(n.replace(",", ".").replace("−", "-").lstrip("+") for n in NUMBER.findall(_without_markers(text)))


def _without_markers(text: str) -> str:
    return BLANK.sub(" ", PLACEHOLDER.sub(" ", text))


def problems(source: str, target: str) -> list[str]:
    """Codes of broken invariants between a source segment and its translation (empty when it is safe)."""
    found = []
    if not target.strip():
        return ["TRANSLATION_EMPTY"]
    if Counter(PLACEHOLDER.findall(source)) != Counter(PLACEHOLDER.findall(target)):
        found.append("PLACEHOLDERS_CHANGED")
    if Counter(BLANK.findall(source)) != Counter(BLANK.findall(target)):
        found.append("BLANKS_CHANGED")
    if numbers(source) != numbers(target):
        found.append("NUMBERS_CHANGED")
    if not Counter(FORMULA_TOKEN.findall(_without_markers(source))) <= Counter(FORMULA_TOKEN.findall(_without_markers(target))):
        found.append("FORMULA_CHANGED")
    if HTML.search(target) and not HTML.search(source):
        found.append("HTML_IN_TRANSLATION")
    return found
