---
id: branch-next-hybrid-tracking-option-b
type: branch-planned
tags: [branch-planned, hybrid-tracking, batches, kpi-system]
summary: "Наступна гілка (Варіант Б, Підхід 1 — High ROI): виробничі партії production_batches та опціональний поштучний серійний облік без дублювання маршрутів і кешу"
updated: 2026-12-24
---

# Гілка (наступна): Варіант Б — Гібридний облік партій і серійників

## Чому саме цей підхід (високий ROI)
Замість створення окремих таблиць `serialized_units` / `unit_scan_events` (що подвоїло б код перевірки маршрутів, антифроду, КПІ та кешу), розширюємо існуючу єдину модель руху:

1. **Нова таблиця `production_batches`:**
   - виробниче замовлення / партія (`code`, `product_id`, `planned_qty`, `status`, `due_date`) — дає відповідь «на скільки % закрите замовлення і де застрягла решта».
2. **Поле `products.tracking_mode`:**
   - `batch_container` — облік лотками/палетами (за замовчуванням для масовки);
   - `serialized_unit` — кожен виріб має власний QR/UID/серійник (для електроніки й гарантійного ремонту).
3. **Розширення `pallets` (єдина сутність руху):**
   - `unit_kind`: `pallet` | `unit`;
   - `batch_id`: посилання на `production_batches`;
   - `parent_pallet_id`: агрегація готових серійних одиниць у коробку/палету на етапі пакування.

## Що залишається незмінним
- Ті самі `product_routes`, `scan_events` (`append-only`), тригер `fn_handle_pallet_stage_transition()` і `ShiftBoardCache` за $O(1)$.

## Вимоги до UI
- У `/admin`: вибір `tracking_mode` при створенні виробу.
- У `/supervisor`: запуск виробничих партій і друк пачки QR (палет або серійників).
- У `/kiosk`: на етапі пакування — простий режим прив'язки `N` серійників у спільну палету.

## Зв'язки
- [[Current_Status_and_Roadmap]]
- [[00_INDEX]]
- [[Identification_and_Pallets]]
- [[Postgres_Schema]]
- [[Branch_Current_Roles_and_Kiosk_UX]]
- [[Branch_Next_Director_Analytics_and_Simulator]]
