"""Request models of the API ↔ AI contract (spec §12.4–§12.6), mirroring the .NET records exactly.

JSON is camelCase; unknown fields are rejected (`extra="forbid"`); optional fields may be missing because the API
omits nulls. Sizes are bounded so a request cannot exhaust memory. Refs are pseudonyms (`a_…`, `t_…`, `q_…`).
"""

from __future__ import annotations

import re
from decimal import Decimal
from enum import StrEnum
from typing import Annotated, Any, Literal
from uuid import UUID

from pydantic import AfterValidator, BaseModel, ConfigDict, Field
from pydantic.alias_generators import to_camel

Language = Literal["en", "ru", "kk"]
Ref = Annotated[str, Field(min_length=1, max_length=64, pattern=r"^[A-Za-z0-9_\-]+$")]
NonNegative = Annotated[int, Field(ge=0)]
Offset = Annotated[int, Field(ge=0, le=7 * 24 * 3600 * 1000)]

_FILE_NAME = re.compile(r"^[^\\/:*?\"<>|\x00-\x1f]{1,255}$")


def _safe_file_name(value: str) -> str:
    if not _FILE_NAME.match(value) or value in (".", "..") or value.startswith("."):
        raise ValueError("invalid file name")
    return value


class ContractModel(BaseModel):
    model_config = ConfigDict(alias_generator=to_camel, populate_by_name=True, extra="forbid", frozen=True, str_max_length=100_000)


class JobType(StrEnum):
    QUESTION_IMPORT = "QuestionImport"
    ATTEMPT_ANALYSIS = "AttemptAnalysis"
    COHORT_ANALYSIS = "CohortAnalysis"
    QUESTION_GENERATION = "QuestionGeneration"
    TRANSLATION = "Translation"
    CALCULATED_VARIANTS = "CalculatedVariants"
    QUALITY_REVIEW = "QualityReview"
    ESSAY_ASSIST = "EssayAssist"


class QuestionType(StrEnum):
    SINGLE_CHOICE = "SingleChoice"
    MULTIPLE_CHOICE = "MultipleChoice"
    TRUE_FALSE = "TrueFalse"
    SHORT_ANSWER = "ShortAnswer"
    NUMERIC = "Numeric"
    FILL_IN_THE_BLANKS = "FillInTheBlanks"
    MATCHING = "Matching"
    ORDERING = "Ordering"
    ESSAY = "Essay"
    CALCULATED = "Calculated"


class Difficulty(StrEnum):
    EASY = "Easy"
    MEDIUM = "Medium"
    HARD = "Hard"


class AttemptStatus(StrEnum):
    IN_PROGRESS = "InProgress"
    PAUSED = "Paused"
    SUBMITTED = "Submitted"
    AUTO_SUBMITTED_TIMEOUT = "AutoSubmittedTimeout"
    TERMINATED_VIOLATION = "TerminatedViolation"
    TERMINATED_CONNECTION_LOST = "TerminatedConnectionLost"
    TERMINATED_BY_TEACHER = "TerminatedByTeacher"
    RESUME_ALLOWED = "ResumeAllowed"
    VOIDED = "Voided"


class ViolationType(StrEnum):
    TAB_HIDDEN = "TabHidden"
    WINDOW_BLUR = "WindowBlur"
    FULLSCREEN_EXIT = "FullscreenExit"
    PAGE_UNLOAD = "PageUnload"
    MULTIPLE_SESSIONS = "MultipleSessions"
    HEARTBEAT_LOST = "HeartbeatLost"
    EXTENDED_DISPLAY = "ExtendedDisplay"
    BLOCKED_SHORTCUT = "BlockedShortcut"
    CLIPBOARD_ATTEMPT = "ClipboardAttempt"
    CLIENT_TAMPERING = "ClientTampering"
    DEV_TOOLS_SUSPECTED = "DevToolsSuspected"
    BRIEF_FOCUS_LOSS = "BriefFocusLoss"
    NETWORK_NOT_ALLOWED = "NetworkNotAllowed"
    NETWORK_CHANGED = "NetworkChanged"
    ANSWER_TOO_FAST = "AnswerTooFast"
    UNSERVED_QUESTION_ANSWER = "UnservedQuestionAnswer"
    CLOCK_DRIFT = "ClockDrift"


