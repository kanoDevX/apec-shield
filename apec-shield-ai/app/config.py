"""Service configuration from the environment. Startup fails fast on missing or weak values."""

from __future__ import annotations

from functools import cached_property
from typing import Annotated, Any, Literal
from urllib.parse import urlsplit

from pydantic import BeforeValidator, Field, SecretStr, field_validator, model_validator
from pydantic_settings import BaseSettings, NoDecode, SettingsConfigDict

MIN_SECRET_BYTES = 32
_PLACEHOLDER_MARKERS = ("change-me", "changeme", "replace", "<", "example", "placeholder", "xxxx")


def _split_comma(value: Any) -> Any:
    if isinstance(value, str):
        return [item.strip() for item in value.split(",") if item.strip()]
    return value


CommaSeparated = Annotated[list[str], NoDecode, BeforeValidator(_split_comma)]


def _looks_like_placeholder(value: str) -> bool:
    lowered = value.lower()
    return any(marker in lowered for marker in _PLACEHOLDER_MARKERS)


class Settings(BaseSettings):
    """All settings come from environment variables (names as in `.env.example`); secrets are never printed."""

    model_config = SettingsConfigDict(case_sensitive=False, extra="ignore", frozen=True)

    environment: Literal["production", "development", "test"] = "production"
    log_level: Literal["DEBUG", "INFO", "WARNING", "ERROR"] = "INFO"

    openrouter_api_key: SecretStr
    openrouter_base_url: str = "https://openrouter.ai/api/v1"
    # Free models change often: checked against https://openrouter.ai/api/v1/models on 2026-12-10.
    openrouter_models: CommaSeparated = Field(
        default_factory=lambda: [
            "nvidia/nemotron-3.5-super-vl:free",
            "nvidia/nemotron-3-ultra-550b-a55b:free",
            "google/gemma-4-31b-it:free",
        ]
    )
    openrouter_vision_models: CommaSeparated = Field(default_factory=list)
    openrouter_rpm: int = Field(default=15, ge=1, le=19)  # the free tier allows 20/min: stay under it
    openrouter_daily_budget: int = Field(default=45, ge=1, le=1000)
    # "deny" routes only to providers that do not store prompts; many free endpoints do, so it may leave no provider.
    openrouter_data_collection: Literal["allow", "deny"] = "allow"
    openrouter_timeout_seconds: float = Field(default=90, gt=0, le=600)
    openrouter_models_refresh_hours: float = Field(default=6, gt=0, le=168)
    # When configured models disappear from OpenRouter, try up to this many free models from the live list (0 = off).
    openrouter_auto_free_models: int = Field(default=3, ge=0, le=10)
    # A model that keeps failing (rate limits, outages, invalid output) moves to the end of the chain for this long.
    openrouter_slow_model_cooldown_seconds: float = Field(default=3600, ge=0, le=86_400)
    openrouter_model_cooldown_seconds: float = Field(default=300, ge=0, le=3600)
    openrouter_app_url: str | None = None  # optional HTTP-Referer attribution
    integrity_llm_summary: bool = True  # False: integrity summaries always use the templates

    ai_inbound_key_id: str = Field(default="api-1", min_length=1, max_length=64)
    ai_inbound_secret: SecretStr
    api_callback_url: str = "http://api:8080/api/v1/internal/ai/callbacks"
    api_callback_key_id: str = Field(default="ai-1", min_length=1, max_length=64)
    api_callback_secret: SecretStr

    outbound_allowed_hosts: CommaSeparated = Field(default_factory=lambda: ["openrouter.ai", "api"])
    max_upload_mb: int = Field(default=10, ge=1, le=50)
    workers: int = Field(default=2, ge=1, le=16)
    job_ttl_minutes: int = Field(default=60, ge=1, le=24 * 60)
    queue_capacity: int = Field(default=100, ge=1, le=10_000)
    parse_timeout_seconds: float = Field(default=60, gt=0, le=600)
    job_timeout_seconds: float = Field(default=600, gt=0, le=3600)

    @field_validator("ai_inbound_secret", "api_callback_secret")
    @classmethod
    def _strong_secret(cls, value: SecretStr) -> SecretStr:
        raw = value.get_secret_value()
        if len(raw.encode("utf-8")) < MIN_SECRET_BYTES or _looks_like_placeholder(raw):
            raise ValueError(f"must be a random value of at least {MIN_SECRET_BYTES} bytes")
        return value

    @field_validator("openrouter_api_key")
    @classmethod
    def _real_api_key(cls, value: SecretStr) -> SecretStr:
        raw = value.get_secret_value().strip()
        if len(raw) < 16 or _looks_like_placeholder(raw):
            raise ValueError("must be set to a real OpenRouter key")
        return value

    @field_validator("outbound_allowed_hosts")
    @classmethod
    def _normalise_hosts(cls, value: list[str]) -> list[str]:
        hosts = [host.lower().rstrip(".") for host in value]
        if not hosts:
            raise ValueError("at least one host is required")
        return hosts

    @field_validator("openrouter_models")
    @classmethod
    def _models_present(cls, value: list[str]) -> list[str]:
        if not value:
            raise ValueError("at least one model is required")
        return value

    @model_validator(mode="after")
    def _consistent(self) -> Settings:
        if self.ai_inbound_secret.get_secret_value() == self.api_callback_secret.get_secret_value():
            raise ValueError("AI_INBOUND_SECRET and API_CALLBACK_SECRET must be different")
        for name, url in (("API_CALLBACK_URL", self.api_callback_url), ("OPENROUTER_BASE_URL", self.openrouter_base_url)):
            parts = urlsplit(url)
            if parts.scheme not in ("http", "https") or not parts.hostname or parts.query or parts.fragment:
                raise ValueError(f"{name} must be an absolute http(s) URL without query")
            if parts.hostname.lower() not in self.outbound_allowed_hosts:
                raise ValueError(f"the host of {name} must be in OUTBOUND_ALLOWED_HOSTS")
        if self.environment == "production" and urlsplit(self.openrouter_base_url).scheme != "https":
            raise ValueError("OPENROUTER_BASE_URL must use https")
        return self

    @cached_property
    def max_upload_bytes(self) -> int:
        return self.max_upload_mb * 1024 * 1024

    @cached_property
    def callback_path(self) -> str:
        return urlsplit(self.api_callback_url).path or "/"

    @property
    def docs_enabled(self) -> bool:
        return self.environment == "development"
