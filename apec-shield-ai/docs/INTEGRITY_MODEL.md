# Integrity model (AI prompt 04)

The attempt and cohort analyses give the teacher a **hint**, never a verdict. Every number is computed
deterministically in `app/integrity/`; the LLM only rewrites the summary from facts with no refs, answers or essay
text. If the LLM is off (`INTEGRITY_LLM_SUMMARY=false`), out of quota or unavailable, a template in en/ru/kk is used.
All thresholds live in `app/integrity/model.py` (`Thresholds`).

## Attempt signals (`attempt.py`)

Expected reading time = 250 ms × words + 1500 ms × options. A question is *hard* when its difficulty is `Hard` or the
cohort answered it correctly less than 40 % of the time.

| Code | Fires when | Weight |
|---|---|---|
| `FAST_CORRECT_HARD` | a hard question answered correctly in < 0.25 × cohort median **and** < reading time (small cohort: < 0.4 × reading time) | 25, +5 per extra question, max 40 |
| `FAST_ANSWERS_OVERALL` | ≥ 40 % of ≥ 5 answered questions faster than their reading time | 15 |
| `PERFECT_SCORE_FAST` | score ≥ 90 % in < 0.35 × the cohort's summed medians (small cohort: < 0.5 × summed reading time) | 20 |
| `IDLE_THEN_CORRECT` | ≥ 2 hard questions with a single visit, correct, longer than the cohort p90 and 3 × the median | 15, +5 per extra, max 30 |
| `UNIFORM_TIMING` | coefficient of variation of ≥ 10 answer times < 0.15 (< 0.08: strong) | 10 (strong 20) |
| `ANSWER_CHANGES_TO_CORRECT` | ≥ 3 hard questions changed and ending correct | 10 |
| `SKIP_PATTERN` | ≥ 3 correct questions: a < 2 s glance first, then a return shorter than reading time | 10 |
| `VIOLATIONS_PRESENT` | a terminating violation or status `TerminatedViolation` (severity always High) | 30 |
| `BRIEF_FOCUS_LOSSES` | ≥ 3 brief focus losses; +5 if ≥ 2 come within 30 s before a correct answer, +5 more if ≥ 4 | 5–15 |
| `NETWORK_CHANGED` | the network changed during the attempt | 5 |

The cohort p90 comes from a log-normal fitted to the median and the interquartile range.

**Score.** Score = sum of the weights, capped at 100. Levels: Low < 30 ≤ Medium < 60 ≤ High. A signal's severity
follows its weight: ≥ 25 High, ≥ 10 Medium, otherwise Low.

**Small cohort.** With fewer than 5 attempts, cohort statistics are ignored and only the absolute thresholds apply.
The score is then capped at 59, so timing alone never reaches High. Violations lift the cap. The flag `absoluteOnly`
in the evidence and a sentence in the summary say so.

## Calibration

`scripts/calibrate.py` simulates the students:

- **Honest students.** Correctness comes from ability; answer times are log-normal, scaled by difficulty and
  reading time. Some answers are changed, some questions are glanced at and revisited, and some focus losses are
  brief.
- **Three kinds of cheater:**
  - *leaked key*: 60 % of the hard questions answered correctly in 8–20 % of the reading time.
  - *lookup*: 3–5 hard questions with one long pause each, then a correct answer.
  - *scripted*: an almost constant pace on every question.

Each scenario runs on a 20-question test in two settings: a full class of 30 and a small class of 4. The table below
uses 2000 honest students and 500 of each cheater kind, seeds 7 / 11 / 23.

| population | Low | Medium | High |
|---|---|---|---|
| full: honest | 99.3–99.8 % | 0.2–0.7 % | **0 %** |
| full: leaked key | 0 % | 99.6–99.8 % | 0.2–0.4 % |
| full: lookup | 60–62 % | 38–40 % | 0–0.2 % |
| full: scripted | 0 % | 26–84 % | 16–74 % |
| small: honest | 100 % | 0 % | **0 %** |
| small: leaked key | 0 % | 100 % | 0 % |
| small: lookup | 100 % | 0 % | 0 % |
| small: scripted | 0.2–39 % | 61–99.8 % | 0 % |