class ViolationAction(StrEnum):
    LOGGED = "Logged"
    WARNED = "Warned"
    TERMINATED = "Terminated"


# ---- §12.4 question import ---------------------------------------------------------------------------------------


class ImportMeta(ContractModel):
    job_id: UUID
    teacher_language: Language
    target_test_language: Language
    suggest_answers: bool = False
    default_points: Decimal = Field(default=Decimal(1), gt=0, le=1000)
    file_name: Annotated[str, AfterValidator(_safe_file_name)]


# ---- §12.5 attempt analysis --------------------------------------------------------------------------------------


class AnalysisQuestion(ContractModel):
    question_ref: Ref
    position: int = Field(ge=1, le=1000)
    type: QuestionType
    difficulty: Difficulty
    word_count: NonNegative
    option_count: NonNegative
    points: Decimal = Field(ge=0, le=1000)
    is_correct: bool | None = None
    points_awarded: Decimal | None = Field(default=None, ge=0, le=1000)
    total_time_ms: Offset
    visit_count: NonNegative
    answer_change_count: NonNegative
    first_viewed_offset_ms: Offset | None = None
    answered_offset_ms: Offset | None = None
    time_limit_ms: Offset | None = None


class AnalysisVisit(ContractModel):
    question_ref: Ref
    entered_offset_ms: Offset
    left_offset_ms: Offset | None = None


class AnalysisViolation(ContractModel):
    type: ViolationType
    offset_ms: Offset
    duration_ms: Annotated[int, Field(ge=0)] | None = None
    action: ViolationAction


class CohortQuestionStats(ContractModel):
    question_ref: Ref
    median_time_ms: NonNegative
    p25_time_ms: NonNegative
    p75_time_ms: NonNegative
    correct_rate: float = Field(ge=0, le=1)


class CohortBaseline(ContractModel):
    attempts_count: NonNegative
    per_question: list[CohortQuestionStats] = Field(max_length=1000)


class AttemptAnalysisRequest(ContractModel):
    job_id: UUID
    attempt_ref: Ref
    test_ref: Ref
    language: Language
    status: AttemptStatus
    duration_limit_seconds: NonNegative
    used_seconds: NonNegative
    questions: list[AnalysisQuestion] = Field(max_length=1000)
    visits: list[AnalysisVisit] = Field(max_length=50_000)
    violations: list[AnalysisViolation] = Field(max_length=10_000)
    cohort: CohortBaseline


# ---- §12.6 cohort analysis ---------------------------------------------------------------------------------------


class CohortAnswer(ContractModel):
    question_ref: Ref
    answer_token: Annotated[str, Field(min_length=1, max_length=128)]
    is_correct: bool | None = None
    answered_at_epoch_ms: NonNegative


class CohortAttempt(ContractModel):
    attempt_ref: Ref
    started_at_epoch_ms: NonNegative
    answers: list[CohortAnswer] = Field(max_length=1000)


class CohortEssay(ContractModel):
    attempt_ref: Ref
    question_ref: Ref
    text: Annotated[str, Field(max_length=50_000)]


class CohortAnalysisRequest(ContractModel):
    job_id: UUID
    test_ref: Ref
    language: Language
    attempts: list[CohortAttempt] = Field(max_length=2000)
    essays: list[CohortEssay] = Field(default_factory=list, max_length=20_000)


# ---- §13.3 F21 question generation (multipart: meta + lecture file) ------------------------------------------------


class DifficultyMix(ContractModel):
    """Shares in percent; they need not add up to 100 (they are normalised)."""

    easy: int = Field(ge=0, le=100)
    medium: int = Field(ge=0, le=100)
    hard: int = Field(ge=0, le=100)


