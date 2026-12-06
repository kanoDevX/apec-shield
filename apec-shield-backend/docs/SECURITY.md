# APEC Shield backend — security controls

Status of the 20 mandatory controls of `PROJECT_SPEC.md` §10 in the ASP.NET Core API, with the code that
implements each one and the tests that prove it. Paths are relative to `apec-shield-backend/`; tests are
`Class.Method` in `tests/ApecShield.UnitTests` (**U**) or `tests/ApecShield.IntegrationTests` (**I**).
Controls that also have a frontend or AI-service side list that side under *Other layers*; it is delivered
by the frontend and AI prompts and verified there.

| # | Control | Where implemented | How it is tested | Status |
|---|---|---|---|---|
| 01 | SQL injection | EF Core LINQ only; raw SQL banned (`*Raw` APIs). RLS predicates + least-privilege logins: `deploy/sql/`, [database-security.md](database-security.md) | U `RawSqlUsageTests.ProductionCode_DoesNotUseRawSqlApis`; I `RowLevelSecurityTests.Teacher_CannotSeeAnotherTeachersModule_EvenWithRawSql` | ✅ |
| 02 | XSS | `Infrastructure/Content/HtmlRichTextSanitizer` (allowlist), `Api/Security/SecurityHeaders` (CSP `default-src 'self'`, no inline script, `nosniff`); AI text reduced to plain text (`Ai/Results/AiTextSanitizer`) | U `RichTextSanitizerTests.*`; I `ContentApiTests.Xss_IsRemovedOnSave`, `SecurityHeadersTests.EveryResponse_CarriesTheFullHeaderSet_AndNoServerHeaders`, `AiApiTests.Callback_NeedsAValidFreshUnreplayedSignature_AndIsIdempotent` (HTML stripped from summary) | ✅ |
| 03 | CSRF | `SameSite=Strict` cookies (`Api/Security/AuthCookies`), antiforgery header on every unsafe `/api/v1` call (`Endpoints/Filters/AntiforgeryFilter`, `Security/CsrfProtection`); beacon checks `Sec-Fetch-Site`/`Origin` + exam token | I `AuthFlowTests.UnsafeRequest_WithoutCsrfHeader_IsRejected`, `AuthFlowTests.UnsafeRequest_WithForeignCsrfToken_IsRejected`, `ExamApiTests.Beacon_RecordsPageUnload_OnlyFromSameOrigin` | ✅ |
| 04 | File uploads | Magic bytes `Files/FileSignatures`, re-encoding (EXIF/scripts stripped) `Files/ImageReencoder`, random names outside web root `Files/LocalDiskFileStorage`, quotas `Files/QuestionImageService`; AI import zip-bomb/macro/type checks `Ai/Import/AiImportFileInspector`; `upload` rate limit | U `ImageReencoderTests.*` (`ExecutableRenamedToPng_IsNotDetectedAsImage`, `DecompressionBomb_IsRefusedBeforeDecoding`), `AiImportFileInspectorTests.*`; I `ContentApiTests.Image_IsServedToOwner_WithSafeHeaders`, `AiApiTests.Import_RejectsZipBombs_Macros_PublishedTests_AndForeignTests` | ✅ |
| 05 | SSRF | No user-supplied URL is ever fetched; outbound HTTP only through `Ai/AiServiceClient` to `AiService:BaseUrl`, whose host must be on `AiService:AllowedHosts` (`Options/AiServiceOptionsValidator`) | U `SupplyChainTests.OutboundHttp_IsOnlyMadeByTheAiServiceClient`, `AiServiceOptionsValidatorTests.BaseUrlOutsideTheAllowList_Fails` | ✅ |
| 06 | BOLA / IDOR | Owner-scoped loading in every service (`Content/OwnedContent`, results/exam/AI services); foreign ids answer **404** | I `IdorTests.EveryIdRoute_Returns404_ToAnotherTeacherOrStudent` (generated from the route table: every `{id}` route × other teacher / other student), `ExamApiTests.StudentCannotTouchAnotherStudentsAttempt`, `ResultsApiTests.AnotherTeachersAttempt_Is404_ForEveryTeacherAction` | ✅ |
| 07 | Rate limiting | `Api/Security/RateLimiting` (+ `LoginThrottle` for IP+user name, `AiQuota` daily) — table below | I `EndpointPolicyTests.NamedRateLimitPolicies_AreAttachedToTheirEndpoints`, `EndpointPolicyTests.Setup_IsLimitedPerHour_WithARateLimitedProblem`, `AuthFlowTests.SixthWrongPassword_IsThrottled_AndAccountIsLockedAfterFive` | ✅ |
| 08 | Password hashing | Identity PBKDF2-HMAC-SHA512, 600 000 iterations; ≥ 10 chars, 3 of 4 classes, common/breached list, user-info check (`Identity/IdentitySetup`, `Identity/Passwords/*`) | I `SecurityConfigurationTests.Passwords_AreHashedWithPbkdf2Sha512_AtLeast600kIterations`, `SecurityConfigurationTests.PasswordPolicy_NeedsTenCharacters_RejectsCommonPasswords_AndLocksOutAfterFiveFailures` | ✅ |
| 09 | MFA | TOTP required for Admin/Teacher, hashed one-time recovery codes (`Identity/Mfa/*`, `AuthPolicies.MfaEnrollment`) | U `TotpTests.Compute_MatchesRfc6238Vectors`; I `AuthFlowTests.TeacherWithoutMfa_CanOnlyEnroll`, `AuthFlowTests.StaffLogin_AfterEnrollment_RequiresSecondFactor_AndAcceptsRecoveryCodeOnce` | ✅ |
| 10 | Server-side permissions | Fallback policy = full session; explicit policy on every endpoint (`Api/Security/AuthPolicies`); hubs `[Authorize(Policy=…)]` | I `EndpointPolicyTests.EveryEndpoint_HasAnExplicitPolicy_OrIsOnTheReviewedAnonymousList`, `IdorTests.*` | ✅ |
| 11 | Row-level security | `Security.ApecShieldAccessPolicy` + `Persistence/Interceptors/SessionContextConnectionInterceptor` | I `RowLevelSecurityTests.*` (12 tests) | ✅ |
| 12 | JWT secret | ≥ 256-bit key from env/secret store, HS256 only, issuer/audience/lifetime/signature validated, 10-min tokens, `kid` rotation (`Identity/Tokens/JwtKeys`, `Options/JwtOptionsValidator`) | I `SecurityConfigurationTests.AccessTokens_AreShortLived_AndFullyValidated`, `PlatformTests.Startup_FailsWhenJwtKeyIsMissing`, `PlatformTests.Startup_FailsWhenJwtKeyIsTooShort` | ✅ |
| 13 | API keys / secrets | All secrets from env / user-secrets (empty in `appsettings.json`); OpenRouter key exists only in the AI service; HMAC secrets validated for strength; gitleaks in CI (`/.gitleaks.toml`) | U `AiServiceOptionsValidatorTests.WeakOrSharedSecrets_Fail`; I `LogRedactionTests.Logs_ContainNoPasswordsTokensCodesAnswersOrSignatures`; CI job `secrets-scan` | ✅ |
| 14 | No localStorage tokens | Access/refresh tokens only in HttpOnly, Secure, SameSite=Strict cookies; never in a response body (`Api/Security/AuthCookies`) | I `AuthFlowTests.Login_SetsHardenedCookies_AndNeverReturnsTokensInTheBody` | ✅ (frontend: no storage use — frontend prompts) |
| 15 | Default credentials | No seeded admin; one-time bootstrap secret, then 404 forever (`Identity/Services/SetupService`); random temporary passwords with `MustChangePassword` | I `SetupBootstrapTests.Bootstrap_CreatesTheOnlyAdmin_ThenDisappears`, `AdminApiTests.CreateTeacher_ReturnsTemporaryPasswordOnce_AndForcesChange`, `AuthFlowTests.TemporaryPassword_GivesPasswordChangeOnlySession` | ✅ |
| 16 | CORS | No CORS policy outside Development; Development: exact `Cors:DevOrigins` (default `https://localhost:5173`), credentials, explicit methods/headers (`Api/Security/CorsSetup`); hubs behind the same middleware | I `CorsTests.NonDevelopmentHost_SendsNoCorsHeaders_EvenForItsOwnDevOrigin`, `CorsTests.DevelopmentHost_AllowsOnlyTheExactSpaOrigin_WithCredentials` | ✅ |
| 17 | Webhook signatures | HMAC-SHA256 over `timestamp.nonce.method.path.sha256(body)`, 5-min window, nonce replay cache, constant-time compare, idempotent by job id; outbound requests signed the same way (`Ai/Signing/*`, `Endpoints/Ai/HmacValidationFilter`) | U `HmacSignatureTests.*`; I `AiApiTests.Callback_NeedsAValidFreshUnreplayedSignature_AndIsIdempotent`, `AiApiTests.UnreachableAiService_KeepsTheJobQueuedWithBackoff_ThenFailsAsUnavailable` (every retry re-signed) | ✅ |
| 18 | Source maps | `Api/Security/SourceMapBlockingMiddleware` (404 for `*.map`), `SourceMap`/`X-SourceMap` headers stripped; `DebugType=none` in Release; CI artifact check | I `SourceMapTests.SourceMaps_Return404_WhileTheBundleIsServed`; U `SupplyChainTests.EveryProject_HasACommittedLockFile_AndLockedRestoreIsOn` (Release `DebugType`); CI job `publish-artifact-checks` | ✅ (frontend: `build.sourcemap=false` — frontend prompts) |
| 19 | Clean production logs | Source-generated log messages with ids/codes only; request log = method, route template, status, user id; `[Sensitive]` masking (`Api/Logging/*`); ProblemDetails without stack traces (`ErrorHandling/GlobalExceptionHandler`) | I `LogRedactionTests.Logs_ContainNoPasswordsTokensCodesAnswersOrSignatures`, `SecurityConfigurationTests.UnhandledException_IsAProblemWithoutDetails_OutsideDevelopment`, `IdorTests.EmptyJsonBodies_AreClientErrors_NeverServerErrors`; U `SensitiveDataDestructuringPolicyTests.SensitiveProperties_AreMasked` | ✅ |
| 20 | Dependencies | Central package versions, committed lock files, `--locked-mode` restore, vulnerable-package gate and Dependabot (`/.github/workflows/backend.yml`, `/.github/dependabot.yml`); no commercially licensed packages | U `SupplyChainTests.EveryProject_HasACommittedLockFile_AndLockedRestoreIsOn`, `SupplyChainTests.NoCommerciallyLicensedPackages_AreReferenced`; CI step "Vulnerable packages" | ✅ (npm audit / pip-audit — frontend and AI prompts) |

