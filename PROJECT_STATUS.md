# Статус проєкту, план робіт, нюанси та баги (`kpi-system`)

Цей файл — живий робочий трекер проєкту. Архітектурний та концептуальний опис знаходиться у [PROJECT_CONTEXT.md](./PROJECT_CONTEXT.md), атомарна Obsidian-база — у [context-vault/00_INDEX.md](./context-vault/00_INDEX.md), робочі правила — у [context-vault/RULES.md](./context-vault/RULES.md).

**Поточний етап:** Базовий MVP і пакування завершено (Ingestion, API+SignalR, Dockerfile, GitHub CI, 16 unit + 11 integration тестів; тимчасову HTML-заглушку видалено). Обрано стек UI: **React + TypeScript + Vite + Tailwind CSS SPA** всередині одного контейнера (`Caddy`/`Nginx` + HTTPS). Новий порядок: **Фаза 1 (КПІ + дрібні задачі + контракти) → Фаза 2 (React UI + prod compose) → Фаза 3 (Антифрод) → Фаза 4 (Telemetry + інтеграція БД) → Фаза 5 (Analytics + Симулятор шахраїв)**.  
**Останнє оновлення:** 2026-12-22

---

## 1. У роботі (In Progress)
- [x] Перевірити та встановити інструменти розробки (Docker `29.10.1`, `.NET SDK 10.0.405`, `Git 2.56.1`).
- [x] Створити схему БД (`db/01_init.sql`), тестові дані (`db/02_seed.sql`) та підняти PostgreSQL 16 у Docker (`docker-compose.yml`).
- [x] Створити каркас .NET 10 рішення (`KpiSystem.slnx`) з `Domain`, `Storage`, інтерактивним `Cli` та `UnitTests`.
- [x] Підключити `KpiSystem.Storage` до PostgreSQL (`Npgsql` + `Dapper`) та додати `KpiSystem.IntegrationTests` (`Testcontainers.PostgreSql`).
- [x] Створити Obsidian-павутину контексту (`context-vault/`), зафіксувати робочі правила (`context-vault/RULES.md`) та синхронізувати з `PROJECT_CONTEXT.md` і `PROJECT_STATUS.md`.
- [x] Додати шар `KpiSystem.Ingestion` (`SlidingWindowPaceLimiter`, `ScanIngestionService`) та `KpiSystem.Api` (Minimal API + SignalR; тимчасову HTML-заглушку видалено).
- [x] Додати універсальний `Dockerfile` та GitHub Actions CI (`.github/workflows/ci.yml`) для розробки без прив'язки до конкретного хмарного деплою.
- [x] **Фаза 1 (КПІ + дрібні задачі — ПЕРЕД UI):** `EarnedHoursCalculator`, `KpiMultiplier`, `auxiliary_tasks` із Time-Box лімітом, `operation_version` у `scan_events`, стабільні REST/SignalR контракти (`/api/payroll/shift`, `/api/auxiliary/*`, `AuxiliaryUpdated`); створено гілки порівняння `dev-kpi-aux-ratio` (15%) та `dev-kpi-aux-fixed-60m` (60 хв). Подальшу активну розробку ведемо на `dev-kpi-aux-ratio` (`dev-kpi-aux-fixed-60m` залишено для подальшого порівняння/перенесення каркасу UI). `KpiSystem.Cli` залишено.
- [x] **Фаза 2.1 і 2.3 (React UI + QR-генератор + TSPL Bluetooth):** SPA `src/kpi-web/` (React + TS + Vite + Tailwind: Термінал робітника «2 піки» / TV-табло / Кабінет майстра), `employees.qr_token` (`KPIW:...`) із перевипуском, `QrLabelModal`, multi-stage `Dockerfile` + CI, 4 канали друку `TSPL2` включно з перемикачем серверного Windows Bluetooth RFCOMM (`/api/printers/tspl/*`, перевірено наживо).
- [ ] **Фаза 2.2 (Turnkey-сервер):** `docker-compose.prod.yml` (`Caddy`/`Nginx` + HTTPS).
- [ ] **Фаза 3 (Антифрод-ядро після тестів):** перехресне підтвердження етапів, атрибуція браку `defect_return`, `station_id` (`CONCURRENT_STATIONS`), баланс палети.
- [ ] **Фаза 4 (Telemetry + Інтеграція в БД компаній + Периферія):** `ITelemetryAdapter`, `POST /api/telemetry`, поштучний лічильник, `external_id`, Transactional Outbox + `LISTEN/NOTIFY` + `FOR UPDATE SKIP LOCKED`, SQL-вітрини для ERP, інтеграція та синхронізація з Bluetooth-сканерами (HID / Web Bluetooth / SPP) і Bluetooth-принтерами етикеток (ZPL / ESC-POS / TSPL).
- [ ] **Фаза 5 (`KpiSystem.Analytics` + Симулятор шахраїв):** погодинні слоти, детектор аномалій, E2E-тест проти 7 векторів атак.

---

## 2. План робіт (Backlog / Roadmap)

