"""The only way the service makes HTTP requests (AI prompt 01 §5, spec §10 #05 SSRF).

Every request goes through one `httpx.AsyncClient` whose request hook rejects hosts outside
`OUTBOUND_ALLOWED_HOSTS`; redirects are never followed. The service never fetches URLs found in documents.
"""

from __future__ import annotations

from collections.abc import Awaitable, Callable

import httpx

from app.config import Settings


class OutboundHostNotAllowedError(RuntimeError):
    """Raised before a request leaves the process when its host is not allow-listed."""


def _host_guard(allowed_hosts: frozenset[str]) -> Callable[[httpx.Request], Awaitable[None]]:
    async def check(request: httpx.Request) -> None:
        host = (request.url.host or "").lower().rstrip(".")
        if request.url.scheme not in ("http", "https") or host not in allowed_hosts:
            raise OutboundHostNotAllowedError(f"outbound request to a host that is not allow-listed: {host or '?'}")

    return check


def create_http_client(settings: Settings, transport: httpx.AsyncBaseTransport | None = None) -> httpx.AsyncClient:
    return httpx.AsyncClient(
        event_hooks={"request": [_host_guard(frozenset(settings.outbound_allowed_hosts))]},
        follow_redirects=False,
        timeout=httpx.Timeout(60.0, connect=5.0),
        limits=httpx.Limits(max_connections=20, max_keepalive_connections=5),
        trust_env=False,  # no proxy or certificate settings picked up from the environment
        transport=transport,
    )