**Additional controls:** HTTPS redirection + HSTS one year with sub-domains (`SecurityHeadersTests.Hsts_IsOneYearWithSubdomains`);
account lockout after 5 failures for 15 minutes (`AuthFlowTests.SixthWrongPassword_IsThrottled_AndAccountIsLockedAfterFive`);
session revocation on password reset/change (`AdminApiTests.ResetPassword_RevokesSessions`, `AuthFlowTests.RefreshTokenReuse_RevokesTheWholeFamily`);
audit log of admin/teacher actions (`AdminApiTests.AuditLog_RecordsAdminActions_AndIsReadOnly`);
uniform login failures (`AuthFlowTests.UnknownUserAndWrongPassword_GiveTheSameAnswer`);
question import (BE10): XML with `DtdProcessing.Prohibit` and no resolver, DOCTYPE/ENTITY refused up front (`Interop/SafeXml`),
archives read in memory with entry/size/ratio limits counted while inflating (`Interop/SafeZip`), 10 MB / 1000 questions per file,
every item validated and sanitised like the editor, images re-encoded by the upload pipeline
(`InteropSecurityTests.*`, `QuestionBankApiTests.Import_RejectsXxe_AndAikenCannotBeExported`);
question bank sharing answers **404** without a share (`QuestionBankApiTests.OtherTeacher_Gets404_UntilTheCategoryIsShared`, `IdorTests`);
calculated questions (BE11): formulas are parsed by a hand-written evaluator with an ASCII allowlist and fixed function list,
no compilation/`eval`/reflection, length/depth/node limits (`FormulaTests.*` incl. malicious and 10 000-parenthesis inputs, fuzzing;
`CalculatedContentTests.InvalidFormula_IsRejectedWithItsPosition`); values drawn per attempt with a CSPRNG and the formula,
ranges, tolerance and expected value never reach the student (`CalculatedExamTests.StudentPayloads_NeverContainTheFormulaRangesOrExpectedValue`);
per-question time limits are enforced on the server (`CalculatedExamTests.QuestionTimeLimit_LocksTheAnswer_AndAutoAdvances`);
network restriction (BE12): the client address comes from the forwarded-headers middleware, which trusts
`X-Forwarded-For` only from `ForwardedHeaders:KnownProxies` (one hop), so a spoofed header from any other peer is
ignored (`NetworkRestrictionTests.SpoofedForwardedFor_FromAnUntrustedPeer_IsIgnored`,
`NetworkRestrictionTests.ForwardedFor_FromTheTrustedProxy_IsHonoured`); every exam request is checked and leaving the
networks ends a running attempt (`NetworkRestrictionTests.LeavingTheNetworkMidAttempt_TerminatesTheAttempt`); CIDRs
must be canonical and `/0` is refused (`NetworkRangeTests.*`); the raw IP is passed only to this check (a `[Sensitive]`
field), everything stored keeps the keyed hash;
classroom PINs (BE12): HMAC-SHA256 over a 30-second step with a 160-bit CSPRNG secret stored protected by the
data-protection key ring, ±1 step, constant-time compare, 5 tries/min and a 5-minute lock after 10 failures per
student, failures audited without the PIN (`SessionPinsTests.*`, `PinThrottleTests.*`,
`ExamSessionApiTests.Pin_WrongAndOldAreRejected_CurrentAndPreviousAccepted`); the lobby hub admits only active
participants; sessions, overrides and accommodations are under RLS V4 and the IDOR sweep
(`IdorTests` covers `{sessionId}` and `{overrideId}`); accommodation notes are never logged or audited.

