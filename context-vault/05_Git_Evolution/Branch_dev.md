---
id: branch-dev
title: "Гілка dev"
kind: git
status: active
area: [devops]
updated: 2026-12-24
summary: "Інтеграційна гілка dev після злиття всіх завершених гілок до ddf34dc та Vault v2"
tags:
  - kind/git
  - status/active
  - area/devops
---

# Гілка `dev`

- **Локальний стан:** містить fast-forward злиття [[Branch_dev-roles-and-kiosk-ux]] (`ddf34dc`) і пакет комітів Vault v2.
- **Стан `origin/dev`:** перебуває на `21bf9ba` (попередній green CI на `485c348` — run `51325653281`); очікує `git push origin dev`.
- **Роль:** основна інтеграційна гілка для прийому завершених функціональних гілок перед `main`.

## Історія інтеграцій
1. `1d69454` → `f4ad6fc` — ядро .NET 10, `Dapper`, SignalR, `PaceLimiter`, Фаза 1 КПІ.
2. `485c348` — злито [[Branch_dev-kpi-aux-ratio]] (альтернатива [[Branch_dev-kpi-aux-fixed-60m]] збережена як архів).
3. `eb53759` — злито [[Branch_dev-antifraud-strict-route]].
4. `21bf9ba` — злито [[Branch_dev-product-routes]] (включно з `.agents/` автобекапом).
5. `ddf34dc` — злито [[Branch_dev-roles-and-kiosk-ux]] і синхронізовано з [[Branch_main]].
6. Vault v2 — консолідація Obsidian-бази, `.gitattributes`, валідатора й ротації бекапів.

## Зв'язки
- [[Git_Evolution_Hub]]
- [[Branch_main]]
- [[Branch_dev-kpi-aux-ratio]]
- [[Branch_dev-kpi-aux-fixed-60m]]
- [[Branch_dev-antifraud-strict-route]]
- [[Branch_dev-product-routes]]
- [[Branch_dev-roles-and-kiosk-ux]]
