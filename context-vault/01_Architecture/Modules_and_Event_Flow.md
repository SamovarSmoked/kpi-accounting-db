---
id: modules-and-event-flow
type: architecture
tags: [architecture, modules, kpi-system]
summary: "Фактична структура .NET 10 + React 18 SPA, SignalR синхронізація та 6-кроковий потік QR-скану"
updated: 2026-12-24
---

# Модулі, потік події та SignalR

## Поточна реалізація в коді (.NET 10, `KpiSystem.slnx`)
- `src/KpiSystem.Domain/` — `Models.cs` (`SystemRoles`, `Employee`, `WorkstationType`, `ProductRouteStep`, `Pallet`, `HourlyScanBucket`, `PalletStatusSummary`), `KpiCalculator.cs`, `EarnedHoursCalculator.cs`, `ProductRouteValidator.cs`, `WorkerQrTokenGenerator.cs`.
- `src/KpiSystem.Ingestion/` — `PaceLimiter.cs` (`SlidingWindowPaceLimiter` із підтримкою `rules_json.min_seconds_between_scans` та `ReleaseAttempt`), `ScanIngestionService.cs` (канонічний `employee.BadgeCode` перед перевіркою темпу).
- `src/KpiSystem.Storage/` — `ShiftBoardCache.cs` (`ReaderWriterLockSlim` + `TryApplyScan`), `PostgresKpiRepository.cs` (`Dapper`, атомарні транзакції, `GetShiftHourlyStatsAsync`, `GetPalletStatusSummaryAsync`), `KpiEngineService.cs`.
- `src/KpiSystem.Api/` — `Program.cs` (Minimal API з паралельними запитами `Task.WhenAll` і спільним `LoadShiftContextAsync`), `RoleAuthHelper.cs` (розділення `supervisor`/`admin` PIN із предзахешованими SHA-256 і `FixedTimeEquals`), `PinAuthRateLimiter.cs` (`429` після 5 невдалих спроб за 60 с), `BluetoothTsplPrinterService.cs` (Winsock RFCOMM із таймаутами й лімітом `8192`), `KpiBoardHub.cs` (`ScanRecorded`, `AuxiliaryUpdated`, `ShiftSwitched`), `Contracts.cs`, `ShiftCacheWarmUpHostedService.cs`.
- `src/kpi-web/` — React + TypeScript + Vite + Tailwind CSS SPA з 4 маршрутами:
  - `/kiosk` (`KioskTerminalView.tsx`, `scannerInput.ts`) — повноекранний режим «2 піки» для робітників.
  - `/supervisor` (`SupervisorView.tsx`) — операційна зміна, підтвердження доп. задач, палети, друк QR, ККД без зарплат.
  - `/admin` (`AdminView.tsx`) — прев'ю **«Аналітика · Директор»** (`ShiftAnalyticsPanel.tsx` з SVG-графіками), розрахунок оплати, конструктор виробів/маршрутів, робочі місця, персонал і ролі.
  - `/tv` (`ShopBoardView.tsx`) — адаптивне публічне TV-табло цеху.
  - Спільні модулі: `RoleHeaderBar.tsx`, `RolePinGate.tsx`, `TsplPrinterControls.tsx`, `QrLabelModal.tsx`, `useTsplPrinter.ts`, `useAppRoute.ts`, `useKpiHub.ts`, `qrTargets.ts`.
- `src/KpiSystem.Cli/` — діагностична консоль поверх PostgreSQL.
- `tests/KpiSystem.UnitTests/` — **63** unit-тести (`EarnedHoursCalculator`, `PaceLimiter`, `ShiftBoardCache`, `ProductRouteValidator`, `PinAuthRateLimiter`, `WorkerQrTokenGenerator`, `BluetoothMacParser`).
- `tests/KpiSystem.IntegrationTests/` — **20** інтеграційних тестів у `Testcontainers.PostgreSql` (`PostgresKpiIntegrationTests`, `ApiIntegrationTests`, `FactoryFloorSimulatorTests`, `Phase1KpiIntegrationTests`).

## Потік однієї події (QR-скан палети)
1. `/kiosk` зчитує персональний токен `KPIW:...` та QR палети (нормалізація `UKR→ENG` + глобальне перехоплення сканера).
2. `ScanIngestionService` знаходить працівника й операцію та перевіряє темп у `SlidingWindowPaceLimiter` по канонічному `BadgeCode` і `rules_json`.
3. `PostgresKpiRepository.RecordPalletScanAtomicAsync` у транзакції (`FOR UPDATE` на палеті) перевіряє відсутність активної доп. сесії, статус палети, **суворий наступний крок маршруту** (`product_routes` або глобальний `operations.sequence_order`) та баланс `good + defect <= available_qty`.
4. `INSERT` у `scan_events` (`append-only`) запускає тригер `fn_handle_pallet_stage_transition()` (оновлення `last_completed_order`, `available_qty`, `packed`/`sold`/`scrapped` і запис у `sales_ledger`).
5. **Лише після commit** у PostgreSQL оновлюється RAM-кеш `ShiftBoardCache.TryApplyScan` за $O(1)$.
6. `KpiBoardHub` (SignalR) розсилає `ScanRecorded` (без `qrToken`), фронтенд оновлює живі дані з дебаунсом `150 мс`.

## Синхронізація та майбутнє розширення
- **Поточна реалізація:** прямий push через SignalR WebSockets + `ShiftBoardCache` для активної зміни.
- **Майбутнє (за потреби інтеграції з ERP):** легкий Transactional Outbox (`outbox_events` + `LISTEN/NOTIFY` + `FOR UPDATE SKIP LOCKED`), див. [[Branch_Future_Production_and_Integrations]].

## Зв'язки
- [[00_INDEX]]
- [[Tech_Stack]]
- [[Shift_Board_Cache]]
- [[Postgres_Schema]]
- [[Antifraud_Controls]]
- [[QR_Badges_and_TSPL_Printing]]
- [[Current_Status_and_Roadmap]]
