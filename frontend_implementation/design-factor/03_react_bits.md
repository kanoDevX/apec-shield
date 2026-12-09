# React Bits — отобранные компоненты

Источник: https://reactbits.dev (просмотрен весь каталог: ~35 текстовых анимаций, ~35 анимаций,
~45 компонентов, ~65 фонов). Ниже — то, что подходит **спокойной образовательной платформе**.
Всё ставится в вариант **TypeScript + Tailwind** через shadcn CLI:

```bash
npx shadcn@latest add @react-bits/<Name>-TS-TW
```

Перед установкой каждого: открыть `https://reactbits.dev/r/<Name>-TS-TW.json` и проверить
`dependencies`. Компоненты кладём в `src/components/fx/`, а не в `components/ui/`, — это украшения.
Каждый оборачивается проверкой `prefers-reduced-motion` и не используется внутри `ExamShell`.

## ✅ Берём

### Текст
| Полное название | Команда | Зависимости | Где использовать |
|---|---|---|---|
| **Split Text** | `@react-bits/SplitText-TS-TW` | gsap, @gsap/react | Заголовок лендинга и экрана входа (один раз, по словам) |
| **Blur Text** | `@react-bits/BlurText-TS-TW` | motion | Подзаголовки на лендинге, приветствие на дашборде |
| **Count Up** | `@react-bits/CountUp-TS-TW` | motion | Итоговый балл, % правильных, счётчики на дашборде |
| **Rotating Text** | `@react-bits/RotatingText-TS-TW` | motion | Лендинг: «Тест / Test / Тест» — три языка платформы |
| **Shiny Text** | `@react-bits/ShinyText-TS-TW` | — | Метка «Предложение ИИ» в импорте/генерации (тихий блик, редко) |
| **Decrypted Text** | `@react-bits/DecryptedText-TS-TW` | motion | Статус «ИИ анализирует…» в импорте и проверке качества |
| **Scroll Reveal** | `@react-bits/ScrollReveal-TS-TW` | gsap | Длинные абзацы на лендинге («как это работает») |

### Анимации-обёртки
| Полное название | Команда | Зависимости | Где использовать |
|---|---|---|---|
| **Animated Content** | `@react-bits/AnimatedContent-TS-TW` | gsap | Появление секций лендинга и карточек дашборда |
| **Fade Content** | `@react-bits/FadeContent-TS-TW` | gsap | Мягкое появление панелей результатов, empty state |
| **Gradual Blur** | `@react-bits/GradualBlur-TS-TW` | — | Края прокручиваемых списков (банк вопросов, журнал) |
| **Glare Hover** | `@react-bits/GlareHover-TS-TW` | — | Карточки документов/сертификатов (PDF-ведомость) |
| **Logo Loop** | `@react-bits/LogoLoop-TS-TW` | — | Лендинг: логотипы колледжа/партнёров (пауза при наведении) |
| **Magnet** | `@react-bits/Magnet-TS-TW` | — | Только главная кнопка лендинга «Войти» |

### Компоненты
| Полное название | Команда | Зависимости | Где использовать |
|---|---|---|---|
| **Stepper** | `@react-bits/Stepper-TS-TW` | @hugeicons → заменить на lucide | Мастер создания теста, импорт ИИ (загрузка → разбор → проверка) |
| **Animated List** | `@react-bits/AnimatedList-TS-TW` | @hugeicons → lucide | Уведомления, лента событий живого мониторинга, клавиатурная навигация |
| **Counter** | `@react-bits/Counter-TS-TW` | — | Живой монитор: «сдают сейчас / завершили / нарушения» (одометр) |
| **Spotlight Card** | `@react-bits/SpotlightCard-TS-TW` | — | Карточки модулей/тестов на дашборде преподавателя (очень слабая подсветка) |
| **Folder** | `@react-bits/Folder-TS-TW` | — | Банк вопросов: модули как папки (empty state / обзор) |
| **Magic Bento** | `@react-bits/MagicBento-TS-TW` | @hugeicons → lucide | Лендинг: сетка возможностей (импорт ИИ, честность, аналитика) |
| **Scroll Stack** | `@react-bits/ScrollStack-TS-TW` | — | Лендинг: «3 шага» для преподавателя |
| **Pill Nav** | `@react-bits/PillNav-TS-TW` | — | Навигация лендинга |
| **Staggered Menu** | `@react-bits/StaggeredMenu-TS-TW` | gsap | Мобильное меню (AppShell на телефоне) |
| **Elastic Slider** | `@react-bits/ElasticSlider-TS-TW` | @hugeicons → lucide | Настройки: доп. время (accommodations), доля вопросов |

### Фоны (только витрина: лендинг, вход, 404 — никогда на рабочих экранах и в экзамене)
| Полное название | Команда | Почему |
|---|---|---|
| **Topography** | `@react-bits/Topography-TS-TW` | Контурные линии = геология/месторождения. Лучший «свой» фон для нефтегазового колледжа |
| **Grainient** | `@react-bits/Grainient-TS-TW` | Зернистый градиент в зелёно-чёрных тонах логотипа — тепло и без «неона» |
| **Dot Grid** | `@react-bits/DotGrid-TS-TW` | Тихая точечная сетка «как миллиметровка» для экрана входа |
| **Soft Aurora** | `@react-bits/SoftAurora-TS-TW` | Запасной вариант для тёмной темы экрана входа |

Фоны — WebGL/canvas: грузить лениво (`React.lazy`), останавливать вне экрана, отключать при
`prefers-reduced-motion` и на слабых устройствах (`navigator.hardwareConcurrency <= 4`).

## ❌ Не берём (slop или мешает учёбе)
Splash Cursor, Blob Cursor, Ghost Cursor, Target Cursor, Glitch Text, Fuzzy Text, ASCII Text,
Letter Glitch, Faulty Terminal, Hyperspeed, Ballpit, Lanyard, Galaxy, Plasma, Lightning,
Liquid Chrome, Balatro, Electric Border, Click Spark, Falling Text, Text Pressure, Dome Gallery,
Fluid Glass, Glass Surface, Holo Card. Причина: курсорные/психоделические эффекты отвлекают,
плохо читаются, тяжёлые для слабых ПК колледжа и выглядят как шаблонные AI-сайты.

## Правила применения
1. Не больше **одного** выразительного эффекта на экран.
2. Цвета компонентов → только токены бренда (`--color-brand-*`), не дефолтные из демо.
3. Каждому эффекту — fallback без анимации (статичный текст/фон).
4. Проверка axe и клавиатуры остаётся обязательной (ТЗ: Acceptance criteria).
