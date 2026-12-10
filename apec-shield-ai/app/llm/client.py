"""OpenRouter chat-completions client with a model fallback chain and validated JSON output.

Flow per call: for each configured model in order → up to 3 HTTP tries on 429/5xx/timeout (exponential back-off
with jitter, honouring `Retry-After`) → parse and validate the answer with Pydantic → on invalid output one repair
retry on the same model → next model. Every HTTP request passes the shared rate limiter and the daily budget.

Nothing from prompts, documents or model output is logged: only model ids, status codes, counts and timings.
"""

from __future__ import annotations

import asyncio
import random
import re
import time
from collections import deque
from collections.abc import Awaitable, Callable, Sequence
from dataclasses import dataclass
from email.utils import parsedate_to_datetime
from typing import Any, Protocol

import httpx
import orjson
from pydantic import BaseModel, ValidationError
from tenacity import AsyncRetrying, RetryCallState, retry_if_exception_type, stop_after_attempt

from app.config import Settings
from app.llm.catalog import ModelCatalog, OutputMode
from app.llm.errors import LlmQuotaExceededError, LlmUnavailableError
from app.llm.limits import DailyBudget, Priority, RateLimiter
from app.llm.prompts import repair_instruction, schema_instruction
from app.llm.schema import strict_json_schema
from app.logging import get_logger

log = get_logger("llm")

Message = dict[str, Any]
Sleep = Callable[[float], Awaitable[None]]
Clock = Callable[[], float]

MAX_TRIES_PER_MODEL = 3
SLOW_REASONS = frozenset({"truncated", "timeout"})
MAX_OUTPUT_CHARS = 200_000
MAX_RETRY_AFTER_SECONDS = 60.0
_FENCE = re.compile(r"^\s*```(?:json)?\s*(.*?)\s*```\s*$", re.DOTALL | re.IGNORECASE)


@dataclass(frozen=True)
class LlmResult[T: BaseModel]:
    data: T
    model_used: str
    prompt_tokens: int
    completion_tokens: int
    attempts: int


class LlmClient(Protocol):
    async def complete_json[T: BaseModel](
        self,
        task: str,
        messages: Sequence[Message],
        schema: type[T],
        *,
        vision: bool = False,
        max_tokens: int = 4096,
        temperature: float = 0.1,
        priority: Priority = Priority.BACKGROUND,
        avoid_model: str | None = None,
    ) -> LlmResult[T]: ...

    def status(self) -> dict[str, Any]: ...


class _RetryableError(Exception):
    """429 (per-minute), 5xx or a transport timeout: try the same model again after a pause."""

    def __init__(self, reason: str, retry_after: float | None = None) -> None:
        super().__init__(reason)
        self.reason = reason
        self.retry_after = retry_after


class _NextModelError(Exception):
    """This model cannot serve the request (4xx, unsupported parameter, retries used up): try the next one."""

    def __init__(self, reason: str, attempts: int = 0) -> None:
        super().__init__(reason)
        self.reason = reason
        self.attempts = attempts


class _InvalidOutputError(Exception):
    def __init__(self, problems: list[str]) -> None:
        super().__init__("invalid model output")
        self.problems = problems


@dataclass(frozen=True)
class _Completion:
    content: str
    prompt_tokens: int
    completion_tokens: int
    finish_reason: str | None = None


def _retry_after(headers: httpx.Headers) -> float | None:
    value = headers.get("retry-after")
    if not value:
        return None
    try:
        seconds = float(value)
    except ValueError:
        try:
            seconds = parsedate_to_datetime(value).timestamp() - time.time()
        except (TypeError, ValueError):
            return None
    return max(0.0, min(seconds, MAX_RETRY_AFTER_SECONDS))


def _is_daily_limit(response: httpx.Response, error: dict[str, Any]) -> bool:
    """OpenRouter's free-model daily cap (50 or 1000/day) — distinct from the 20/min limit."""
    message = str(error.get("message", "")).lower()
    if "per-day" in message or "per day" in message or "daily" in message:
        return True
    remaining, reset = response.headers.get("x-ratelimit-remaining"), response.headers.get("x-ratelimit-reset")
    if remaining == "0" and reset and reset.isdigit():
        return int(reset) / 1000 - time.time() > 300  # the limit resets more than 5 minutes from now
    return False


def extract_json_text(content: str) -> str:
    match = _FENCE.match(content)
    return match.group(1) if match else content.strip()


