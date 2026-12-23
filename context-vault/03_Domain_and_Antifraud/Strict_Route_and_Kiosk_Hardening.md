---
id: strict-route-and-kiosk-hardening
type: subbranch
tags: [subbranch, domain, antifraud, kiosk, kpi-system]
summary: "Окрема підгілка гартування (dev-antifraud-strict-route): залізний техмаршрут палет, кіоск «2 піки» без списку робітників, PIN-доступ майстра та антифрод-виправлення"
updated: 2026-12-23
---

# Підгілка: жорсткий техмаршрут, кіоск «2 піки» та антифрод-гартування

Ця нотатка фіксує окрему підгілку розвитку з Git-гілки `dev-antifraud-strict-route` (відгалужена від `dev-kpi-aux-ratio`, `485c348`), **не переписуючи** базове 5-фазне бачення проєкту.

## 1. Залізний техмаршрут палет і баланс кількості
- У `db/01_init.sql` додано колонки `pallets.last_completed_order` і `pallets.available_qty` + `BEFORE INSERT` тригер ініціалізації (`trg_pallets_init_available_qty`).
- У `db/01_init.sql` додано часткові `UNIQUE`-індекси: `uq_shifts_single_active` (лише 1 активна зміна), `uq_operations_active_sequence` (унікальний порядок серед активних операцій), `uq_aux_logs_active_session` (не більше 1 активної `in_progress` доп. сесії на робітника в зміні), а також `CHECK` для `sequence_order > 0` та `kpi_weight > 0`.
- У `db/02_seed.sql` кроки маршруту розставлено з запасом: `10, 20, 30, 40, 50` (щоб можна було вставляти нові операції між існуючими).
- У `PostgresKpiRepository.RecordPalletScanAtomicAsync` у межах **однієї транзакції** (`FOR UPDATE` на палеті):
  - блокується скан, якщо у працівника активна доп. сесія (`ACTIVE_AUX_SESSION`);
  - забороняється сканувати закриті палети зі статусом `sold` або `scrapped` (`PALLET_CLOSED`);
  - жорстко перевіряється рівно наступний активний крок маршруту (`ROUTE_VIOLATION`);
  - контролюється `good_qty + defect_qty <= available_qty` (`INVALID_QTY`), без «воскресіння» браку на наступних етапах;
  - `fn_handle_pallet_stage_transition()` автоматично оновлює `last_completed_order`, `available_qty` і при `good_qty = 0` переводить палету у `scrapped` (без запису в `sales_ledger`).
- `scan_events` лишається строго `append-only`; поле `OverrideGoodQty` прибрано з HTTP-контракту `ScanHttpRequest`.

## 2. Кіоск-термінал «2 піки» та приховування `qr_token`
- У `WorkerTerminalView.tsx` повністю прибрано випадаючий список (`<select>`) робітників та поле пошуку бейджа — авторизація лише через сканування персонального токена `KPIW:...`.
- Додано авто-скидання після скану (за замовчуванням увімкнено), авто-вихід через 30 секунд неактивності та закріплення операції за дільницею (`localStorage`).
- Публічні `GET /api/employees` та `GET /api/employees/resolve` повертають `PublicEmployeeDto` **без** `qrToken`; SignalR-подія `ScanRecorded` транслює лише `BadgeCode`.
- При `KioskAuth:RequireQrToken = true` робочі ендпоінти (`/api/scans`, `/api/auxiliary/*`, `/api/employees/resolve`) приймають лише токен формату `KPIW:...`.

## 3. Захист «Кабінету майстра» (PIN-авторизація)
- У `appsettings.json` додано `SupervisorAuth:Pin` (перевизначається змінною оточення `KPI_SUPERVISOR_PIN`) і `SupervisorAuth:Required`.
- Додано `POST /api/supervisor/verify` та `GET /api/supervisor/employees` (повні записи з `qrToken` для друку бейджів).
- Усі адміністративні маршрути (`/api/payroll/shift`, `/api/auxiliary/{id}/approve`, `/api/employees` `POST` / `regenerate-qr`, `/api/operations` `POST`, `/api/pallets` `POST`, `/api/products/{sku}/price`, `/api/shifts/next`, `/api/printers/tspl/print`) перевіряють заголовок `X-Supervisor-Pin` через `CryptographicOperations.FixedTimeEquals`.
- У `SupervisorCabinetView.tsx` реалізовано екран блокування за PIN, кнопку ручного блокування та авто-блокування при відповіді `401`.

