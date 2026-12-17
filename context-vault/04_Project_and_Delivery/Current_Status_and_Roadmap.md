---
id: current-status-and-roadmap
type: status
tags: [status, roadmap, kpi-system]
summary: "Поточний етап (Крок 3 виконано: Ingestion/PaceLimiter, Minimal API+SignalR+UI, симулятор цеху 20x500) та чеклісти MVP/v0.2/v0.3"
updated: 2026-12-17
---

# Поточний статус і Roadmap

**Поточний стан (2026-12-17):** Крок 3 виконано (`KpiSystem.Ingestion` + `SlidingWindowPaceLimiter`, `KpiSystem.Api` на Minimal API + SignalR + тестовий UI, E2E-симулятор цеху 20×500, 16 unit + 11 `Testcontainers` тестів).
**Наступний крок (v0.2):** Transactional Outbox + `LISTEN/NOTIFY` + `FOR UPDATE SKIP LOCKED`, динамічні формули КПІ (`JSONB` + версіонування) та модель переключення операцій протягом зміни.

## Етап 1: Базовий MVP (вертикальний зріз)
- [x] **Середовище:** Docker `29.10.1`, `.NET SDK 10.0.405`, Git `2.56.1`.
- [x] **БД:** `docker-compose.yml`, `db/01_init.sql`, `db/02_seed.sql` ([[Postgres_Schema]]).
- [x] **RAM-кеш + Live CLI:** `ShiftBoardCache`, `KpiCalculator`, `KpiSystem.Cli` (`add-worker`, `add-op`, `scan`, `board`, `shift-next`), 11 unit-тестів (зокрема 50 потоків × 200 сканів).
- [x] **PostgreSQL + прогрів + інтеграційні тести:** `PostgresKpiRepository`, `KpiEngineService` (`WarmUpAsync`, дубль `23505`, `packed -> OP-SOLD -> sales_ledger`), 6 тестів на `Testcontainers.PostgreSql`.
- [x] **Контекст і правила:** створено Obsidian-павутину `context-vault/`, зафіксовано правила в [[RULES]] і синхронізовано з `PROJECT_CONTEXT.md` / `PROJECT_STATUS.md`.
- [x] **Модулі Ingestion та Api:** `KpiSystem.Ingestion` (`SlidingWindowPaceLimiter`, `ScanIngestionService`) та `KpiSystem.Api` (Minimal API + SignalR `KpiBoardHub` + тестовий QR/Live UI) ([[Modules_and_Event_Flow]]).
- [x] **Універсальне пакування (без прямого деплою):** multi-stage `Dockerfile` + `.dockerignore` + GitHub Actions CI (`.github/workflows/ci.yml`), ізольовані межі інтеграції (`IKpiRepository` + подальший Transactional Outbox) для легкого підключення до БД компаній.
- [ ] **Модуль Analytics:** `KpiSystem.Analytics` (агрегація по часових слотах, детектор аномалій) ([[Modules_and_Event_Flow]]).

## Етап 2: Real-Time, Антифрод та Формули (v0.2)
- [x] **SignalR (WebSockets):** `KpiBoardHub` (`/hubs/kpi-board`) пушить `ScanRecorded` та `ShiftSwitched` на тестовий Live UI.
- [ ] **Transactional Outbox + `LISTEN/NOTIFY` + `FOR UPDATE SKIP LOCKED`** ([[Realtime_Sync]]).
- [x] **Антифрод (`PaceLimiter`):** контроль темпу сканувань (`SlidingWindowPaceLimiter`) + 5 unit-тестів та HTTP `429` тест ([[Antifraud_Controls]]).
- [ ] **Динамічні формули КПІ (`JSONB` + версіонування):** NCalc / DynamicExpresso / RulesEngine.
- [x] **«Симулятор цеху» (E2E тест):** 20 віртуальних робітників, 500 палет, 50 дублів, інваріант `RAM == PostgreSQL == очікуване` та відновлення після холодного старту (`FactoryFloorSimulatorTests`).

## Етап 3: Розширений облік (v0.3+)
- [ ] Перехресне підтвердження етапів (ВТК / склад) і прив'язка браку до виконавця.
- [ ] Баланс сировини (`видано = готове + брак + залишок`).
- [ ] Опціональна заміна локального кешу на **Redis Hash** для горизонтального масштабування.

## Відкриті питання
1. Модель розрахунку КПІ при постійній зміні типу операцій робітником протягом однієї зміни (складання → пакування тощо — заплановано дослідити в окремому чаті).

## Зв'язки
- [[00_INDEX]]
- [[RULES]]
- [[Modules_and_Event_Flow]]
- [[Antifraud_Controls]]
- [[Realtime_Sync]]
- [[Technical_Nuances_and_Bugs]]
- [[Dev_Log]]
