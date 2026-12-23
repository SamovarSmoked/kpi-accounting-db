---
id: branch-dev-antifraud-strict-route
type: git-branch
tags: [git-branch, git, kpi-system]
summary: "Гілка dev-antifraud-strict-route: залізний маршрут палет, кіоск-режим, PIN майстра та антифрод-гартування (локально)"
updated: 2026-12-23
---

# Гілка `dev-antifraud-strict-route`

- **Статус:** синхронізована з `origin/dev-antifraud-strict-route` на коміті `eb53759` (запушено 2026-12-23).
- **Точка відгалуження:** `485c348` ([[Branch_dev-kpi-aux-ratio]] / `main` / `dev`).
- **Роль:** реалізація результатів повного аудиту коду: захист від обходу маршруту, накрутки КПІ/оплати, підміни робітника на терміналі та несанкціонованого доступу до кабінету майстра.

## Коміти гілки
1. `e41e73d` — `Added features for strict pallet routing schema and earned hours antifraud fixes`:
   часткові `UNIQUE`-індекси БД, `last_completed_order` і `available_qty` + тригер `scrapped`, клампінг `CalculateElapsedShiftHours`, захист від подвійної оплати й бонусу за простій (`0.80x`).
2. `8f28d9f` — `Added features for atomic route validation thread safe cache and antifraud pace limiting`:
   атомарна транзакція `RecordPalletScanAtomicAsync` (`FOR UPDATE`), атомарні доп. задачі, `ReaderWriterLockSlim` + `TryApplyScan` у кеші, `PaceLimiter` по канонічному `BadgeCode` + `rules_json` per-operation + `ReleaseAttempt`.
3. `27910ce` — `Added features for supervisor pin auth kiosk token enforcement and printer hardening`:
   `sequence_order` `10..50`, видалення `OverrideGoodQty`, PIN-доступ майстра (`X-Supervisor-Pin`), приховування `qrToken` у публічних API та SignalR, примусовий `KPIW:...` для терміналу, rate-limit на мікрозадачі, таймаути/ліміт TSPL-принтера та оновлення інтеграційних тестів.
4. `f9b0263` — `Added features for kiosk qr terminal supervisor pin ui and signalr refresh optimization`:
   кіоск-термінал без `<select>` робітників, авто-вихід 30 с, закріплення операції дільниці, екран PIN майстра, розділення `loadCatalogs` / `loadLiveState` з дебаунсом 150 мс.
5. `28bc46c` — `Added features for missing domain import in integration tests`.
6. Поточний коміт документації: підгілка в основному графі + цей окремий граф еволюції GitHub.

## Результати перевірок
- **React UI (`src/kpi-web`):** `tsc --noEmit`, `tsc -b`, `vite build` — **успішно**.
- **.NET 10 Release build:** `KpiSystem.slnx` — **0 попереджень, 0 помилок**.
- **UnitTests (Release):** **48 / 48 пройдено**.
- **IntegrationTests (`Testcontainers.PostgreSql`):** скомпільовано чисто; очікують запуску Docker Desktop локально або push в `origin` для перевірки у GitHub Actions CI.

## Зв'язки
- [[Git_Evolution_Hub]]
- [[Branch_dev-kpi-aux-ratio]]
- [[Branch_dev-product-routes]]
