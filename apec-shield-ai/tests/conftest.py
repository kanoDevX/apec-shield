from __future__ import annotations

import json
import time
import uuid
from collections.abc import Iterator
from dataclasses import dataclass, field
from typing import Any

import httpx
import pytest
from fastapi.testclient import TestClient

from app.config import Settings
from app.llm.fake import FakeLlmClient
from app.main import Overrides, create_app
from app.security.hmac import HmacVerifier, InMemoryNonceCache, SignedRequest, sign_headers

INBOUND_SECRET = "inbound-secret-for-tests-0123456789abcdef"
CALLBACK_SECRET = "callback-secret-for-tests-fedcba9876543210"
CALLBACK_URL = "http://api:8080/api/v1/internal/ai/callbacks"


def make_settings(**overrides: Any) -> Settings:
    values: dict[str, Any] = {
        "environment": "test",
        "openrouter_api_key": "sk-or-v1-test-key-not-real-0000",
        "ai_inbound_key_id": "api-1",
        "ai_inbound_secret": INBOUND_SECRET,
        "api_callback_url": CALLBACK_URL,
        "api_callback_key_id": "ai-1",
        "api_callback_secret": CALLBACK_SECRET,
        "outbound_allowed_hosts": ["openrouter.ai", "api"],
        "workers": 1,
    }
    values.update(overrides)
    return Settings(**values)


@dataclass
class CallbackRecorder:
    """Plays the API's callback endpoint: verifies each callback like the .NET HmacValidationFilter does."""

    status_codes: list[int] = field(default_factory=list)
    received: list[dict[str, Any]] = field(default_factory=list)
    rejected: list[str] = field(default_factory=list)
    calls: int = 0

    def __post_init__(self) -> None:
        self._verifier = HmacVerifier("ai-1", CALLBACK_SECRET, InMemoryNonceCache())

    def handler(self, request: httpx.Request) -> httpx.Response:
        self.calls += 1
        body = request.read()
        reason = self._verifier.verify(
            SignedRequest(
                key_id=request.headers.get("X-AS-KeyId"),
                timestamp=request.headers.get("X-AS-Timestamp"),
                nonce=request.headers.get("X-AS-Nonce"),
                signature=request.headers.get("X-AS-Signature"),
                method=request.method,
                path=request.url.path,
                body=body,
            )
        )
        if reason is not None:
            self.rejected.append(reason)
            return httpx.Response(401)
        status = self.status_codes.pop(0) if self.status_codes else 200
        if status < 300:
            self.received.append(json.loads(body))
        return httpx.Response(status)


class SignedClient:
    """Signs requests like the API's HmacSigningHandler."""

    def __init__(self, client: TestClient, secret: str = INBOUND_SECRET, key_id: str = "api-1") -> None:
        self.client = client
        self.secret = secret
        self.key_id = key_id

    def post_json(self, path: str, payload: Any, *, headers: dict[str, str] | None = None) -> httpx.Response:
        body = json.dumps(payload).encode()
        signed = sign_headers(self.key_id, self.secret, "POST", path, body)
        return self.client.post(path, content=body, headers={**signed, "Content-Type": "application/json", **(headers or {})})

    def post_multipart(self, path: str, meta: dict[str, Any], file_name: str, data: bytes) -> httpx.Response:
        request = self.client.build_request(
            "POST", path, files={"meta": (None, json.dumps(meta), "application/json"), "file": (file_name, data)}
        )
        body = request.read()
        signed = sign_headers(self.key_id, self.secret, "POST", path, body)
        return self.client.post(
            path, content=body, headers={**signed, "Content-Type": request.headers["Content-Type"]}
        )

    def get(self, path: str) -> httpx.Response:
        return self.client.get(path, headers=sign_headers(self.key_id, self.secret, "GET", path, b""))

    def wait_finished(self, job_id: str, timeout: float = 30) -> dict[str, Any]:
        deadline = time.monotonic() + timeout
        while time.monotonic() < deadline:
            response = self.get(f"/v1/jobs/{job_id}")
            if response.status_code == 200 and response.json()["status"] in ("Completed", "Failed"):
                return response.json()
            time.sleep(0.05)
        raise AssertionError(f"job {job_id} did not finish")


@pytest.fixture
def recorder() -> CallbackRecorder:
    return CallbackRecorder()


@pytest.fixture
def app_overrides(recorder: CallbackRecorder) -> Overrides:
    return Overrides(
        transport=httpx.MockTransport(recorder.handler), callback_initial_wait=0.01, llm=FakeLlmClient()
    )


@pytest.fixture
def signed(app_overrides: Overrides) -> Iterator[SignedClient]:
    app = create_app(make_settings(), app_overrides)
    with TestClient(app) as client:
        yield SignedClient(client)


def analysis_request(job_id: str | None = None) -> dict[str, Any]:
    return {
        "jobId": job_id or str(uuid.uuid4()),
        "attemptRef": "a_0123456789abcdef",
        "testRef": "t_0123456789abcdef",
        "language": "ru",
        "status": "Submitted",
        "durationLimitSeconds": 2400,
        "usedSeconds": 1810,
        "questions": [
            {
                "questionRef": "q_0123456789abcdef",
                "position": 1,
                "type": "SingleChoice",
                "difficulty": "Hard",
                "wordCount": 64,
                "optionCount": 4,
                "points": 2,
                "isCorrect": True,
                "pointsAwarded": 2,
                "totalTimeMs": 4200,
                "visitCount": 1,
                "answerChangeCount": 0,
                "firstViewedOffsetMs": 120000,
                "answeredOffsetMs": 124100,
            }
        ],
        "visits": [{"questionRef": "q_0123456789abcdef", "enteredOffsetMs": 120000, "leftOffsetMs": 124300}],
        "violations": [{"type": "BriefFocusLoss", "offsetMs": 300000, "durationMs": 900, "action": "Logged"}],
        "cohort": {
            "attemptsCount": 27,
            "perQuestion": [
                {
                    "questionRef": "q_0123456789abcdef",
                    "medianTimeMs": 38000,
                    "p25TimeMs": 25000,
                    "p75TimeMs": 52000,
                    "correctRate": 0.31,
                }
            ],
        },
    }
