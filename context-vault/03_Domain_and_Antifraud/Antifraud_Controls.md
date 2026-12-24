---
id: antifraud-controls
title: "Антифрод і чесний облік"
kind: domain
status: active
area: [antifraud, rbac, database]
updated: 2026-12-24
summary: "Матриця 10 векторів антифроду: 7 реалізованих контролів БД/API/UI і 3 заплановані"
tags:
  - kind/domain
  - status/active
  - area/antifraud
  - area/rbac
  - area/database
---

# Антифрод і чесний облік

Система поєднує обмеження PostgreSQL, темпу, суворого техмаршруту, ролей і балансу для захисту від накрутки виробітку й зарплати.

| # | Вектор обходу | Технічний контрзахід | Статус |
| :--- | :--- | :--- | :--- |
| 1 | **Подвійний скан палети** | `UNIQUE (pallet_id, operation_id) WHERE event_type = 'scan'` (`23505`) | **Реалізовано** |
| 2 | **Пропуск етапів маршруту** | Атомарна перевірка `product_routes` / `sequence_order` у `RecordPalletScanAtomicAsync` (`ROUTE_VIOLATION`) | **Реалізовано** |
| 3 | **Спам / чергування бейджів** | `SlidingWindowPaceLimiter` (`429`) по `BadgeCode` + `rules_json.min_seconds_between_scans` + `ReleaseAttempt` | **Реалізовано** |
| 4 | **«Воскресіння» браку** | `available_qty`, перевірка `good + defect <= available_qty`, автоперехід `scrapped` при `good = 0` | **Реалізовано** |
| 5 | **Фармінг підсобних задач** | Time-Box `15%` зміни, `approvedAuxHours <= shiftElapsedHours`, атомарний `WHERE status = 'pending_approval'` | **Реалізовано** |
| 6 | **Фармінг «важчих» операцій** | `kpi_weight` виключено з `KpiMultiplier` і зарплати ([[ADR-002_Exclude_KpiWeight_From_Pay]]) | **Реалізовано** |
| 7 | **Зловживання терміналом / правами** | Кіоск без `<select>` і `datalist`, приховування `qrToken`, RBAC (`401`/`403`) + `PinAuthRateLimiter` (`429`) | **Реалізовано** |
| 8 | **Атрибуція браку етапу `N-1`** | `defect_return` (`append-only`) з прив'язкою до попереднього виконавця | **Заплановано** |
| 9 | **Передача бейджа між станціями** | `station_id` + алерт `CONCURRENT_STATIONS` | **Заплановано** |
| 10 | **Сплески в кінці зміни** | Погодинний детектор аномалій та Chaos Simulator | **Заплановано** |

## Зв'язки
- [[00_INDEX]]
- [[Postgres_Triggers_Indexes_and_Queries]]
- [[Pallet_Lifecycle_and_Routes]]
- [[KPI_Decomposition_and_Formulas]]
- [[QR_Badges_and_TSPL_Printing]]
- [[Scan_Event_Lifecycle]]
- [[Current_Status_and_Roadmap]]
- [[Branch_Next_Director_Analytics_and_Simulator]]
- [[Branch_Future_Production_and_Integrations]]
