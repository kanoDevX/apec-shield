# Sub-processors

Who else receives personal data when APEC Shield runs, and what they get (PROJECT_SPEC §14 #19). The college, as
data controller, fills in the provider names before go-live and keeps this list current; changes are announced
by publishing a new Privacy Policy version (which forces re-acceptance).

| Sub-processor | Role | Location | Data received | Not received |
|---|---|---|---|---|
| **Hosting provider** – *to be filled in by the college* | Runs the API, the AI service, SQL Server and backups | Kazakhstan (required: data stays in the country) | Everything stored in the database and the file store (accounts, attempts, answers, grades, audit log, uploaded images) | — |
| **SMTP provider** – *only if e-mail is enabled* (`Notifications:Email`) | Delivers notification e-mails | per provider contract | Recipient e-mail address, name, notification text (test titles, dates, grade released notice); no answers, no grades | Passwords, answers, integrity data |
| **OpenRouter, Inc.** (USA) | Routes AI requests from the AI service to the configured model | USA | Question text, rubrics and anonymised student answers for AI features (question generation, grading suggestions, integrity summaries). The AI service strips names, user names, e-mail addresses and IDs before sending (AI prompts 01–07). | Names, e-mail, user names, IP addresses, IIN |
| **Model providers behind the configured OpenRouter models** (the provider of each model configured in the AI service) | Run the model inference | per provider (see OpenRouter's provider list) | The same prompt content OpenRouter forwards | Same as above |

Notes:

- AI features are switched off per feature flag; with AI disabled, no data goes to OpenRouter.
- OpenRouter is configured with zero data retention / "no training" providers where the setting is available;
  confirm the current provider policy before enabling a new model.
- The API key for OpenRouter lives only in the AI service configuration (never in the backend or the browser).
- No analytics, advertising or tracking services are used (see the cookie registry:
  `GET /api/v1/legal/cookies/registry` – strictly necessary cookies only).
