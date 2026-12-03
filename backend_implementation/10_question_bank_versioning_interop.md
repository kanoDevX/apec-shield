# Backend Prompt 10 — Question Bank, Random Draw Rules, Versioning & Import/Export Formats

## Role
Senior .NET engineer. Attach `PROJECT_SPEC.md` (§4, §5, **§13 F01–F04, §13.1**),
`ENGINEERING_STANDARDS.md`, and the code from prompts 01–09.

## Task

### 1. Question bank (F01)
- Entities from §13.1: `QuestionBankCategory` (tree, materialised `Path` like `/drilling/mud/`
  for fast subtree queries, max depth 6), `BankQuestion`, `BankQuestionVersion` (immutable),
  tags (normalised lowercase, ≤ 10 per question, table `BankQuestionTag`).
- Ownership: categories belong to a teacher; sharing with co-teachers through
  `ModuleCollaborator` is handled in prompt 13 — here add `BankShare (CategoryId, TeacherId,
  Role Viewer|Editor)`. Every access check goes through `IBankAccessPolicy`. Extend RLS (prompt 02)
  to the new tables.
- Endpoints `/api/v1/bank`: categories CRUD + move (prevent cycles), questions CRUD with search
  (full-text on text via SQL Server Full-Text Index or `LIKE` fallback), filters (category subtree,
  type, difficulty, tags, used-in-test, created by AI), bulk move/tag/archive, usage stats
  (tests using it, times served, p-value from item analysis).
- "Save to bank" from a test question and "Add from bank" into a test (copies the **version
  reference**, not the text).

### 2. Versioning (F03)
- Editing a bank question creates `BankQuestionVersion VersionNo+1`; `CurrentVersionId` moves.
  Old versions are never modified or deleted while referenced.
- `Question` (test question) gains `BankQuestionVersionId?`. On attempt creation, each
  `AttemptQuestion` stores `QuestionVersionId` → results, grading and reviews always use the exact
  version the student saw.
- When a newer version exists, the test builder shows "Update to v3" (allowed only for unlocked
  tests). `GET /bank/questions/{id}/versions` + diff endpoint (field-level diff JSON).

### 3. Random draw rules (F02)
- `TestDrawRule` (§13.1). A test may mix fixed questions and rules.
- Publish validation: for each rule, the matching pool size ≥ `Count` (`DRAW_POOL_TOO_SMALL` with
  numbers); warn when pool < 2 × Count ("students will often get the same questions").
- At attempt start: draw per rule with `RandomNumberGenerator`, **without replacement across
  rules**, then shuffle globally if `ShuffleQuestions`. Persist the drawn version ids.
- Fairness option `BalanceDifficulty`: when a rule has no difficulty filter, draw proportionally
  from Easy/Medium/Hard so all students get similar difficulty.
- Statistics (prompt 06) are computed per bank question version across tests.

### 4. Import/export formats (F04) — `IQuestionFormatConverter` strategy per format
| Format | Import | Export | Notes |
|---|---|---|---|
| APEC Shield JSON (`.asq.json`, versioned schema) | ✅ | ✅ | lossless backup of categories + questions + images (zip) |
| Moodle XML | ✅ | ✅ | multichoice, truefalse, shortanswer, numerical, matching, essay, cloze (→ FillInTheBlanks where possible), calculated(simple) → Calculated; categories from `$course$/...` |
| GIFT | ✅ | ✅ | text format; parse escapes (`\~ \= \# \{ \}`) correctly |
| Aiken | ✅ | ❌ | simple multiple choice |
| QTI 2.1 (IMS content package zip) | ✅ | ✅ | choiceInteraction, textEntry, extendedText, order, match; unsupported interactions reported |
- Import pipeline: upload (file rules from spec §10 #04, XML via secure `XmlReaderSettings`:
  `DtdProcessing.Prohibit`, `XmlResolver = null`, max chars) → parse → **preview report**
  (per-item: OK / converted with loss / unsupported + reason) → confirm → insert into a chosen
  category in one transaction. Embedded images (base64 in Moodle XML, files in QTI) go through
  the image pipeline from prompt 04 (re-encode, size limits).
- Export: stream a file; images embedded; HTML sanitised; CSV/Excel not used for questions.
- Golden tests with real-world sample files for each format (generate samples covering all
  supported types, Cyrillic text, special characters).

## Acceptance criteria
- Editing a bank question after students took a test does not change their review/grade (test).
- 30 students taking a test with rules "10 from Drilling (pool 40)" get different sets; no student
  gets duplicates; publish fails with a clear error when the pool is too small.
- Moodle XML exported from a Moodle 4.x sample imports with a correct preview report; GIFT round-trip
  (export → import) is lossless for supported types.
- XXE payload in an XML import is rejected/neutralised (test).
- Teacher B cannot see Teacher A's bank unless shared (404).
