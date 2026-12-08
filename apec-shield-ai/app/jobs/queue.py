"""Job registry (idempotent by the API's jobId, TTL purge) and the asyncio worker pool (AI prompt 01 §4)."""

from __future__ import annotations

import asyncio
import time
from collections.abc import Awaitable, Callable
from dataclasses import dataclass
from uuid import UUID

from app.jobs.contracts import JobType
from app.jobs.model import ErrorCode, Job, JobError, JobOutcome, JobPayload, JobStatus
from app.llm.errors import LlmQuotaExceededError, LlmUnavailableError
from app.logging import get_logger

log = get_logger("jobs")

JobHandler = Callable[[Job], Awaitable[JobOutcome]]
CallbackSender = Callable[[Job], Awaitable[bool]]


class QueueFullError(RuntimeError):
    """The queue is at capacity: the API retries later (503)."""


class JobTypeConflictError(RuntimeError):
    """The jobId is already registered for another job type."""


@dataclass(frozen=True)
class Submission:
    job: Job
    created: bool


class JobRegistry:
    def __init__(self, ttl_seconds: float, clock: Callable[[], float] = time.monotonic) -> None:
        self._jobs: dict[UUID, Job] = {}
        self._ttl = ttl_seconds
        self._clock = clock

    def now(self) -> float:
        return self._clock()

    def get(self, job_id: UUID) -> Job | None:
        return self._jobs.get(job_id)

    def add_or_get(self, job_id: UUID, job_type: JobType, payload: JobPayload) -> Submission:
        existing = self._jobs.get(job_id)
        if existing is not None:
            if existing.type != job_type:
                raise JobTypeConflictError(str(job_id))
            return Submission(existing, created=False)
        job = Job(job_id=job_id, type=job_type, payload=payload, created_at=self._clock())
        self._jobs[job_id] = job
        return Submission(job, created=True)

    def remove(self, job_id: UUID) -> None:
        self._jobs.pop(job_id, None)

    def purge_expired(self) -> int:
        now = self._clock()
        expired = [
            job_id
            for job_id, job in self._jobs.items()
            if (job.finished_at or job.created_at) + self._ttl <= now and (job.is_finished or job.created_at + 2 * self._ttl <= now)
        ]
        for job_id in expired:
            self._jobs[job_id].release_payload()
            del self._jobs[job_id]
        return len(expired)

    def __len__(self) -> int:
        return len(self._jobs)


class JobQueue:
    """Bounded queue with `workers` consumer tasks. Each job runs under the whole-job timeout."""

    def __init__(
        self,
        registry: JobRegistry,
        handlers: dict[JobType, JobHandler],
        send_callback: CallbackSender,
        *,
        workers: int,
        capacity: int,
        job_timeout_seconds: float,
    ) -> None:
        self._registry = registry
        self._handlers = handlers
        self._send_callback = send_callback
        self._workers = workers
        self._timeout = job_timeout_seconds
        self._queue: asyncio.Queue[Job] = asyncio.Queue(maxsize=capacity)
        self._tasks: list[asyncio.Task[None]] = []
        self._purger: asyncio.Task[None] | None = None

    @property
    def depth(self) -> int:
        return self._queue.qsize()

    def submit(self, job_id: UUID, job_type: JobType, payload: JobPayload) -> Submission:
        if self._queue.full() and self._registry.get(job_id) is None:
            raise QueueFullError
        submission = self._registry.add_or_get(job_id, job_type, payload)
        if submission.created:
            self._queue.put_nowait(submission.job)
            log.info("job.queued", job_id=str(job_id), job_type=job_type.value, queue_depth=self.depth)
        else:
            payload.file_bytes = None  # the duplicate's copy is not needed
            log.info("job.duplicate", job_id=str(job_id), job_type=job_type.value, status=submission.job.status.value)
        return submission

    async def start(self, purge_interval_seconds: float = 60) -> None:
        self._tasks = [asyncio.create_task(self._work(i), name=f"ai-worker-{i}") for i in range(self._workers)]
        self._purger = asyncio.create_task(self._purge_loop(purge_interval_seconds), name="ai-job-purger")

    async def stop(self) -> None:
        for task in [*self._tasks, *([self._purger] if self._purger else [])]:
            task.cancel()
        await asyncio.gather(*self._tasks, *([self._purger] if self._purger else []), return_exceptions=True)
        self._tasks.clear()

    async def join(self) -> None:
        """Waits until every queued job has been processed (tests)."""
        await self._queue.join()

    async def _purge_loop(self, interval: float) -> None:
        while True:
            await asyncio.sleep(interval)
            removed = self._registry.purge_expired()
            if removed:
                log.info("jobs.purged", count=removed)

    async def _work(self, index: int) -> None:
        while True:
            job = await self._queue.get()
            try:
                await self.process(job)
            except asyncio.CancelledError:
                raise
            except Exception as error:  # noqa: BLE001 — never let one job kill the worker
                log.error("job.worker_error", job_id=str(job.job_id), exception_type=type(error).__name__, worker=index)
            finally:
                self._queue.task_done()

    async def process(self, job: Job) -> None:
        job.status = JobStatus.PROCESSING
        started = time.monotonic()
        log.info("job.started", job_id=str(job.job_id), job_type=job.type.value)
        try:
            handler = self._handlers.get(job.type)
            if handler is None:
                raise JobError(ErrorCode.INTERNAL, "This job type is not available yet.")
            outcome = await asyncio.wait_for(handler(job), timeout=self._timeout)
            job.result, job.model_used, job.status = outcome.result, outcome.model_used, JobStatus.COMPLETED
        except JobError as error:
            job.error, job.status = error, JobStatus.FAILED
        except TimeoutError:
            job.error, job.status = JobError(ErrorCode.TIMEOUT), JobStatus.FAILED
        except LlmQuotaExceededError:
            job.error, job.status = JobError(ErrorCode.LLM_QUOTA_EXCEEDED), JobStatus.FAILED
        except LlmUnavailableError:
            job.error, job.status = JobError(ErrorCode.LLM_UNAVAILABLE), JobStatus.FAILED
        except Exception as error:  # noqa: BLE001 — any bug becomes INTERNAL, never a crash
            log.error("job.unexpected_error", job_id=str(job.job_id), exception_type=type(error).__name__)
            job.error, job.status = JobError(ErrorCode.INTERNAL), JobStatus.FAILED
        finally:
            job.release_payload()
            job.duration_ms = int((time.monotonic() - started) * 1000)
            job.finished_at = self._registry.now()

        log.info(
            "job.finished",
            job_id=str(job.job_id),
            job_type=job.type.value,
            status=job.status.value,
            error_code=job.error.code.value if job.error else None,
            model=job.model_used,
            duration_ms=job.duration_ms,
        )
        job.callback_delivered = await self._send_callback(job)
