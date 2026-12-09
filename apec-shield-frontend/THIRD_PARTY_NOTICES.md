# Third-party notices (frontend runtime dependencies)

Runtime packages shipped in the SPA bundle (`package.json` → `dependencies`). Development tools are not shipped.
No AGPL / GPL-3 / SSPL licences (checked when this list is regenerated; see the command at the end).

| Package                      | Version | Licence                                                          |
| ---------------------------- | ------- | ---------------------------------------------------------------- |
| `@dnd-kit/core`              | 6.3.1   | MIT                                                              |
| `@dnd-kit/sortable`          | 10.0.0  | MIT                                                              |
| `@dnd-kit/utilities`         | 3.2.2   | MIT                                                              |
| `@fontsource/noto-sans`      | 5.3.1   | OFL-1.1                                                          |
| `@fontsource/noto-sans-mono` | 5.3.1   | OFL-1.1                                                          |
| `@gsap/react`                | 2.1.2   | SEE LICENSE AT https://gsap.com/standard-license                 |
| `@hookform/resolvers`        | 7.0.12  | MIT                                                              |
| `@microsoft/signalr`         | 11.0.0  | MIT                                                              |
| `@tailwindcss/vite`          | 4.3.5   | MIT                                                              |
| `@tanstack/react-query`      | 5.108.7 | MIT                                                              |
| `@zxcvbn-ts/core`            | 4.3.0   | MIT                                                              |
| `@zxcvbn-ts/language-common` | 4.2.0   | MIT                                                              |
| `@zxcvbn-ts/language-en`     | 4.1.2   | MIT                                                              |
| `clsx`                       | 2.1.1   | MIT                                                              |
| `date-fns`                   | 4.4.0   | MIT                                                              |
| `date-fns-tz`                | 3.2.0   | MIT                                                              |
| `dompurify`                  | 3.5.1   | (MPL-2.0 OR Apache-2.0)                                          |
| `gsap`                       | 3.15.1  | Standard 'no charge' license: https://gsap.com/standard-license. |
| `i18next`                    | 27.2.11 | MIT                                                              |
| `lucide-react`               | 1.89.0  | ISC                                                              |
| `qrcode`                     | 1.5.4   | MIT                                                              |
| `react`                      | 19.3.1  | MIT                                                              |
| `react-dom`                  | 19.3.1  | MIT                                                              |
| `react-hook-form`            | 7.93.0  | MIT                                                              |
| `react-i18next`              | 18.0.3  | MIT                                                              |
| `react-router`               | 8.5.3   | MIT                                                              |
| `recharts`                   | 3.11.3  | MIT                                                              |
| `tailwind-merge`             | 3.7.3   | MIT                                                              |
| `tailwindcss`                | 4.3.5   | MIT                                                              |
| `zod`                        | 4.6.7   | MIT                                                              |

## Notes

- **GSAP** (`gsap`, `@gsap/react`): GSAP Standard "No Charge" licence (https://gsap.com/standard-license), free for
  commercial and non-commercial use since GSAP 3.13; not open-source and not AGPL. Plugins used: CustomEase,
  CustomWiggle (app shell); SplitText and DrawSVG (sign-in screen only); other plugins only in the chunks that use them. The student and exam
  routes load no GSAP plugin beyond the app shell (checked by `scripts/check-build.mjs`).
- **React Bits**: the Topography background in `src/components/fx/` is adapted from React Bits (MIT licence);
  it is a copy, not a dependency, and loads only on the sign-in screen.
- **Noto Sans / Noto Sans Mono** (`@fontsource/*`): SIL Open Font License 1.1.
- **DOMPurify**: dual MPL-2.0 / Apache-2.0; used under Apache-2.0.

Regenerate: `node -e "const p=require(\"./package.json\");for(const n of Object.keys(p.dependencies).sort()){const m=require(\"./node_modules/\"+n+\"/package.json\");console.log(n,m.version,m.license)}"`
