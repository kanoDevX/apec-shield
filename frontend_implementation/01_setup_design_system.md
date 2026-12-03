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
  - `--color-brand-900: #0B1F3A` (navy, shield), `--color-brand-600: #1E4E8C`
  - `--color-petro-500: #16A34A` (success/green), `--color-amber-500: #F59E0B` (warnings/highlight)
  - `--color-danger-600: #DC2626` (violations), neutrals slate 50–900
  - Status colours for attempt states and risk levels (Low green, Medium amber, High red) — never
    colour-only: always icon + text.
- Typography: self-hosted **Noto Sans** (via `@fontsource/noto-sans`, subsets latin + cyrillic +
  cyrillic-ext) — verify it renders Kazakh letters ӘәҒғҚқҢңӨөҰұҮүҺһІі. No Google Fonts CDN (CSP).
- Dark mode: `@custom-variant dark (&:where(.dark, .dark *));`, toggle stored in a non-sensitive
  preference (localStorage is fine for theme only).
- Logo: simple SVG shield with "AS" monogram + text "APEC Shield", component `<Logo />`.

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

## Acceptance criteria
- `npm run dev` shows a styled placeholder with Logo, buttons, inputs, a table and a modal using tokens.
- `npm run build` succeeds; output contains **no `.map` files**; `npm run lint` and `npm test` pass.
- All components usable by keyboard only; axe check (vitest-axe) has no violations on the demo page.
