# APEC Shield — frontend

React 19 + TypeScript + Vite 8 + Tailwind CSS v4 SPA for APEC Shield. Generated stage by stage from
`../frontend_implementation/` (prompts 01–12) with the design inputs in
`../frontend_implementation/design-factor/`.

## Run

```bash
npm ci
npm run dev        # http://localhost:5173, proxies /api and /hubs to https://localhost:7266
npm run build      # typecheck + build into ../apec-shield-backend/src/ApecShield.Api/wwwroot (no source maps)
npm run lint
npm test
```

- API target: `VITE_API_PROXY_TARGET` (see `.env.example`; put overrides in `.env.development.local`).
- Build output: `APEC_BUILD_OUT_DIR` overrides the default `wwwroot` path; `npm run build:local` writes to `dist/`.
- HTTPS dev server: put `dev-cert.pem` / `dev-key.pem` in `.cert/` (gitignored), see `vite.config.ts`.

## Design system (prompt 01)

| Area | Where |
|---|---|
| Brand tokens (college green `#006837`, ink `#111412`, light + dark) | `src/styles/index.css` |
| Motion & shadow tokens (Astryx scale), reduced motion, exam rule | `src/styles/motion.css` |
| Fonts: Noto Sans + Noto Sans Mono, self-hosted, with Kazakh letters | `src/styles/fonts.ts` |
| GSAP setup and recipes (`useCountTo`, `useShake`, `useFlipList`, …) | `src/lib/motion/` |
| Components (Button … ThemeToggle) | `src/components/ui/` |
| Shells: `AppShell`, `ExamShell`, `AuthShell` | `src/components/layout/` |
| Demo of every component | `/` and `/demo/auth` (replaced by real routes in prompt 02) |

Rules that the code relies on:

- Web storage is used only by `src/lib/preferences.ts` (theme, language, cookie notice). ESLint blocks
  `localStorage` / `sessionStorage` / `indexedDB` everywhere else.
- Every status is colour + icon + text (`Badge`, `StatusBadge`, `RiskBadge`).
- GSAP plugins other than CustomEase/CustomWiggle register in the module that uses them, so the
  exam and login chunks do not carry them.
- `ExamShell` sets `data-shell="exam"`: all CSS animations stop except the question fade.
- The logo paths in `src/components/ui/Logo.tsx` are a tracing of the college shield; replace them
  with the official vector when available (keep the viewBox).
