#!/usr/bin/env python3
"""Fails when user-facing text promises more than the platform does (backend prompt 16 §8, docs/UX_COPY_RULES.md).

Scans .resx, locale/template JSON, Markdown legal templates and email/PDF text resources for the phrases in
tools/banned-phrases.txt (case-insensitive substring). Exit code 0 = clean, 1 = match found.

    python3 tools/banned_phrases.py apec-shield-backend/src apec-shield-frontend apec-shield-ai
"""
from __future__ import annotations

import argparse
import os
import sys

EXTENSIONS = {".resx", ".json", ".md", ".txt", ".html", ".htm", ".po", ".yml", ".yaml"}
SKIP_DIRS = {"node_modules", "bin", "obj", ".git", "dist", "build", ".venv", "venv", "__pycache__", "TestResults"}
SKIP_FILES = {"packages.lock.json", "package-lock.json", "banned-phrases.txt"}


def load_phrases(path: str) -> list[str]:
    with open(path, encoding="utf-8") as handle:
        return [line.strip() for line in handle if line.strip() and not line.lstrip().startswith("#")]


def files(roots: list[str]):
    for root in roots:
        if os.path.isfile(root):
            yield root
            continue
        for directory, subdirs, names in os.walk(root):
            subdirs[:] = [d for d in subdirs if d not in SKIP_DIRS]
            for name in names:
                if name not in SKIP_FILES and os.path.splitext(name)[1].lower() in EXTENSIONS:
                    yield os.path.join(directory, name)


def scan(roots: list[str], phrases: list[str]) -> list[tuple[str, int, str]]:
    lowered = [(p, p.casefold()) for p in phrases]
    hits = []
    for path in files(roots):
        try:
            with open(path, encoding="utf-8") as handle:
                lines = handle.readlines()
        except (UnicodeDecodeError, OSError):
            continue
        for number, line in enumerate(lines, 1):
            text = line.casefold()
            hits += [(path, number, phrase) for phrase, low in lowered if low in text]
    return hits


def main(argv: list[str]) -> int:
    here = os.path.dirname(os.path.abspath(__file__))
    parser = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    parser.add_argument("roots", nargs="+", help="files or directories to scan (missing ones are skipped)")
    parser.add_argument("--phrases", default=os.path.join(here, "banned-phrases.txt"))
    args = parser.parse_args(argv)
    roots = [r for r in args.roots if os.path.exists(r)]
    hits = scan(roots, load_phrases(args.phrases))
    for path, number, phrase in hits:
        print(f"::error file={path},line={number},title=Banned phrase::'{phrase}' (see docs/UX_COPY_RULES.md)")
    print(f"banned phrases: {len(hits)} match(es) in {len(roots)} root(s)")
    return 1 if hits else 0


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
