# Frontend — React + TypeScript + Vite + Tailwind CSS v4

Генерируйте строго по порядку. К каждому промпту прикладывайте `../PROJECT_SPEC.md` и `../ENGINEERING_STANDARDS.md`.
Бэкенд (промпты 01–09) должен быть готов: фронтенд использует его реальные эндпоинты.

| # | Файл | Результат |
|---|---|---|
| 01 | `01_setup_design_system.md` | Vite + React + TS, Tailwind v4 (`@tailwindcss/vite`), дизайн-система, компоненты |
| 02 | `02_i18n_api_auth.md` | EN/RU/KZ, API-клиент с CSRF, cookie-сессия, вход, MFA, смена пароля, роутинг по ролям |
| 03 | `03_admin_panel.md` | Пользователи, bulk-импорт, листки с паролями, группы, аудит |
| 04 | `04_teacher_modules_test_builder.md` | Модули, списки студентов, конструктор тестов, все типы вопросов |
| 05 | `05_ai_import_and_integrity_ui.md` | Загрузка файла → проверка черновика → вставка; отчёты о рисках |
| 06 | `06_student_exam_lockdown.md` | **Ядро**: экран экзамена, полноэкранный режим, детекция ухода, heartbeat |
| 07 | `07_results_analytics_monitor.md` | Результаты, восстановление доступа, live-мониторинг, статистика |
| 08 | `08_security_testing_build.md` | Безопасность, тесты (Vitest/Playwright), продакшн-сборка без source maps |
| **Фаза 2** | | |
| 09 | `09_question_bank_calculated_ai_tools_ui.md` | Банк вопросов, правила выборки, редактор вычисляемых вопросов, импорт форматов, AI-генерация/перевод/проверка |
| 10 | `10_exam_sessions_accommodations_practice_ui.md` | Экран проектора с PIN, лобби, вход по коду, доп. время, режим практики, доступность в экзамене |
| 11 | `11_gradebook_documents_appeals_notifications_admin_ui.md` | Журнал оценок, PDF-документы, апелляции, уведомления, со-преподаватели, настройки админа, согласие на обработку данных |
| 12 | `12_legal_privacy_accessibility_ui.md` | Юридические страницы, cookie-уведомление, экраны согласия, «мои данные», аудит доступности (контраст, клавиатура, alt-текст) |

Фреймворк: **React 19 + TypeScript** (самый распространённый вариант с Vite и Tailwind). Если хотите Vue/Angular — скажите до генерации.
