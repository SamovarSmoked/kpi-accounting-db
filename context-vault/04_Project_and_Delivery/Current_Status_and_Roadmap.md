---
id: current-status-and-roadmap
type: status
tags: [status, roadmap, kpi-system]
summary: "Поточний етап (Крок 2 виконано, далі Крок 3: Ingestion/PaceLimiter або Web API+SignalR) та чеклісти MVP/v0.2/v0.3"
updated: 2026-12-17
---

# Поточний статус і Roadmap

**Поточний стан (2026-12-17):** Крок 2 виконано (`PostgresKpiRepository` на Dapper, `KpiEngineService`, Live CLI з БД, 11 unit + 6 `Testcontainers` тестів).
**Наступний крок (Крок 3):** додати шар `KpiSystem.Ingestion` (антифрод `PaceLimiter`) або `KpiSystem.Api` (Minimal API + SignalR).

## Етап 1: Базовий MVP (вертикальний зріз)
- [x] **Середовище:** Docker `29.10.1`, `.NET SDK 10.0.405`, Git `2.56.1`.
- [x] **БД:** `docker-compose.yml`, `db/01_init.sql`, `db/02_seed.sql` ([[Postgres_Schema]]).
- [x] **RAM-кеш + Live CLI:** `ShiftBoardCache`, `KpiCalculator`, `KpiSystem.Cli` (`add-worker`, `add-op`, `scan`, `board`, `shift-next`), 11 unit-тестів (зокрема 50 потоків × 200 сканів).
- [x] **PostgreSQL + прогрів + інтеграційні тести:** `PostgresKpiRepository`, `KpiEngineService` (`WarmUpAsync`, дубль `23505`, `packed -> OP-SOLD -> sales_ledger`), 6 тестів на `Testcontainers.PostgreSql`.
- [x] **Контекст і правила:** створено Obsidian-павутину `context-vault/`, зафіксовано правила в [[RULES]] і синхронізовано з `PROJECT_CONTEXT.md` / `PROJECT_STATUS.md`.
- [ ] **Повний 5-модульний каркас + Ingestion / Api:** розширити рішення `Ingestion`, `Analytics`, `Api` ([[Modules_and_Event_Flow]]).

## Етап 2: Real-Time, Антифрод та Формули (v0.2)
- [ ] **SignalR (WebSockets)** та **Transactional Outbox + `LISTEN/NOTIFY` + `FOR UPDATE SKIP LOCKED`** ([[Realtime_Sync]]).
- [ ] **Антифрод (`PaceLimiter`):** контроль темпу сканувань + unit-тести ([[Antifraud_Controls]]).
- [ ] **Динамічні формули КПІ (`JSONB` + версіонування):** NCalc / DynamicExpresso / RulesEngine.
- [ ] **«Симулятор цеху» (E2E тест):** 20 віртуальних робітників, 500 палет, інваріант `RAM == PostgreSQL == очікуване без дублів`.

## Етап 3: Розширений облік (v0.3+)
- [ ] Перехресне підтвердження етапів (ВТК / склад) і прив'язка браку до виконавця.
- [ ] Баланс сировини (`видано = готове + брак + залишок`).
- [ ] Опціональна заміна локального кешу на **Redis Hash** для горизонтального масштабування.

## Відкриті питання
1. Формат першого UI для тестів: Swagger / Postman / проста вебсторінка для симуляції QR-сканера?
2. Модель розрахунку КПІ при постійній зміні типу операцій робітником протягом однієї зміни (складання → пакування тощо — заплановано дослідити в окремому чаті).

## Зв'язки
- [[00_INDEX]]
- [[RULES]]
- [[Modules_and_Event_Flow]]
- [[Antifraud_Controls]]
- [[Realtime_Sync]]
- [[Technical_Nuances_and_Bugs]]
- [[Dev_Log]]
