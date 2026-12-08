"""`verify_hmac` dependency for every `/v1/*` route (spec §12.1). Any failure → 401 with an empty body."""

from __future__ import annotations

from fastapi import Request

from app.logging import get_logger
from app.security.hmac import (
    KEY_ID_HEADER,
    NONCE_HEADER,
    SIGNATURE_HEADER,
    TIMESTAMP_HEADER,
    HmacVerifier,
    SignedRequest,
)

log = get_logger("auth")


class UnauthorizedError(Exception):
    """Mapped to a bare 401 by the app's exception handler (no detail for the caller)."""


def request_path(request: Request) -> str:
    """The path exactly as sent (the API signs `Uri.AbsolutePath`, which keeps percent-encoding)."""
    raw = request.scope.get("raw_path")
    return raw.decode("latin-1") if raw else request.url.path


async def verify_hmac(request: Request) -> bytes:
    """Verifies the signature over the raw body bytes and returns them for the handler (read once, cached)."""
    verifier: HmacVerifier = request.app.state.verifier
    body = await request.body()
    headers = request.headers
    reason = verifier.verify(
        SignedRequest(
            key_id=headers.get(KEY_ID_HEADER),
            timestamp=headers.get(TIMESTAMP_HEADER),
            nonce=headers.get(NONCE_HEADER),
            signature=headers.get(SIGNATURE_HEADER),
            method=request.method,
            path=request_path(request),
            body=body,
        )
    )
    if reason is not None:
        log.warning("auth.rejected", reason=reason, path=request.url.path)
        raise UnauthorizedError
    return body