### Етап 1: Базовий MVP (вертикальний зріз)
- [x] **БД:** створено `docker-compose.yml`, `db/01_init.sql` (7 таблиць + тригер автоматичного переходу `OP-PACK -> packed` та `OP-SOLD -> sold + sales_ledger`) та `db/02_seed.sql` (3 моделі відеокарт, 2 зміни, 16 робітників по 8 на зміну, 5 етапів циклу, 30 палет).
- [x] **Каркас .NET:** рішення `KpiSystem.slnx` із модулями `Domain`, `Ingestion`, `Storage`, `Api`, `Cli` та тестовими проєктами `KpiSystem.UnitTests` і `KpiSystem.IntegrationTests` (залишився `Analytics`).
- [x] **Хеш-таблиця в RAM + Live CLI:** реалізовано потокобезпечну вкладену структуру `ShiftBoardCache` (`EmployeeId -> OperationId -> OperationStats`), `KpiCalculator`, інтерактивний консольний режим `KpiSystem.Cli` із логами в реальному часі (`add-worker`, `add-op`, `scan`, `board`, `shift-next`) та 11 unit-тестів (включно з тестом на 50 потоків × 200 сканів).
- [x] **PostgreSQL + Прогрів кешу + Тести:** реалізовано `PostgresKpiRepository` (`Npgsql` + `Dapper`), `KpiEngineService` (`WarmUpAsync`, захист від дублів `23505`, контроль `packed -> OP-SOLD -> sales_ledger`), оновлено `KpiSystem.Cli` під живу БД і додано 6 інтеграційних тестів на `Testcontainers.PostgreSql`.

### Етап 2: Real-Time, Антифрод та Формули (v0.2)
- [x] **SignalR (WebSockets):** `KpiBoardHub` (`/hubs/kpi-board`) пушить `ScanRecorded` та `ShiftSwitched` на веб-інтерфейс.
- [ ] **Transactional Outbox + `LISTEN/NOTIFY` + `FOR UPDATE SKIP LOCKED`:** надійна асинхронна синхронізація подій.
- [x] **Антифрод (Pace Limiter):** `SlidingWindowPaceLimiter` + `ScanIngestionService`, 5 unit-тестів та HTTP `429` тест.
- [ ] **Динамічні формули КПІ:** зберігання правил у `JSONB` із версіонуванням + виконання через NCalc / DynamicExpresso / RulesEngine.
- [x] **«Симулятор цеху» (E2E тест):** `FactoryFloorSimulatorTests` — 20 віртуальних робітників, 500 палет, 3 операції, 50 дублів, інваріант `RAM == PostgreSQL == очікуване без дублів` та холодне відновлення.

### Етап 3: Розширений облік (v0.3+)
- [ ] Перехресне підтвердження етапів (ВТК / склад) та облік браку по виконавцю.
- [ ] Баланс сировини (видано = готове + брак + залишок).
- [ ] Опціональна заміна локального кешу на **Redis Hash** для горизонтального масштабування.

---

## 3. Нюанси, ризики та відкриті питання

### Відкриті питання
1. Залишати `KpiSystem.Cli` як діагностичний інструмент чи прибрати після запуску React UI?
2. Точна шкала `KpiMultiplier` (наприклад, `0.8x`–`1.4x`) та дефолтний Time-Box ліміт дрібних задач без підтвердження майстра (15% зміни чи 60 хв) перед стартом Фази 1.

### Середовище розробки (налаштовано)
* **Docker:** `29.10.1` (Compose `v5.8.1`, демон працює) → використовуємо для dev-БД та `Testcontainers.PostgreSql`.
* **.NET SDK:** `10.0.405` (LTS).
* **Git:** `2.56.1.windows.2`.

### Технічні нюанси (тримати в голові при кодуванні)
* **Паралелізм (Race Conditions):** у `ConcurrentDictionary` не робити звичайне `stats.Qty += x` без синхронізації; використовувати lock на ключ, незмінні `record` через `AddOrUpdate` або `System.Threading.Channels`.
* **Захист від подвійного скану:** фіксується жорстко в PostgreSQL через `UNIQUE (pallet_id, operation_id)`. Хеш-таблиця оновлюється лише після успішного `INSERT` у БД.
* **Межі зміни:** хеш-таблиця тримає лише поточну зміну (`ShiftId`), щоб лічильники не накопичувались вічно; історія завжди в `scan_events`.
* **Часткова палета / брак:** зберігати `GoodQty` і `DefectQty` окремо; кількість із палети підставляється за замовчуванням, але може бути скоригована при фіксації браку.
* **Версіонування формул:** при зміні формули КПІ створювати нову версію, щоб не зламати розрахунки за минулі зміни.
* **Ізоляція тестів:** інтеграційні тести ніколи не запускаються на dev-базі — лише на тимчасовому контейнері (`Testcontainers`) або окремій базі `kpi_system_test` з очищенням між тестами.
* **Юридична чистота:** розробка виключно у вільний час, на власному обладнанні, без специфіки чи даних будь-якого роботодавця.

---

## 4. Проблеми та баги (Issues & Bugs)

| ID | Статус | Модуль | Опис проблеми / бага | Причина / Рішення |
| :--- | :--- | :--- | :--- | :--- |
| — | — | — | *Наразі відкритих багів немає* | — |

