---
id: branch-main
title: "Гілка main"
kind: git
status: active
area: [devops]
updated: 2026-12-24
summary: "Головна стабільна гілка main, fast-forward синхронізована з dev і dev-roles-and-kiosk-ux локально"
tags:
  - kind/git
  - status/active
  - area/devops
---

# Гілка `main`

- **Локальний стан:** fast-forward злита з [[Branch_dev]] та [[Branch_dev-roles-and-kiosk-ux]] (`ddf34dc` + коміти Vault v2).
- **Стан `origin/main`:** перебуває на `485c348` (CI run `51325663944` — `success`); очікує локального `git push origin main`.
- **Роль:** головна стабільна версія проєкту та базова точка для нових worktree й чатів.

## Ключові етапи на `main`
- `f56db86` (2026-12-17) — стартова схема PostgreSQL 16 і seed-дані.
- `485c348` (2026-12-23) — .NET 10 ядро, SignalR, КПІ `15%`, React SPA, `KPIW:...`, Bluetooth `TSPL2`.
- `ddf34dc` (2026-12-24) — антифрод-маршрути (`eb53759`), `product_routes` і `30×20 мм` (`21bf9ba`), рольовий RBAC, `/kiosk` `/supervisor` `/admin` `/tv` та SVG-аналітика.
- Vault v2 (2026-12-24) — `.gitattributes`, `validate-vault.ps1`, ротація 5 бекапів, атомарні ноди, 3-осьові теги, 4 ADR та `Vault_Dashboard.base`.

## Зв'язки
- [[Git_Evolution_Hub]]
- [[Branch_dev]]
- [[Branch_dev-roles-and-kiosk-ux]]
