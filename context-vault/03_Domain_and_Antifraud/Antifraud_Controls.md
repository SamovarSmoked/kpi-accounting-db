---
id: antifraud-controls
type: domain
tags: [domain, antifraud, kpi-system]
summary: "Антифрод-матриця kpi-system: актуальний стан захисту БД, темпу, маршрутів, кіоску, ролей та запланованих контролів"
updated: 2026-12-24
---

# Антифрод і чесний облік

Система поєднує обмеження рівня PostgreSQL, темпу, суворого техмаршруту, ролей і балансу, щоб унеможливити накрутку виробітку й зарплати.

| # | Вектор обходу | Технічний контрзахід | Статус |
| :--- | :--- | :--- | :--- |
| 1 | **Подвійний скан палети** | `UNIQUE (pallet_id, operation_id) WHERE event_type = 'scan'` (`23505`) у [[Postgres_Schema]] | **Реалізовано** |
| 2 | **Обхід / пропуск етапів маршруту** | Атомарна перевірка `product_routes` (або глобального `operations.sequence_order`) у `RecordPalletScanAtomicAsync` + `ROUTE_VIOLATION` | **Реалізовано** |
| 3 | **Спам / чергування бейджів і токенів** | `SlidingWindowPaceLimiter` (`429`) по канонічному `employee.BadgeCode` + `rules_json.min_seconds_between_scans` + `ReleaseAttempt` + ліміт мікро-задач | **Реалізовано** |
| 4 | **«Воскресіння» браку / підміна кількості** | `available_qty` + перевірка `good + defect <= available_qty` + автоперехід у `scrapped` при `good = 0` + видалено `OverrideGoodQty` | **Реалізовано** |
| 5 | **«Фармінг» підсобних задач і подвійна оплата** | Time-Box `15%` зміни, `approvedAuxHours <= shiftElapsedHours`, атомарний `WHERE status = 'pending_approval'`, авто-закриття `in_progress` при зміні зміни | **Реалізовано** |
| 6 | **Фармінг «важчих» операцій заради більшої ЗП** | `kpi_weight` навмисно виключено з `KpiMultiplier` / зарплати (складність враховується в `norm_per_hour`) | **Реалізовано** |
| 7 | **Зловживання спільним терміналом / ескалація прав** | Кіоск без `<select>` робітників і без `datalist` палет, приховування `qrToken` у публічних API/SignalR, RBAC (`supervisor` vs `admin` → `401`/`403`) + `PinAuthRateLimiter` (`429`) | **Реалізовано** |
| 8 | **Атрибуція браку попередньому етапу** | `defect_return` (`append-only`) з прив'язкою до виконавця етапу `N-1` | **Заплановано** ([[Branch_Future_Production_and_Integrations]]) |
| 9 | **Передача бейджа між станціями** | Прив'язка `station_id` + алерт `CONCURRENT_STATIONS` | **Заплановано** ([[Branch_Future_Production_and_Integrations]]) |
| 10 | **Приховані сплески в кінці зміни** | Погодинний детектор аномалій та Chaos Simulator | **Заплановано** ([[Branch_Next_Director_Analytics_and_Simulator]]) |

## Зв'язки
- [[00_INDEX]]
- [[Postgres_Schema]]
- [[Identification_and_Pallets]]
- [[KPI_Decomposition_and_Formulas]]
- [[QR_Badges_and_TSPL_Printing]]
- [[Current_Status_and_Roadmap]]
- [[Modules_and_Event_Flow]]