---

## 5. Короткий журнал змін (Dev Log)
* **2026-12-17:** Зафіксовано архітектурний контекст у `PROJECT_CONTEXT.md`, визначено 3-рівневу стратегію тестування (Unit + Integration Postgres + Симулятор цеху), створено робочий трекер `PROJECT_STATUS.md`.
* **2026-12-17:** Встановлено `.NET SDK 10.0.405` та `Git 2.56.1`; піднято PostgreSQL 16 у Docker (`kpi-system-postgres`), перевірено seed-дані (30 палет відеокарт, 2 зміни по 8 людей) і тригер автоматичного обліку продажів `sales_ledger`.
* **2026-12-17:** Створено `KpiSystem.slnx` (.NET 10) у гілці `dev`: реалізовано `KpiSystem.Domain` (`Models`, `KpiCalculator`), `KpiSystem.Storage` (`ShiftBoardCache`), інтерактивну консоль `KpiSystem.Cli` з логами в реальному часі та `KpiSystem.UnitTests` (11/11 тестів пройдено).
* **2026-12-17:** Крок 2 виконано: додано `PostgresKpiRepository` (`Npgsql` + `Dapper`), `KpiEngineService`, підключено `KpiSystem.Cli` до живого PostgreSQL (прогрів кешу, QR-скани, `sales_ledger`, зміна прайсу, перемикання змін) та створено `KpiSystem.IntegrationTests` (`Testcontainers.PostgreSql`, 6/6 тестів пройдено).
* **2026-12-17:** Створено Obsidian-павутину `context-vault/` (14 нотаток + `graph.json`), зафіксовано робочі правила (`RULES.md`: self-documenting код без коментарів, мінімалістичні коміти `Added features for ...`, відповіді з варіантами/питаннями та оцінкою швидкодії й рентабельності), зафіксовано головну мету (гнучкий облік при постійній зміні типу робіт) і синхронізовано `PROJECT_CONTEXT.md` та `PROJECT_STATUS.md`.
* **2026-12-17:** Крок 3 виконано: додано `KpiSystem.Ingestion` (`SlidingWindowPaceLimiter`, `ScanIngestionService`), `KpiSystem.Api` (Minimal API, SignalR `KpiBoardHub`, симулятор QR-сканера та Live табло `wwwroot/index.html`), розширено `PostgresKpiRepository` методом `AddPalletAsync` та додано `ApiIntegrationTests` і E2E «Симулятор цеху» `FactoryFloorSimulatorTests` (20 робітників × 500 палет). Пройшли всі 16 unit-тестів і 11 інтеграційних тестів на `Testcontainers.PostgreSql`.
* **2026-12-17:** Додано `Dockerfile`, `.dockerignore` та `.github/workflows/ci.yml`; зафіксовано стратегію універсальної розробки без прив'язки до хмарного деплою; сформовано майстер-план Divide & Conquer (8 векторів антифроду, Гібрид `EarnedHours` + Time-Box дрібних задач, 4 рівні автоматизації ручної роботи, 5 блоків реалізації) й оновлено `context-vault/`.
* **2026-12-22:** Видалено тимчасову HTML-заглушку `src/KpiSystem.Api/wwwroot/index.html`; оновлено бачення (готова система під будь-який сервер із Docker + `Caddy`/`Nginx` HTTPS), зафіксовано стек фронтенду **React + TypeScript + Vite + Tailwind SPA** та переставлено фази: Фаза 1 (КПІ + дрібні задачі + контракти) → Фаза 2 (React UI) → Фаза 3 (Антифрод) → Фаза 4 (Telemetry + інтеграція БД) → Фаза 5 (Analytics + Симулятор шахраїв).
* **2026-12-22:** Фазу 1 реалізовано на `dev` (`f4ad6fc`): `EarnedHoursCalculator`, `KpiMultiplierPolicy`, `auxiliary_task_catalog` / `auxiliary_work_logs`, `operation_version` у `scan_events`, `/api/payroll/shift`, `/api/auxiliary/*`, SignalR `AuxiliaryUpdated` (19/19 unit, 0 warnings, `KpiSystem.Cli` збережено). Створено 2 гілки порівняння Time-Box: `dev-kpi-aux-ratio` (`2486fa2`, 15% зміни, 23/23 unit) та `dev-kpi-aux-fixed-60m` (`671e70a`, фіксовані 60 хв, 23/23 unit).
* **2026-12-22:** На `dev-kpi-aux-ratio` реалізовано React + TS + Vite + Tailwind SPA (`src/kpi-web/`), генератор персональних QR-токенів `KPIW:<BADGE>:<12HEX>` (`employees.qr_token`, перевипуск, режим «2 піки»), 4 канали друку `TSPL2` (включно з прямим Windows Bluetooth Classic RFCOMM через `/api/printers/tspl/*`, окремою кнопкою та перемикачем у UI; перевірено наживо на фізичному принтері), оновлено multi-stage `Dockerfile`, CI та Obsidian-базу (`QR_Badges_and_TSPL_Printing.md`).
