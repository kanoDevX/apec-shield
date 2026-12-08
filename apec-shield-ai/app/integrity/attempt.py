"""Attempt-level integrity signals and the risk score (AI prompt 04 §1, spec §12.5).

Deterministic and explainable: every signal carries the numbers behind it (ms, rates, counts). The output is a hint
for the teacher, never a verdict.
"""

from __future__ import annotations

import math
import statistics
from dataclasses import dataclass

from app.integrity.model import DEFAULT, Level, Signal, Thresholds, level_of
from app.jobs.contracts import (
    AnalysisQuestion,
    AttemptAnalysisRequest,
    AttemptStatus,
    CohortQuestionStats,
    Difficulty,
    ViolationAction,
    ViolationType,
)

Z_P90 = 1.2816
IQR_TO_SIGMA = 1.349


@dataclass(frozen=True)
class AttemptFindings:
    score: int
    level: Level
    signals: list[Signal]
    small_cohort: bool


class _Context:
    def __init__(self, request: AttemptAnalysisRequest, thresholds: Thresholds) -> None:
        self.request = request
        self.t = thresholds
        self.stats: dict[str, CohortQuestionStats] = {s.question_ref: s for s in request.cohort.per_question}
        self.small = request.cohort.attempts_count < thresholds.min_cohort
        self.questions = sorted(request.questions, key=lambda q: q.position)

    def expected_read(self, q: AnalysisQuestion) -> float:
        return self.t.read_ms_per_word * q.word_count + self.t.read_ms_per_option * q.option_count

    def cohort(self, q: AnalysisQuestion) -> CohortQuestionStats | None:
        stats = self.stats.get(q.question_ref)
        return None if self.small or stats is None or stats.median_time_ms <= 0 else stats

    def is_hard(self, q: AnalysisQuestion) -> bool:
        stats = self.cohort(q)
        return q.difficulty == Difficulty.HARD or (stats is not None and stats.correct_rate < self.t.hard_correct_rate)

    @staticmethod
    def answered(q: AnalysisQuestion) -> bool:
        return q.answered_offset_ms is not None or q.is_correct is not None

    def p90(self, stats: CohortQuestionStats) -> float:
        """p90 of a log-normal fitted to the cohort median and IQR."""
        if stats.p25_time_ms > 0 and stats.p75_time_ms > stats.p25_time_ms:
            sigma = (math.log(stats.p75_time_ms) - math.log(stats.p25_time_ms)) / IQR_TO_SIGMA
        else:
            sigma = 0.5
        return math.exp(math.log(stats.median_time_ms) + Z_P90 * sigma)


def analyse_attempt(request: AttemptAnalysisRequest, thresholds: Thresholds = DEFAULT) -> AttemptFindings:
    ctx = _Context(request, thresholds)
    detectors = (
        _fast_correct_hard,
        _fast_answers_overall,
        _perfect_score_fast,
        _idle_then_correct,
        _uniform_timing,
        _answer_changes_to_correct,
        _skip_pattern,
        _violations_present,
        _brief_focus_losses,
        _network_changed,
    )
    signals = [signal for detect in detectors if (signal := detect(ctx)) is not None]
    signals.sort(key=lambda s: (-s.weight, s.code))
    total = sum(s.weight for s in signals) * thresholds.severity_factor
    score = min(100, round(total))
    violations = any(s.code == "VIOLATIONS_PRESENT" for s in signals)
    if ctx.small and not violations:
        score = min(score, thresholds.high_from - 1)  # a small class can never reach High on timing alone
    return AttemptFindings(score, level_of(score, thresholds), signals[:50], ctx.small)


# ----- detectors ------------------------------------------------------------------------------------------------------