## Security headers (every response)

```
Content-Security-Policy: default-src 'self'; script-src 'self'; style-src 'self'; img-src 'self' blob: data:;
  font-src 'self'; connect-src 'self' wss://<host>; frame-ancestors 'none'; base-uri 'self';
  form-action 'self'; object-src 'none'; upgrade-insecure-requests
X-Content-Type-Options: nosniff        Referrer-Policy: no-referrer        X-Frame-Options: DENY
Permissions-Policy: camera=(), microphone=(), geolocation=(), payment=(), usb=()
Cross-Origin-Opener-Policy: same-origin                Cross-Origin-Resource-Policy: same-origin
Strict-Transport-Security: max-age=31536000; includeSubDomains          (outside Development)
Cache-Control: no-store (+ Pragma: no-cache)          (all /api responses unless the endpoint sets its own)
```

`Server`, `X-Powered-By`, `X-AspNet-Version`, `SourceMap` and `X-SourceMap` are removed. `<host>` is the request host,
which host filtering (`AllowedHosts`) restricts to the configured names. The Development-only API reference
(`/scalar`, `/openapi`) is exempt from the CSP because it ships inline scripts; it is not mapped in other environments.

## Rate limits

| Policy | Limit | Partition | Endpoints |
|---|---|---|---|
| `login` | 20/min (+ 5/min per IP + user name in `LoginThrottle`) | IP | `POST /auth/login` |
| `mfa` | 5/min | pending-login ticket, else user | `POST /auth/mfa/verify`, `/auth/mfa/enable` |
| `api` (global) | 120/min | user, else IP | every `/api` request |
| `exam-answer` | 60/min | attempt | `PUT /me/attempts/{id}/questions/{position}/answer` |
| `exam-violation` | 30/min | attempt | `POST /me/attempts/{id}/violations` |
| `upload` | 10/min | user | `POST /files/question-images`, `POST /admin/students/import` |
| `ai` | 10/min + daily quota (100 units) | teacher | `POST /ai/import`, `/ai/analysis/attempts/{id}`, `/ai/analysis/tests/{id}`, `/ai/generate-questions`, `/ai/translate`, `/ai/quality-review`, `/ai/essay-assist`, `/ai/calculated-variants` |
| `export` | 5/min | user | `GET /data-exports/{token}`, `GET /tests/{id}/export`, `GET /admin/students/import/slips/{token}`, `GET /modules/{id}/gradebook/export`, the three `POST …/documents/…` PDFs |
| `document-verify` | 30/min | IP | `GET /documents/verify/{docId}` (anonymous QR check) |
| `setup` | 3/hour | IP | `POST /setup/admin` |
| `public-info` | 60/min | IP | `GET /about`, `GET /legal/privacy` (anonymous, BE14) |

