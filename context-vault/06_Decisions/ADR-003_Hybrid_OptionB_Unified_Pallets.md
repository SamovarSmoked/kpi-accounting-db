---
id: adr-003-hybrid-option-b-unified-pallets
title: "ADR-003: Єдина таблиця pallets для Варіанту Б"
kind: adr
status: planned
area: [database, backend]
updated: 2026-12-24
summary: "Чому гібридний облік партій і серійників розширює pallets, а не дублює схему"
tags:
  - kind/adr
  - status/planned
  - area/database
  - area/backend
---

# ADR-003: Розширення `pallets` замість дублювання таблиць серійників

## Контекст
Потрібен гібридний облік: масові вироби рухаються палетами/лотками, а складна електроніка потребує поштучного серійного відстеження та контролю виробничих замовлень.

## Рішення
Додати `production_batches`, `products.tracking_mode` (`batch_container | serialized_unit`) та розширити **існуючу** таблицю `pallets` полями `unit_kind`, `batch_id`, `parent_pallet_id`.

## Відхилена альтернатива
- Окремі `serialized_units` і `unit_scan_events`: це подвоїло б код маршрутів, антифроду, тригерів, розрахунку КПІ та `ShiftBoardCache`.

## Наслідки
- Зберігається єдина логіка `product_routes`, `scan_events` (`append-only`), тригерів та $O(1)$ RAM-кешу з мінімальною складністю міграції.

## Зв'язки
- [[00_INDEX]]
- [[Branch_Next_Hybrid_Tracking_Option_B]]
- [[Postgres_Tables_and_Model]]
- [[Current_Status_and_Roadmap]]