def validate_output[T: BaseModel](content: str, schema: type[T]) -> T:
    if len(content) > MAX_OUTPUT_CHARS:
        raise _InvalidOutputError(["the answer is too long"])
    text = extract_json_text(content)
    try:
        return schema.model_validate_json(text)
    except ValidationError as error:
        problems = [f"{'.'.join(str(p) for p in item['loc']) or '$'}: {item['msg']}" for item in error.errors()[:10]]
        raise _InvalidOutputError(problems) from None


class OpenRouterClient:
    def __init__(
        self,
        settings: Settings,
        http: httpx.AsyncClient,
        *,
        catalog: ModelCatalog | None = None,
        limiter: RateLimiter | None = None,
        budget: DailyBudget | None = None,
        sleep: Sleep = asyncio.sleep,
        rng: random.Random | None = None,
        clock: Clock = time.monotonic,
    ) -> None:
        self._settings = settings
        self._http = http
        self.catalog = catalog or ModelCatalog(settings.openrouter_models, settings.openrouter_vision_models)
        self.limiter = limiter or RateLimiter(settings.openrouter_rpm)
        self.budget = budget or DailyBudget(settings.openrouter_daily_budget)
        self._sleep = sleep
        self._rng = rng or random.Random()
        self._base = settings.openrouter_base_url.rstrip("/")
        self._recent: deque[bool] = deque(maxlen=5)  # outcome of the last calls, for /health
        self._clock = clock
        # (model id, vision) -> clock value until which the model goes last for that kind of request
        self._cooldown_until: dict[tuple[str, bool], float] = {}

    # ----- public -----------------------------------------------------------------------------------------------

    def headers(self) -> dict[str, str]:
        headers = {
            "Authorization": f"Bearer {self._settings.openrouter_api_key.get_secret_value()}",
            "X-Title": "APEC Shield",
        }
        if self._settings.openrouter_app_url:
            headers["HTTP-Referer"] = self._settings.openrouter_app_url
        return headers

    async def refresh_models(self) -> bool:
        return await self.catalog.refresh(self._http, self._base, self.headers())

    def status(self) -> dict[str, Any]:
        failing = len(self._recent) == self._recent.maxlen and not any(self._recent)
        chain = self.chain(vision=False)
        no_models = self.catalog.loaded and not chain
        degraded = self.budget.exhausted or failing or no_models
        return {
            "openrouter": "degraded" if degraded else "ok",
            "requestsToday": self.budget.used,
            "budget": self.budget.limit,
            "degraded": degraded,
            "models": chain,
            "coolingDown": sorted(m for m in chain if self._cooling(m, vision=False)),
        }

    def chain(self, *, vision: bool) -> list[str]:
        """Models in the order a request tries them: healthy ones first, cooling-down ones last."""
        chain = self.catalog.chain(vision, self._settings.openrouter_auto_free_models)
        return [m for m in chain if not self._cooling(m, vision=vision)] + [m for m in chain if self._cooling(m, vision=vision)]

    def _cooling(self, model: str, *, vision: bool) -> bool:
        until = self._cooldown_until.get((model, vision))
        if until is None:
            return False
        if self._clock() >= until:
            del self._cooldown_until[(model, vision)]
            return False
        return True

    def _cool_down(self, model: str, *, vision: bool, reason: str) -> None:
        """A failed model goes last for a while; one that was too slow (cut off, timed out) for much longer.

        Kept per kind of request: a thinking model too slow to write questions may still read page images well.
        """
        slow = reason in SLOW_REASONS
        seconds = self._settings.openrouter_slow_model_cooldown_seconds if slow else self._settings.openrouter_model_cooldown_seconds
        if seconds > 0:
            self._cooldown_until[(model, vision)] = self._clock() + seconds

    async def complete_json[T: BaseModel](
        self,
        task: str,
        messages: Sequence[Message],
        schema: type[T],
        *,
        vision: bool = False,
        max_tokens: int = 4096,
        temperature: float = 0.1,
        priority: Priority = Priority.BACKGROUND,
        avoid_model: str | None = None,
    ) -> LlmResult[T]:
        chain = self.chain(vision=vision)
        if avoid_model is not None and len(chain) > 1:  # e.g. a verifier pass: prefer a second opinion from another model
            chain = [m for m in chain if m != avoid_model] + [m for m in chain if m == avoid_model]
        if not chain:
            log.warning("llm.no_models", task=task, vision=vision)
            raise LlmUnavailableError("no model configured")
        attempts = 0
        for model in chain:
            try:
                result, used = await self._run_model(task, model, list(messages), schema, max_tokens, temperature, priority)
                attempts += used
                self._recent.append(True)
                self._cooldown_until.pop((model, vision), None)
                return LlmResult(result.data, model, result.prompt_tokens, result.completion_tokens, attempts)
            except _ModelFailedError as failure:
                attempts += failure.attempts
                self._cool_down(model, vision=vision, reason=failure.reason)
                log.warning("llm.model_failed", task=task, model=model, reason=failure.reason, attempts=failure.attempts)
        self._recent.append(False)
        raise LlmUnavailableError("every configured model failed")

    # ----- one model ----------------------------------------------------------------------------------------------

    async def _run_model[T: BaseModel](
        self,
        task: str,
        model: str,
        messages: list[Message],
        schema: type[T],
        max_tokens: int,
        temperature: float,
        priority: Priority,
    ) -> tuple[_Validated[T], int]:
        info = self.catalog.info(model)
        mode = info.output_mode if info else None
        reasoning = info is not None and "reasoning" in info.supported_parameters
        json_schema = strict_json_schema(schema)
        conversation = self._with_schema(messages, json_schema, mode)
        attempts = 0
        for repair in (False, True):
            body = self._body(model, conversation, schema.__name__, json_schema, mode, max_tokens, temperature, reasoning=reasoning)
            try:
                completion, used = await self._send_with_retries(task, model, body, priority)
            except _NextModelError as error:
                raise _ModelFailedError(error.reason, attempts + error.attempts) from None
            attempts += used
            try:
                data = validate_output(completion.content, schema)
                log.info(
                    "llm.completed",
                    task=task,
                    model=model,
                    attempts=attempts,
                    repaired=repair,
                    prompt_tokens=completion.prompt_tokens,
                    completion_tokens=completion.completion_tokens,
                )
                return _Validated(data, completion.prompt_tokens, completion.completion_tokens), attempts
            except _InvalidOutputError as error:
                log.warning(
                    "llm.invalid_output",
                    task=task,
                    model=model,
                    repair=repair,
                    problems=len(error.problems),
                    finish_reason=completion.finish_reason,
                    completion_tokens=completion.completion_tokens,
                )
                if completion.finish_reason == "length":
                    # Cut off at max_tokens (a thinking model reasoning past the budget): asking the same model to
                    # repair costs minutes and is cut off again, so the next model gets the request.
                    raise _ModelFailedError("truncated", attempts) from None
                conversation = [
                    *conversation,
                    {"role": "assistant", "content": completion.content[:20_000]},
                    {"role": "user", "content": repair_instruction(error.problems)},
                ]
        raise _ModelFailedError("invalid_output", attempts)

    def _with_schema(self, messages: list[Message], json_schema: dict[str, Any], mode: OutputMode | None) -> list[Message]:
        if mode == OutputMode.JSON_SCHEMA:
            return messages
        # JSON mode or prompt-only (or unknown support): the schema goes into the instructions.
        return [{"role": "system", "content": schema_instruction(json_schema)}, *messages]

    def _body(
        self,
        model: str,
        messages: list[Message],
        name: str,
        json_schema: dict[str, Any],
        mode: OutputMode | None,
        max_tokens: int,
        temperature: float,
        *,
        reasoning: bool = False,
    ) -> dict[str, Any]:
        provider: dict[str, Any] = {
            "allow_fallbacks": True,
            "data_collection": self._settings.openrouter_data_collection,
        }
        body: dict[str, Any] = {
            "model": model,
            "messages": messages,
            "temperature": temperature,
            "max_tokens": max_tokens,
            "stream": False,
            "provider": provider,
        }
        if reasoning:
            # Thinking models spend max_tokens on reasoning first; long reasoning cut the JSON off and took minutes.
            # Low effort keeps the budget for the answer, and the reasoning text is not sent back.
            body["reasoning"] = {"effort": "low", "exclude": True}
        if mode == OutputMode.JSON_SCHEMA:
            body["response_format"] = {
                "type": "json_schema",
                "json_schema": {"name": name[:64], "strict": True, "schema": json_schema},
            }
            provider["require_parameters"] = True
        elif mode == OutputMode.JSON_OBJECT:
            body["response_format"] = {"type": "json_object"}
            provider["require_parameters"] = True
        elif mode is None:
            body["response_format"] = {"type": "json_object"}  # support unknown: ask, but do not require it
        return body

    # ----- HTTP -----------------------------------------------------------------------------------------------------

    async def _send_with_retries(self, task: str, model: str, body: dict[str, Any], priority: Priority) -> tuple[_Completion, int]:
        attempts = 0
        retrying = AsyncRetrying(
            stop=stop_after_attempt(MAX_TRIES_PER_MODEL),
            wait=self._wait,
            retry=retry_if_exception_type(_RetryableError),
            sleep=self._sleep,
            reraise=True,
        )
        try:
            async for attempt in retrying:
                with attempt:
                    attempts += 1
                    return await self._send_once(task, model, body, priority), attempts
        except _RetryableError as error:
            raise _NextModelError(error.reason, attempts) from None
        except _NextModelError as error:
            raise _NextModelError(error.reason, attempts) from None
        raise _NextModelError("no_attempt", attempts)  # pragma: no cover - AsyncRetrying always runs once

    def _wait(self, state: RetryCallState) -> float:
        error = state.outcome.exception() if state.outcome else None
        if isinstance(error, _RetryableError) and error.retry_after is not None:
            return float(error.retry_after)
        backoff = min(30.0, 2.0 ** (state.attempt_number - 1))
        return backoff + self._rng.uniform(0, 1.0)

    async def _send_once(self, task: str, model: str, body: dict[str, Any], priority: Priority) -> _Completion:
        await self.limiter.acquire(priority)
        self.budget.consume()  # raises LlmQuotaExceededError: no model can help any more today
        started = time.monotonic()
        try:
            response = await self._http.post(
                f"{self._base}/chat/completions",
                headers=self.headers(),
                content=orjson.dumps(body),
                timeout=httpx.Timeout(self._settings.openrouter_timeout_seconds, connect=5.0),
            )
        except httpx.TimeoutException:
            # A model that did not answer in time is asked again later, not now: three more waits would use up the job.
            raise _NextModelError("timeout") from None
        except httpx.TransportError:
            raise _RetryableError("transport") from None
        log.info(
            "llm.request",
            task=task,
            model=model,
            status_code=response.status_code,
            duration_ms=int((time.monotonic() - started) * 1000),
        )
        return self._read(response)

    def _read(self, response: httpx.Response) -> _Completion:
        try:
            payload = response.json()
        except ValueError:
            payload = {}
        payload = payload if isinstance(payload, dict) else {}
        error = payload.get("error") if isinstance(payload.get("error"), dict) else None
        status = response.status_code
        if status == 200 and error:
            code = error.get("code")
            status = code if isinstance(code, int) and code >= 400 else 502
        if status != 200:
            self._raise_for_status(status, response, error or {})
        return self._completion(payload)

    def _raise_for_status(self, status: int, response: httpx.Response, error: dict[str, Any]) -> None:
        if status == 429:
            if _is_daily_limit(response, error):
                self.budget.mark_exhausted_upstream()
                log.warning("llm.daily_limit_reached")
                raise LlmQuotaExceededError("OpenRouter daily free-model limit reached")
            raise _RetryableError("rate_limited", _retry_after(response.headers))
        if status in (401, 403):
            log.error("llm.unauthorized", status_code=status)
            raise LlmUnavailableError("OpenRouter rejected the API key")
        if status == 402:
            raise LlmQuotaExceededError("OpenRouter credits exhausted")
        if status in (408, 502, 503, 504) or status >= 500:
            raise _RetryableError(f"http_{status}", _retry_after(response.headers))
        raise _NextModelError(f"http_{status}")

    @staticmethod
    def _completion(payload: dict[str, Any]) -> _Completion:
        choices = payload.get("choices") or []
        message = choices[0].get("message", {}) if choices and isinstance(choices[0], dict) else {}
        content = message.get("content") if isinstance(message, dict) else None
        if isinstance(content, list):  # some providers return content parts
            content = "".join(part.get("text", "") for part in content if isinstance(part, dict))
        usage = payload.get("usage") or {}
        return _Completion(
            content=content if isinstance(content, str) else "",
            prompt_tokens=int(usage.get("prompt_tokens") or 0),
            completion_tokens=int(usage.get("completion_tokens") or 0),
            finish_reason=choices[0].get("finish_reason") if choices and isinstance(choices[0], dict) else None,
        )


@dataclass(frozen=True)
class _Validated[T: BaseModel]:
    data: T
    prompt_tokens: int
    completion_tokens: int


class _ModelFailedError(Exception):
    def __init__(self, reason: str, attempts: int) -> None:
        super().__init__(reason)
        self.reason = reason
        self.attempts = attempts