A rejection is `429` with `Retry-After` and the problem code `RATE_LIMITED`. Limits are configured in the
`RateLimits` section (`LoginPerIp`, `Mfa`, `Api`, `ExamAnswers`, `ExamViolations`, `Uploads`, `Ai`, `Exports`, `DocumentVerify`, `PublicInfo`, `SetupPerHour`).

## Anonymous endpoints (reviewed list)

`GET /auth/csrf`, `POST /auth/login`, `POST /auth/mfa/verify` (bound to the protected pending-login cookie),
`POST /auth/refresh`, `POST /auth/logout`, `GET /setup/status`, `POST /setup/admin` (one-time secret),
`POST /internal/ai/callbacks` (HMAC), `GET /documents/verify/{docId}` (BE13 QR check: random v4 id, answers only
`valid`/`kind`/`issuedAt`, no personal data, rate limited), `GET /about`, `GET /legal/{kind}`,
`GET /legal/{kind}/versions`, `GET /legal/cookies/registry`, `GET /legal/third-party` (BE14/BE16: business details and
legal texts must be readable before login; published text only, rate limited, cacheable), `GET|POST /email/unsubscribe`
(BE16: HMAC token, GET never changes anything, POST is CSRF-exempt by design for RFC 8058 one-click),
`/health/live`, `/health/ready` (loopback only), and the
`/api/{**path}` 404 fallback. Any other anonymous endpoint fails `EndpointPolicyTests`.