- **False positives.** The target was a High-level false-positive rate below 2 %. The measured rate is 0 % in both
  settings, and Medium is below 1 %.
- **Lookup cheaters** are the hardest case. A single long pause looks like honest thinking, so they reach Medium only
  when the pauses repeat. In a small class they are invisible, because there is no cohort p90 to compare against.
- **Leaked-key cheaters** stay mostly at Medium on purpose. Speed alone is never enough for High; High needs a second
  independent signal.

`tests/test_integrity.py::test_calibration_meets_the_documented_targets` reruns a smaller version on every test run.

## Cohort collusion (`cohort.py`)

Each pair of attempts is checked in three ways.

**Shared rare wrong answers.**

- A wrong token is *rare* when at most 20 % of the class gave it on that question.
- The chance that two students share it is Σ p(t)², summed over the rare wrong tokens of each question both answered.
- The number of rare wrong answers a pair shares is compared with a Poisson distribution of that mean.
- The pair is flagged at ≥ 3 shared and p < 0.001. At ≥ 6 shared it is High.
- Popular wrong answers (a common misconception) are counted in `sharedWrongAnswers` but are no evidence. An earlier
  version counted every wrong token: in a simulated random class of 30 it flagged about 1 pair in 13 000, and copied
  popular mistakes were not told apart from copied rare ones.

**Answer synchronisation.**

- Two answers are *synced* when they were given within 10 s of each other.
- The chance of that on a question is the share of all pairs of the class synced on it.
- The pair's count is compared with a Poisson distribution of the summed chance.
- The pair is flagged only when the count is ≥ 5, p < 0.0001 **and** the pair is synced on ≥ 70 % of the common
  questions.
- The share condition is needed because classmates with the same pace drift in and out of sync, while a follower
  stays in it. A robust z-score against the class (the first design) flagged a few honest pairs in every simulated
  class.

**Essay similarity** (`essays.py`, computed locally; essays never leave the service):

- Each essay is turned into hashed character 3–5-gram counts: sublinear term frequency, 2^15 dimensions,
  L2-normalised.
- N-grams that appear in ≥ 80 % of a question's essays are dropped, when there are ≥ 5 essays. This removes copied
  prompt text.
- Similarity = 0.6 × cosine + 0.4 × rapidfuzz `token_set_ratio`.
- Essays of 30 words or fewer are ignored, at most 500 essays per question.
- Pairs are flagged at ≥ 0.85; ≥ 0.92 is High.
- **Deviation from the prompt:** the prompt suggests TF-IDF. IDF over a handful of essays on the same question pushed
  down exactly the shared phrases that make a paraphrase, and a light paraphrase scored 0.65. Term frequency with the
  common-n-gram filter scores it 0.93, while unrelated essays on the same question score about 0.36.

**Pair level.**

- *High*: rare shared wrong ≥ 6, essay ≥ 0.92, or two different flags.
- *Medium*: one flag.
- *Low*: reported only for ≥ 3 rare shared with p < 0.01.

Pairs are sorted High first; at most 5000 are returned.

Results on simulated random classes (30 students, 20 questions, `tests/test_integrity.py::random_class`):

- 1 of 26 100 pairs over 60 classes was flagged (Medium).
- A pair sharing 6 planted rare wrong answers is High.
- A follower answering within ±4 s of a leader is flagged.

## Libraries

numpy and rapidfuzz (both MIT) cover the vector maths and the fuzzy matching. scipy and scikit-learn were not added.
The statistics needed (Poisson tail, log-normal quantile, cosine) take a few lines, and the two packages would add
about 100 MB to the image.

## Privacy

The LLM receives only the risk score, level, signal codes, weights and numeric evidence for an attempt. For a cohort
it receives pair counts and the numeric evidence of the strongest pairs. It never receives attempt or question refs,
answer tokens or essay text; `test_cohort_job_never_sends_essays_answers_or_refs_to_the_llm` checks this.