## 4. Антифрод у формулах, `PaceLimiter`, кеші, принтері та SignalR
- `EarnedHoursCalculator.CalculateElapsedShiftHours` обмежує тривалість зміни в межах `[1, standardShiftHours]`, щоб «забута» зміна не обнуляла КПІ.
- `approvedAuxHours` обмежується значенням `shiftElapsedHours`, що повністю прибирає подвійну оплату; за простій при `productionHours > 0` та `totalQty == 0` повертається `MinMultiplier` (`0.80x`) замість `1.00x`.
- У `ShiftBoardCache` впроваджено `ReaderWriterLockSlim` і метод `TryApplyScan` (атомарний захист від перегонів при перемиканні зміни).
- `ScanIngestionService` резолвить канонічний `employee.BadgeCode` **до** виклику `PaceLimiter` (закрито обхід через чергування `EMP-101` / `KPIW:...`), враховує `rules_json.min_seconds_between_scans` для кожної операції, звільняє квоту `ReleaseAttempt` на невдалі скани та обмежує частоту `/api/auxiliary/micro-task` (`AUX:{employee.Id}`).
- Атомарні транзакції `RecordMicroTaskAtomicAsync` і `CompleteAuxiliarySessionAtomicAsync` + `WHERE status = 'pending_approval'` у `UpdateAuxiliaryLogStatusAsync` + авто-закриття `in_progress` сесій при зміні зміни + скидання `paceLimiter.Reset()`.
- У `BluetoothTsplPrinterService` додано таймаути Winsock `SO_SNDTIMEO`/`SO_RCVTIMEO` (5000 мс), ліміт TSPL `8192` символів, `shutdown` і перевірку `CancellationToken`.
- У `App.tsx` запити розділено на довідники (`loadCatalogs`) та живі дані (`loadLiveState`) із дебаунсом 150 мс на події SignalR; у `WorkerTerminalView.tsx` виправлено сортування останніх 6 доп. задач (`right.id - left.id`).

## 5. Індивідуальні техмаршрути виробів та типи робочих місць (`dev-product-routes`)
- **Типи робочих місць (`workstation_types`):** довідник у `db/01_init.sql` (`WS-SMT`, `WS-ASM`, `WS-TEST`, `WS-PACK`, `WS-SHIP` у `db/02_seed.sql`), пов'язаний з `operations.workstation_type_id`.
- **Індивідуальні лінійні маршрути (`product_routes`):** зв'язок `(product_id, operation_id, step_order)` з унікальністю операції й порядку в межах виробу. Якщо виріб не має власного маршруту, система автоматично використовує базовий глобальний порядок `operations` (повна зворотна сумісність).
- **Чистий валідатор (`ProductRouteValidator`):** перевіряє відсутність дублів, `step_order > 0`, активність операцій та інваріант фінального продажу (`IsFinalSale` має бути останнім кроком після `IsPacking`).
- **Атомарна перевірка та тригер БД:** `RecordPalletScanAtomicAsync` і `fn_handle_pallet_stage_transition()` використовують `product_routes.step_order`, коли для виробу заданий кастомний маршрут, і жорстко відхиляють пропуск кроків чи чужі операції (`ROUTE_VIOLATION`).
- **API:** `GET/POST /api/workstation-types`, `GET /api/products/routes`, `POST /api/products` (із маршрутом), `PUT /api/products/{id}/route` (усі зміни — лише за `X-Supervisor-Pin`).
- **UI:** у `SupervisorCabinetView` додано вкладки **«Виріб і маршрут»** (конструктор із готових або нових кастомних операцій, `↑`/`↓`/`×`, перелік маршрутів) і **«Робочі місця»**; у `WorkerTerminalView` додано фільтр типу робочого місця (`localStorage`) з автофільтрацією операцій.
- **Компактний друк `30×20 мм` і живий тест (`036208c`):** у `tsplPrinter.ts` додано пресет `30x20` (виставлений за замовчуванням у `SupervisorCabinetView`). Проведено живий тест із фізичним Bluetooth `TSPL2`-принтером і скануванням телефоном: підтверджено запис `OP-PCB` у PostgreSQL 16 (`PLT-GPU-0001`, `PLT-GPU-0002`), блокування дублів (`DUPLICATE_SCAN`) і заборону обходу маршруту (`ROUTE_VIOLATION`).

## Зв'язки
- [[00_INDEX]]
- [[Antifraud_Controls]]
- [[QR_Badges_and_TSPL_Printing]]
- [[Postgres_Schema]]
- [[KPI_Decomposition_and_Formulas]]
- [[Shift_Board_Cache]]
