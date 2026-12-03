# AI Prompt 04 — Integrity Analysis: Answer-Timing Signals, Risk Score & Collusion Detection

## Role
Senior data scientist / Python engineer (statistics, anomaly detection, explainability). Attach
`PROJECT_SPEC.md` (§6, §7, **§12.5, §12.6**) and code from AI prompts 01–02.

## Principles
1. **Deterministic first:** all signals and the risk score are computed by transparent,
   unit-tested Python code (numpy/scipy/rapidfuzz/scikit-learn). The LLM is used **only** to write
   a short human explanation from the computed signals. Without the LLM the result is identical
   except `summarySource="template"`.
2. **Advisory only:** output is a hint for the teacher, never a verdict. Wording must be neutral
   ("unusually fast", "worth reviewing"), never accusatory.
3. **Explainable:** every signal includes evidence numbers the teacher can verify in the UI.
4. **Robust to small classes:** with < 5 cohort attempts, use absolute thresholds only and say so.

## Task (`app/integrity/`)

### 1. Attempt-level signals (input §12.5)
Compute per question: `expected_read_ms = 250 ms × wordCount + 1500 ms × optionCount` (tunable),
cohort median/IQR from `cohort.perQuestion`, robust z-score `z = (log t − log median) / (IQR-based σ)`.

| Code | Rule (initial thresholds, all configurable) | Weight |
|---|---|---|
| `FAST_CORRECT_HARD` | correct, difficulty Hard or cohort correctRate < 0.4, time < 0.25 × cohort median **and** < expected_read_ms | 25 (cap 40 total) |
| `FAST_ANSWERS_OVERALL` | ≥ 40 % of answered questions faster than expected_read_ms | 15 |
| `PERFECT_SCORE_FAST` | score ≥ 90 % with total time < 35 % of cohort median total | 20 |
| `IDLE_THEN_CORRECT` | single visit with long time (> p90 of cohort and > 3× median) ending in a correct answer to a hard question, repeated ≥ 2 times (pattern of looking something up) | 15 |
| `UNIFORM_TIMING` | coefficient of variation of per-question times < 0.15 across ≥ 10 questions (scripted/copied pacing) | 10 |
| `ANSWER_CHANGES_TO_CORRECT` | ≥ 3 answer changes that end correct on hard questions, cohort rarely changes | 10 |
| `SKIP_PATTERN` | many questions opened < 2 s then returned later and answered quickly & correctly | 10 |
| `VIOLATIONS_PRESENT` | any terminating violation (from `violations`) | 30 |
| `BRIEF_FOCUS_LOSSES` | ≥ 3 `BriefFocusLoss` events, more if clustered right before correct answers | 5–15 |
| `NETWORK_CHANGED` | `NetworkChanged` event present | 5 |

- `riskScore = min(100, Σ weights × severity factor)`; levels: Low < 30 ≤ Medium < 60 ≤ High
  (configurable). If cohort < 5, cap score at 60 unless `VIOLATIONS_PRESENT`.
- Each signal: `{code, severity, weight, questionRefs, evidence}` — evidence uses numbers only
  (ms, rates, counts). Sort by weight.
- Calibrate: write `scripts/calibrate.py` that simulates honest students (log-normal times
  scaled by difficulty & word count) and cheaters (fast-correct, look-up pauses, scripted pacing)
  and reports false-positive rate at each level. **Target: High level FPR < 2 % on simulated
  honest students**; document chosen thresholds in `docs/INTEGRITY_MODEL.md`.

### 2. Cohort-level collusion (input §12.6)
- **Shared wrong answers:** for each pair of attempts, count questions where both chose the **same
  wrong** `answerToken`; compare with expected chance (product of each wrong option's popularity).
  Score with a binomial/Poisson tail probability; flag pairs with p < 0.001 and ≥ 3 shared wrong.
- **Answer synchronisation:** for pairs, fraction of questions answered within ±10 s of each
  other (absolute epoch) in the same order; flag when well above the class distribution
  (z > 3) and ≥ 5 questions.
- **Essay similarity (local only, never sent to OpenRouter):** normalise (lowercase, NFC,
  strip punctuation), TF-IDF char n-grams (3–5) cosine + `rapidfuzz` token-set ratio; flag
  ≥ 0.85 for answers > 30 words. Exclude text that matches the question prompt itself.
- Combine into pair `level` Low/Medium/High with evidence. Complexity: O(n²) pairs is fine for
  n ≤ 300 (vectorise with numpy).

### 3. LLM summary (optional, low priority queue)
- Input to the LLM: **only** the computed signals list, score, level and the target `language`
  (`en|ru|kk`) — no raw answers, no essays, no refs. Output schema
  `{ "summary": string ≤ 600 chars }`.
- System prompt: neutral, factual tone; 2–4 sentences; mention the 1–3 strongest signals with
  numbers; end with a recommendation to review the timeline; never claim cheating as fact.
  Language must match `language` (Kazakh in Cyrillic).
- Template fallback in all three languages for every signal code (used on quota exhaustion,
  errors, or when disabled) — `summarySource="template"`.

### 4. Output
Exactly §12.5 / §12.6 result schemas, validated with Pydantic before the callback.

## Acceptance criteria
- Unit tests for every signal with hand-made timelines (positive and negative cases).
- Calibration script reproduces documented FPR/TPR; High-level FPR < 2 % on simulated honest data.
- Two attempts sharing 6 identical rare wrong answers are flagged High; random pairs are not.
- Essay pair with light paraphrase (≥ 0.85) flagged; unrelated essays not.
- Summaries generated in en/ru/kk (template path always tested; LLM path with FakeLlmClient).
- No essay text or answer content appears in any outbound OpenRouter request (test with a
  recording fake client).
