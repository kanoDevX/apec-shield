# Licence exceptions

`tools/licence_gate.py` fails CI for any component whose licence is not on the allow-list
(MIT, MIT-0, Apache-2.0, BSD-2-Clause, BSD-3-Clause, ISC, OFL-1.1, MPL-2.0, Zlib, Unicode, PSF-2.0, MIT-CMU) or that has no licence
data at all. A component may pass only if it is listed below **with a justification**. The first column is the
package name as it appears in the SBOM; a trailing `*` matches a name prefix. Keep this list short: every row is a
decision someone has to be able to defend.

| Package | Licence | Justification |
|---|---|---|
| SonarAnalyzer.CSharp | LGPL-3.0-only | Roslyn analyzer used at build time only (`PrivateAssets=all`); it is not shipped in the API image or linked into the product. Listed in case the SBOM includes development dependencies. |
| pypdfium2 | BSD-3-Clause / Apache-2.0 (free text) | AI service PDF rendering (via pdfplumber). The package publishes "BSD-3-Clause, Apache-2.0, dependency licenses" as free text instead of an SPDX expression; the bundled PDFium binary is BSD-3-Clause. Permissive; listed only because the text cannot be parsed. |
| runtime.* | Microsoft .NET Library License (URL only) | Legacy .NET platform runtime packages (`runtime.<rid>.*`) pulled transitively; published by Microsoft with the old licence URL instead of an SPDX id; the same code is MIT in dotnet/runtime. Remove once no transitive reference remains. |

## Not allowed without a licence decision

- **GPL / AGPL / LGPL** libraries linked into the API, the AI service or the frontend bundle. PDFsharp 6.5.0+ is
  AGPL-3.0-only: the backend stays on 6.2.x (`SupplyChainTests.PdfSharp_StaysOnTheMitLicensedLine`).
- **SSPL, BUSL, Commons Clause, "non-commercial"** or any source-available licence.
- Components with **no licence** information.

Containers run unmodified as separate services (Grafana, Loki, Tempo – AGPL-3.0) are not part of the SBOMs; they are
listed in `THIRD_PARTY_NOTICES.md`.
