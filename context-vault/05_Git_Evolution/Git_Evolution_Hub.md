---
id: git-evolution-hub
type: evolution-hub
tags: [evolution-hub, git, kpi-system]
summary: "Центральна точка окремого графу GitHub: повна хронологія еволюції kpi-system і карта всіх гілок репозиторію"
updated: 2026-12-24
---

# Еволюція GitHub-репозиторію `kpi-accounting-db` (Центральна точка)

- **Репозиторій:** https://github.com/SamovarSmoked/kpi-accounting-db
- **Базова гілка:** `main`
- **Стан GitHub:** останні CI-прогони на `main` (`51325663944`) та `dev` (`51325653281`) — **успішні (`success`)** на коміті `485c348`; відкритих issues/PR: `0`.

## Загальна еволюція проєкту (2026-12-17 → 2026-12-24)

1. **Хвиля 1 — Фундамент даних та ядра (`f56db86` → `607d2f9`, 2026-12-17)**
   Закладено схему PostgreSQL 16 (`products`, `shifts`, `employees`, `operations`, `pallets`, `scan_events`, `sales_ledger`, тригер `OP-PACK`/`OP-SOLD`), доменну логіку на .NET 10, RAM-кеш `ShiftBoardCache`, репозиторій `Dapper`, живий CLI і перші інтеграційні тести в `Testcontainers.PostgreSql`.
2. **Хвиля 2 — Потік у реальному часі, антифрод-основа і портативність (`8ad14c2` → `193c4fb`, 2026-12-17)**
   Додано правила проєкту та Obsidian-контекст, прибрано коментарі з коду й SQL, реалізовано `SlidingWindowPaceLimiter`, Minimal API + SignalR `KpiBoardHub`, симулятор цеху на 20 робітників × 500 палет, портативний `Dockerfile` і GitHub Actions CI.
3. **Хвиля 3 — 5-фазний план та Фаза 1 КПІ (`7867b92` → `f4ad6fc`, 2026-12-17–22)**
   Оформлено 5-фазний план розробки та реалізовано `EarnedHoursCalculator`, множник `KpiMultiplier`, облік допоміжних задач (`auxiliary_task_catalog`, `auxiliary_work_logs`), версіонування `operation_version` і контракти API/SignalR.
4. **Хвиля 4 — Порівняння політик Time-Box (`671e70a` vs `2486fa2`, 2026-12-22)**
   Створено дві альтернативні гілки для порівняння автопідтвердження допоміжних задач: фіксовані `60 хв` (`dev-kpi-aux-fixed-60m`) проти `15%` від зміни (`dev-kpi-aux-ratio`). Активна розробка пішла далі гілкою `dev-kpi-aux-ratio`.
5. **Хвиля 5 — Веб-інтерфейс, QR-бейджі та TSPL2-друк (`1a24e5b` → `485c348`, 2026-12-22)**
   Створено SPA на React + TypeScript + Tailwind (Термінал робітника, TV-табло цеху, Кабінет майстра), персональні QR-токени `KPIW:...` з перевипуском, режим «2 піки» та 4 канали друку `TSPL2` (включно з Windows Bluetooth Classic RFCOMM, перевіреним на фізичному принтері). 2026-12-23 цей стан синхронізовано fast-forward у `dev` та `main`.
6. **Хвиля 6 — Аудит безпеки, залізний маршрут і кіоск-режим (`e41e73d` → `eb53759`, 2026-12-23, `origin`)**
   Після незалежного аудиту коду на новій гілці `dev-antifraud-strict-route` реалізовано суворий послідовний маршрут палет, захист балансу кількості (без «воскресіння» браку і з автопереходом у `scrapped`), кіоск-термінал без `<select>` робітників, приховування `qrToken`, PIN-авторизацію кабінету майстра, потокобезпечний `ReaderWriterLockSlim` у кеші, захист від подвійної оплати та фікси `PaceLimiter` і Bluetooth-принтера. Запушено в `origin`.
