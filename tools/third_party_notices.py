#!/usr/bin/env python3
"""Regenerates the component table of THIRD_PARTY_NOTICES.md from CycloneDX JSON SBOMs (backend prompt 16 §7).

Everything above the marker line is hand-written (attribution notes, fonts, pinned versions) and kept as is;
everything below it is replaced by one table per SBOM. The API serves the file at /api/v1/legal/third-party.

    python3 tools/third_party_notices.py --notices apec-shield-backend/THIRD_PARTY_NOTICES.md sbom/*.json
"""
from __future__ import annotations

import argparse
import glob
import json
import os
import sys

from licence_gate import component_name, licence_sets

MARKER = "<!-- generated from the SBOMs by tools/third_party_notices.py: do not edit below -->"


def table(path: str) -> list[str]:
    with open(path, encoding="utf-8") as handle:
        bom = json.load(handle)
    rows = {}
    for component in bom.get("components", []) or []:
        licences = " OR ".join(" AND ".join(sorted(alt)) for alt in licence_sets(component)) or "see package"
        key = (component_name(component).lower(), component.get("version", ""))
        rows[key] = f"| {component_name(component)} | {component.get('version', '')} | {licences} |"
    title = os.path.splitext(os.path.basename(path))[0]
    lines = [f"### {title}", "", "| Component | Version | Licence |", "|---|---|---|"]
    lines += [rows[k] for k in sorted(rows)]
    return lines + [""]


def main(argv: list[str]) -> int:
    parser = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    parser.add_argument("sboms", nargs="+")
    parser.add_argument("--notices", required=True)
    args = parser.parse_args(argv)
    paths = sorted({p for pattern in args.sboms for p in glob.glob(pattern)})
    if not paths:
        print("notices: no SBOM files found", file=sys.stderr)
        return 2
    with open(args.notices, encoding="utf-8") as handle:
        head = handle.read().split(MARKER)[0].rstrip()
    body = [head, "", MARKER, "", "## All components (from the CycloneDX SBOMs)", ""]
    for path in paths:
        body += table(path)
    with open(args.notices, "w", encoding="utf-8", newline="\n") as handle:
        handle.write("\n".join(body).rstrip() + "\n")
    print(f"notices: {args.notices} regenerated from {len(paths)} SBOM(s)")
    return 0


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