## Consent gate and feature gates (BE14)

`ConsentGateMiddleware` runs after authorization: while `Privacy.PolicyVersion` or `Terms.Version` > 0 and the
signed-in user has not accepted that version, every API call answers `403 CONSENT_REQUIRED` except `/auth`, `/setup`, `/me/consent`,
`/legal`, `/about`, `/features`, `/data-exports`, the AI callback and the exam-taking routes `/me/attempts/…` (a
running exam is never interrupted). Disabled features answer `403 FEATURE_DISABLED` from an endpoint filter before
the handler runs. The notification hub joins only the caller's own group (`user:{id}`), so there is nothing to
subscribe to by id. Data exports are one-time links: the token (32 random bytes) is shown once, only its SHA-256 is
stored, the file is deleted after the download or after 24 h, and the link works only for the person or an Admin.

## Minors, cookies and uploads (BE16)

A minor without recorded guardian consent is refused at the password step (`403 GUARDIAN_CONSENT_REQUIRED`, audited)
and on refresh; revoking consent rotates the security stamp and revokes refresh tokens. Every cookie the API sets is
in `CookieRegistry` (strictly necessary only); integration tests fail on any other `Set-Cookie`. Image uploads require
`rightsConfirmed=true`. Legal Markdown is rendered with raw HTML disabled and sanitised again (allow-listed tags,
https/mailto links only).

## AI data flow (BE15)

Only the AI service talks to the model provider, and only with what each job needs:

- **Generation**: the uploaded lecture file (inspected like an import: type sniffing, zip-bomb and macro checks, 10 MB)
  and the parameters. **Translation** and **calculated variants**: question content only. **Quality review**: question
  content and aggregated item statistics — never a student's own answer text.
- **Essay assist** (off by default): each essay is referenced by its attempt's HMAC pseudonym (`a_…`) and scrubbed
  before it leaves the server by `EssayPiiScrubber`: e-mail addresses → `[EMAIL]`, links → `[URL]`, 12-digit IINs →
  `[IIN]`, phone numbers → `[PHONE]`, and the names and user names of the test's students and of the teacher
  (also inflected forms) → `[NAME]`; at most 5000 characters per essay. An integration test seeds all of these and
  checks the signed body the stub AI service received.
- Request bodies are built in the teacher's own request scope (module permissions and row-level security apply) and
  kept in `AiJobs.RequestJson` only until the job ends. Results are validated against the contracts; unknown refs,
  out-of-range values or wrong shapes fail the job (`AI_RESULT_INVALID`); AI text is reduced to plain text and cut to
  size. Suggestions never change data by themselves: a teacher inserts, saves or accepts them.
- Each request is audited (`AI_REQUESTED`: type, target, size, units), never its content.

