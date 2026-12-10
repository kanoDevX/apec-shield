# UX copy rules — frontend

The full rules live in [`apec-shield-backend/docs/UX_COPY_RULES.md`](../../apec-shield-backend/docs/UX_COPY_RULES.md)
(PROJECT_SPEC §14 #09 #11 #12). This page lists what they mean for screens in this app.

## Checks

- `npm run check:copy` scans every string in `src/locales/**` against `../tools/banned-phrases.txt` (the same list
  CI's `tools/banned_phrases.py` uses) plus a few patterns for fake social proof and fake urgency
  (star ratings, "trusted by 10 000", "only 3 left", "hurry"). It fails on any hit.
- Locale parity (`src/lib/lib.test.ts`) fails when en / ru / kk do not have the same keys, so no language
  can carry a message the others lack.

## In practice

| Screen                         | Rule                                                                                                              |
| ------------------------------ | ----------------------------------------------------------------------------------------------------------------- |
| Exam warnings, timers          | State the fact ("Little time left", "Leaving full screen is recorded"), never pressure or threats.                |
| Integrity panel, AI summaries  | AI _summarises recorded events for the teacher_; the teacher decides. No "AI detected cheating".                  |
| Consent, cookie notice         | No pre-ticked boxes; the notice only informs because there are no optional cookies; "OK" closes it.               |
| Confirm dialogs                | Cancel and Confirm have equal size; destructive actions say what is lost ("Grades stay, the account is deleted"). |
| Forms collecting personal data | One-line purpose note and a link to `/privacy` (`<PurposeNote />`).                                               |
| Errors                         | Say what to do next (guardian consent → college office), never internals.                                         |
| Unsubscribe                    | Opening the link changes nothing; a visible button confirms.                                                      |

## Adding text

1. Add the key to all three `src/locales/{en,ru,kk}/<namespace>.json` with the same meaning.
2. Run `npm run check:copy` and `npm test`.
3. Russian plurals need `_one`, `_few`, `_many` (and `_other`); Kazakh and English `_one`, `_other`.