def _fast_correct_hard(ctx: _Context) -> Signal | None:
    hits: list[tuple[AnalysisQuestion, float]] = []
    for q in ctx.questions:
        if q.is_correct is not True or not ctx.is_hard(q) or q.total_time_ms <= 0:
            continue
        read = ctx.expected_read(q)
        stats = ctx.cohort(q)
        if stats is not None:
            fast = q.total_time_ms < ctx.t.fast_cohort_ratio * stats.median_time_ms and q.total_time_ms < read
        else:
            fast = q.total_time_ms < ctx.t.fast_absolute_ratio * read
        if fast:
            hits.append((q, stats.median_time_ms if stats else read))
    if not hits:
        return None
    fastest, reference = min(hits, key=lambda h: h[0].total_time_ms)
    weight = min(ctx.t.fast_weight_cap, ctx.t.fast_weight + 5 * (len(hits) - 1))
    evidence: dict[str, object] = {
        "count": len(hits),
        "timeMs": fastest.total_time_ms,
        "expectedReadMs": round(ctx.expected_read(fastest)),
    }
    if ctx.small:
        evidence["absoluteOnly"] = True
    else:
        evidence["cohortMedianMs"] = round(reference)
    return Signal("FAST_CORRECT_HARD", weight, evidence, [q.question_ref for q, _ in hits])


def _fast_answers_overall(ctx: _Context) -> Signal | None:
    answered = [q for q in ctx.questions if ctx.answered(q) and q.total_time_ms > 0]
    if len(answered) < ctx.t.fast_overall_min_answered:
        return None
    fast = [q for q in answered if q.total_time_ms < ctx.expected_read(q)]
    share = len(fast) / len(answered)
    if share < ctx.t.fast_overall_share:
        return None
    return Signal(
        "FAST_ANSWERS_OVERALL",
        ctx.t.fast_overall_weight,
        {"fastCount": len(fast), "answeredCount": len(answered), "fastRate": round(share, 2)},
    )


def _score_rate(ctx: _Context) -> float | None:
    points = sum(float(q.points) for q in ctx.questions)
    if points <= 0:
        return None
    awarded = sum(float(q.points_awarded or 0) for q in ctx.questions)
    return awarded / points


def _perfect_score_fast(ctx: _Context) -> Signal | None:
    rate = _score_rate(ctx)
    if rate is None or rate < ctx.t.perfect_score:
        return None
    total = sum(q.total_time_ms for q in ctx.questions)
    if ctx.small:
        reference = sum(ctx.expected_read(q) for q in ctx.questions)
        ratio = ctx.t.perfect_absolute_ratio
        key = "expectedTotalMs"
    else:
        reference = sum(s.median_time_ms for q in ctx.questions if (s := ctx.cohort(q)) is not None)
        ratio = ctx.t.perfect_cohort_ratio
        key = "cohortMedianTotalMs"
    if reference <= 0 or total >= ratio * reference:
        return None
    return Signal(
        "PERFECT_SCORE_FAST",
        ctx.t.perfect_weight,
        {"scoreRate": round(rate, 2), "totalTimeMs": total, key: round(reference), "timeRatio": round(total / reference, 2)},
    )


def _idle_then_correct(ctx: _Context) -> Signal | None:
    hits = []
    for q in ctx.questions:
        stats = ctx.cohort(q)
        if stats is None or q.is_correct is not True or q.visit_count != 1 or not ctx.is_hard(q):
            continue
        if q.total_time_ms > ctx.p90(stats) and q.total_time_ms > ctx.t.idle_median_factor * stats.median_time_ms:
            hits.append((q, stats))
    if len(hits) < ctx.t.idle_min_count:
        return None
    longest, stats = max(hits, key=lambda h: h[0].total_time_ms)
    return Signal(
        "IDLE_THEN_CORRECT",
        min(ctx.t.idle_weight_cap, ctx.t.idle_weight + 5 * (len(hits) - ctx.t.idle_min_count)),
        {"count": len(hits), "longestMs": longest.total_time_ms, "cohortMedianMs": stats.median_time_ms},
        [q.question_ref for q, _ in hits],
    )


