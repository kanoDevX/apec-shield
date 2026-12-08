#!/usr/bin/env python3
"""Licence gate over CycloneDX JSON SBOMs (backend prompt 16 §7, PROJECT_SPEC §14 #08 #19).

Every component must carry a licence from the allow-list. A component whose licence is missing, unknown or not
allowed fails the gate unless docs/LICENSE_EXCEPTIONS.md lists it (name or name prefix ending in '*') with a
justification. Exit code 0 = pass, 1 = violations, 2 = usage error.

    python3 tools/licence_gate.py --exceptions apec-shield-backend/docs/LICENSE_EXCEPTIONS.md sbom/*.json
"""
from __future__ import annotations

import argparse
import glob
import json
import re
import sys
from dataclasses import dataclass

ALLOWED = {
    "MIT", "MIT-0", "Apache-2.0", "BSD-2-Clause", "BSD-3-Clause", "ISC", "OFL-1.1", "MPL-2.0", "Zlib",
    "Unicode-DFS-2016", "Unicode-3.0", "Unicode-TOU",
    "PSF-2.0",  # Python Software Foundation licence (typing-extensions, defusedxml): permissive
    "MIT-CMU",  # Pillow's historical PIL licence: permissive, MIT-like
}

# Licence URLs and free-text names some packages still publish instead of an SPDX id.
ALIASES = {
    "mit": "MIT", "the mit license": "MIT", "mit license": "MIT",
    "https://opensource.org/licenses/mit": "MIT", "http://opensource.org/licenses/mit": "MIT",
    "https://licenses.nuget.org/mit": "MIT",
    "apache 2.0": "Apache-2.0", "apache-2.0": "Apache-2.0", "apache license 2.0": "Apache-2.0",
    "apache software license": "Apache-2.0", "apache license, version 2.0": "Apache-2.0",
    "http://www.apache.org/licenses/license-2.0": "Apache-2.0",
    "https://www.apache.org/licenses/license-2.0": "Apache-2.0",
    "http://www.apache.org/licenses/license-2.0.html": "Apache-2.0",
    "https://licenses.nuget.org/apache-2.0": "Apache-2.0",
    "bsd": "BSD-3-Clause", "bsd license": "BSD-3-Clause", "new bsd license": "BSD-3-Clause",
    "https://opensource.org/licenses/bsd-3-clause": "BSD-3-Clause",
    "isc license": "ISC", "isc license (iscl)": "ISC",
    "mozilla public license 2.0 (mpl 2.0)": "MPL-2.0",
    "psfl": "PSF-2.0", "python software foundation license": "PSF-2.0", "psf": "PSF-2.0",
}


@dataclass(frozen=True)
class Finding:
    sbom: str
    name: str
    version: str
    licences: tuple[str, ...]


def normalise(value: str) -> str:
    key = value.strip().rstrip("/").lower()
    return ALIASES.get(key, value.strip())


def licence_sets(component: dict) -> list[set[str]]:
    """Alternatives the component may be used under; each alternative is a set of licences that all apply."""
    alternatives: list[set[str]] = []
    for entry in component.get("licenses", []) or []:
        if "expression" in entry:
            for branch in re.split(r"\s+OR\s+", entry["expression"].strip("() ")):
                alternatives.append({normalise(p.strip("() ")) for p in re.split(r"\s+AND\s+", branch)})
            continue
        lic = entry.get("license", {})
        value = lic.get("id") or lic.get("name") or lic.get("url") or ""
        if value:
            alternatives.append({normalise(value)})
    return alternatives


def is_allowed(component: dict) -> bool:
    return any(alt and alt <= ALLOWED for alt in licence_sets(component))


def load_exceptions(path: str | None) -> list[str]:
    """Rows of the first table column in LICENSE_EXCEPTIONS.md; '*' at the end matches a prefix."""
    if not path:
        return []
    names = []
    with open(path, encoding="utf-8") as handle:
        for line in handle:
            cells = [c.strip().strip("`") for c in line.strip().strip("|").split("|")]
            if len(cells) < 3 or not line.lstrip().startswith("|") or set(cells[0]) <= {"-", ":", " "}:
                continue
            if cells[0].lower() in {"package", "component"} or not cells[-1]:
                continue
            names.append(cells[0].lower())
    return names


def excepted(name: str, exceptions: list[str]) -> bool:
    lowered = name.lower()
    return any(lowered.startswith(e[:-1]) if e.endswith("*") else lowered == e for e in exceptions)


def component_name(component: dict) -> str:
    group = component.get("group")
    return f"{group}/{component['name']}" if group else component.get("name", "?")


def scan(paths: list[str], exceptions: list[str]) -> tuple[int, list[Finding]]:
    checked, findings = 0, []
    for path in paths:
        with open(path, encoding="utf-8") as handle:
            bom = json.load(handle)
        for component in bom.get("components", []) or []:
            if component.get("type") not in (None, "library", "framework", "file"):
                continue
            checked += 1
            name = component_name(component)
            if is_allowed(component) or excepted(name, exceptions):
                continue
            seen = tuple(sorted({l for alt in licence_sets(component) for l in alt})) or ("(none)",)
            findings.append(Finding(path, name, component.get("version", "?"), seen))
    return checked, findings


def main(argv: list[str]) -> int:
    parser = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    parser.add_argument("sboms", nargs="+", help="CycloneDX JSON files (globs allowed)")
    parser.add_argument("--exceptions", help="docs/LICENSE_EXCEPTIONS.md")
    args = parser.parse_args(argv)
    paths = sorted({p for pattern in args.sboms for p in glob.glob(pattern)})
    if not paths:
        print("licence gate: no SBOM files found", file=sys.stderr)
        return 2
    checked, findings = scan(paths, load_exceptions(args.exceptions))
    for f in findings:
        print(f"::error title=Licence not allowed::{f.name} {f.version}: {', '.join(f.licences)} ({f.sbom})")
    print(f"licence gate: {checked} component(s) checked in {len(paths)} SBOM(s), {len(findings)} violation(s)")
    return 1 if findings else 0


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
