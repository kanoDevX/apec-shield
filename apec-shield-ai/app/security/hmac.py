"""Request signatures shared with the API (spec §12.1).

    X-AS-Signature: v1=hex(HMAC_SHA256(secret, "{timestamp}.{nonce}.{METHOD}.{path}.{hex(SHA256(body))}"))

The secret is used as its UTF-8 bytes, exactly like the .NET side (`HmacSignature.Compute`). The shared test
vectors in `tests/hmac_vectors.json` are checked by both test suites.
"""

from __future__ import annotations

import hashlib
import hmac
import threading
import time
import uuid
from collections.abc import Callable
from dataclasses import dataclass
from typing import Protocol

KEY_ID_HEADER = "X-AS-KeyId"
TIMESTAMP_HEADER = "X-AS-Timestamp"
NONCE_HEADER = "X-AS-Nonce"
SIGNATURE_HEADER = "X-AS-Signature"
VERSION = "v1="
MAX_CLOCK_SKEW_SECONDS = 300
NONCE_TTL_SECONDS = 600


def compute_signature(secret: str, timestamp: int, nonce: str, method: str, path: str, body: bytes) -> str:
    body_hash = hashlib.sha256(body).hexdigest()
    canonical = f"{timestamp}.{nonce}.{method.upper()}.{path}.{body_hash}"
    digest = hmac.new(secret.encode("utf-8"), canonical.encode("utf-8"), hashlib.sha256).hexdigest()
    return VERSION + digest


def signatures_match(expected: str, received: str | None) -> bool:
    if received is None:
        return False
    return hmac.compare_digest(expected.encode("ascii"), received.strip().lower().encode("ascii", "replace"))


def sign_headers(key_id: str, secret: str, method: str, path: str, body: bytes, now: float | None = None) -> dict[str, str]:
    """Headers for an outbound signed request; a fresh timestamp and nonce every call (each retry included)."""
    timestamp = int(now if now is not None else time.time())
    nonce = str(uuid.uuid4())
    return {
        KEY_ID_HEADER: key_id,
        TIMESTAMP_HEADER: str(timestamp),
        NONCE_HEADER: nonce,
        SIGNATURE_HEADER: compute_signature(secret, timestamp, nonce, method, path, body),
    }


class NonceCache(Protocol):
    """Replay cache. In-memory today; a Redis implementation (SET NX EX) fits the same interface."""

    def add_if_new(self, nonce: str) -> bool:
        """Records the nonce; False when it was already seen within the TTL."""
        ...


class InMemoryNonceCache:
    """Nonces seen in the last `ttl_seconds`, bounded so a flood cannot exhaust memory."""

    def __init__(self, ttl_seconds: int = NONCE_TTL_SECONDS, max_entries: int = 100_000, clock: Callable[[], float] = time.monotonic) -> None:
        self._ttl = ttl_seconds
        self._max = max_entries
        self._clock = clock
        self._seen: dict[str, float] = {}
        self._lock = threading.Lock()

    def add_if_new(self, nonce: str) -> bool:
        now = self._clock()
        key = nonce.lower()
        with self._lock:
            expires = self._seen.get(key)
            if expires is not None and expires > now:
                return False
            if len(self._seen) >= self._max:
                self._purge(now)
                if len(self._seen) >= self._max:
                    return False  # refuse rather than forget nonces that are still valid
            self._seen[key] = now + self._ttl
            return True

    def _purge(self, now: float) -> None:
        for key in [k for k, expires in self._seen.items() if expires <= now]:
            del self._seen[key]

    def __len__(self) -> int:
        return len(self._seen)


@dataclass(frozen=True)
class SignedRequest:
    key_id: str | None
    timestamp: str | None
    nonce: str | None
    signature: str | None
    method: str
    path: str
    body: bytes


class HmacVerifier:
    """Verifies inbound requests: key id, ±300 s clock window, signature, then the nonce (recorded only when valid)."""

    def __init__(self, key_id: str, secret: str, nonces: NonceCache, clock: Callable[[], float] = time.time) -> None:
        self._key_id = key_id
        self._secret = secret
        self._nonces = nonces
        self._clock = clock

    def verify(self, request: SignedRequest) -> str | None:
        """Returns why the request is rejected (for the log only), or None when it is authentic and fresh."""
        if request.key_id is None or not hmac.compare_digest(request.key_id.encode(), self._key_id.encode()):
            return "key id"
        if request.timestamp is None or not request.timestamp.isdigit():
            return "timestamp"
        timestamp = int(request.timestamp)
        if abs(self._clock() - timestamp) > MAX_CLOCK_SKEW_SECONDS:
            return "timestamp"
        if request.nonce is None or not _is_uuid(request.nonce):
            return "nonce format"
        expected = compute_signature(self._secret, timestamp, request.nonce, request.method, request.path, request.body)
        if not signatures_match(expected, request.signature):
            return "signature"
        if not self._nonces.add_if_new(request.nonce):
            return "replayed nonce"
        return None


def _is_uuid(value: str) -> bool:
    try:
        return str(uuid.UUID(value)) == value.lower()
    except ValueError:
        return False
