# UX copy rules (truthful wording)

Applies to every text the platform shows or sends: UI strings, e-mails, PDFs, legal templates, error messages
(PROJECT_SPEC §14 #09 #11 #12). CI runs `tools/banned_phrases.py` over `.resx`, locale/template JSON and Markdown
resources and fails on any phrase in `tools/banned-phrases.txt`.

## Rules

1. **No absolute security or integrity claims.** The platform *reduces* and *records* integrity risks; it does not
   make cheating impossible. Say "the test records tab switches" – not "cheat-proof" or "100% secure".
2. **AI suggests, people decide.** AI output is a *suggestion* or a *summary for the teacher*. Never "AI detects
   cheating" or "AI grades your test". Violations are *signals* a teacher reviews; they are never a verdict.
3. **Free of charge.** The service is free for students; never imply payment, premium tiers or trials.
4. **Say what is stored and for how long.** When a screen collects data, link the privacy policy; do not say
   "we never store anything" when the audit log keeps records.
5. **Plain, neutral, the same in three languages.** en / ru / kk texts carry the same meaning; no stronger promise in
   one language than in another.
6. **No dark patterns.** No pre-ticked consent boxes, no "are you sure you want to miss out" wording, the
   unsubscribe link is as visible as other footer links.
7. **Errors explain the next step** ("Contact the college office to record guardian consent") without exposing
   internals (no stack traces, no table names, no other users' data).

## Examples

| Avoid | Use instead |
|---|---|
| Cheat-proof exams | Exams with integrity monitoring the teacher can review |
| AI detects cheating | AI summarises recorded events for the teacher |
| 100% secure | Data is encrypted in transit and access is logged |
| Невозможно списать | Платформа фиксирует нарушения, преподаватель их проверяет |
| Көшіру мүмкін емес | Платформа бұзушылықтарды тіркейді, оларды оқытушы қарайды |

Adding a phrase: append it to `tools/banned-phrases.txt` (one per line, case-insensitive substring). This file
itself is not scanned.
