# Backend — ASP.NET Core 10 + C# + MS SQL Server

Генерируйте строго по порядку. К каждому промпту прикладывайте `../PROJECT_SPEC.md` и `../ENGINEERING_STANDARDS.md`.

| # | Файл | Результат |
|---|---|---|
| 01 | `01_solution_setup.md` | Clean Architecture решение, конфиг, логирование, ProblemDetails, OpenAPI |
| 02 | `02_domain_and_database.md` | Сущности, EF Core, миграции, индексы, Row-Level Security |
| 03 | `03_auth_accounts_admin.md` | Identity, JWT в HttpOnly cookie, refresh, MFA, админ-панель, bulk-импорт |
| 04 | `04_modules_tests_questions.md` | Модули, доступ студентов, тесты, все типы вопросов, файлы-картинки |
| 05 | `05_exam_engine_anticheat.md` | **Ядро**: старт попытки, SignalR heartbeat, нарушения, таймер, тайминг вопросов, автосдача |
| 06 | `06_results_grading_restore_reports.md` | Оценивание, восстановление доступа, live-мониторинг, статистика, экспорт Excel |
| 07 | `07_ai_gateway_files_webhooks.md` | Связь с Python AI-сервисом: задачи, HMAC-подписи, callback, анонимизация |
| 08 | `08_security_hardening.md` | Проверка всех 20 пунктов безопасности, заголовки, rate limits |
| 09 | `09_testing_deployment.md` | Unit/интеграционные тесты, тесты IDOR, Docker, CI |
| **Фаза 2** | | |
| 10 | `10_question_bank_versioning_interop.md` | Банк вопросов, категории, правила случайной выборки, версии, импорт/экспорт Moodle XML/GIFT/Aiken/QTI |
| 11 | `11_calculated_questions_timing.md` | Вычисляемые вопросы (у каждого студента свои числа), безопасный парсер формул, лимит времени на вопрос |
| 12 | `12_exam_sessions_network_accommodations.md` | Режим аудитории (PIN на проекторе, старт для всех, пауза), ограничение по сети колледжа, доп. время, Exam/Quiz/Practice |
| 13 | `13_gradebook_documents_appeals_collaboration.md` | Журнал оценок (шкала РК: A–F, GPA), PDF-ведомости и акты нарушений, апелляции, семестры, со-преподаватели |
| 14 | `14_notifications_settings_observability_compliance.md` | Уведомления (outbox), настройки и feature flags, OpenTelemetry, закон РК о персональных данных |
| 15 | `15_ai_gateway_extensions.md` | Новые AI-функции через бэкенд: генерация, перевод, проверка качества, помощь в оценке эссе |
| 16 | `16_legal_privacy_compliance.md` | 20 юридических/UX пунктов: политика конфиденциальности, условия, cookie, согласие опекунов для несовершеннолетних, отписка в письмах, удаление данных, лицензии, SBOM |

Каждый промпт заканчивается разделом **Acceptance criteria**. Не переходите к следующему, пока текущий не выполнен.
