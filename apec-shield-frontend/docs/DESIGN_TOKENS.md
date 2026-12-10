# Design tokens

APEC Shield is the college's own examination system, and its purpose is exam integrity. The green shield of the
college logo stands both for the college and for "protected / verified", so the interface is built on that green.

`npm run check:contrast` reads the table below and fails when `src/styles/index.css` drifts from it or when any text
colour falls below WCAG AA (4.5:1) on a background it is used on.

| Role                            | Light theme            | Dark theme             | Contrast        |
| ------------------------------- | ---------------------- | ---------------------- | --------------- |
| Primary (buttons, links, focus) | `#006837`              | `#4CC38A`              | 6.9:1 / 7.8:1   |
| Primary pressed / hover         | `#004D29`              | —                      | 10:1            |
| Selection tint                  | `#E6F2EC`              | —                      | —               |
| Text                            | `#111412` on `#F7F6F3` | `#ECEFEC` on `#0F1311` | 17:1 / 16:1     |
| Secondary text                  | `#5C6660`              | `#9AA39D`              | 5.5–6:1 / 6.7:1 |
| Warning (text)                  | `#A94E08`              | `#F5A524`              | 5.6:1 / 8.5:1   |
| Danger (text)                   | `#B91C1C`              | `#F87171`              | 6.5:1 / 6.2:1   |
| Info                            | `#1D4ED8`              | `#7AA7FF`              | 6.7:1 / 7.2:1   |

Success and primary share the same green, so a "Passed" status is always shown with a check mark and text, never
colour alone.

## Logo

The logo is the college's three-stripe shield (`src/components/ui/Logo.tsx`). Keep clear space of at least the
stripe width around it and do not recolour it outside the primary green, white or the current text colour.

## Motion

Durations and easings are CSS variables in `src/styles/motion.css`, mirrored for GSAP in `src/lib/motion/tokens.ts`.
All of them drop to 0 ms under `prefers-reduced-motion`; see [ACCESSIBILITY.md](ACCESSIBILITY.md).
