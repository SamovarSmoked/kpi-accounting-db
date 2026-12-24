---
id: pallet-lifecycle-and-routes
title: "Життєвий цикл палети та техмаршрути"
kind: domain
status: active
area: [database, antifraud]
updated: 2026-12-24
summary: "Реалізована модель палет, балансу available_qty, продукт-маршрутів product_routes і QR-токенів KPIW"
tags:
  - kind/domain
  - status/active
  - area/database
  - area/antifraud
---

# Життєвий цикл палети та техмаршрути (Реалізовано)

## Модель руху палети (`pallets`)
- **Ідентифікація:** QR містить лише унікальний ID (`pallets.qr_code`); виріб, `planned_qty` і `available_qty` підтягуються з [[Postgres_Tables_and_Model]].
- **Статуси:** `in_production` → `packed` (`is_packing`) → `sold` (`is_final_sale` + запис у `sales_ledger`), або `scrapped` (при `good_qty = 0`).
- **Контроль балансу:** на кожному етапі перевіряється `good_qty + defect_qty <= available_qty`, а `available_qty` оновлюється тригером — «воскресіння» браку неможливе.

## Індивідуальні техмаршрути (`product_routes`)
- **Типи робочих місць:** `workstation_types` групує операції для фільтрації на кіоску й побудови маршрутів.
- **Валідація маршруту:** `ProductRouteValidator` гарантує коректну лінійну послідовність кроків (`step_order`).
- **Сувора перевірка в БД:** `RecordPalletScanAtomicAsync` пропускає лише **наступний** крок із `product_routes` (або глобального `operations.sequence_order`, якщо власний маршрут не задано), інакше повертає `ROUTE_VIOLATION`.

## Персональні QR-бейджі працівників
- При створенні працівника генерується унікальний `employees.qr_token` (`KPIW:<BADGE>:<12HEX>`).
- Перевипуск / відкликання (`POST /api/employees/{id}/regenerate-qr`) доступні **лише для ролі `admin`** (`/admin`), миттєво анулюючи старий бейдж.
- Друк етикеток і бейджів описано в [[QR_Badges_and_TSPL_Printing]], майбутню автоматизацію — у [[Telemetry_and_Automation_Vision]].

## Зв'язки
- [[00_INDEX]]
- [[Postgres_Tables_and_Model]]
- [[QR_Badges_and_TSPL_Printing]]
- [[Antifraud_Controls]]
- [[Telemetry_and_Automation_Vision]]
- [[Branch_Next_Hybrid_Tracking_Option_B]]
