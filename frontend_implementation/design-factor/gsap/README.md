# GSAP в APEC Shield

Источник: https://gsap.com (docs v3, проверено по документации 3.13+).
**Всё бесплатно**, включая бывшие «Club»-плагины (SplitText, MorphSVG, DrawSVG, ScrollSmoother,
Inertia…): GSAP поддерживается Webflow, лицензия «Standard No Charge». Это не open-source и не
AGPL; запрещено только делать на GSAP визуальный конструктор анимаций, конкурирующий с Webflow
(к нам не относится). Приватный npm `npm.greensock.com` больше не нужен.

```bash
npm install gsap @gsap/react      # спросить перед установкой (правило проекта)
```

## Файлы

| Файл | Что делает |
|---|---|
| [recipes/tokens.ts](recipes/tokens.ts) | Длительности и easing (из `04_motion_astryx.md`) в секундах для GSAP |
| [recipes/setup.ts](recipes/setup.ts) | Регистрация плагинов один раз, defaults, reduced-motion |
| [recipes/useReveal.ts](recipes/useReveal.ts) | Появление карточек/строк лесенкой при прокрутке (ScrollTrigger.batch) |
| [recipes/useSplitHeading.ts](recipes/useSplitHeading.ts) | Заголовок по словам/строкам (SplitText, autoSplit, mask) |
| [recipes/useFlipList.ts](recipes/useFlipList.ts) | Перестановка/фильтрация без прыжков (Flip) |
| [recipes/ShieldLogo.tsx](recipes/ShieldLogo.tsx) | Логотип-щит, обводка рисуется (DrawSVG) |
| [recipes/useShake.ts](recipes/useShake.ts) | «Нет» — встряска поля при ошибке (CustomEase + CustomWiggle) |
| [recipes/useScrambleSwap.ts](recipes/useScrambleSwap.ts) | Смена текста заголовка при смене языка (ScrambleText) |
| [recipes/useCountTo.ts](recipes/useCountTo.ts) | Счётчик числа без React-ререндеров (core + snap) |
| [recipes/ScoreRing.tsx](recipes/ScoreRing.tsx) | Кольцо результата: дуга рисуется до процента (DrawSVG) |

Рецепты — эталонный код для копирования в `src/lib/motion/` при выполнении ТЗ 01. Перед
использованием прогнать через `tsc --strict` проекта.

## Все возможности GSAP и решение по каждой

### Ядро
| Возможность | Что это | У нас |
|---|---|---|
| `gsap.to / from / fromTo / set` | Твины любых свойств | ✅ везде |
| `gsap.timeline()` | Последовательности, `position` (`"<"`, `"+=0.1"`), labels | ✅ импорт ИИ, логотип |
| `stagger` | Лесенка по элементам (`each`, `from: "start"/"center"`, `grid`) | ✅ списки, карточки |
| `gsap.matchMedia()` | Анимации по media-запросам, в т.ч. `prefers-reduced-motion`, авто-revert | ✅ обязательно |
| `gsap.context()` | Сбор анимаций для очистки (в React делает `useGSAP`) | ✅ через `useGSAP` |
| `gsap.quickTo / quickSetter` | Быстрое обновление по событиям (курсор, ползунок) | ✅ Elastic-ползунки, монитор |
| `gsap.utils` | `clamp`, `mapRange`, `snap`, `toArray`, `wrap`, `interpolate`, `random` | ✅ |
| `gsap.ticker` | Общий rAF-цикл | ⚪ только для фона лендинга |
| `gsap.defaults / config` | Глобальные ease/duration, `nullTargetWarn` | ✅ в setup |
| `keyframes`, `repeat`, `yoyo` | Ключевые кадры и повторы | ⚪ точечно |
| Eases: `power1–4`, `expo`, `circ`, `back`, `elastic`, `bounce`, `sine`, `steps()` | Встроенные кривые | ✅ `power2/power3`, без `elastic/bounce` на рабочих экранах |