class GenerationMeta(ContractModel):
    job_id: UUID
    language: Language
    count: int = Field(ge=1, le=50)
    types: list[QuestionType] = Field(min_length=1, max_length=10)
    difficulty_mix: DifficultyMix
    topic_hint: Annotated[str, Field(max_length=200)] | None = None
    file_name: Annotated[str, AfterValidator(_safe_file_name)]


# ---- F22 translation ------------------------------------------------------------------------------------------------


class TranslationQuestion(ContractModel):
    client_ref: Ref
    type: QuestionType
    text: Annotated[str, Field(min_length=1, max_length=5000)]
    options: list[Annotated[str, Field(max_length=1000)]] | None = Field(default=None, max_length=20)
    answer_key: dict[str, Any] | None = None
    explanation: Annotated[str, Field(max_length=2000)] | None = None


class TranslationRequest(ContractModel):
    job_id: UUID
    source_language: Language
    target_language: Language
    questions: list[TranslationQuestion] = Field(min_length=1, max_length=200)


# ---- F05 calculated variants ----------------------------------------------------------------------------------------


class CalculatedSource(ContractModel):
    question_ref: Ref
    text: Annotated[str, Field(min_length=1, max_length=5000)]
    value: Decimal
    tolerance: Decimal = Field(ge=0)
    unit: Annotated[str, Field(max_length=20)] | None = None
    explanation: Annotated[str, Field(max_length=2000)] | None = None


class CalculatedVariantsRequest(ContractModel):
    job_id: UUID
    language: Language
    source_question: CalculatedSource


# ---- F23 quality review ---------------------------------------------------------------------------------------------


class ReviewOption(ContractModel):
    text: Annotated[str, Field(max_length=1000)]
    is_correct: bool


class ReviewQuestion(ContractModel):
    question_ref: Ref
    position: int = Field(ge=1, le=1000)
    type: QuestionType
    text: Annotated[str, Field(min_length=1, max_length=5000)]
    points: Decimal = Field(ge=0, le=1000)
    difficulty: Difficulty
    options: list[ReviewOption] | None = Field(default=None, max_length=20)
    answer_key: dict[str, Any] | None = None
    explanation: Annotated[str, Field(max_length=2000)] | None = None


class ReviewItemStats(ContractModel):
    """Aggregates only (no student data): facility p, discrimination D, point-biserial, option counts in display order."""

    question_ref: Ref
    served: NonNegative
    answered: NonNegative
    difficulty: Decimal | None = Field(default=None, ge=0, le=1)
    discrimination: Decimal | None = Field(default=None, ge=-1, le=1)
    point_biserial: Decimal | None = Field(default=None, ge=-1, le=1)
    median_time_ms: NonNegative | None = None
    option_counts: list[NonNegative] | None = Field(default=None, max_length=20)


class QualityReviewRequest(ContractModel):
    job_id: UUID
    language: Language
    test_language: Language
    duration_minutes: int = Field(ge=0, le=600)
    questions: list[ReviewQuestion] = Field(min_length=1, max_length=1000)
    item_stats: list[ReviewItemStats] | None = Field(default=None, max_length=1000)
    shuffle_options: bool | None = None


# ---- F24 essay assist (enabled only by the Admin flag in the API; PII already scrubbed there) -------------------------


class EssayItem(ContractModel):
    essay_ref: Ref
    text: Annotated[str, Field(max_length=100_000)]


class EssayAnchor(ContractModel):
    """A teacher-graded example the model is calibrated with."""

    text: Annotated[str, Field(min_length=1, max_length=100_000)]
    points: Decimal = Field(ge=0, le=1000)


class EssayAssistRequest(ContractModel):
    job_id: UUID
    language: Language
    question: Annotated[str, Field(min_length=1, max_length=5000)]
    rubric: Annotated[str, Field(max_length=5000)] | None = None
    max_points: Decimal = Field(gt=0, le=1000)
    essays: list[EssayItem] = Field(min_length=1, max_length=100)
    anchors: list[EssayAnchor] | None = Field(default=None, max_length=2)
