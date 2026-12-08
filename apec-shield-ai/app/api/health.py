"""Unauthenticated liveness/readiness probe: status words and the queue depth only, nothing sensitive."""

from __future__ import annotations

from fastapi import APIRouter, Request

router = APIRouter()


@router.get("/health")
async def health(request: Request) -> dict[str, object]:
    state = request.app.state
    return {"status": "ok", "openrouter": state.llm_status(), "queueDepth": state.queue.depth}
