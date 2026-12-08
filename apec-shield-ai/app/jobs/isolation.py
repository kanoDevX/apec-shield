"""Runs CPU-heavy parsing of untrusted files in a separate process with a hard timeout (AI prompt 01 §4).

A `ProcessPoolExecutor` cannot stop a task that hangs (a crafted PDF can loop forever), so every call gets its own
short-lived process from a "spawn" context; on timeout the process is killed. The event loop never blocks: the
wait happens in a thread. The function and its arguments must be picklable (module-level functions).
"""

from __future__ import annotations

import asyncio
import logging
import multiprocessing
import queue as queue_module
from collections.abc import Callable
from typing import Any

from app.jobs.model import ErrorCode, JobError

_CONTEXT = multiprocessing.get_context("spawn")


def _child(func: Callable[..., Any], args: tuple[Any, ...], results: Any) -> None:
    # Parsers (pypdf, pdfminer, openpyxl) log warnings that quote fragments of the file; nothing from the child may
    # reach stderr, so stdlib logging is switched off in this process.
    logging.disable(logging.CRITICAL)
    try:
        results.put(("ok", func(*args)))
    except JobError as error:
        results.put(("job_error", error.code.value))
    except MemoryError:
        results.put(("job_error", ErrorCode.FILE_TOO_LARGE.value))
    except Exception as error:  # noqa: BLE001 — the message may quote file content: only the type crosses the boundary
        results.put(("error", type(error).__name__))


def _run_blocking(func: Callable[..., Any], args: tuple[Any, ...], timeout: float) -> Any:
    results = _CONTEXT.Queue(maxsize=1)
    process = _CONTEXT.Process(target=_child, args=(func, args, results), daemon=True)
    process.start()
    answered = False
    try:
        try:
            kind, value = results.get(timeout=timeout)
            answered = True
        except queue_module.Empty:
            raise JobError(ErrorCode.TIMEOUT) from None
        if kind == "ok":
            return value
        if kind == "job_error":
            raise JobError(ErrorCode(value))
        raise JobError(ErrorCode.FILE_CORRUPT)
    finally:
        if answered:
            process.join(timeout=5)  # let a child that has answered exit on its own (flushes, interpreter shutdown)
        if process.is_alive():
            process.kill()
        process.join(timeout=5)
        results.close()


async def run_isolated(func: Callable[..., Any], *args: Any, timeout: float) -> Any:
    """Runs `func(*args)` in a child process; JobError(TIMEOUT) when it takes longer than `timeout` seconds."""
    return await asyncio.to_thread(_run_blocking, func, args, timeout)