## Logging review (prompt 08 §5)

All 52 log statements in `src/` are source-generated `[LoggerMessage]` methods whose parameters are ids, codes,
counts, statuses or exceptions — no request bodies, headers, cookies, answers, file contents, access codes, TOTP or
recovery codes, temporary passwords or AI prompts. Serilog writes JSON to stdout; `Microsoft.AspNetCore` and
`Microsoft.EntityFrameworkCore` are limited to `Warning`, so SQL text is never logged, and
`EnableSensitiveDataLogging` is not used anywhere. Production minimum level is `Information`
(`appsettings.json`); Development raises it to `Debug`.

## Deployment requirements (start-up fails otherwise)

| Setting | Requirement |
|---|---|
| `AllowedHosts` | The real host name(s) in Production, never `*` (`ProductionGuards`). |
| `DataProtection:KeysPath` | Required outside Development/Testing: a persistent directory outside the web root, ACL restricted to the service account. |
| `DataProtection:CertificatePath` (+ `CertificatePassword` from the secret store) | Required on non-Windows hosts: the PFX that encrypts the key ring at rest. Windows hosts use machine DPAPI. |
| `Jwt:SigningKey`, `Security:IpHashKey`, `Bootstrap:AdminSecret`, `AiService:*Secret`, `AiService:PseudonymPepper` | From environment / secret store only (validated for length and strength). |
| `Cors:DevOrigins` | Development only; exact origins, no wildcard. |

Kestrel caps request bodies at 1 MB; only the upload endpoints raise it (images 2 MB, AI import 10 MB, bulk import).
No developer exception page outside Development; errors are `application/problem+json` with a code and trace id only.

## Continuous integration (`/.github/workflows/backend.yml`)

1. `dotnet restore --locked-mode` (lock files must match), Release build with warnings as errors.
2. `dotnet list package --vulnerable --include-transitive` → any finding fails the build.
3. Unit + integration tests (SQL Server container with a throwaway password) — includes the IDOR sweep, endpoint-policy
   test, header/CORS/source-map tests and the log-redaction test.
4. `dotnet publish` and fail on `*.map`, `*.pdb` or `sourceMappingURL` in the artifact.
5. gitleaks over the full history with `/.gitleaks.toml`. Local hook: `pip install pre-commit && pre-commit install`
   (`/.pre-commit-config.yaml`).

Dependabot (`/.github/dependabot.yml`) updates NuGet, npm, pip and GitHub Actions weekly.

## OWASP ZAP baseline scan

Run against the development server (database migrated). The container reaches the host as
`host.docker.internal`, so for the scan only listen on all interfaces and add that name to host filtering:

```powershell
$env:ASPNETCORE_ENVIRONMENT = "Development"; $env:AllowedHosts = "localhost;host.docker.internal"
dotnet run --project src/ApecShield.Api --no-launch-profile --urls "https://0.0.0.0:7266"
```

```powershell
docker run --rm -v "${PWD}:/zap/wrk" ghcr.io/zaproxy/zaproxy:stable zap-baseline.py -t https://host.docker.internal:7266/api/v1/auth/csrf -r zap-baseline.html -I
```

`-I` keeps warnings from failing the run; open `zap-baseline.html` and confirm there are **no High** alerts.
Expected informational/low items: `Cache-Control` on static files and the Development-only `/scalar` page (not
mapped in Production). Re-run after any change to headers, cookies or CORS.

## Fixed while hardening (prompt 08)

- **Empty request bodies caused 500s.** `{}` sent to ten endpoints (add time, force end, grade, restore, assign
  students, questions save/bulk/reorder) threw `NullReferenceException` inside validators, because a rule kept
  running after `NotEmpty()` had failed. All validators now derive from `RequestValidator<T>` (rule-level
  `CascadeMode.Stop`), and nested answer-key collections are null-checked. Guarded by
  `IdorTests.EmptyJsonBodies_AreClientErrors_NeverServerErrors`, which sends `{}` to every JSON endpoint.
- Rate-limit policies `exam-violation`, `upload` and `export` added; answer and violation limits are partitioned
  per attempt; setup is limited per hour.
- `GET /files/{id}` and `PATCH /auth/me/preferences` now state their policy (`FullSession`) instead of relying
  on the fallback.
