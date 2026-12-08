"""Terminology glossary for translations (`glossary.toml`). TOML instead of the YAML the prompt names: `tomllib` is in
the standard library, so the glossary adds no dependency."""

from __future__ import annotations

import re
import tomllib
from dataclasses import dataclass
from functools import cache
from pathlib import Path

GLOSSARY_FILE = Path(__file__).with_name("glossary.toml")
LANGUAGES = ("en", "ru", "kk")
_WORD = re.compile(r"[^\W\d_]+", re.UNICODE)


@dataclass(frozen=True)
class Term:
    forms: dict[str, str]

    def stems(self, language: str) -> tuple[str, ...]:
        return tuple(_stem(word) for word in _WORD.findall(self.forms[language].lower()))


def _stem(word: str) -> str:
    """A crude prefix stem that survives Russian case endings and Kazakh suffixes: ерітіндісі → ерітінді(сін)."""
    return word if len(word) <= 4 else word[: max(4, len(word) - 2)]


def _contains(stems: tuple[str, ...], words: list[str]) -> bool:
    return bool(stems) and all(any(w.startswith(stem) for w in words) for stem in stems)


@cache
def load(path: Path = GLOSSARY_FILE) -> tuple[Term, ...]:
    data = tomllib.loads(path.read_text(encoding="utf-8"))
    terms = []
    for entry in data.get("term", []):
        if all(isinstance(entry.get(language), str) and entry[language].strip() for language in LANGUAGES):
            terms.append(Term({language: entry[language].strip() for language in LANGUAGES}))
    return tuple(terms)


def terms_in(text: str, language: str, terms: tuple[Term, ...] | None = None) -> list[Term]:
    """Glossary terms that occur in `text`; a longer term hides the shorter one it contains (blowout preventer ⊃ blowout)."""
    words = _WORD.findall(text.lower())
    found = [t for t in (terms or load()) if _contains(t.stems(language), words)]
    return [t for t in found if not any(o is not t and _covers(o, t, language) for o in found)]


def _covers(longer: Term, shorter: Term, language: str) -> bool:
    a, b = longer.stems(language), shorter.stems(language)
    return len(a) > len(b) and all(any(x.startswith(y) for x in a) for y in b)


def has_term(text: str, term: Term, language: str) -> bool:
    return _contains(term.stems(language), _WORD.findall(text.lower()))
