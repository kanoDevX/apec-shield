"""Unauthenticated liveness/readiness probe: status words and counters only, nothing sensitive."""

from __future__ import annotations

from fastapi import APIRouter, Request

router = APIRouter()


@router.get("/health")
async def health(request: Request) -> dict[str, object]:
    state = request.app.state
    return {"status": "ok", **state.llm.status(), "queueDepth": state.queue.depth}
