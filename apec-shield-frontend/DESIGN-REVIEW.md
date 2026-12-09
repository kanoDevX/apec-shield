# Design review — anti-slop checklist (prompt 08)

Checklist: `frontend_implementation/design-factor/hallmark/README.md` (the sloplint rules taken without installing
Hallmark). Reviewed on the main pages of every role in the code and in the dev server; repeatable parts are automated
(see the last section).

| Rule                                              | Result | Notes                                                                                                                                                                                                                                                                         |
| ------------------------------------------------- | ------ | ----------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| No sparse UPPERCASE tracked labels on every label | ✅     | Uppercase is used in three places only: sidebar group headings (`AppShell`), settings section headings in the test builder (`TestSettingsPanel`), and the three-letter language codes (`Header`). Field labels, buttons, table headers and KPI labels are sentence case.      |
| No low-contrast text over photos                  | ✅     | No photos anywhere. Text sits on tokens; all 66 text/background pairs pass AA (`npm run check:contrast`).                                                                                                                                                                     |
| Never two filled buttons side by side             | ✅     | Dialog footers: ghost + one primary (or one danger). Attempt page: "Add time" (secondary) next to "End attempt" (danger, the only filled one); "Restore access" is alone. Results / statistics headers use secondary links only.                                              |
| No gradient instead of a real image               | ✅     | Sign-in brand panel: Topography canvas in brand colours (not a gradient, not mounted with reduced motion). Two decorative CSS gradients remain: the hover spotlight of `SpotlightCard` and the shiny-text effect; neither stands in for content.                              |
| Nothing invented: real data, real numbers         | ✅     | Every KPI, chart and table renders API data; empty states say so instead of showing sample numbers. Sample data exists only on the dev-only `/demo` page. The logo is a tracing of the college shield; swap in the official vector when available (`components/ui/Logo.tsx`). |
| Structure fits the task, not a landing template   | ✅     | Work screens: header + KPIs + table/filters (results), tiles grid (live monitor), list + editor (builder), focused single column (exam). No hero/cards/testimonial pattern.                                                                                                   |

## Per page

| Page                           | Notes                                                                                                               |
| ------------------------------ | ------------------------------------------------------------------------------------------------------------------- |
| Sign-in                        | Split layout (R10 layout only); logo draws once, then static; language switch visible before login.                 |
| Teacher home / module          | KPI tiles + module cards; status always icon + text.                                                                |
| Test builder (R5)              | Numbered question list + editor card; one primary action ("Publish").                                               |
| Results / attempt / statistics | Tables first, charts with a "Show as table" switch; colour never the only signal (icons, numbers in heatmap cells). |
| Live monitor (R8)              | Counters + tile grid; a violation tints a tile once (no loop), sound off by default.                                |
| Student home / exam            | Calm, single column; exam shell stops every animation except the question fade.                                     |

## Automated parts

- Contrast and token-table drift: `scripts/check-contrast.mjs` (CI).
- Reduced motion, logo visible in light/dark, no layout overflow in en/ru/kk, screenshots for review:
  `e2e/motion-visual.spec.ts` (CI, three browsers).
- Accessibility (axe, serious/critical = fail): `e2e/a11y.spec.ts` and `vitest-axe` component tests.
