# Backend Prompt 15 — AI Gateway Extensions (Generation, Translation, Quality Review, Essay Assist, Calculated Variants)

## Role
Senior .NET integration engineer. Attach `PROJECT_SPEC.md` (§7, §12, **§13 F21–F24, §13.3**),
`ENGINEERING_STANDARDS.md`, and code from prompts 07 and 10–14. Reuse the existing job queue,
HMAC signing, callback handler and pseudonymiser from prompt 07 — **no new transport code**.

## Task
Add the new job types to `AiJobType`, DTOs matching §13.3 exactly (shared JSON Schemas from AI
prompt 05 `contracts/`), endpoints, feature-flag gates (prompt 14) and per-teacher quotas.

| Endpoint (Teacher + MFA + flag) | Input | Notes |
|---|---|---|
| `POST /ai/generate-questions` (`AiQuestionGeneration`) | multipart: source file (lecture PDF/DOCX/TXT ≤ 10 MB), `testId` or `bankCategoryId`, `count` 1–50, `types[]`, `difficultyMix {easy, medium, hard}` (%), `language`, `topicHint?` (≤ 200 chars) | same file validation as prompt 07; result is a draft (§12.4 + `sourceQuote`) — reviewed in the same UI as import |
| `POST /ai/translate` (`AiTranslation`) | `testId` or `questionIds[]`, `targetLanguage` | sends only question content; result creates a **new Draft test copy** in the target language after review (never overwrites the original) |
| `POST /ai/quality-review` (`AiQualityReview`) | `testId` | sends questions + item statistics (no student data); stores `QualityReport` with issues per question |
| `POST /ai/essay-assist` (`AiEssayAssist`, **off by default**, Admin enables) | `testId`, `questionId`, optional `attemptIds[]` | API scrubs PII from essays before sending (remove the student's own name/login, emails, phone numbers, IIN — 12-digit Kazakhstan ID — via regex + name list); refs are pseudonymised; results stored as **suggestions** only, teacher must confirm each grade |
| `POST /ai/calculated-variants` (`AiQuestionGeneration`) | `questionId` (Numeric) | returns a proposed `Calculated` definition; teacher previews with prompt 11's preview endpoint before saving |

Also:
- `QualityReport (Id, TestId, IssuesJson, Summary, CreatedAt)`; `EssaySuggestion (AttemptId,
  QuestionId, SuggestedPoints, Justification, RubricMatchesJson, AcceptedAt?, AcceptedBy?)`.
- Quotas: generation & translation count 1 unit per 10 questions; essay assist 1 unit per 5
  essays; return remaining quota in responses (`X-AI-Quota-Remaining`).
- Audit every AI request (who, what type, size) — never the content.
- Teacher-facing disclosure stored with each AI-created question (`Source=AiGenerated|AiTranslated`)
  and shown in the UI.

## Acceptance criteria
- Each endpoint returns 403 `FEATURE_DISABLED` when its flag is off.
- Essay-assist request body contains no names, logins, IINs or emails (unit test with seeded PII).
- Translation creates a new draft and leaves the source test untouched.
- Generated/translated questions flow through `POST /tests/{id}/questions/bulk` or bank insert
  with full validation.
