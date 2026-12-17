---
id: current-status-and-roadmap
type: status
tags: [status, roadmap, kpi-system]
summary: "Поточний стан після Кроку 3 та новий план Divide & Conquer (5 блоків: Антифрод, Змішаний КПІ, Telemetry, Інтеграція БД, Аналітика)"
updated: 2026-12-17
---

# Поточний статус і Roadmap (Divide & Conquer)

**Поточний стан (2026-12-17):** Базовий вертикальний зріз і пакування завершені (`Domain`, `Storage` + RAM `ShiftBoardCache`, `Ingestion` + `SlidingWindowPaceLimiter`, `Api` + SignalR + Live UI, `Cli`, `Dockerfile`, GitHub Actions CI, 16 unit + 11 `Testcontainers` тестів включно з E2E-симулятором 20×500).
**Стратегія:** універсальна розробка й верифікація без прив'язки до конкретного хмарного деплою, із чистими точками інтеграції в БД будь-якої компанії.

## Завершений фундамент (MVP)
- [x] **Ядро та БД:** `KpiSystem.Domain`, `PostgresKpiRepository` (`Dapper`), `ShiftBoardCache`, `KpiEngineService`, схема PostgreSQL 16 (`01_init.sql`, `02_seed.sql`).
- [x] **Вхід, API та Real-Time:** `KpiSystem.Ingestion` (`SlidingWindowPaceLimiter`), `KpiSystem.Api` (Minimal API + SignalR `KpiBoardHub` + тестовий QR/Live UI).
- [x] **Портативність і тести:** `Dockerfile`, `.github/workflows/ci.yml`, 16 unit-тестів та 11 `Testcontainers.PostgreSql` тестів (включно з `FactoryFloorSimulatorTests`).

## Новий план розвитку (5 блоків Divide & Conquer)

### Блок 1. Антифрод-ядро та достовірність фактів
- [ ] `1.1` Перехресне підтвердження обов'язкового попереднього етапу (`requires_previous_stage` у `rules_json`).
- [ ] `1.2` Атрибуція браку виконавцю попереднього етапу (`defect_return`, `append-only`).
- [ ] `1.3` Прив'язка `station_id` + захист від передачі бейджа (`CONCURRENT_STATIONS`).
- [ ] `1.4` Баланс кількості по палеті (`good_qty + defect_qty <= доступно з етапу N-1`).

### Блок 2. Рушій КПІ та Зарплатна модель ([[KPI_Decomposition_and_Formulas]])
- [ ] `2.1` `EarnedHoursCalculator` + зведений КПІ зміни `ShiftKpiSummary` + шкала погодинного коефіцієнта `KpiMultiplier`.
- [ ] `2.2` Контур дрібних задач (`auxiliary_task_catalog`, `auxiliary_work_logs`, Time-Box ліміт + підтвердження майстра).
- [ ] `2.3` Фіксація `operation_version` у `scan_events` (історична незмінність розрахунків).
- [ ] `2.4` Оновлення Live UI: зведення КПІ працівника за зміну + панель підтвердження дрібних задач для майстра.

### Блок 3. Універсальний Telemetry Ingestion ([[Identification_and_Pallets]])
- [ ] `3.1` `ITelemetryAdapter` + `POST /api/telemetry` з ідемпотентністю по `external_event_id`.
- [ ] `3.2` Режим поштучного лічильника на станції (автогрупування `+1` у поточну касету/лоток).
- [ ] `3.3` API сесій дрібних задач (`POST /api/auxiliary/start`, `stop`, `micro-task`).

### Блок 4. Універсальна інтеграція в БД компаній
- [ ] `4.1` Поля `external_id` у довідниках для мапінгу з ERP/1C/SAP/Odoo.
- [ ] `4.2` Transactional Outbox + `LISTEN/NOTIFY` + `FOR UPDATE SKIP LOCKED` ([[Realtime_Sync]]).
- [ ] `4.3` SQL-вітрини (`v_shift_payroll_summary`, `v_antifraud_alerts`, `v_material_balance`).

### Блок 5. `KpiSystem.Analytics` та «Симулятор шахраїв»
- [ ] `5.1` Погодинні слоти (`hour_slot`) + детектор аномалій (батчинг у кінці зміни, сплески браку, ліміт дрібних задач).
- [ ] `5.2` E2E «Симулятор шахраїв» у `Testcontainers.PostgreSql` (7 векторів атак).

## Відкриті питання на затвердження
1. Затвердження моделі КПІ/зарплати: Гібрид (`EarnedHours` + погодинний коефіцієнт + Time-Box контур дрібних задач `1.0x`)?
2. Дефолтний поріг автопідтвердження дрібних задач без майстра (15% зміни чи фіксовано 60 хв)?
3. Порядок старту: Блок 1 (Антифрод-ядро) чи Блок 2 (Змішаний КПІ + Дрібні задачі)?

## Зв'язки
- [[00_INDEX]]
- [[RULES]]
- [[Modules_and_Event_Flow]]
- [[Antifraud_Controls]]
- [[KPI_Decomposition_and_Formulas]]
- [[Identification_and_Pallets]]
- [[Realtime_Sync]]
