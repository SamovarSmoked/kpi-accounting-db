---
id: branch-dev-product-routes
title: "Гілка dev-product-routes (архів)"
kind: git
status: archived
area: [database, hardware]
updated: 2026-12-24
summary: "Завершена й злита у dev/main гілка 21bf9ba: типи робочих місць, product_routes, пресет 30×20 мм і автобекап"
tags:
  - kind/git
  - status/archived
  - area/database
  - area/hardware
---

# Гілка `dev-product-routes`

- **Коміт завершення:** `21bf9ba` (`origin/dev-product-routes`, відгалужена від `eb53759`).
- **Статус:** **злита** в [[Branch_dev]] і [[Branch_main]].

## Основні коміти
1. `b9f6d61` — таблиці `workstation_types`, `product_routes`, route-aware тригер і `ProductRouteValidator`.
2. `c6cbfe8` — атомарна перевірка власного маршруту виробу та захищені API-ендпоінти.
3. `622a631` — UI-конструктор маршрутів, робочі місця й фільтр типу станції на кіоску.
4. `c42985e` — оновлення Obsidian-документації гілки.
5. `036208c` — компактний пресет `TSPL2` **`30×20 мм`** за замовчуванням.
6. `e4210b0` — синхронізація vault після живого тесту (PostgreSQL 16 + Bluetooth-принтер + телефон).
7. `491b276` — локальний хук автобекапу `.agents/hooks.json` + `.agents/scripts/auto-backup.ps1`.
8. `21bf9ba` — оновлення графу еволюції після злиття в `dev`.

## Зв'язки
- [[Git_Evolution_Hub]]
- [[Branch_dev-antifraud-strict-route]]
- [[Branch_dev]]
