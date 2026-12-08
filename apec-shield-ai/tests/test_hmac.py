import base64
import json
from pathlib import Path

import pytest

from app.security.hmac import (
    HmacVerifier,
    InMemoryNonceCache,
    SignedRequest,
    compute_signature,
    sign_headers,
    signatures_match,
)

VECTORS = json.loads((Path(__file__).parent / "hmac_vectors.json").read_text(encoding="utf-8"))["vectors"]


@pytest.mark.parametrize("vector", VECTORS, ids=[v["name"] for v in VECTORS])
def test_signature_matches_shared_vector(vector):
    body = base64.b64decode(vector["bodyBase64"])
    signature = compute_signature(
        vector["secret"], vector["timestamp"], vector["nonce"], vector["method"], vector["path"], body
    )
    assert signature == vector["signature"]


def test_signatures_match_is_case_insensitive_and_rejects_others():
    signature = compute_signature("s" * 32, 1, "n", "POST", "/p", b"a")
    assert signatures_match(signature, signature.upper().replace("V1=", "v1="))
    assert not signatures_match(signature, signature[:-1] + ("1" if signature[-1] == "0" else "0"))
    assert not signatures_match(signature, None)
    assert not signatures_match(signature, "")


def _request(headers, body=b"{}", path="/v1/jobs/attempt-analysis", method="POST"):
    return SignedRequest(
        key_id=headers.get("X-AS-KeyId"),
        timestamp=headers.get("X-AS-Timestamp"),
        nonce=headers.get("X-AS-Nonce"),
        signature=headers.get("X-AS-Signature"),
        method=method,
        path=path,
        body=body,
    )


def test_verifier_accepts_valid_then_rejects_replay_skew_key_and_tampering():
    secret = "x" * 40
    now = 1_780_000_000
    verifier = HmacVerifier("api-1", secret, InMemoryNonceCache(), clock=lambda: now)
    headers = sign_headers("api-1", secret, "POST", "/v1/jobs/attempt-analysis", b"{}", now=now)

    assert verifier.verify(_request(headers)) is None
    assert verifier.verify(_request(headers)) == "replayed nonce"

    fresh = sign_headers("api-1", secret, "POST", "/v1/jobs/attempt-analysis", b"{}", now=now)
    assert verifier.verify(_request(fresh, body=b'{"x":1}')) == "signature"
    assert verifier.verify(_request(fresh, path="/v1/jobs/cohort-analysis")) == "signature"
    assert verifier.verify(_request({**fresh, "X-AS-KeyId": "other"})) == "key id"

    old = sign_headers("api-1", secret, "POST", "/v1/jobs/attempt-analysis", b"{}", now=now - 301)
    assert verifier.verify(_request(old)) == "timestamp"
    assert verifier.verify(_request({**fresh, "X-AS-Nonce": "not-a-uuid"})) == "nonce format"
    # The tampered attempts above did not burn the nonce: the genuine request still passes once.
    assert verifier.verify(_request(fresh)) is None


def test_nonce_cache_expires_and_is_bounded():
    clock = [0.0]
    cache = InMemoryNonceCache(ttl_seconds=600, max_entries=2, clock=lambda: clock[0])
    assert cache.add_if_new("a")
    assert not cache.add_if_new("A")
    assert cache.add_if_new("b")
    assert not cache.add_if_new("c"), "full of live nonces: refuse rather than forget"
    clock[0] = 601
    assert cache.add_if_new("a")
    assert cache.add_if_new("c")
