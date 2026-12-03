# Backend Prompt 11 — Calculated (Parametric) Questions & Per-Question Time Limits

## Role
Senior .NET engineer with numerical-computing care. Attach `PROJECT_SPEC.md` (§5 `Calculated`,
§6, **§13 F05–F06**), `ENGINEERING_STANDARDS.md`, and code from prompts 01–10.

## Why
Petroleum-engineering tests are full of calculations (hydrostatic pressure, flow rate, porosity,
Darcy's law, mud weight). If every student gets **different input values**, a neighbour's or a
chat's answer is worthless. This is one of the strongest anti-cheating tools available.

## Task

### 1. `Calculated` question type
- Definition (in `AnswerKeyJson`, see spec §5 example): variables
  `[{ name, min, max, step, decimals, unit? }]` (1–8 variables, names `^[a-zA-Z_][a-zA-Z0-9_]{0,15}$`),
  `formula` (string), `tolerance {type: absolute|relative, value}`, `answerDecimals`,
  `unit` (display), optional `sharedVariableGroup` (questions in the same group of one test reuse
  the same generated values, e.g. a multi-part well problem).
- Question text references variables as `{rho}`, `{h}`; the student DTO receives text with values
  substituted (formatted with the test language's number format) — **never the formula**.
- **Safe expression evaluator** — no `eval`, no Roslyn scripting, no DataTable.Compute:
  - Write a small tokenizer + shunting-yard / recursive-descent parser producing an AST.
  - Allowed: numbers, variables, `+ - * / ^`, parentheses, unary minus, functions
    `sqrt, abs, ln, log10, exp, sin, cos, tan, asin, acos, atan, min, max, round(x, n), pi, e`.
  - Limits: formula ≤ 500 chars, AST depth ≤ 32, ≤ 200 nodes; reject on parse error with a
    position-specific error code for the teacher UI (`FORMULA_INVALID`, `UNKNOWN_VARIABLE`, …).
  - Evaluate with `double`; detect NaN/∞/division by zero → regenerate values (max 20 tries) or
    fail publishing with `FORMULA_UNSTABLE`.
  - Use `decimal` rounding for final comparison display; tolerance comparison on `double`.
  - 100 % unit-test coverage incl. property-based tests (FsCheck, BSD) comparing against
    known results; fuzz the parser.
- Value generation at attempt start: for each variable pick `min + k*step` with CSPRNG, round to
  `decimals`; store in `AttemptQuestion.VariablesJson`; compute and store the expected answer
  server-side only (`ExpectedValue`), never sent to the client.
- Grading: parse student number (`,` or `.`), compare with tolerance; optional unit check is
  informational only.
- Teacher tools: `POST /questions/calculated/preview {definition, samples: 5}` → returns 5 sample
  value sets with computed answers (validates the formula before saving); publish validation runs
  1000 random samples to prove stability.
- Item analysis and AI timing analysis treat each attempt's variant as the same question.
- Import/export: Moodle XML `calculatedsimple`/`calculated` mapping (prompt 10).

### 2. Per-question time limit (F06)
- `Question.TimeLimitSeconds?` (10–3600). Allowed only when `NavigationMode = Linear`
  (validation `TIME_LIMIT_REQUIRES_LINEAR`).
- When the question is served, the server stores `QuestionDeadlineAt = now + limit` on the
  `AttemptQuestion`; answers after it (+2 s grace) → 409 `QUESTION_TIME_EXPIRED`; the server
  auto-advances (next `GET` allowed, previous answer locked). The student DTO includes
  `questionDeadlineAt`.
- Hub push `QuestionExpired {position}` so the client advances even if idle.
- Timing analysis receives `timeLimitMs` per question (AI prompt 04 ignores "fast" signals that are
  explained by a short limit).

## Acceptance criteria
- Two students get different values for the same calculated question; each is graded correctly
  against their own values (integration test).
- The client payload never contains `formula`, `ExpectedValue` or variable ranges (snapshot test).
- Malicious formulas (`System.IO…`, `while`, 10 000 nested parentheses) are rejected safely.
- Per-question limit: answer after expiry rejected; auto-advance works.
