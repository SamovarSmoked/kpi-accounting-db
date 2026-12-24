---
id: backend-modules-and-api
title: "Бекенд-модулі та API (.NET 10)"
kind: arch
status: active
area: [backend, rbac]
updated: 2026-12-24
summary: "Структура проєктів KpiSystem.slnx, Minimal API, SignalR Hub, RBAC/rate-limit та набір тестів"
tags:
  - kind/arch
  - status/active
  - area/backend
  - area/rbac
---

# Бекенд-модулі та API (.NET 10, `KpiSystem.slnx`)

## Проєкти рішення
- `src/KpiSystem.Domain/` — `Models.cs` (`SystemRoles`, `Employee`, `WorkstationType`, `ProductRouteStep`, `Pallet`, `HourlyScanBucket`, `PalletStatusSummary`), `KpiCalculator.cs`, `EarnedHoursCalculator.cs`, `ProductRouteValidator.cs`, `WorkerQrTokenGenerator.cs`.
- `src/KpiSystem.Ingestion/` — `PaceLimiter.cs` (`SlidingWindowPaceLimiter` із підтримкою `rules_json.min_seconds_between_scans` та `ReleaseAttempt`), `ScanIngestionService.cs` (канонічний `employee.BadgeCode` перед перевіркою темпу).
- `src/KpiSystem.Storage/` — `ShiftBoardCache.cs` (`ReaderWriterLockSlim` + `TryApplyScan`), `PostgresKpiRepository.cs` (`Dapper`, атомарні транзакції, `GetShiftHourlyStatsAsync`, `GetPalletStatusSummaryAsync`), `KpiEngineService.cs`.
- `src/KpiSystem.Api/` — `Program.cs` (Minimal API з `Task.WhenAll` та спільним `LoadShiftContextAsync`), `RoleAuthHelper.cs` (SHA-256 + `FixedTimeEquals` для `supervisor`/`admin` PIN), `PinAuthRateLimiter.cs` (`429` після 5 невдалих спроб за 60 с), `BluetoothTsplPrinterService.cs` (Winsock RFCOMM, таймаут `5000 мс`, ліміт `8192`), `KpiBoardHub.cs` (`ScanRecorded`, `AuxiliaryUpdated`, `ShiftSwitched`), `Contracts.cs`, `ShiftCacheWarmUpHostedService.cs`.
- `src/KpiSystem.Cli/` — діагностична консоль поверх PostgreSQL.

## Тестовий контур
- `tests/KpiSystem.UnitTests/` — **63** unit-тести (`EarnedHoursCalculator`, `PaceLimiter`, `ShiftBoardCache`, `ProductRouteValidator`, `PinAuthRateLimiter`, `WorkerQrTokenGenerator`, `BluetoothMacParser`).
- `tests/KpiSystem.IntegrationTests/` — **20** інтеграційних тестів у `Testcontainers.PostgreSql` (`PostgresKpiIntegrationTests`, `ApiIntegrationTests`, `FactoryFloorSimulatorTests`, `Phase1KpiIntegrationTests`).

## Зв'язки
- [[00_INDEX]]
- [[Tech_Stack]]
- [[Frontend_SPA_and_Views]]
- [[Scan_Event_Lifecycle]]
- [[Shift_Board_Cache]]
- [[ADR-004_Role_Split_And_Pin_RBAC]]
