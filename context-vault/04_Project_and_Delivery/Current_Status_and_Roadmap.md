---
id: current-status-and-roadmap
type: status
tags: [status, roadmap, kpi-system]
summary: "Головне бачення (готова система під будь-який сервер + React SPA) та 5 фаз: КПІ/дрібні задачі → React UI → Антифрод → Telemetry/Інтеграція → Analytics"
updated: 2026-12-22
---

# Поточний статус і Roadmap (5 фаз)

**Поточний стан (2026-12-22):** Фундамент MVP і Docker/CI готові (`Domain`, `Storage` + RAM `ShiftBoardCache`, `Ingestion` + `SlidingWindowPaceLimiter`, `Api` + SignalR, `Cli`, `Dockerfile`, GitHub Actions CI, 16 unit + 11 `Testcontainers` тестів). Тимчасову HTML-заглушку `wwwroot/index.html` видалено.
**Бачення:** максимально готова «під ключ» система виробничого обліку й КПІ, яку можна розгорнути однією командою на будь-якому сервері з підтримкою Docker / .NET 10 / PostgreSQL 16 (через `Caddy`/`Nginx` + HTTPS, а не localhost-заглушку) та інтегрувати в існуючу БД компанії.

## Завершений фундамент (MVP)
- [x] **Ядро та БД:** `KpiSystem.Domain`, `PostgresKpiRepository` (`Dapper`), `ShiftBoardCache`, `KpiEngineService`, схема PostgreSQL 16 (`01_init.sql`, `02_seed.sql`).
- [x] **Вхід, API та Real-Time:** `KpiSystem.Ingestion` (`SlidingWindowPaceLimiter`), `KpiSystem.Api` (Minimal API + SignalR `KpiBoardHub`).
- [x] **Портативність і тести:** `Dockerfile`, `.github/workflows/ci.yml`, 16 unit-тестів та 11 `Testcontainers.PostgreSql` тестів (включно з `FactoryFloorSimulatorTests`).

## Порядок реалізації (5 фаз)

### Фаза 1 — Основний розрахунок КПІ та контракти (ПЕРЕД UI)
- [ ] `1.1` `EarnedHoursCalculator` + зведений КПІ зміни `ShiftKpiSummary` + погодинний коефіцієнт `KpiMultiplier` ([[KPI_Decomposition_and_Formulas]]).
- [ ] `1.2` Контур дрібних задач (`auxiliary_task_catalog`, `auxiliary_work_logs`, Time-Box ліміт + підтвердження майстра).
- [ ] `1.3` Збереження `operation_version` у `scan_events` (історична незмінність розрахунків).
- [ ] `1.4` Стабільні REST/SignalR контракти під фронтенд (`/api/board`, `/api/payroll/shift`, `/api/auxiliary/*`, OpenAPI/Swagger).

### Фаза 2 — Веб-інтерфейс React + TypeScript + Vite + Tailwind та Turnkey-сервер
- [ ] `2.1` SPA `src/kpi-web/` (компілюється в статику всередину `KpiSystem.Api`): **Термінал робітника** (QR/планшет), **TV-табло цеху**, **Кабінет майстра**.
- [ ] `2.2` `docker-compose.prod.yml` із reverse proxy (`Caddy`/`Nginx` + HTTPS + env-конфіг) для запуску на будь-якому сервері.

### Фаза 3 — Докручування антифроду після тестів ([[Antifraud_Controls]])
- [ ] `3.1` Перехресне підтвердження обов'язкового попереднього етапу (`requires_previous_stage` у `rules_json`).
- [ ] `3.2` Атрибуція браку виконавцю попереднього етапу (`defect_return`, `append-only`).
- [ ] `3.3` Прив'язка `station_id` + захист від передачі бейджа (`CONCURRENT_STATIONS`).
- [ ] `3.4` Баланс кількості по палеті (`good_qty + defect_qty <= доступно з етапу N-1`).

### Фаза 4 — Універсальний Telemetry Ingestion та інтеграція в БД компаній
- [ ] `4.1` `ITelemetryAdapter` + `POST /api/telemetry` з ідемпотентністю по `external_event_id` + поштучний лічильник ([[Identification_and_Pallets]]).
- [ ] `4.2` Поля `external_id` у довідниках для мапінгу з ERP/1C/SAP/Odoo.
- [ ] `4.3` Transactional Outbox + `LISTEN/NOTIFY` + `FOR UPDATE SKIP LOCKED` ([[Realtime_Sync]]) + SQL-вітрини (`v_shift_payroll_summary`, `v_antifraud_alerts`, `v_material_balance`).

### Фаза 5 — `KpiSystem.Analytics` та «Симулятор шахраїв»
- [ ] `5.1` Погодинні слоти (`hour_slot`) + детектор аномалій (батчинг у кінці зміни, сплески браку, ліміт дрібних задач).
- [ ] `5.2` E2E «Симулятор шахраїв» у `Testcontainers.PostgreSql` (7 векторів атак).

## Відкриті питання
1. Залишати `KpiSystem.Cli` як діагностичний інструмент чи видалити після запуску React UI?
2. Точна шкала `KpiMultiplier` (наприклад, `0.8x`–`1.4x`) та дефолтний Time-Box ліміт дрібних задач (15% зміни чи 60 хв) перед стартом Фази 1.

## Зв'язки
- [[00_INDEX]]
- [[RULES]]
- [[Tech_Stack]]
- [[Modules_and_Event_Flow]]
- [[Antifraud_Controls]]
- [[KPI_Decomposition_and_Formulas]]
- [[Identification_and_Pallets]]
- [[Realtime_Sync]]
