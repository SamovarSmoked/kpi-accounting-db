---
id: postgres-schema
type: storage
tags: [storage, database, postgres, kpi-system]
summary: "Схема PostgreSQL 16 (7 таблиць з db/01_init.sql), анти-дубль індекс, тригер пакування/продажу та seed"
updated: 2026-12-17
---

# Схема PostgreSQL та тригери (`db/01_init.sql`)

PostgreSQL 16 — єдине джерело істини. Початкові дані (`db/02_seed.sql`): 3 моделі відеокарт, 2 зміни, 16 робітників (по 8 на зміну), 5 етапів циклу, 30 QR-палет.

## Таблиці (7 сутностей)
1. `products` (`id`, `sku`, `name`, `unit_cost`, `sale_price`, `is_active`) — довідник моделей і прайс.
2. `shifts` (`id`, `shift_order`, `name`, `started_at`, `ended_at`, `is_active`) — робочі зміни.
3. `employees` (`id`, `full_name`, `badge_code`, `default_shift_id`, `role_title`, `is_active`) — робітники.
4. `operations` (`id`, `code`, `name`, `sequence_order`, `norm_per_hour`, `kpi_weight`, `is_packing`, `is_final_sale`, `rules_json` JSONB, `version`, `is_active`) — етапи та версіоновані формули ([[KPI_Decomposition_and_Formulas]]).
5. `pallets` (`id`, `qr_code`, `product_id`, `planned_qty`, `status`: `in_production | packed | sold | scrapped`) — партії/палети ([[Identification_and_Pallets]]).
6. `scan_events` (`id`, `shift_id`, `employee_id`, `operation_id`, `pallet_id`, `good_qty`, `defect_qty`, `event_type`: `scan | correction`, `scanned_at`) — журнал фактів **append-only**.
7. `sales_ledger` (`id`, `scan_event_id`, `pallet_id`, `product_id`, `shift_id`, `sold_qty`, `unit_cost`, `unit_price`, згенеровані `revenue` і `profit`, `sold_at`) — фінансовий облік продажів.

## Індекси та обмеження
- `uq_scan_pallet_operation`: `UNIQUE (pallet_id, operation_id) WHERE event_type = 'scan'` — жорсткий анти-дубль (код помилки `23505` обробляється в `KpiEngineService`, див. [[Antifraud_Controls]]).
- `idx_scan_events_shift_emp_op`: `(shift_id, employee_id, operation_id)` — швидкий прогрів [[Shift_Board_Cache]].

## Тригер `trg_scan_events_stage_transition`
Спрацьовує `AFTER INSERT` на `scan_events` для `event_type = 'scan'` (`fn_handle_pallet_stage_transition`):
- Якщо `operations.is_packing = TRUE` (`OP-PACK`) → переводить `pallets.status` з `in_production` у `packed`.
- Якщо `operations.is_final_sale = TRUE` (`OP-SOLD`) → переводить `pallets.status` у `sold` та при `good_qty > 0` автоматично створює запис у `sales_ledger` з актуальними `unit_cost` і `sale_price`.

## Зв'язки
- [[00_INDEX]]
- [[Shift_Board_Cache]]
- [[Antifraud_Controls]]
- [[Identification_and_Pallets]]
- [[KPI_Decomposition_and_Formulas]]
- [[Realtime_Sync]]
