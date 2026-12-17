# Статус проєкту, план робіт, нюанси та баги (`kpi-system`)

Цей файл — живий робочий трекер проєкту. Архітектурний та концептуальний опис знаходиться у [PROJECT_CONTEXT.md](./PROJECT_CONTEXT.md), атомарна Obsidian-база — у [context-vault/00_INDEX.md](./context-vault/00_INDEX.md), робочі правила — у [context-vault/RULES.md](./context-vault/RULES.md).

**Поточний етап:** Крок 2 виконано (PostgreSQL Dapper репозиторій, KpiEngineService, Live CLI з БД, Testcontainers IntegrationTests); далі Крок 3 (Ingestion/Антифрод або Web API + SignalR)  
**Останнє оновлення:** 2026-12-17

---

## 1. У роботі (In Progress)
- [x] Перевірити та встановити інструменти розробки (Docker `29.10.1`, `.NET SDK 10.0.405`, `Git 2.56.1`).
- [x] Створити схему БД (`db/01_init.sql`), тестові дані (`db/02_seed.sql`) та підняти PostgreSQL 16 у Docker (`docker-compose.yml`).
- [x] Створити каркас .NET 10 рішення (`KpiSystem.slnx`) з `Domain`, `Storage`, інтерактивним `Cli` та `UnitTests`.
- [x] Підключити `KpiSystem.Storage` до PostgreSQL (`Npgsql` + `Dapper`) та додати `KpiSystem.IntegrationTests` (`Testcontainers.PostgreSql`).
- [x] Створити Obsidian-павутину контексту (`context-vault/`), зафіксувати робочі правила (`context-vault/RULES.md`) та синхронізувати з `PROJECT_CONTEXT.md` і `PROJECT_STATUS.md`.
- [ ] Додати шар `KpiSystem.Ingestion` (антифрод `PaceLimiter`) або `KpiSystem.Api` (Minimal API + SignalR).

---

## 2. План робіт (Backlog / Roadmap)

### Етап 1: Базовий MVP (вертикальний зріз)
- [x] **БД:** створено `docker-compose.yml`, `db/01_init.sql` (7 таблиць + тригер автоматичного переходу `OP-PACK -> packed` та `OP-SOLD -> sold + sales_ledger`) та `db/02_seed.sql` (3 моделі відеокарт, 2 зміни, 16 робітників по 8 на зміну, 5 етапів циклу, 30 палет).
- [ ] **Каркас .NET:** створити рішення `KpiSystem.sln` із модулями (`Domain`, `Ingestion`, `Storage`, `Analytics`, `Api`) та двома тестовими проєктами (`KpiSystem.UnitTests`, `KpiSystem.IntegrationTests`).
- [x] **Хеш-таблиця в RAM + Live CLI:** реалізовано потокобезпечну вкладену структуру `ShiftBoardCache` (`EmployeeId -> OperationId -> OperationStats`), `KpiCalculator`, інтерактивний консольний режим `KpiSystem.Cli` із логами в реальному часі (`add-worker`, `add-op`, `scan`, `board`, `shift-next`) та 11 unit-тестів (включно з тестом на 50 потоків × 200 сканів).
- [x] **PostgreSQL + Прогрів кешу + Тести:** реалізовано `PostgresKpiRepository` (`Npgsql` + `Dapper`), `KpiEngineService` (`WarmUpAsync`, захист від дублів `23505`, контроль `packed -> OP-SOLD -> sales_ledger`), оновлено `KpiSystem.Cli` під живу БД і додано 6 інтеграційних тестів на `Testcontainers.PostgreSql`.

### Етап 2: Real-Time, Антифрод та Формули (v0.2)
- [ ] **SignalR (WebSockets):** миттєве оновлення екрана робітника / дашборду цеху.
- [ ] **Transactional Outbox + `LISTEN/NOTIFY` + `FOR UPDATE SKIP LOCKED`:** надійна асинхронна синхронізація подій.
- [ ] **Антифрод (Pace Limiter):** перевірка аномального фізичного темпу сканувань + unit-тести.
- [ ] **Динамічні формули КПІ:** зберігання правил у `JSONB` із версіонуванням + виконання через NCalc / DynamicExpresso / RulesEngine.
- [ ] **«Симулятор цеху» (E2E тест):** 20 віртуальних робітників, 500 палет, перевірка інваріанта `RAM == PostgreSQL == очікуване без дублів`.

### Етап 3: Розширений облік (v0.3+)
- [ ] Перехресне підтвердження етапів (ВТК / склад) та облік браку по виконавцю.
- [ ] Баланс сировини (видано = готове + брак + залишок).
- [ ] Опціональна заміна локального кешу на **Redis Hash** для горизонтального масштабування.

---

## 3. Нюанси, ризики та відкриті питання

### Відкриті питання
1. Формат першого інтерфейсу для тестів: Swagger / Postman / проста вебсторінка для симуляції QR-сканера?
2. Модель розрахунку КПІ при постійній зміні типу робіт одним працівником протягом зміни (наприклад, складання → пакування; винесено на дослідження в окремий чат).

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