### Скролл
| Плагин | Что это | У нас |
|---|---|---|
| **ScrollTrigger** | Анимации по прокрутке, `scrub`, `pin`, `batch`, `toggleActions`, `once` | ✅ лендинг; `batch` — для длинных списков |
| **ScrollTo** | Плавная прокрутка к элементу/координате | ✅ «к вопросу №N» в навигаторе экзамена (мгновенно при reduce) |
| **ScrollSmoother** | «Плавный» скролл всей страницы | ❌ ломает нативную прокрутку, якоря и скринридеры |
| **Observer** | Единые события wheel/touch/pointer | ⚪ только если на лендинге будет секционный скролл |

### Текст
| Плагин | Что это | У нас |
|---|---|---|
| **SplitText** | Деление на строки/слова/символы, `mask`, `autoSplit`, `onSplit`, `aria: "auto"` | ✅ заголовок лендинга/входа |
| **ScrambleText** | Перебор символов до целевого текста | ✅ смена языка в заголовках, статус ИИ |
| **Text** (TextPlugin) | Замена текста посимвольно/по словам | ⚪ эффект печати; предпочтительнее React Bits Text Type |

### SVG
| Плагин | Что это | У нас |
|---|---|---|
| **DrawSVG** | Прорисовка обводки (`drawSVG: "0%"` → `"100%"`) | ✅ логотип-щит, кольцо результата, иллюстрации empty state |
| **MorphSVG** | Морфинг одной фигуры в другую | ⚪ иконка «загрузка → галочка» в импорте |
| **MotionPath** (+ **MotionPathHelper**) | Движение по кривой | ❌ не нужно |

### UI
| Плагин | Что это | У нас |
|---|---|---|
| **Flip** | Анимация смены layout (`getState` → изменить DOM → `Flip.from`) | ✅ фильтры банка вопросов, сортировка, раскрытие карточки |
| **Draggable** | Перетаскивание с границами и снапом | ⚪ ползунки; списки — через `@dnd-kit` (ТЗ, доступность с клавиатуры) |
| **Inertia** | Инерция после броска для Draggable | ⚪ только вместе с Draggable |

### Остальное
| Плагин | Что это | У нас |
|---|---|---|
| **CustomEase** | Своя кривая из SVG-пути | ✅ фирменная кривая `shield` (см. tokens) |
| **CustomWiggle / CustomBounce** | Колебания и отскоки | ✅ Wiggle для «ошибки»; Bounce ❌ |
| **EasePack** (Rough, SlowMo, ExpoScale) | Особые кривые | ❌ |
| **Physics2D / PhysicsProps** | Физика (гравитация, трение) | ❌ |
| **GSDevTools** | Панель отладки таймлайнов | ⚪ только в dev, не в сборку |
| **Easel / Pixi** | Интеграция с canvas-движками | ❌ |
| **`useGSAP()`** (`@gsap/react`) | Хук: авто-cleanup через context, `scope`, `dependencies`, `revertOnUpdate`, `contextSafe` | ✅ единственный способ запускать GSAP в React |

Легенда: ✅ используем · ⚪ по необходимости · ❌ не используем.

## Правила (обязательные)

1. Только внутри `useGSAP(..., { scope })`; обработчики событий — через `contextSafe`.
2. Плагины регистрируются **один раз** в `setup.ts` (иначе tree-shaking их выкинет).
3. Анимируем только `transform` и `opacity` (`x`, `y`, `scale`, `autoAlpha`); не `width/height/top`.
4. Каждая анимация проходит через `gsap.matchMedia()` с `reduceMotion` (см. рецепты).
5. В `ExamShell` GSAP-эффектов нет, кроме fade вопроса и ScrollTo в навигаторе.
6. Анимация не блокирует ввод: никаких `pointer-events: none` на время твина у рабочих элементов.
7. SplitText — всегда `aria: "auto"` (по умолчанию), чтобы скринридер читал целое предложение.
