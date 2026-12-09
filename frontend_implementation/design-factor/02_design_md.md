# DESIGN.md с getdesign.md

## Выбор: **Notion** — https://getdesign.md/notion/design-md

Сохраните его как `design-factor/DESIGN.md` (кнопка копирования/скачивания на странице).

### Почему Notion
- Описание почти дословно совпадает с ТЗ (`01_setup_design_system.md` §3): тёплый «бумажный» фон
  `#f6f5f4`, белые карточки, скругление 12–16 px, тонкие линии вместо тяжёлых теней, **один**
  структурный акцентный цвет.
- Это система для **чтения документов** — студенты на экзамене читают длинные вопросы, а
  преподаватели работают с таблицами. Notion здесь лучше маркетинговых систем.
- Есть готовые примеры для app shell, таблиц, модалок, тостов, empty state, формы входа.
- Шрифт — Inter; у нас Noto Sans (кириллица и казахские буквы) — заменяется без потери стиля.

### Почему не другие (кратко)
| Кандидат | Причина отказа |
|---|---|
| Stripe | Хороший navy-текст и табличные цифры, но фиолетовый акцент и градиентные «меши» — легко скатиться в slop |
| Coinbase | Синий «биржевой» акцент `#0052ff` и тёмные hero-блоки — холоднее и агрессивнее, чем нужно колледжу |
| IBM (Carbon) | Отличная доступность, но квадратные углы и лёгкий 300-й вес — противоречит ТЗ (rounded-2xl) |
| Linear | Почти чёрный фон — для экзамена и долгого чтения хуже |

Запасной вариант: если захочется строже и «финансовее» — **Stripe**, с теми же переопределениями ниже.

## Обязательные переопределения поверх Notion DESIGN.md

ТЗ главнее DESIGN.md. Поместите этот блок в начало вашего `DESIGN.md` (или рядом, как
`DESIGN.overrides.md`), чтобы агент применял его первым:

```yaml
overrides:
  brand: "APEC Shield"
  colors:
    primary: "#1E4E8C"          # brand-600 вместо Notion Blue #0075de
    primary-active: "#163B6B"
    secondary: "#0B1F3A"        # brand-900 (navy, щит) вместо indigo #213183
    canvas-soft: "#f6f5f4"      # оставить Notion
    success: "#16A34A"          # petro-500
    warning: "#F59E0B"          # amber-500
    danger: "#DC2626"           # danger-600
    sticker-palette: "не использовать на рабочих экранах; допускается только в иллюстрациях пустых состояний"
  typography:
    fontFamily: "Noto Sans (self-hosted, latin + cyrillic + cyrillic-ext)"
    numerals: "tabular-nums для таблиц, баллов, таймера"
  rounded:
    card: 16px                  # rounded-2xl из ТЗ
    button: 12px                # pill (9999px) только на лендинге
  dark-mode: "обязателен (ТЗ): ink → #f6f5f4, canvas → #0B1F3A, surface → #102849"
  status: "риск и статусы всегда цвет + иконка + текст"
```

## Как подключить в проект
1. Сохраните файл: `frontend_implementation/design-factor/DESIGN.md`.
2. Токены переносятся в `src/styles/index.css` → `@theme { … }` (Tailwind v4, CSS-first).
3. При генерации экранов агент читает: ТЗ → `DESIGN.overrides` → `DESIGN.md` → `04_motion_astryx.md`.
