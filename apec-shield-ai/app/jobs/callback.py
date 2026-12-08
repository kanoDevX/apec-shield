"""Signed callbacks to the API (spec §12.3): fixed URL from config, retried 5× with exponential back-off and jitter.

Every attempt is signed anew (fresh timestamp and nonce: the API rejects a replayed nonce). When all attempts fail,
the result stays available through `GET /v1/jobs/{jobId}` until the TTL ends, so the API can still poll it.
"""

from __future__ import annotations

import httpx
import orjson
from tenacity import AsyncRetrying, RetryError, retry_if_exception_type, stop_after_attempt, wait_exponential_jitter

from app.config import Settings
from app.jobs.model import Job
from app.logging import get_logger
from app.outbound import OutboundHostNotAllowedError
from app.security.hmac import sign_headers

log = get_logger("callback")

RETRYABLE_STATUS = {408, 425, 429, 500, 502, 503, 504}


class _RetryableCallbackError(Exception):
    def __init__(self, status: int | None) -> None:
        super().__init__(str(status))
        self.status = status


class CallbackClient:
    def __init__(
        self,
        settings: Settings,
        http: httpx.AsyncClient,
        *,
        attempts: int = 5,
        initial_wait: float = 1.0,
        max_wait: float = 30.0,
    ) -> None:
        self._url = settings.api_callback_url
        self._path = settings.callback_path
        self._key_id = settings.api_callback_key_id
        self._secret = settings.api_callback_secret
        self._http = http
        self._attempts = attempts
        self._initial_wait = initial_wait
        self._max_wait = max_wait

    async def send(self, job: Job) -> bool:
        body = orjson.dumps(job.envelope())
        try:
            async for attempt in AsyncRetrying(
                stop=stop_after_attempt(self._attempts),
                wait=wait_exponential_jitter(multiplier=self._initial_wait, max=self._max_wait),
                retry=retry_if_exception_type(_RetryableCallbackError),
                reraise=False,
            ):
                with attempt:
                    status = await self._post(body)
                    if status in RETRYABLE_STATUS:
                        raise _RetryableCallbackError(status)
                    if status >= 300:
                        log.warning("callback.rejected", job_id=str(job.job_id), status_code=status)
                        return False
                    log.info("callback.delivered", job_id=str(job.job_id), attempt=attempt.retry_state.attempt_number)
                    return True
        except RetryError as error:
            last = error.last_attempt.exception()
            last_status = last.status if isinstance(last, _RetryableCallbackError) else None
            log.warning("callback.gave_up", job_id=str(job.job_id), attempts=self._attempts, last_status=last_status)
        except OutboundHostNotAllowedError:
            log.error("callback.host_not_allowed", job_id=str(job.job_id))
        return False

    async def _post(self, body: bytes) -> int:
        headers = sign_headers(self._key_id, self._secret.get_secret_value(), "POST", self._path, body)
        headers["Content-Type"] = "application/json"
        try:
            response = await self._http.post(self._url, content=body, headers=headers)
        except httpx.TransportError as error:
            raise _RetryableCallbackError(None) from error
        await response.aclose()  # the answer body is not needed (and never logged)
        return response.status_code
