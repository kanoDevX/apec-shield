# AI Prompt 06 — Question Generation from Lecture Material, Translation & Calculated Variants

## Role
Senior Python/LLM engineer. Attach `PROJECT_SPEC.md` (§5, §7, §12, **§13 F05, F21, F22, §13.3**),
`ENGINEERING_STANDARDS.md`, and code from AI prompts 01–05. Reuse the job framework, OpenRouter
client, file extraction (prompt 03 document model) and validators — add new job handlers only.

## Task

### 1. `question-generation` job (F21)
- Input: lecture file + `meta {jobId, language, count 1–50, types[], difficultyMix, topicHint?}`.
- Pipeline:
  1. Extract the document model (prompt 03). Reject if < 500 characters of usable text
     (`SOURCE_TOO_SHORT`).
  2. **Segment** into topical passages (headings, paragraphs; ~800–1500 tokens), score passages
     for "testable content" (definitions, numbers, processes, cause–effect) with a cheap heuristic.
  3. **Plan** (1 LLM call): allocate the requested count across passages and types according to
     `difficultyMix` and `types` (Bloom levels: Easy = remember/understand, Medium = apply,
     Hard = analyse/evaluate).
  4. **Generate** per passage batch (structured output = §12.4 schema + `sourceQuote` ≤ 300 chars
     copied verbatim from the passage + `bloomLevel`). Rules in the system prompt:
     questions must be answerable **only** from the passage; exactly one defensible correct
     answer for SingleChoice; distractors plausible, same length/grammar class, no "all of the
     above"/"none of the above", no negations unless bolded; language = `language` (Kazakh in
     Cyrillic, correct terminology); no trivia about page numbers or authors.
  5. **Verify** (second LLM pass on a different model when available): for each question,
     answer it from the passage blind (without the key); if the verifier's answer ≠ key or it finds
     2 correct options → drop or flag `VERIFICATION_FAILED` with lowered confidence.
  6. Deterministic checks: `sourceQuote` must be a substring of the source (fuzzy ≥ 0.9) else
     flag `QUOTE_NOT_FOUND`; dedupe; type rules (prompt 03 §5).
- All generated answers are `answerSource="AiSuggested"` → the teacher must confirm (UI rule).
- Budget: ≤ 2 + ceil(count / 10) × 2 LLM calls; honour priority queue.

### 2. `translation` job (F22)
- Input: questions (text, options, answer keys, explanations) + source/target language.
- Translate with a terminology glossary for petroleum engineering in en/ru/kk
  (`app/translation/glossary.yaml`, e.g. "drilling mud ↔ буровой раствор ↔ бұрғылау ерітіндісі",
  "porosity ↔ пористость ↔ кеуектілік", "blowout preventer ↔ превентор ↔ превентор") — enforce
  glossary terms in the prompt and verify afterwards (warning `GLOSSARY_TERM_MISSING`).
- Preserve: placeholders `{var}` and `[[b1]]`, numbers, units, formulas, HTML-free plain text,
  option count and order (the answer key maps by index). Validate these invariants
  deterministically; fail the item if broken.
- ShortAnswer accepted answers: translate and **also keep originals** as accepted variants.
- Output keeps the same `clientRef`s.

### 3. `calculated-variants` job (F05 helper)
- Input: a Numeric question with its fixed numbers. Output: proposed `Calculated` definition —
  identify the input quantities in the text, replace with `{vars}`, propose realistic ranges
  (physically sensible for petroleum context, e.g. depth 500–4000 m, density 1.0–2.2 g/cm³),
  step/decimals, formula reproducing the original answer, tolerance and unit.
- **Deterministic verification:** evaluate the proposed formula (port of the backend's safe
  evaluator grammar in Python, same functions) with the original values → must equal the
  original answer within tolerance; reject otherwise (`FORMULA_MISMATCH`). Sample 200 random
  value sets → no NaN/∞.

## Acceptance criteria
- From a 10-page Russian drilling lecture, generating 20 questions returns ≥ 18 valid questions
  with verbatim `sourceQuote`s found in the source; verification removes injected
  ambiguous items (test with FakeLlmClient scenarios + optional live run).
- Translation ru → kk preserves placeholders, numbers and option order (property tests) and uses
  glossary terms.
- Calculated variant for "hydrostatic pressure at 2500 m with mud density 1.2 g/cm³" yields a
  formula that reproduces the original answer.
