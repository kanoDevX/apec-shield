# Accessibility

Target: **WCAG 2.2 level AA** for every screen, including the exam runner (PROJECT_SPEC §14, frontend prompt 12).

## How it is checked

| Check           | Command                                | What it covers                                                                                         |
| --------------- | -------------------------------------- | ------------------------------------------------------------------------------------------------------ |
| Colour contrast | `npm run check:contrast`               | Every text / background token pair in light, dark and high-contrast themes (AA 4.5:1, large text 3:1). |
| axe-core        | `npx playwright test e2e/a11y.spec.ts` | Sign-in and the public legal pages with mocked APIs; fails on serious or critical violations.          |
| Lint            | `npm run lint`                         | `jsx-a11y` rules: labels, alt text, roles, focusable scroll regions.                                   |
| Manual          | recommended before each release        | Keyboard-only pass, NVDA on the exam runner, 200 % zoom, 320 px width.                                 |

## What is in place

- Skip link to the main content on every layout (app shell, sign-in, public pages).
- Controls are reachable by keyboard with a visible focus ring; dialogs use native `<dialog>` (focus is trapped and returned).
- Form fields have labels; hints and errors are linked to the field.
- The exam runner exposes the question timer as `role="timer"`, autosave and connection state as `role="status"`,
  and moves focus to the question heading on navigation.
- Ordering questions can be answered without drag and drop (move up / move down buttons).
- Images in questions require alt text in the question editor.
- Tables use captions and `scope` on header cells.
- Exam reading settings (text size, line spacing, dyslexia-friendly font) and a high-contrast theme; the reading
  settings are kept in the browser as `examReading`.
- Three interface languages; dates and numbers are formatted for the chosen language.
- Print styles hide navigation and the footer.

## Known limitations

- Charts (Recharts) on dashboards and the AI quality page have no separate data-table alternative yet; the key numbers
  are also shown as text next to them.
- Rich text in questions is sanitised HTML; complex tables inside it are not checked for header cells.
- Generated PDFs (documents, slips) have not been audited with a screen reader.
- Accessibility preferences are stored in the browser only (no server-side profile yet), so they do not follow a
  student to another computer.

## Reporting a problem

Students and staff report barriers to the college office (contacts on `/about`). Include the page address, what you
tried to do, and the browser or assistive technology used. If a barrier blocks an exam, tell the teacher at once: the
teacher can grant extra time or reopen the attempt.

## Reduced-motion inventory

With `prefers-reduced-motion: reduce`, `src/styles/motion.css` sets every duration token to 0 ms, and each animation
below has its own fallback. Nothing in the app flashes more than three times per second.

| Animation                                  | Where                                               | Reduced-motion fallback                          |
| ------------------------------------------ | --------------------------------------------------- | ------------------------------------------------ |
| `skeleton-pulse`                           | loading placeholders (`States.tsx`)                 | static grey block (`motion-reduce:animate-none`) |
| `dialog-in`, `drawer-in`                   | Modal, Drawer, ConfirmDialog                        | appear instantly (duration tokens 0 ms)          |
| `toast-in`                                 | toasts                                              | appear instantly                                 |
| `menu-in`                                  | dropdowns, notification bell menu                   | appear instantly                                 |
| `fade-in`, `rise-in`                       | page sections, cookie notice                        | appear instantly                                 |
| `indeterminate`                            | progress bars                                       | static bar                                       |
| `animate-spin`                             | button loading spinner                              | static icon (`motion-reduce:animate-none`)       |
| `shiny-text`                               | sign-in accent words                                | plain text colour                                |
| `violation-flash`                          | live monitor tile, once per new event (never loops) | solid danger border, no fade                     |
| `.glare-card`                              | document cards hover glare                          | no glare                                         |
| GSAP shield drawing (`AnimatedShieldMark`) | sign-in page                                        | final logo shown at once (`gsap.matchMedia`)     |
| GSAP heading words (`AuthHeading`)         | sign-in heading                                     | text shown at once                               |
| Shake (`useShake`: `CodeInput`, `Dialog`)  | wrong MFA code, invalid dialog submit               | no shake; error text only                        |
| GSAP list entrance (`QualityPage`)         | AI quality issues                                   | shown at once (`prefersReducedMotion`)           |
| `Topography` canvas                        | auth background                                     | not rendered (also off on weak devices)          |
| `Folder` hover                             | empty states                                        | static (`motion-reduce:transition-none`)         |
| `GradualBlur`                              | long scroll edges                                   | static by design (no animation)                  |
| Transitions (`--duration-*`)               | hover, tabs, switches, accordions                   | 0 ms                                             |
