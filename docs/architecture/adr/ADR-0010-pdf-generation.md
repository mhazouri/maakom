# ADR-0010 – PDF generation

**Status:** Accepted

## Decision
PDFsharp 6 (MIT) with an embedded IBM Plex Sans font resolver (no system fonts in containers) renders the demonstration GOP
(watermarked "DEMO – NOT A VALID FINANCIAL GUARANTEE") and the governance PDF report. QuestPDF was not chosen because its community
licence has revenue conditions unsuitable for a government evaluation.

## Consequences
− PDFsharp has no Arabic shaping; PDFs are English-only (Arabic content is available in the UI). Documented in KNOWN_LIMITATIONS.md.
