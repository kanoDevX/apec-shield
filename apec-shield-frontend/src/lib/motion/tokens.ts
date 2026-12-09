/**
 * Motion tokens for GSAP, in seconds. Same values as the CSS variables in `design-factor/astryx/README.md`
 * (Astryx motion scale), so CSS transitions and GSAP tweens feel like one system.
 */
export const duration = {
  fastMin: 0.13,
  fast: 0.175,
  fastMax: 0.23,
  mediumMin: 0.31,
  medium: 0.41,
  mediumMax: 0.55,
  slowMin: 0.73,
  slow: 0.975,
  slowMax: 1.3,
  exit: 0.175,
} as const;

/** CSS cubic-bezier strings converted to CustomEase ids in `setup.ts`. */
export const easeCurves = {
  standard: "M0,0 C0.24,1 0.4,1 1,1",
  exit: "M0,0 C0.3,0 0.6,0.6 1,1",
} as const;

/** Names to use in tweens after `setupMotion()` has run. */
export const ease = {
  standard: "as-standard",
  entrance: "as-standard",
  move: "as-standard",
  exit: "as-exit",
} as const;

/** Stagger between items of a list: fast enough that 20 rows finish under ~0.8 s. */
export const stagger = {
  list: 0.04,
  cards: 0.06,
  words: 0.05,
} as const;

/** Distance for entrance offsets, in px. Small: things settle, they don't fly in. */
export const offset = {
  y: 12,
  x: 16,
} as const;
