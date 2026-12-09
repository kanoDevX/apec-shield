# Frontend Prompt 01 — Project Setup, Tailwind v4 & Design System

## Role
Senior frontend engineer and UI designer. Attach `PROJECT_SPEC.md`. Write strict TypeScript,
accessible (WCAG 2.1 AA), production-quality React.

## Task
Create the SPA at `apec-shield/src/frontend/` and a reusable component library. No business pages yet
except a styled placeholder.

### 1. Stack (latest stable versions; verify with official docs)
- `npm create vite@latest frontend -- --template react-ts`
- Tailwind CSS v4 via the Vite plugin: `npm install tailwindcss @tailwindcss/vite`
  - `vite.config.ts`: `plugins: [react(), tailwindcss()]`
  - `src/styles/index.css`: `@import "tailwindcss";` + `@theme { … }` design tokens
    (Tailwind v4 is CSS-first — **no `tailwind.config.js`** unless strictly needed)
- `react-router` (v7, data router), `@tanstack/react-query`, `react-hook-form` + `zod` +
  `@hookform/resolvers`, `i18next` + `react-i18next`, `@microsoft/signalr`, `dompurify`,
  `lucide-react` (icons), `@dnd-kit/core` + `@dnd-kit/sortable` (reorder), `recharts` (charts),
  `clsx` + `tailwind-merge`, `qrcode` (render TOTP QR **locally**), `date-fns` (+ `date-fns-tz`).
- Design & motion (see "Design inputs" below): `gsap` + `@gsap/react`, `motion` (React Bits
  dependency), `@fontsource/noto-sans-mono`.
- Dev: `vitest`, `@testing-library/react`, `@testing-library/user-event`, `jsdom`, `msw`,
  `@playwright/test`, `eslint` (typescript-eslint, react-hooks, jsx-a11y), `prettier`.
- `tsconfig`: `strict`, `noUncheckedIndexedAccess`, `exactOptionalPropertyTypes`, path alias `@/`.

### 2. Dev server & proxy
- `vite.config.ts` `server.proxy`: `/api` and `/hubs` (with `ws: true`) → `https://localhost:7266`
  (configurable via `VITE_API_PROXY_TARGET` in `.env.development`, which is **not** a secret).
  Same-origin in dev and prod ⇒ cookies + CSRF just work; no CORS needed.
- `server.https` with a local dev certificate (document `mkcert` or `dotnet dev-certs https --export-path`).
- `build.outDir` → `../backend/ApecShield.Api/wwwroot` (configurable), `build.sourcemap: false`.

### 3. Brand & design tokens ("APEC Shield")
- Feel: clean, calm, trustworthy — white cards on a very light background, rounded-2xl cards,
  soft shadows, clear hierarchy (inspired by modern checklist UIs: bold titles, green check
  badges, numbered pills).
- Colours (define in `@theme` as CSS variables, light + dark):
  - Brand = the college green from the APEC PetroTechnic logo (decided 2026-12-09, replaces the
    earlier navy `#0B1F3A`/`#1E4E8C`):
    `--color-brand-600: #006837` (primary: buttons, links, active nav, focus ring — 6.9:1 on white),
    `--color-brand-700: #004D29` (hover/pressed), `--color-brand-50: #E6F2EC` (tints, selected rows),
    dark-mode primary `#4CC38A` (7.8:1 on dark surface)
  - Ink (text, dark surfaces) from the logo's black: `--color-ink-900: #111412`,
    muted text `#5C6660`; canvas `#F7F6F3`, surface `#FFFFFF`; neutrals stone 50–900
  - `--color-success-600: #006837` (same green — success always carries a check icon + text),
    `--color-amber-700: #B45309` (warning text) / `--color-amber-500: #F59E0B` (warning fills),
    `--color-danger-700: #B91C1C` (violation text) / `--color-danger-600: #DC2626` (fills),
    `--color-info-700: #1D4ED8`
  - Dark mode: canvas `#0F1311`, surface `#171C19`, text `#ECEFEC`, muted `#9AA39D`
  - Status colours for attempt states and risk levels (Low green, Medium amber, High red) — never
    colour-only: always icon + text.
- Typography: self-hosted **Noto Sans** (via `@fontsource/noto-sans`, subsets latin + cyrillic +
  cyrillic-ext) — verify it renders Kazakh letters ӘәҒғҚқҢңӨөҰұҮүҺһІі. No Google Fonts CDN (CSP).
- Dark mode: `@custom-variant dark (&:where(.dark, .dark *));`, toggle stored in a non-sensitive
  preference (localStorage is fine for theme only).
- Logo: the college's three-stripe shield (`design-factor/reference/README.md`) as an SVG component
  `<Logo />`, with a light-background and a dark-background version, + text "APEC Shield".

