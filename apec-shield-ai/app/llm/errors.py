"""LLM failures. Messages are fixed text: never the prompt, the document or the model output."""

from __future__ import annotations


class LlmError(Exception):
    """Base class of every failure of the LLM layer."""


class LlmUnavailableError(LlmError):
    """No configured model produced a valid answer (all failed, timed out or returned invalid output)."""


class LlmQuotaExceededError(LlmError):
    """The daily budget (ours or OpenRouter's free-model limit) is used up."""
