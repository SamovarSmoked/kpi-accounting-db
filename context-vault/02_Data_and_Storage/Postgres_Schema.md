---
id: postgres-schema
type: storage
tags: [storage, database, postgres, kpi-system]
summary: "Схема PostgreSQL 16 (11 таблиць із db/01_init.sql), ролі, техмаршрути виробів, часткові UNIQUE-індекси та route-aware тригер"
updated: 2026-12-24
---

# Схема PostgreSQL та тригери (`db/01_init.sql`)

PostgreSQL 16 — єдине джерело істини. Початкові дані (`db/02_seed.sql`): 3 моделі відеокарт, 2 зміни, **18 працівників** (16 операторів + `SUP-001` майстер + `ADM-001` адмін), **5 типів робочих місць** (`WS-SMT`..`WS-SHIP`), 5 етапів (`sequence_order` `10..50`), 30 QR-палет і 4 допоміжні задачі.

## Таблиці (11 сутностей)
1. `products` (`id`, `sku`, `name`, `unit_cost`, `sale_price`, `is_active`) — довідник виробів і прайс.
2. `shifts` (`id`, `shift_order`, `name`, `started_at`, `ended_at`, `is_active`) — робочі зміни.
3. `employees` (`id`, `full_name`, `badge_code`, `qr_token` UNIQUE `KPIW:...`, `default_shift_id`, `role_title`, **`system_role`**: `worker | supervisor | admin | director`, `is_active`) — працівники, QR-токени та системні ролі.
4. `workstation_types` (`id`, `code`, `name`, `is_active`) — типи робочих місць для фільтрації кіоску й побудови маршрутів.
5. `operations` (`id`, `code`, `name`, `sequence_order`, `norm_per_hour`, `kpi_weight`, `workstation_type_id`, `is_packing`, `is_final_sale`, `rules_json` JSONB, `version`, `is_active`) — операції та правила (`min_seconds_between_scans`).
6. `product_routes` (`id`, `product_id`, `operation_id`, `step_order`) — індивідуальні лінійні техмаршрути виробів (із fallback на глобальний `operations.sequence_order`, якщо власний маршрут не задано).
7. `pallets` (`id`, `qr_code`, `product_id`, `planned_qty`, **`available_qty`**, **`last_completed_order`**, `status`: `in_production | packed | sold | scrapped`) — партії/палети з балансом кількості ([[Identification_and_Pallets]]).
8. `scan_events` (`id`, `shift_id`, `employee_id`, `operation_id`, `pallet_id`, `operation_version`, `good_qty`, `defect_qty`, `event_type`: `scan | correction`, `scanned_at`) — журнал фактів **append-only**.
9. `sales_ledger` (`id`, `scan_event_id`, `pallet_id`, `product_id`, `shift_id`, `sold_qty`, `unit_cost`, `unit_price`, згенеровані `revenue` і `profit`, `sold_at`) — фінансовий журнал відвантажень.
10. `auxiliary_task_catalog` (`id`, `code`, `name`, `is_micro_task`, `fixed_minutes`, `requires_approval`, `is_active`) — каталог дрібних і допоміжних робіт.
11. `auxiliary_work_logs` (`id`, `shift_id`, `employee_id`, `task_id`, `started_at`, `ended_at`, `duration_minutes`, `status`: `in_progress | auto_approved | pending_approval | approved | rejected`, `approved_by`) — журнал сесій та мікро-задач.

## Ключові індекси та обмеження
- `uq_shifts_single_active`: лише 1 активна зміна одночасно.
- `uq_operations_active_sequence`: унікальний `sequence_order` серед активних операцій.
- `uq_aux_logs_active_session`: не більше 1 активної `in_progress` доп. сесії на робітника в зміні.
- `uq_scan_pallet_operation`: `UNIQUE (pallet_id, operation_id) WHERE event_type = 'scan'` — жорсткий анти-дубль (`23505`).
- `idx_product_routes_product_step`: швидкий пошук кроків маршруту виробу.
- `idx_scan_events_shift_emp_op` і `idx_auxiliary_work_logs_shift_emp`: швидкий прогрів [[Shift_Board_Cache]] та агрегації.

## Тригери
- `trg_pallets_init_available_qty` (`BEFORE INSERT ON pallets`): гарантує `available_qty = planned_qty`, якщо не передано явно.
- `trg_scan_events_stage_transition` (`AFTER INSERT ON scan_events`):
  - бере `step_order` із `product_routes` (або `operations.sequence_order`);
  - при `good_qty = 0` переводить палету в `scrapped` і обнуляє `available_qty` (без запису в `sales_ledger`);
  - при `is_packing` переводить `in_production → packed`;
  - при `is_final_sale` переводить у `sold` і створює запис у `sales_ledger`.

## Оптимізовані аналітичні запити
- `GetShiftHourlyStatsAsync`: погодинна агрегація `date_trunc('hour', scanned_at)` із `COUNT(*) FILTER (WHERE event_type = 'scan')::int`.
- `GetPalletStatusSummaryAsync`: єдиний SQL із 4 `COUNT(*) FILTER (WHERE status = ...)::int` без вичитки рядків `pallets` у RAM.

## Наступне розширення (Варіант Б)
Додавання `production_batches`, `products.tracking_mode` та полів `unit_kind`/`batch_id`/`parent_pallet_id` — див. [[Branch_Next_Hybrid_Tracking_Option_B]].

## Зв'язки
- [[00_INDEX]]
- [[Shift_Board_Cache]]
- [[Antifraud_Controls]]
- [[Identification_and_Pallets]]
- [[KPI_Decomposition_and_Formulas]]
- [[Branch_Next_Hybrid_Tracking_Option_B]]
