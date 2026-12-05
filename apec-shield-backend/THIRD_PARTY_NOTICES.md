# Third-party notices (backend)

Components bundled with the APEC Shield backend whose licences ask for attribution or a copy of the licence.
NuGet packages are listed with their licence in `Directory.Packages.props`; all are MIT, Apache-2.0 or BSD unless
noted here.

| Component | Version | Licence | Use |
|---|---|---|---|
| PDFsharp & MigraDoc (empira Software GmbH) | 6.2.4 | MIT | official PDF documents (BE13). **Pinned:** 6.5.0 and later are AGPL-3.0-only with a runtime licence check; upgrading needs a licence decision (`SupplyChainTests.PdfSharp_StaysOnTheMitLicensedLine`). |
| QRCoder (Raffael Herrmann and contributors) | 1.9.0 | MIT | verification QR code on the PDFs |
| Noto Sans Regular / Bold (Google, The Noto Project Authors) | — | SIL Open Font License 1.1 | embedded in the PDFs for Latin, Cyrillic and Kazakh; the licence text is in `src/ApecShield.Infrastructure/Resources/Fonts/OFL.txt` |
| ClosedXML | see `Directory.Packages.props` | MIT | XLSX exports |
| MailKit / MimeKit (.NET Foundation, Jeffrey Stedfast) | 5.0.0 | MIT | notification e-mail over SMTP (BE14) |
| Microsoft.FeatureManagement (+ .AspNetCore) | 4.8.0 | MIT | feature flags (BE14) |
| OpenTelemetry .NET (hosting, OTLP exporter, ASP.NET Core / HTTP / SqlClient instrumentation) | 1.21.0 | Apache-2.0 | traces, metrics and logs (BE14) |
| Serilog.Sinks.OpenTelemetry | 4.3.0 | Apache-2.0 | logs over OTLP (BE14) |

Observability containers referenced by `deploy/` (not bundled, pulled by the operator): OpenTelemetry Collector
Contrib (Apache-2.0), Prometheus (Apache-2.0), Grafana, Tempo and Loki (AGPL-3.0, run unmodified as separate
services), .NET Aspire dashboard (MIT).
