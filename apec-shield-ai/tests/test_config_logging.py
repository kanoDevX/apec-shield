import io
import json

import pytest
from pydantic import ValidationError

from app.logging import REDACTED, configure_logging, get_logger
from tests.conftest import make_settings


def test_settings_fail_fast_on_weak_or_equal_secrets_and_bad_urls():
    with pytest.raises(ValidationError):
        make_settings(ai_inbound_secret="short")
    with pytest.raises(ValidationError):
        make_settings(ai_inbound_secret="<hex-64>" + "0" * 40)
    with pytest.raises(ValidationError):
        make_settings(api_callback_secret="inbound-secret-for-tests-0123456789abcdef")
    with pytest.raises(ValidationError):
        make_settings(api_callback_url="http://elsewhere:8080/callbacks")
    with pytest.raises(ValidationError):
        make_settings(openrouter_rpm=20)
    with pytest.raises(ValidationError):
        make_settings(openrouter_api_key="<openrouter-key>")


def test_comma_separated_settings_from_environment(monkeypatch):
    monkeypatch.setenv("OUTBOUND_ALLOWED_HOSTS", "openrouter.ai, API ,172.31.3.20")
    monkeypatch.setenv("OPENROUTER_MODELS", "a/b:free,c/d:free")
    from app.config import Settings

    settings = Settings(
        openrouter_api_key="sk-or-v1-test-key-not-real-0000",
        ai_inbound_secret="i" * 40,
        api_callback_secret="c" * 40,
        api_callback_url="http://172.31.3.20:8080/api/v1/internal/ai/callbacks",
    )
    assert settings.outbound_allowed_hosts == ["openrouter.ai", "api", "172.31.3.20"]
    assert settings.openrouter_models == ["a/b:free", "c/d:free"]
    assert settings.callback_path == "/api/v1/internal/ai/callbacks"
    assert "c" * 40 not in repr(settings)


def test_logs_redact_sensitive_keys_at_any_depth_and_drop_exception_messages():
    stream = io.StringIO()
    configure_logging("INFO", stream)
    log = get_logger("t")
    log.info("e", api_key="k", nested={"essay_text": "x", "ok": 1, "deeper": [{"prompt": "p"}]}, size=10)
    try:
        raise ValueError("document line with SECRET content")
    except ValueError:
        log.error("failed", exc_info=True)

    first, second = (json.loads(line) for line in stream.getvalue().splitlines())
    assert first["api_key"] == REDACTED
    assert first["nested"] == {"essay_text": REDACTED, "ok": 1, "deeper": [{"prompt": REDACTED}]}
    assert first["size"] == 10
    assert second["exception_type"] == "ValueError"
    assert "SECRET" not in stream.getvalue()
