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
