---
id: postgres-triggers-indexes-and-queries
title: "Тригери, індекси та SQL-запити PostgreSQL"
kind: arch
status: active
area: [database, antifraud]
updated: 2026-12-24
summary: "Часткові UNIQUE-індекси антифроду, route-aware тригер палет та оптимізовані SQL-агрегації"
tags:
  - kind/arch
  - status/active
  - area/database
  - area/antifraud
---

# Тригери, індекси та SQL-запити

## Унікальні обмеження та індекси
- `uq_shifts_single_active` — гарантує рівно 1 активну зміну одночасно.
- `uq_operations_active_sequence` — унікальний `sequence_order` серед активних операцій.
- `uq_aux_logs_active_session` — не більше 1 активної `in_progress` доп. сесії на робітника в зміні.
- `uq_scan_pallet_operation` — `UNIQUE (pallet_id, operation_id) WHERE event_type = 'scan'` (жорсткий анти-дубль, код `23505`).
- `idx_product_routes_product_step` — швидке читання кроків маршруту виробу.
- `idx_scan_events_shift_emp_op` і `idx_auxiliary_work_logs_shift_emp` — швидкий прогрів [[Shift_Board_Cache]] та агрегації зміни.

## Тригери (`db/01_init.sql`)
- `trg_pallets_init_available_qty` (`BEFORE INSERT ON pallets`): виставляє `available_qty = planned_qty`, якщо значення не передано.
- `trg_scan_events_stage_transition` (`AFTER INSERT ON scan_events`):
  - бере `step_order` із `product_routes` (або fallback на `operations.sequence_order`);
  - при `good_qty = 0` переводить палету в `scrapped` та обнуляє `available_qty` (без запису в `sales_ledger`);
  - при `is_packing` переводить `in_production → packed`;
  - при `is_final_sale` переводить у `sold` і вставляє запис у `sales_ledger`.

## Оптимізовані аналітичні SQL-запити
- `GetShiftHourlyStatsAsync`: погодинне групування `date_trunc('hour', scanned_at)` із `COUNT(*) FILTER (WHERE event_type = 'scan')::int`.
- `GetPalletStatusSummaryAsync`: один запит із 4 `COUNT(*) FILTER (WHERE status = ...)::int` без вичитки всіх рядків `pallets` у RAM.

## Зв'язки
- [[00_INDEX]]
- [[Postgres_Tables_and_Model]]
- [[Scan_Event_Lifecycle]]
- [[Antifraud_Controls]]
- [[Engineering_Invariants]]
