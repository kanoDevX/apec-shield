"""Cohort-level collusion signals between attempts of one test (AI prompt 04 §2, spec §12.6).

- Shared rare wrong answers: pairs choosing the same *rare wrong* answer token (one picked by at most 20 % of the
  class on that question) far more often than chance. Chance per question is Σ p(t)² over the rare wrong tokens t (two
  students picking t independently); the count is compared with a Poisson distribution of that mean. Popular wrong
  answers (a common misconception) are reported but are no evidence.
- Answer synchronisation: common questions answered within ±10 s of each other. Chance per question is the share of
  all pairs of the class synced on it; the count is compared with a Poisson distribution of the summed chance, and the
  synced share must also reach 70 % of the common questions (classmates with the same pace drift in and out of
  sync; a follower stays in it).
- Essay similarity: local only (`essays.py`).

Pairwise work is vectorised with numpy (n × n per question), fine for the contract's 2 000 attempts.
"""

from __future__ import annotations

import math
from dataclasses import dataclass, field
from typing import Any

import numpy as np

from app.integrity.essays import MAX_ESSAYS, similarity_matrix, word_count
from app.integrity.model import DEFAULT, Level, Thresholds
from app.jobs.contracts import CohortAnalysisRequest

MAX_PAIRS = 5000
MIN_SYNC_COMMON = 5


@dataclass
class Pair:
    a: str
    b: str
    level: Level
    shared_wrong: int
    shared_wrong_rate: float
    sync_score: float
    essay_similarity: float | None
    evidence: dict[str, Any] = field(default_factory=dict)

    def as_json(self) -> dict[str, Any]:
        body: dict[str, Any] = {
            "attemptRefA": self.a,
            "attemptRefB": self.b,
            "level": self.level.value,
            "sharedWrongAnswers": self.shared_wrong,
            "sharedWrongRate": round(self.shared_wrong_rate, 3),
            "answerSyncScore": round(self.sync_score, 3),
            "evidence": self.evidence,
        }
        if self.essay_similarity is not None:
            body["essaySimilarity"] = round(self.essay_similarity, 3)
        return body


def poisson_tail(k: int, mean: float) -> float:
    """P(X ≥ k) for X ~ Poisson(mean)."""
    if k <= 0:
        return 1.0
    if mean <= 0:
        return 0.0
    term = math.exp(-mean)
    below = term
    for i in range(1, k):
        term *= mean / i
        below += term
    return max(0.0, 1.0 - below)


@dataclass
class _Matrices:
    refs: list[str]
    shared_wrong: np.ndarray  # same wrong token
    shared_rare: np.ndarray  # same rare wrong token
    expected: np.ndarray  # chance of the same rare wrong token, summed over common questions
    common: np.ndarray  # both answered
    synced: np.ndarray  # both answered within the sync window
    expected_synced: np.ndarray  # chance of that, summed over common questions


def _matrices(request: CohortAnalysisRequest, t: Thresholds) -> _Matrices:
    refs = [a.attempt_ref for a in request.attempts]
    n = len(refs)
    questions = sorted({answer.question_ref for a in request.attempts for answer in a.answers})
    column = {q: i for i, q in enumerate(questions)}
    tokens = np.full((n, len(questions)), -1, dtype=np.int64)
    wrong = np.zeros((n, len(questions)), dtype=bool)
    times = np.full((n, len(questions)), np.nan)
    token_ids: dict[str, int] = {}
    for row, attempt in enumerate(request.attempts):
        for answer in attempt.answers:
            col = column[answer.question_ref]
            tokens[row, col] = token_ids.setdefault(answer.answer_token, len(token_ids))
            wrong[row, col] = answer.is_correct is False
            times[row, col] = answer.answered_at_epoch_ms
    shared = np.zeros((n, n), dtype=np.int32)
    shared_rare = np.zeros((n, n), dtype=np.int32)
    expected = np.zeros((n, n))
    common = np.zeros((n, n), dtype=np.int32)
    synced = np.zeros((n, n), dtype=np.int32)
    expected_synced = np.zeros((n, n))
    for col in range(len(questions)):
        answered = tokens[:, col] >= 0
        total = int(answered.sum())
        if total < 2:
            continue
        both = np.outer(answered, answered)
        values, counts = np.unique(tokens[wrong[:, col], col], return_counts=True)
        shares = counts / total
        rare_tokens = values[shares <= t.rare_wrong_share]
        chance = float((shares[shares <= t.rare_wrong_share] ** 2).sum())
        rare = wrong[:, col] & np.isin(tokens[:, col], rare_tokens)
        common += both
        expected += both * chance
        same = tokens[:, col][:, None] == tokens[:, col][None, :]
        shared += np.outer(wrong[:, col], wrong[:, col]) & same
        shared_rare += np.outer(rare, rare) & same
        stamp = np.nan_to_num(times[:, col], nan=-1e18)
        close = both & (np.abs(stamp[:, None] - stamp[None, :]) <= t.sync_window_ms)
        np.fill_diagonal(close, False)
        synced += close
        expected_synced += both * (float(close.sum()) / (total * (total - 1)))
    for matrix in (shared, shared_rare, common, synced):
        np.fill_diagonal(matrix, 0)
    return _Matrices(refs, shared, shared_rare, expected, common, synced, expected_synced)