def _uniform_timing(ctx: _Context) -> Signal | None:
    times = [q.total_time_ms for q in ctx.questions if ctx.answered(q) and q.total_time_ms > 0]
    if len(times) < ctx.t.uniform_min_questions:
        return None
    mean = statistics.fmean(times)
    cv = statistics.pstdev(times) / mean if mean > 0 else 1.0
    if cv >= ctx.t.uniform_cv:
        return None
    weight = ctx.t.uniform_strong_weight if cv < ctx.t.uniform_strong_cv else ctx.t.uniform_weight
    return Signal("UNIFORM_TIMING", weight, {"questions": len(times), "meanMs": round(mean), "cv": round(cv, 3)})


def _answer_changes_to_correct(ctx: _Context) -> Signal | None:
    hits = [q for q in ctx.questions if q.answer_change_count > 0 and q.is_correct is True and ctx.is_hard(q)]
    if len(hits) < ctx.t.changes_min_questions:
        return None
    return Signal(
        "ANSWER_CHANGES_TO_CORRECT",
        ctx.t.changes_weight,
        {"questions": len(hits), "changes": sum(q.answer_change_count for q in hits)},
        [q.question_ref for q in hits],
    )


def _skip_pattern(ctx: _Context) -> Signal | None:
    visits: dict[str, list[tuple[int, int]]] = {}
    for visit in sorted(ctx.request.visits, key=lambda v: v.entered_offset_ms):
        if visit.left_offset_ms is not None and visit.left_offset_ms >= visit.entered_offset_ms:
            visits.setdefault(visit.question_ref, []).append((visit.entered_offset_ms, visit.left_offset_ms))
    by_ref = {q.question_ref: q for q in ctx.questions}
    hits = []
    for ref, spans in visits.items():
        q = by_ref.get(ref)
        if q is None or q.is_correct is not True or len(spans) < 2:
            continue
        first, last = spans[0], spans[-1]
        if first[1] - first[0] < ctx.t.skip_glance_ms and last[1] - last[0] < ctx.expected_read(q):
            hits.append(q)
    if len(hits) < ctx.t.skip_min_count:
        return None
    return Signal("SKIP_PATTERN", ctx.t.skip_weight, {"questions": len(hits)}, [q.question_ref for q in hits])


def _violations_present(ctx: _Context) -> Signal | None:
    terminating = [v for v in ctx.request.violations if v.action == ViolationAction.TERMINATED]
    if not terminating and ctx.request.status != AttemptStatus.TERMINATED_VIOLATION:
        return None
    first = min((v.offset_ms for v in terminating), default=None)
    evidence: dict[str, object] = {"terminatingCount": len(terminating), "terminated": ctx.request.status == AttemptStatus.TERMINATED_VIOLATION}
    if first is not None:
        evidence["firstOffsetMs"] = first
        evidence["type"] = terminating[0].type.value
    return Signal("VIOLATIONS_PRESENT", ctx.t.violations_weight, evidence, severity=Level.HIGH)


def _brief_focus_losses(ctx: _Context) -> Signal | None:
    losses = [v for v in ctx.request.violations if v.type == ViolationType.BRIEF_FOCUS_LOSS]
    if len(losses) < ctx.t.focus_losses_min:
        return None
    correct_at = [q.answered_offset_ms for q in ctx.questions if q.is_correct is True and q.answered_offset_ms is not None]
    window = ctx.t.focus_cluster_window_ms
    clustered = sum(1 for v in losses if any(0 <= t - v.offset_ms <= window for t in correct_at))
    weight = ctx.t.focus_weight + (5 if clustered >= 2 else 0) + (5 if clustered >= 4 else 0)
    return Signal(
        "BRIEF_FOCUS_LOSSES",
        min(weight, ctx.t.focus_weight_max),
        {"count": len(losses), "beforeCorrectAnswer": clustered, "totalDurationMs": sum(v.duration_ms or 0 for v in losses)},
    )


def _network_changed(ctx: _Context) -> Signal | None:
    changes = [v for v in ctx.request.violations if v.type == ViolationType.NETWORK_CHANGED]
    if not changes:
        return None
    return Signal("NETWORK_CHANGED", ctx.t.network_weight, {"count": len(changes), "firstOffsetMs": changes[0].offset_ms})
