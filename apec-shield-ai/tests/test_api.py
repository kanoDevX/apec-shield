import io
import json
import time
import uuid

import httpx
from fastapi.testclient import TestClient

from app.jobs.contracts import JobType
from app.jobs.model import JobOutcome
from app.llm.fake import FakeLlmClient
from app.logging import configure_logging
from app.main import Overrides, create_app
from app.security.hmac import sign_headers
from tests.conftest import INBOUND_SECRET, SignedClient, analysis_request, make_settings


def test_unsigned_wrong_and_replayed_requests_get_401_without_detail(signed):
    body = analysis_request()
    unsigned = signed.client.post("/v1/jobs/attempt-analysis", json=body)
    assert unsigned.status_code == 401
    assert unsigned.content == b""

    wrong = SignedClient(signed.client, secret="w" * 40)
    assert wrong.post_json("/v1/jobs/attempt-analysis", body).status_code == 401

    raw = json.dumps(body).encode()
    headers = {**sign_headers("api-1", INBOUND_SECRET, "POST", "/v1/jobs/attempt-analysis", raw), "Content-Type": "application/json"}
    first = signed.client.post("/v1/jobs/attempt-analysis", content=raw, headers=headers)
    assert first.status_code == 202
    replay = signed.client.post("/v1/jobs/attempt-analysis", content=raw, headers=headers)
    assert replay.status_code == 401

    assert signed.client.get(f"/v1/jobs/{body['jobId']}").status_code == 401


def test_valid_request_is_accepted_and_duplicate_job_id_returns_the_same_job(app_overrides, recorder):
    calls = []

    async def counting_handler(job):
        calls.append(job.job_id)
        return JobOutcome(result={"riskScore": 0, "riskLevel": "Low", "signals": [], "summary": "", "summarySource": "template"})

    app_overrides.handlers = {JobType.ATTEMPT_ANALYSIS: counting_handler}
    with TestClient(create_app(make_settings(), app_overrides)) as client:
        signed = SignedClient(client)
        body = analysis_request()
        first = signed.post_json("/v1/jobs/attempt-analysis", body)
        assert first.status_code == 202
        assert first.json() == {"jobId": body["jobId"]}
        finished = signed.wait_finished(body["jobId"])
        again = signed.post_json("/v1/jobs/attempt-analysis", body)
        assert again.status_code == 202
        assert again.json() == {"jobId": body["jobId"]}
        time.sleep(0.2)

    assert finished["status"] == "Completed"
    assert finished["type"] == "AttemptAnalysis"
    assert len(calls) == 1, "a duplicate jobId must not be processed twice"
    assert len(recorder.received) == 1
    assert recorder.received[0]["jobId"] == body["jobId"]
    assert recorder.rejected == []


def test_same_job_id_for_another_type_is_a_conflict(signed):
    body = analysis_request()
    assert signed.post_json("/v1/jobs/attempt-analysis", body).status_code == 202
    cohort = {"jobId": body["jobId"], "testRef": "t_1", "language": "en", "attempts": [], "essays": []}
    response = signed.post_json("/v1/jobs/cohort-analysis", cohort)
    assert response.status_code == 409


def test_invalid_body_is_422_without_echoing_values(signed):
    body = analysis_request()
    body["questions"][0]["type"] = "SECRET-QUESTION-TEXT"
    body["unexpected"] = "SECRET-EXTRA"
    response = signed.post_json("/v1/jobs/attempt-analysis", body)
    assert response.status_code == 422
    assert response.json()["code"] == "INVALID_REQUEST"
    assert "SECRET" not in response.text


def test_callback_is_signed_retried_and_verifiable(app_overrides, recorder):
    recorder.status_codes = [503, 500]

    async def handler(job):
        return JobOutcome(result={"pairs": [], "summary": "", "summarySource": "template"})

    app_overrides.handlers = {JobType.COHORT_ANALYSIS: handler}
    with TestClient(create_app(make_settings(), app_overrides)) as client:
        signed = SignedClient(client)
        job_id = str(uuid.uuid4())
        response = signed.post_json(
            "/v1/jobs/cohort-analysis", {"jobId": job_id, "testRef": "t_1", "language": "kk", "attempts": [], "essays": []}
        )
        assert response.status_code == 202
        deadline = time.monotonic() + 10
        while not recorder.received and time.monotonic() < deadline:
            time.sleep(0.05)

    assert recorder.calls == 3, "two transient failures, then delivered"
    assert recorder.rejected == [], "every attempt carries a fresh, valid signature"
    assert recorder.received[0]["status"] == "Completed"
    assert recorder.received[0]["type"] == "CohortAnalysis"
    assert "durationMs" in recorder.received[0]


