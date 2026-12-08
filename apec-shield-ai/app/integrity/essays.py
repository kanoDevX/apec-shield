"""Local essay similarity (AI prompt 04 §2). Essay text never leaves this process: it is not logged and never sent
to OpenRouter.

Similarity of two essays answering the same question = 0.6 × cosine of character 3–5-gram vectors (sublinear TF)
+ 0.4 × rapidfuzz token-set ratio. N-grams found in most essays of a question (≥ 80 % of ≥ 5 essays) are treated as
the question prompt copied by everyone and get no weight (the "IDF" step). A full smooth IDF is not used: over a
handful of essays it down-weights exactly the shared text this check looks for (calibration in
`docs/INTEGRITY_MODEL.md`).
"""

from __future__ import annotations

import math
import re
import unicodedata
import zlib
from collections import Counter

import numpy as np
from rapidfuzz import fuzz, process

NGRAMS = (3, 4, 5)
DIMENSIONS = 2**15
MAX_ESSAYS = 500
COSINE_WEIGHT = 0.6
_PUNCT = re.compile(r"[^\w\s]", re.UNICODE)
_SPACES = re.compile(r"\s+")


def normalise(text: str) -> str:
    text = unicodedata.normalize("NFC", text).lower()
    return _SPACES.sub(" ", _PUNCT.sub(" ", text)).strip()


def word_count(text: str) -> int:
    return len(normalise(text).split())


def _grams(text: str) -> Counter[str]:
    padded = f" {text} "
    return Counter(padded[i : i + n] for n in NGRAMS for i in range(len(padded) - n + 1))


def _bucket(gram: str) -> int:
    return zlib.crc32(gram.encode("utf-8")) & (DIMENSIONS - 1)


def similarity_matrix(texts: list[str], common_share: float = 0.8) -> np.ndarray:
    """Pairwise similarity (0–1) of the essays of one question (at most MAX_ESSAYS; the caller limits)."""
    normalised = [normalise(t) for t in texts]
    grams = [_grams(t) for t in normalised]
    count = len(texts)
    df: Counter[str] = Counter()
    for g in grams:
        df.update(g.keys())
    common = {gram for gram, n in df.items() if count >= 5 and n / count >= common_share}
    # Feature hashing keeps memory at count × 2^15 floats whatever the vocabulary size.
    matrix = np.zeros((count, DIMENSIONS), dtype=np.float32)
    for row, g in enumerate(grams):
        for gram, tf in g.items():
            if gram not in common:
                matrix[row, _bucket(gram)] += 1 + math.log(tf)
    norms = np.linalg.norm(matrix, axis=1)
    norms[norms == 0] = 1
    matrix /= norms[:, None]
    cosine = np.clip(matrix @ matrix.T, 0, 1)
    tokens = process.cdist(normalised, normalised, scorer=fuzz.token_set_ratio, dtype=np.float32) / 100
    result = COSINE_WEIGHT * cosine + (1 - COSINE_WEIGHT) * tokens
    np.fill_diagonal(result, 0)
    return np.asarray(result, dtype=np.float64)
