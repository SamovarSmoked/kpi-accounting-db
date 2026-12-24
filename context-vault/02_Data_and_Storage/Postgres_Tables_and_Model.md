---
id: postgres-tables-and-model
title: "Таблиці та модель даних PostgreSQL"
kind: arch
status: active
area: [database]
updated: 2026-12-24
summary: "Схема PostgreSQL 16 (11 таблиць із db/01_init.sql), ролі та початкові seed-дані"
tags:
  - kind/arch
  - status/active
  - area/database
---

# Таблиці та модель даних (`db/01_init.sql`)

PostgreSQL 16 — єдине джерело істини. Початкові дані (`db/02_seed.sql`): 3 моделі відеокарт, 2 зміни, **18 працівників** (16 операторів + `SUP-001` майстер + `ADM-001` адмін), **5 типів робочих місць** (`WS-SMT`..`WS-SHIP`), 5 етапів (`sequence_order` `10..50`), 30 QR-палет і 4 допоміжні задачі.

## 11 таблиць схеми
1. `products` (`id`, `sku`, `name`, `unit_cost`, `sale_price`, `is_active`) — довідник виробів і прайс.
2. `shifts` (`id`, `shift_order`, `name`, `started_at`, `ended_at`, `is_active`) — робочі зміни.
3. `employees` (`id`, `full_name`, `badge_code`, `qr_token` UNIQUE `KPIW:...`, `default_shift_id`, `role_title`, `system_role`, `is_active`) — персонал і ролі (`worker | supervisor | admin | director`).
4. `workstation_types` (`id`, `code`, `name`, `is_active`) — типи робочих місць.
5. `operations` (`id`, `code`, `name`, `sequence_order`, `norm_per_hour`, `kpi_weight`, `workstation_type_id`, `is_packing`, `is_final_sale`, `rules_json`, `version`, `is_active`) — етапи та правила темпу.
6. `product_routes` (`id`, `product_id`, `operation_id`, `step_order`) — індивідуальні техмаршрути виробів.
7. `pallets` (`id`, `qr_code`, `product_id`, `planned_qty`, `available_qty`, `last_completed_order`, `status`) — партії/палети з балансом кількості.
8. `scan_events` (`id`, `shift_id`, `employee_id`, `operation_id`, `pallet_id`, `operation_version`, `good_qty`, `defect_qty`, `event_type`, `scanned_at`) — журнал фактів **append-only**.
9. `sales_ledger` (`id`, `scan_event_id`, `pallet_id`, `product_id`, `shift_id`, `sold_qty`, `unit_cost`, `unit_price`, згенеровані `revenue`/`profit`, `sold_at`) — журнал продажів.
10. `auxiliary_task_catalog` (`id`, `code`, `name`, `is_micro_task`, `fixed_minutes`, `requires_approval`, `is_active`) — каталог допоміжних робіт.
11. `auxiliary_work_logs` (`id`, `shift_id`, `employee_id`, `task_id`, `started_at`, `ended_at`, `duration_minutes`, `status`, `approved_by`) — журнал сесій та мікро-задач.

## Плановане розширення (Варіант Б)
Додавання `production_batches`, `products.tracking_mode` та полів `unit_kind`, `batch_id`, `parent_pallet_id` — див. [[Branch_Next_Hybrid_Tracking_Option_B]] і [[ADR-003_Hybrid_OptionB_Unified_Pallets]].

## Зв'язки
- [[00_INDEX]]
- [[Postgres_Triggers_Indexes_and_Queries]]
- [[Shift_Board_Cache]]
- [[Pallet_Lifecycle_and_Routes]]
- [[Branch_Next_Hybrid_Tracking_Option_B]]
- [[ADR-003_Hybrid_OptionB_Unified_Pallets]]
