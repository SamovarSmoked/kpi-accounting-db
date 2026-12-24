---
id: branch-dev-roles-and-kiosk-ux
title: "Гілка dev-roles-and-kiosk-ux (архів)"
kind: git
status: archived
area: [rbac, frontend, backend]
updated: 2026-12-24
summary: "Завершена й злита у dev/main гілка ddf34dc: ролі, RBAC/rate-limit, 4 маршрути SPA і SVG-аналітика"
tags:
  - kind/git
  - status/archived
  - area/rbac
  - area/frontend
  - area/backend
---

# Гілка `dev-roles-and-kiosk-ux`

- **Коміт завершення:** `ddf34dc` (відгалужена від `dev` `21bf9ba`).
- **Статус:** fast-forward **злита** в [[Branch_dev]] і [[Branch_main]] (2026-12-24).

## Зміни в гілці (8 комітів)
1. `0780574` — рольова модель (`worker`, `supervisor`, `admin`, резерв `director`) і репозиторій аналітики зміни.
2. `9d44bd6` — RBAC PIN (`401`/`403`), `PinAuthRateLimiter` (`429`) і `GET /api/analytics/shift`.
3. `277c6ca` — розділені екрани `/kiosk`, `/supervisor`, `/admin`, `/tv` та SVG-графіки (`ShiftAnalyticsPanel`).
4. `a9f873f` — оновлення Obsidian roadmap і графу еволюції.
5. `63e9b9c` — паралельні запити `Task.WhenAll`, предзахешовані PIN SHA-256, `GetPalletStatusSummaryAsync`.
6. `1423806` — спільний хук `useTsplPrinter`, `useMemo`/`useCallback`, фікси `/kiosk` і `/tv`.
7. `92416be` — чистка основного графу Obsidian і 4 roadmap-вузли.
8. `ddf34dc` — правила `P0 / P1 / P2` і детальних пояснень «що і чому».

## Зв'язки
- [[Git_Evolution_Hub]]
- [[Branch_dev]]
- [[Branch_main]]
