---
id: branch-dev-antifraud-strict-route
title: "Гілка dev-antifraud-strict-route (архів)"
kind: git
status: archived
area: [antifraud, database]
updated: 2026-12-24
summary: "Завершена й злита у dev/main гілка eb53759: залізний маршрут палет, кіоск-режим, PIN та антифрод"
tags:
  - kind/git
  - status/archived
  - area/antifraud
  - area/database
---

# Гілка `dev-antifraud-strict-route`

- **Коміт завершення:** `eb53759` (`origin/dev-antifraud-strict-route`, відгалужена від `485c348`).
- **Статус:** **злита** в [[Branch_dev]] і [[Branch_main]]; перевірено unit та `Testcontainers.PostgreSql` інтеграційними тестами.

## Коміти гілки
1. `e41e73d` — часткові `UNIQUE`-індекси, `last_completed_order`, `available_qty`, тригер `scrapped`, фікси `EarnedHoursCalculator`.
2. `8f28d9f` — атомарний `RecordPalletScanAtomicAsync` (`FOR UPDATE`), `ReaderWriterLockSlim` у `ShiftBoardCache`, `PaceLimiter` по `BadgeCode`.
3. `27910ce` — `sequence_order` `10..50`, видалення `OverrideGoodQty`, PIN майстра, приховування `qrToken`, таймаути TSPL-принтера.
4. `f9b0263` — кіоск без `<select>` робітників, авто-вихід 30 с, дебаунс SignalR `150 мс`.
5. `28bc46c` — виправлення імпорту домену в інтеграційних тестах.
6. `eb53759` — оформлення ізольованого графу `05_Git_Evolution/`.

## Зв'язки
- [[Git_Evolution_Hub]]
- [[Branch_dev-kpi-aux-ratio]]
- [[Branch_dev-product-routes]]
