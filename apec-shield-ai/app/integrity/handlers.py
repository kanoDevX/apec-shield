"""Attempt- and cohort-analysis jobs (spec §12.5, §12.6). The numbers are computed deterministically; the LLM only
phrases the summary and is optional (`INTEGRITY_LLM_SUMMARY`). The result is validated against the contract before
the callback."""

from __future__ import annotations

import asyncio
from typing import Any, Literal

from pydantic import BaseModel, ConfigDict, Field
from pydantic.alias_generators import to_camel

from app.integrity.attempt import analyse_attempt
from app.integrity.cohort import analyse_cohort
from app.integrity.model import DEFAULT, Level, Thresholds
from app.integrity.summary import attempt_template, cohort_template, llm_summary
from app.jobs.contracts import AttemptAnalysisRequest, CohortAnalysisRequest
from app.jobs.model import Job, JobOutcome
from app.llm.client import LlmClient
from app.logging import get_logger

log = get_logger("integrity")

Evidence = dict[str, int | float | bool | str | None]


class _Result(BaseModel):
    model_config = ConfigDict(alias_generator=to_camel, populate_by_name=True, extra="forbid")


class SignalResult(_Result):
    code: str = Field(pattern=r"^[A-Z][A-Z0-9_]{1,63}$")
    severity: Literal["Low", "Medium", "High"]
    weight: int = Field(ge=0, le=100)
    question_refs: list[str] | None = Field(default=None, max_length=50)
    evidence: Evidence = Field(max_length=20)


class AttemptResult(_Result):
    risk_score: int = Field(ge=0, le=100)
    risk_level: Literal["Low", "Medium", "High"]
    signals: list[SignalResult] = Field(max_length=50)
    summary: str = Field(min_length=1, max_length=2000)
    summary_source: Literal["llm", "template"]


class PairResult(_Result):
    attempt_ref_a: str
    attempt_ref_b: str
    level: Literal["Low", "Medium", "High"]
    shared_wrong_answers: int = Field(ge=0)
    shared_wrong_rate: float = Field(ge=0, le=1)
    answer_sync_score: float = Field(ge=0, le=1)
    essay_similarity: float | None = Field(default=None, ge=0, le=1)
    evidence: Evidence = Field(max_length=20)


class CohortResult(_Result):
    pairs: list[PairResult] = Field(max_length=5000)
    summary: str = Field(min_length=1, max_length=2000)
    summary_source: Literal["llm", "template"]


def _validated(model: type[_Result], body: dict[str, Any]) -> dict[str, Any]:
    return model.model_validate(body).model_dump(by_alias=True, exclude_none=True, mode="json")


class AttemptAnalysisHandler:
    def __init__(self, llm: LlmClient | None, thresholds: Thresholds = DEFAULT) -> None:
        self._llm = llm
        self._thresholds = thresholds

    async def __call__(self, job: Job) -> JobOutcome:
        assert job.payload is not None
        request = job.payload.request
        assert isinstance(request, AttemptAnalysisRequest)
        findings = await asyncio.to_thread(analyse_attempt, request, self._thresholds)
        template = attempt_template(findings.signals, findings.score, findings.level, request.language, findings.small_cohort)
        facts = {
            "riskScore": findings.score,
            "riskLevel": findings.level.value,
            "smallCohort": findings.small_cohort,
            "signals": [{k: v for k, v in s.as_json().items() if k != "questionRefs"} for s in findings.signals[:10]],
        }
        llm = self._llm if findings.signals else None  # nothing to explain: the template says so
        summary, source, model = await llm_summary(llm, facts, request.language, template)
        result = {
            "riskScore": findings.score,
            "riskLevel": findings.level.value,
            "signals": [s.as_json() for s in findings.signals],
            "summary": summary,
            "summarySource": source,
        }
        log.info("integrity.attempt", job_id=str(request.job_id), risk_score=findings.score, signals=len(findings.signals), summary_source=source)
        return JobOutcome(_validated(AttemptResult, result), model)


class CohortAnalysisHandler:
    def __init__(self, llm: LlmClient | None, thresholds: Thresholds = DEFAULT) -> None:
        self._llm = llm
        self._thresholds = thresholds

    async def __call__(self, job: Job) -> JobOutcome:
        assert job.payload is not None
        request = job.payload.request
        assert isinstance(request, CohortAnalysisRequest)
        pairs = await asyncio.to_thread(analyse_cohort, request, self._thresholds)
        template = cohort_template(pairs, request.language)
        # Only counts and numbers: no attempt refs, answer tokens or essay text ever reach the model.
        facts = {
            "attempts": len(request.attempts),
            "pairsHigh": sum(1 for p in pairs if p.level == Level.HIGH),
            "pairsMedium": sum(1 for p in pairs if p.level == Level.MEDIUM),
            "pairsLow": sum(1 for p in pairs if p.level == Level.LOW),
            "strongestPairs": [p.evidence for p in pairs[:3]],
        }
        llm = self._llm if pairs else None
        summary, source, model = await llm_summary(llm, facts, request.language, template)
        result = {"pairs": [p.as_json() for p in pairs], "summary": summary, "summarySource": source}
        log.info("integrity.cohort", job_id=str(request.job_id), attempts=len(request.attempts), pairs=len(pairs), summary_source=source)
        return JobOutcome(_validated(CohortResult, result), model)