7. **Хвиля 7 — Типи робочих місць, маршрути виробів і живий тест QR/TSPL (`b9f6d61` → `036208c`+, 2026-12-23, `origin`)**
   На гілці `dev-product-routes` додано довідник `workstation_types`, таблицю `product_routes` із жорсткою атомарною перевіркою маршруту на кожен виріб (і зворотною сумісністю для старих виробів), `ProductRouteValidator`, захищені API-ендпоінти, UI-конструктор виробів і маршрутів, фільтр типу робочого місця на кіоск-терміналі та компактний пресет `TSPL2` `30×20 мм`. Проведено живий тест на PostgreSQL 16 + Bluetooth-принтері + скануванні телефоном. Запушено в `origin`.
8. **Хвиля 8 — Розділення ролей, UX кіоску, аналітика ККД та оптимізації (`dev-roles-and-kiosk-ux`, від `21bf9ba`, 2026-12-24, local)**
   Реалізовано рольову модель (`worker`, `supervisor`, `admin` + слот `director`), розділення PIN-кодів із `403 Forbidden` та `PinAuthRateLimiter` (`429`), окремі маршрути `/kiosk`, `/supervisor`, `/admin`, `/tv`, ендпоінт `GET /api/analytics/shift`, SVG-графіки, а також застосовано перформанс-оптимізації (`Task.WhenAll`, `GetPalletStatusSummaryAsync`, `useTsplPrinter`, `useCallback`/`useMemo`) і очищено основний граф Obsidian.

## Карта родоводу гілок

```mermaid
flowchart LR
    mainStart["f56db86 Initial (main)"] --> devCore["1d69454..f4ad6fc Core & Phase 1 (dev)"]
    devCore --> fixed["671e70a dev-kpi-aux-fixed-60m (60 хв)"]
    devCore --> ratio["2486fa2..485c348 dev-kpi-aux-ratio (15% + UI + QR/TSPL)"]
    devCore --> devDoc["b80decd dev docs"]
    devDoc --> ratio
    ratio --> synced["485c348 main & dev (CI green)"]
    synced --> hardened["e41e73d..eb53759 dev-antifraud-strict-route (origin)"]
    hardened --> routes["b9f6d61..e4210b0+ dev-product-routes (origin)"]
    routes --> devMerged["dev (fast-forward, origin)"]
    devMerged --> rolesUx["dev-roles-and-kiosk-ux (local)"]
    rolesUx -.-> hybridPlan["Planned: Option B Hybrid Tracking"]
```

## Усі гілки проєкту

| Гілка | HEAD | Стан із `origin` | Призначення |
| :--- | :--- | :--- | :--- |
| [[Branch_main]] | `485c348` | Синхронізована (CI green) | Головна стабільна гілка (очікує злиття з `dev`) |
| [[Branch_dev]] | `HEAD` | Синхронізована (злита з `dev-product-routes`) | Інтеграційна гілка розробки |
| [[Branch_dev-kpi-aux-fixed-60m]] | `671e70a` | Синхронізована (архів порівняння) | Time-Box фіксовані 60 хв |
| [[Branch_dev-kpi-aux-ratio]] | `485c348` | Синхронізована (злита в `dev`/`main`) | Time-Box 15% + React UI + QR/TSPL |
| [[Branch_dev-antifraud-strict-route]] | `eb53759` | Синхронізована (в складі `dev`) | Антифрод, залізний маршрут, кіоск і PIN |
| [[Branch_dev-product-routes]] | `HEAD` | Синхронізована (злита в `dev`) | Типи робочих місць, маршрути виробів, UI-конструктор, `30×20 мм` TSPL і `.agents/` |
| [[Branch_dev-roles-and-kiosk-ux]] | `local` | Локальна (від `dev` `21bf9ba`) | Ролі, RBAC + `PinAuthRateLimiter`, `/kiosk` `/supervisor` `/admin` `/tv` та SVG-аналітика ККД |