### 4. Component library (`src/components/ui/`), each with props typed, keyboard-accessible, tests for key ones
Button (variants primary/secondary/ghost/danger, sizes, loading), IconButton, Input, Textarea,
Select, Combobox (async search), Checkbox, Radio, Switch, NumberInput, DateTimePicker (local TZ
display, emits UTC ISO), FileDropzone (accept list, size limit, shows errors), Card, Badge,
StatusBadge (attempt status), RiskBadge, Tabs, Modal/Dialog (focus trap, Esc), ConfirmDialog
(for destructive actions, requires typing a word for very destructive ones), Drawer, Toast
system, Tooltip, Table (sortable headers, sticky header, empty state, loading skeleton,
pagination), Pagination, EmptyState, ErrorState, Skeleton, Stepper, ProgressBar, CountdownTimer
(display only), Avatar (initials), Breadcrumbs, PageHeader, LanguageSwitcher, ThemeToggle.

### 5. Layout shells
- `AppShell`: responsive sidebar (collapsible) + top bar (user menu, language, theme). Role-based
  navigation items (Admin / Teacher / Student).
- `ExamShell`: **completely separate minimal layout** (no sidebar, no links out) — used only by
  the exam page in prompt 06.
- `AuthShell`: centred card with logo and college name.

### 6. Project structure
```
src/
  app/ (router, providers, query client)
  components/ui/, components/layout/
  features/ auth/ admin/ teacher/ student/ exam/ ai/ results/
  lib/ (api client, signalr, i18n, utils, time)
  locales/ en/ ru/ kk/ (*.json)
  styles/index.css
  test/ (msw handlers, utils)
```


## Design inputs (`design-factor/`)
Attach `design-factor/README.md` and the files named below. Priority: this prompt and
`PROJECT_SPEC.md` → `design-factor/02_design_md.md` (brand overrides) → `design-factor/DESIGN-notion.md`
→ `design-factor/astryx/README.md` (motion). Brand = college green `#006837`, ink `#111412`
(full token table: `design-factor/reference/README.md`). References are cited as **R1–R11** by
their row in `design-factor/reference/README.md`; take layout ideas only, never their colours,
photos or copy. Every screen passes the anti-slop checklist in `design-factor/hallmark/README.md`.

**Motion zone:** all three zones are defined here — showcase (landing, login, 404), work screens,
exam (almost no motion). See `design-factor/README.md`.
- **Tokens:** paste `design-factor/astryx/motion.css` into `src/styles/index.css` after the colour
  tokens (durations, easings, `--shadow-low/med/high`, reduced-motion block, `[data-shell="exam"]`
  rule). Radii from the overrides: cards 16 px, buttons 12 px.
- **GSAP:** copy `design-factor/gsap/recipes/*` into `src/lib/motion/`, call `setupMotion()` once in
  `main.tsx`, follow the 7 rules in `design-factor/gsap/README.md` (only `useGSAP` with `scope`,
  transform/opacity only, `matchMedia` reduce fallback). Typecheck the recipes once gsap is installed.
- **React Bits:** decoration components go to `src/components/fx/`, installed as the **TS-TW**
  variant (`npx shadcn@latest add @react-bits/<Name>-TS-TW`); the saved prompts in
  `design-factor/react-bits/` (JS+CSS variant) are API/usage references only. Replace
  `@hugeicons/*` with `lucide-react`. Every fx component has a static fallback under reduced motion
  and is never rendered inside `ExamShell`. Pick list and placements: `design-factor/03_react_bits.md`.
- **Second font:** `@fontsource/noto-sans-mono` (self-hosted) for timers, times, TOTP codes,
  attempt IDs, formulas; numbers in tables use `tabular-nums`.
- **Logo:** `<Logo />` = the college three-stripe shield (see "Логотипы" in
  `design-factor/reference/README.md`): light-background version (green stripes) and dark-background
  version (white stripes, green outline). Animated variant from `gsap/recipes/ShieldLogo.tsx`
  (stripes drawn one by one with DrawSVG, then fill) — used only on the loading screen and login.
  The college wordmark `design-factor/reference/apec.svg` (green) appears in `AuthShell` and the footer.
- **AppShell:** grouped sidebar with small section labels and count badges (R1), collapsing to a
  narrow icon rail (R6, R9); active item = `brand-50` background + `brand-600` text + left bar.
- **Table:** hybrid of R2 + R6 — toolbar "Filter · Sort · View", tag chips, row checkboxes with a
  **floating bulk-action bar** at the bottom, expandable row details, sticky header, pagination with
  "Show N" and "Jump to page".
- **StatusBadge / RiskBadge:** pill with dot or icon + text (R1, R4, R6), never colour alone.
- **Stepper:** React Bits Stepper (TS-TW) restyled with tokens. **ConfirmDialog:** wrong confirm
  word → `useShake` (230 ms). **Toasts:** enter `medium-min` from below, exit `exit`.
- Packages that need the owner's approval before install: `gsap`, `@gsap/react`, `motion`,
  `@fontsource/noto-sans-mono`.
- **Acceptance (design):** demo page shows every component in light and dark; with
  `prefers-reduced-motion: reduce` nothing moves (Playwright `emulateMedia`); token contrast pairs
  match the table in `design-factor/reference/README.md`.

## Acceptance criteria
- `npm run dev` shows a styled placeholder with Logo, buttons, inputs, a table and a modal using tokens.
- `npm run build` succeeds; output contains **no `.map` files**; `npm run lint` and `npm test` pass.
- All components usable by keyboard only; axe check (vitest-axe) has no violations on the demo page.
