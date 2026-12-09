# Frontend Prompt 12 — Legal Pages, Consents, Privacy Self-Service & Accessibility Audit

## Role
Senior frontend engineer with accessibility (WCAG 2.1 AA) and privacy-UX expertise. Attach
`PROJECT_SPEC.md` (**§14**), `ENGINEERING_STANDARDS.md`, and code from frontend prompts 01–11.
Backend: prompts 14 and 16.

## Task

### 1. Public legal pages (#01 #02 #04 #16)
- Routes (anonymous, inside `AuthShell` style layout): `/privacy`, `/terms`, `/cookies`, `/about`,
  `/legal/third-party`. Content from `GET /api/v1/legal/{kind}?lang=` (sanitised HTML rendered via
  the shared `sanitizeHtml` helper), version + publish date, "Previous versions" list, language
  switcher.
- `/cookies` renders the live cookie registry table (name, purpose, duration, category) and the
  localStorage keys used (`theme`, `lang`).
- Global **footer** on all non-exam pages: college legal name, address, BIN, contacts, links to
  Privacy · Terms · Cookies · About · Third-party licences (data from `GET /api/v1/about`). The exam
  page shows no footer links (lockdown).

### 2. Cookie notice (#05)
- One-time, **non-blocking** bottom notice: "APEC Shield uses only strictly necessary cookies for
  sign-in and security." + "Details" link → `/cookies` + "OK". No accept/reject choice is needed
  because there are no optional cookies; dismissal stored in localStorage key `cookieNotice`
  (add it to the registry page). Must not cover the login button; keyboard accessible.

### 3. Consent & acceptance flows (#02 #06 #17)
- After login, if the API returns `CONSENT_REQUIRED`: full-page step showing Terms and Privacy
  summaries with "Read full text" links, two **unticked** checkboxes, primary "Continue" enabled
  only when both are ticked, and a secondary "Sign out" of equal size (no dark patterns, #09).
- `GUARDIAN_CONSENT_REQUIRED` login result → friendly page in the user's language explaining that a
  parent/guardian consent form must be submitted to the college office, with contact details (#16).
- All forms collecting personal data (admin user creation, bulk import, profile) show a one-line
  purpose note + privacy link; bulk import has the unticked Admin attestation checkbox.
- Image upload in the builder: required **alt text** field (#13) and unticked "I have the right to
  use this image" checkbox (#19).

### 4. Privacy self-service (#20)
- Profile → "Privacy" tab: what data the platform stores about me (summary from the data
  inventory), consent history (document, version, date), buttons "Download my data" and "Request
  deletion" → confirmation dialog explaining what is kept (official grades) and the expected
  deadline; request list with statuses.
- Notification preferences page shows that email unsubscribe is also available from every email
  (#18). Public `/email/unsubscribe?t=…` page: explains the action and has a **"Confirm
  unsubscribe"** button (POST) — never unsubscribes on page load.

### 5. Admin compliance screens
- `/admin/legal`: edit drafts per language with Markdown editor + preview, publish new version
  (warning: "All users will have to accept again"), version history with diff.
- `/admin/guardian-consents`: list of minors with consent status, filters, record/revoke dialog
  (document number, date), CSV bulk record, counter on the admin dashboard.
- `/admin/settings` (prompt 11) → "College details" section with validation (BIN 12 digits) and a
  "missing details" warning badge until filled.

### 6. UX copy & dark-pattern review (#09 #10 #11 #12)
- Create `src/frontend/docs/UX_COPY_RULES.md` and apply it across all locales: neutral,
  factual, no confirmshaming, no fake urgency, equal-weight choices, no claims like
  "cheat-proof"/"AI detects cheating" (use "detects leaving the test page", "AI hint, not proof").
- CI: banned-phrase check over `src/locales/**` (same list as backend `tools/banned-phrases.txt`).
- Login/landing page: no testimonials, ratings or invented numbers.

### 7. Accessibility audit pass (#13 #14 #15) — whole app
- **Contrast:** script that checks every foreground/background token pair used in components for
  AA (4.5:1 text, 3:1 large text & UI) in light, dark and high-contrast themes; fix tokens.
- **Keyboard:** "Skip to main content" link; visible `:focus-visible` ring (≥ 2 px, AA contrast);
  verify tab order on every page; dnd-kit keyboard sensors; Esc closes dialogs; no traps.
- **Alt text & names:** all images have `alt`; icon-only buttons have `aria-label`; charts have
  table alternatives; form errors linked with `aria-describedby`; live regions for toasts/timer.
- Playwright + `@axe-core/playwright` on every route in all three languages and both themes; zero
  serious/critical violations; keyboard-only e2e for login → exam → submit and for building a test.
- Produce `docs/ACCESSIBILITY.md` (conformance notes, known limitations, how to report issues).


## Design inputs (`design-factor/`)
Attach `design-factor/README.md` and the files named below. Priority: this prompt and
`PROJECT_SPEC.md` → `design-factor/02_design_md.md` (brand overrides) → `design-factor/DESIGN-notion.md`
→ `design-factor/astryx/README.md` (motion). Brand = college green `#006837`, ink `#111412`
(full token table: `design-factor/reference/README.md`). References are cited as **R1–R11** by
their row in `design-factor/reference/README.md`; take layout ideas only, never their colours,
photos or copy. Every screen passes the anti-slop checklist in `design-factor/hallmark/README.md`.

- **Legal pages:** editorial typography from `DESIGN-notion.md` (comfortable measure ~70ch,
  1.5 line height), no decorative motion; footer with the college wordmark `apec.svg`.
- **Cookie notice:** bottom card, enters `medium-min`, exits `exit`, never covers the login button.
- **Contrast audit:** start from the token table in `design-factor/reference/README.md` (light,
  dark) and add the high-contrast theme; focus ring = `brand-600` 2 px with offset (dark:
  `#4CC38A`).
- **Reduced motion audit:** list every animation in the app (GSAP recipes, React Bits, CSS) with
  its reduced-motion fallback in `docs/ACCESSIBILITY.md`.
- **UX copy review** includes the Hallmark/sloplint checklist (`design-factor/hallmark/README.md`):
  no invented numbers, no fake testimonials, one primary button per screen.

## Acceptance criteria
- Legal pages render in en/ru/kk from the API; footer shows Admin-configured college details.
- Consent screen has unticked boxes and equal-weight buttons; Continue disabled until both ticked.
- Email unsubscribe page requires a click (POST); visiting the link alone changes nothing.
- Image upload cannot be saved without alt text and rights confirmation.
- axe: 0 serious/critical violations across all routes; contrast script passes for all themes.
- Banned-phrase CI check passes.
