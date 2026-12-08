"""Thresholds and result types of the integrity analysis (AI prompt 04). All numbers are tunable; the values below
are the calibrated defaults documented in `docs/INTEGRITY_MODEL.md`."""

from __future__ import annotations

from dataclasses import dataclass, field
from enum import StrEnum
from typing import Any


class Level(StrEnum):
    LOW = "Low"
    MEDIUM = "Medium"
    HIGH = "High"


@dataclass(frozen=True)
class Thresholds:
    # expected reading time
    read_ms_per_word: float = 250
    read_ms_per_option: float = 1500
    min_cohort: int = 5  # below this only absolute thresholds are used and the score is capped below High
    # FAST_CORRECT_HARD
    fast_cohort_ratio: float = 0.25
    fast_absolute_ratio: float = 0.4  # small cohort: time < 0.4 × expected reading time
    hard_correct_rate: float = 0.4
    fast_weight: int = 25
    fast_weight_cap: int = 40
    # FAST_ANSWERS_OVERALL
    fast_overall_share: float = 0.4
    fast_overall_min_answered: int = 5
    fast_overall_weight: int = 15
    # PERFECT_SCORE_FAST
    perfect_score: float = 0.9
    perfect_cohort_ratio: float = 0.35
    perfect_absolute_ratio: float = 0.5
    perfect_weight: int = 20
    # IDLE_THEN_CORRECT
    idle_median_factor: float = 3.0
    idle_min_count: int = 2
    idle_weight: int = 15
    idle_weight_cap: int = 30  # +5 per pause beyond the minimum
    # UNIFORM_TIMING
    uniform_cv: float = 0.15
    uniform_min_questions: int = 10
    uniform_weight: int = 10
    uniform_strong_cv: float = 0.08
    uniform_strong_weight: int = 20
    # ANSWER_CHANGES_TO_CORRECT
    changes_min_questions: int = 3
    changes_weight: int = 10
    # SKIP_PATTERN
    skip_glance_ms: int = 2000
    skip_min_count: int = 3
    skip_weight: int = 10
    # violations
    violations_weight: int = 30
    focus_losses_min: int = 3
    focus_cluster_window_ms: int = 30_000
    focus_weight: int = 5
    focus_weight_max: int = 15
    network_weight: int = 5
    # score
    severity_factor: float = 1.0
    medium_from: int = 30
    high_from: int = 60
    # cohort collusion
    rare_wrong_share: float = 0.2  # a wrong token picked by ≤ 20 % of the class on that question is rare
    shared_wrong_min: int = 3
    shared_wrong_high: int = 6
    shared_wrong_p: float = 0.001
    sync_window_ms: int = 10_000
    sync_min: int = 5
    sync_share: float = 0.7  # synced on at least 70 % of the common questions
    sync_p: float = 0.0001  # Poisson tail against the class's own sync rate per question
    essay_min_words: int = 30
    essay_flag: float = 0.85
    essay_high: float = 0.92
    essay_common_share: float = 0.8  # n-grams in ≥ 80 % of a question's essays (≥ 5 essays) are prompt text


DEFAULT = Thresholds()


@dataclass
class Signal:
    code: str
    weight: int
    evidence: dict[str, Any]
    question_refs: list[str] = field(default_factory=list)
    severity: Level | None = None

    def as_json(self) -> dict[str, Any]:
        body: dict[str, Any] = {
            "code": self.code,
            "severity": (self.severity or severity_of(self.weight)).value,
            "weight": self.weight,
            "evidence": self.evidence,
        }
        if self.question_refs:
            body["questionRefs"] = self.question_refs[:50]
        return body


def severity_of(weight: int) -> Level:
    return Level.HIGH if weight >= 25 else Level.MEDIUM if weight >= 10 else Level.LOW


def level_of(score: int, thresholds: Thresholds = DEFAULT) -> Level:
    return Level.HIGH if score >= thresholds.high_from else Level.MEDIUM if score >= thresholds.medium_from else Level.LOW