def test_unexpected_handler_error_fails_with_internal_and_body_too_large_is_413(app_overrides, recorder):
    async def broken(_job):
        raise RuntimeError("secret detail that must not leak")

    app_overrides.handlers = {JobType.ATTEMPT_ANALYSIS: broken}
    with TestClient(create_app(make_settings(), app_overrides)) as client:
        signed = SignedClient(client)
        body = analysis_request()
        assert signed.post_json("/v1/jobs/attempt-analysis", body).status_code == 202
        finished = signed.wait_finished(body["jobId"])
        assert finished["status"] == "Failed"
        assert finished["error"] == {"code": "INTERNAL", "message": "The job failed."}

        big = b"x" * (11 * 1024 * 1024)
        response = client.post("/v1/jobs/attempt-analysis", content=big, headers={"Content-Type": "application/json"})
        assert response.status_code == 413


def test_attempt_analysis_end_to_end_uses_the_template_without_llm(app_overrides, recorder):
    app_overrides.llm = FakeLlmClient([])  # an LLM call would fail: summaries must fall back
    with TestClient(create_app(make_settings(integrity_llm_summary=False), app_overrides)) as client:
        signed = SignedClient(client)
        body = analysis_request()
        assert signed.post_json("/v1/jobs/attempt-analysis", body).status_code == 202
        finished = signed.wait_finished(body["jobId"])
    assert finished["status"] == "Completed", finished
    assert finished["result"]["summarySource"] == "template" and finished["result"]["summary"]
    assert 0 <= finished["result"]["riskScore"] <= 100




def test_health_is_public_and_minimal(signed):
    response = signed.client.get("/health")
    assert response.status_code == 200
    assert set(response.json()) == {"status", "openrouter", "requestsToday", "budget", "degraded", "queueDepth"}


def test_docs_are_disabled_outside_development(signed):
    assert signed.client.get("/docs").status_code == 404
    assert signed.client.get("/openapi.json").status_code == 404


def test_import_job_logs_contain_no_document_text(app_overrides, recorder):
    stream = io.StringIO()
    secret_text = "СЕКРЕТНЫЙ-ВОПРОС-42 What is the bubble point pressure?"
    app_overrides.llm = FakeLlmClient([
        {"questions": [{"type": "Essay", "text": secret_text, "answerSource": "Missing", "confidence": 0.9}]}
    ])
    app = create_app(make_settings(log_level="DEBUG"), app_overrides)
    configure_logging("DEBUG", stream)  # capture exactly what the service prints
    with TestClient(app) as client:
        signed = SignedClient(client)
        job_id = str(uuid.uuid4())
        meta = {
            "jobId": job_id,
            "teacherLanguage": "ru",
            "targetTestLanguage": "ru",
            "suggestAnswers": False,
            "defaultPoints": 1,
            "fileName": "lecture.txt",
        }
        response = signed.post_multipart("/v1/jobs/question-import", meta, "lecture.txt", secret_text.encode())
        assert response.status_code == 202, response.text
        finished = signed.wait_finished(job_id, timeout=60)

    logs = stream.getvalue()
    assert "job.finished" in logs and "import.extracted" in logs
    assert "СЕКРЕТНЫЙ" not in logs and "bubble point" not in logs
    assert finished["status"] == "Completed"
    assert finished["result"]["questions"][0]["text"] == secret_text
    assert recorder.received and recorder.received[0]["jobId"] == job_id


def test_import_rejects_a_file_whose_bytes_do_not_match_its_name(signed):
    job_id = str(uuid.uuid4())
    meta = {"jobId": job_id, "teacherLanguage": "en", "targetTestLanguage": "en", "fileName": "lecture.pdf"}
    assert signed.post_multipart("/v1/jobs/question-import", meta, "lecture.pdf", b"MZ\x90\x00 not a pdf").status_code == 202
    assert signed.wait_finished(job_id)["error"]["code"] == "FILE_UNSUPPORTED"


def test_outbound_request_to_a_host_outside_the_allow_list_is_blocked():
    import asyncio

    import pytest

    from app.outbound import OutboundHostNotAllowedError, create_http_client

    async def run():
        client = create_http_client(make_settings(), transport=httpx.MockTransport(lambda _r: httpx.Response(200)))
        async with client:
            assert (await client.get("https://openrouter.ai/api/v1/models")).status_code == 200
            with pytest.raises(OutboundHostNotAllowedError):
                await client.get("http://169.254.169.254/latest/meta-data")
            with pytest.raises(OutboundHostNotAllowedError):
                await client.get("https://evil.example.com/")

    asyncio.run(run())