def _essay_similarity(request: CohortAnalysisRequest, refs: list[str], t: Thresholds) -> tuple[np.ndarray, np.ndarray]:
    """Max similarity per pair over questions, and the number of questions where the pair is flagged."""
    n = len(refs)
    index = {ref: i for i, ref in enumerate(refs)}
    best = np.full((n, n), np.nan)
    flagged = np.zeros((n, n), dtype=np.int32)
    by_question: dict[str, list[tuple[int, str]]] = {}
    for essay in request.essays:
        if essay.attempt_ref in index and word_count(essay.text) > t.essay_min_words:
            by_question.setdefault(essay.question_ref, []).append((index[essay.attempt_ref], essay.text))
    for essays in by_question.values():
        essays = essays[:MAX_ESSAYS]
        if len(essays) < 2:
            continue
        rows = np.array([i for i, _ in essays])
        matrix = similarity_matrix([text for _, text in essays], t.essay_common_share)
        current = best[np.ix_(rows, rows)]
        best[np.ix_(rows, rows)] = np.fmax(current, matrix)
        flagged[np.ix_(rows, rows)] += (matrix >= t.essay_flag).astype(np.int32)
    np.fill_diagonal(best, np.nan)
    return best, flagged


def analyse_cohort(request: CohortAnalysisRequest, thresholds: Thresholds = DEFAULT) -> list[Pair]:
    t = thresholds
    m = _matrices(request, t)
    n = len(m.refs)
    if n < 2:
        return []
    essays, essay_flags = _essay_similarity(request, m.refs, t)
    sync = np.divide(m.synced, m.common, out=np.zeros((n, n)), where=m.common > 0)
    upper = np.triu(np.ones((n, n), dtype=bool), k=1)
    pairs: list[Pair] = []
    candidates = upper & (
        (m.shared_rare >= t.shared_wrong_min) | (m.synced >= t.sync_min) | (np.nan_to_num(essays) >= t.essay_flag * 0.9)
    )
    for i, j in zip(*np.nonzero(candidates), strict=True):
        pair = _pair(m, i, j, sync[i, j], essays[i, j], int(essay_flags[i, j]), t)
        if pair is not None:
            pairs.append(pair)
    order = {Level.HIGH: 0, Level.MEDIUM: 1, Level.LOW: 2}
    pairs.sort(key=lambda p: (order[p.level], -p.shared_wrong, -(p.essay_similarity or 0), -p.sync_score))
    return pairs[:MAX_PAIRS]


def _pair(
    m: _Matrices, i: int, j: int, sync: float, essay: float, essay_flags: int, t: Thresholds
) -> Pair | None:
    shared, rare, common = int(m.shared_wrong[i, j]), int(m.shared_rare[i, j]), int(m.common[i, j])
    mean = float(m.expected[i, j])
    p_value = poisson_tail(rare, mean)
    shared_flag = rare >= t.shared_wrong_min and p_value < t.shared_wrong_p
    synced = int(m.synced[i, j])
    sync_p = poisson_tail(synced, float(m.expected_synced[i, j]))
    sync_flag = synced >= t.sync_min and common >= MIN_SYNC_COMMON and sync >= t.sync_share and sync_p < t.sync_p
    essay_value = None if math.isnan(essay) else float(essay)
    essay_flag = essay_value is not None and essay_value >= t.essay_flag
    flags = sum((shared_flag, sync_flag, essay_flag))
    if flags == 0:
        if not (rare >= t.shared_wrong_min and p_value < 0.01):
            return None
        level = Level.LOW
    elif (shared_flag and rare >= t.shared_wrong_high) or (essay_value or 0) >= t.essay_high or flags >= 2:
        level = Level.HIGH
    else:
        level = Level.MEDIUM
    evidence: dict[str, Any] = {
        "sharedWrong": shared,
        "sharedRareWrong": rare,
        "expectedRareShared": round(mean, 3),
        "pValue": float(f"{p_value:.2g}"),
        "commonAnswered": common,
        "syncedAnswers": synced,
        "expectedSynced": round(float(m.expected_synced[i, j]), 3),
        "syncPValue": float(f"{sync_p:.2g}"),
    }
    if essay_value is not None:
        evidence["essaySimilarity"] = round(essay_value, 3)
        evidence["similarEssays"] = essay_flags
    return Pair(m.refs[i], m.refs[j], level, shared, shared / common if common else 0.0, sync, essay_value, evidence)
