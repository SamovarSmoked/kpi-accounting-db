---
id: modules-and-event-flow
type: architecture
tags: [architecture, modules, kpi-system]
summary: "Цільова 5-модульна архітектура, поточна структура .NET 10 рішення та 6-кроковий потік QR-скану"
updated: 2026-12-22
---

# Модулі та потік події

## Цільова 5-модульна архітектура
1. `1_domain/` — сутності (`Worker`, `Operation`, `Pallet`, `WorkEvent`) та чисті формули КПІ.
2. `2_ingestion/` — адаптери (QR-сканер, стенд, UI) + валідатори з [[Antifraud_Controls]].
3. `3_storage/` — вкладена хеш-таблиця ([[Shift_Board_Cache]]) + [[Postgres_Schema]] (`append-only` + Outbox).
4. `4_analytics/` — агрегація по часових слотах, детектор аномалій, дашборди.
5. `5_api/` — ASP.NET Core REST API + SignalR ([[Realtime_Sync]]).

## Поточна реалізація в коді (.NET 10, `KpiSystem.slnx`)
- `src/KpiSystem.Domain/` — `Models.cs`, `KpiCalculator.cs`.
- `src/KpiSystem.Ingestion/` — `PaceLimiter.cs` (`SlidingWindowPaceLimiter`), `ScanIngestionService.cs`.
- `src/KpiSystem.Storage/` — `ShiftBoardCache.cs`, `PostgresKpiRepository.cs`, `KpiEngineService.cs`.
- `src/KpiSystem.Api/` — `Program.cs` (Minimal API), `KpiBoardHub.cs` (SignalR), `Contracts.cs`, `ShiftCacheWarmUpHostedService.cs` (тимчасову HTML-заглушку видалено; заплановано SPA `src/kpi-web/`).
- `src/KpiSystem.Cli/` — `Program.cs`: живий CLI поверх БД (`add-worker`, `add-op`, `scan`, `board`, `shift-next`, `sales_ledger`, зміна прайсу).
- `tests/KpiSystem.UnitTests/` — 16/16 unit-тестів (`KpiCalculatorTests`, `ShiftBoardCacheTests`, `PaceLimiterTests`).
- `tests/KpiSystem.IntegrationTests/` — 11/11 тестів на `Testcontainers.PostgreSql` (`PostgresKpiIntegrationTests`, `ApiIntegrationTests`, `FactoryFloorSimulatorTests`).

## Потік однієї події (QR-скан палети)
1. Сканер або стенд надсилає `PalletId`, `EmployeeId`, `OperationId` у `5_api/rest`.
2. `2_ingestion/adapters` формує уніфікований `WorkEvent` (кількість підтягується з довідника палет).
3. `2_ingestion/antifraud` перевіряє фізичний темп (`PaceLimiter`) і валідність партії/UID.
4. `3_storage` пише подію в `scan_events` (PostgreSQL перевіряє `UNIQUE (pallet_id, operation_id)`) і лише після успіху оновлює RAM-кеш за $O(1)$.
5. `1_domain/kpi_engine` перераховує КПІ за актуальною версією формули.
6. `5_api/websockets` (SignalR) оновлює екран робітника та дашборд цеху.

## Зв'язки
- [[00_INDEX]]
- [[Tech_Stack]]
- [[Shift_Board_Cache]]
- [[Postgres_Schema]]
- [[Antifraud_Controls]]
- [[Realtime_Sync]]
- [[Current_Status_and_Roadmap]]
