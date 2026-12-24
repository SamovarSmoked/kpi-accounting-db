---
id: branch-next-hybrid-tracking-option-b
title: "Roadmap: Варіант Б (партії + серійники)"
kind: roadmap
status: planned
area: [database, backend, frontend]
updated: 2026-12-24
summary: "Запланована гілка: production_batches, tracking_mode і єдина таблиця pallets для партій та серійників"
tags:
  - kind/roadmap
  - status/planned
  - area/database
  - area/backend
  - area/frontend
---

# Гілка (наступна): Варіант Б — Гібридний облік партій і серійників

## Чому обрано єдину модель (High ROI)
Замість окремих таблиць `serialized_units` / `unit_scan_events` (що подвоїли б код маршрутів, антифроду, КПІ та кешу), розширюємо існуючу модель руху ([[ADR-003_Hybrid_OptionB_Unified_Pallets]]):

1. **Нова таблиця `production_batches`:** виробниче замовлення (`code`, `product_id`, `planned_qty`, `status`, `due_date`) — показує % закриття замовлення й вузькі місця.
2. **Поле `products.tracking_mode`:** `batch_container` (лотки/палети за замовчуванням) або `serialized_unit` (індивідуальний QR/UID/серійник).
3. **Розширення `pallets`:** `unit_kind` (`pallet | unit`), `batch_id` (FK на `production_batches`) та `parent_pallet_id` (агрегація серійників у коробку/палету).

## Що не змінюється
- Ті самі `product_routes`, `scan_events` (`append-only`), тригер `fn_handle_pallet_stage_transition()` та `ShiftBoardCache` за $O(1)$.

## Зміни в UI
- `/admin`: вибір `tracking_mode` при створенні виробу.
- `/supervisor`: запуск партій і пакетний друк QR.
- `/kiosk`: режим пакування `N` серійників у спільну палету.

## Зв'язки
- [[Current_Status_and_Roadmap]]
- [[00_INDEX]]
- [[Pallet_Lifecycle_and_Routes]]
- [[Postgres_Tables_and_Model]]
- [[ADR-003_Hybrid_OptionB_Unified_Pallets]]
- [[Branch_Next_Director_Analytics_and_Simulator]]
