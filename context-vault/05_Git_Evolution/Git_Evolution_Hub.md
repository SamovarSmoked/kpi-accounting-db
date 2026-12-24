---
id: git-evolution-hub
title: "Хаб еволюції GitHub-гілок"
kind: git
status: active
area: [devops]
updated: 2026-12-24
summary: "Ізольований граф історії гілок kpi-accounting-db: 9 хвиль розвитку та точні хеші комітів"
tags:
  - kind/git
  - status/active
  - area/devops
---

# Еволюція GitHub-репозиторію `kpi-accounting-db`

- **Репозиторій:** https://github.com/SamovarSmoked/kpi-accounting-db
- **Стан гілок (2026-12-24):** локальні `main`, `dev` і `dev-roles-and-kiosk-ux` синхронізовані після `ddf34dc` і Vault v2 (готові до `git push origin`). На `origin` останні green CI: `main` (`51325663944`), `dev` (`51325653281`) на `485c348`.

## Хвилі еволюції (2026-12-17 → 2026-12-24)
1. **Фундамент (`f56db86`→`607d2f9`):** PostgreSQL 16, .NET 10, `ShiftBoardCache`, `Dapper`, CLI, `Testcontainers`.
2. **Реалтайм і CI (`8ad14c2`→`193c4fb`):** zero-comments, `PaceLimiter`, SignalR, `Dockerfile`, GitHub Actions.
3. **Фаза 1 КПІ (`7867b92`→`f4ad6fc`):** `EarnedHoursCalculator`, допоміжні задачі, `operation_version`.
4. **Time-Box A/B (`671e70a` vs `2486fa2`):** `60 хв` vs `15%` зміни (перемогла `15%`).
5. **UI, QR і TSPL (`1a24e5b`→`485c348`):** React SPA, `KPIW:...`, Bluetooth `TSPL2`.
6. **Антифрод (`e41e73d`→`eb53759`):** жорсткий маршрут, баланс палет, кіоск і PIN.
7. **Маршрути виробів (`b9f6d61`→`21bf9ba`):** `workstation_types`, `product_routes`, `30×20 мм`, автобекап `.agents/`.
8. **Ролі й UX кіоску (`0780574`→`ddf34dc`):** RBAC, rate-limit, `/kiosk` `/supervisor` `/admin` `/tv`, SVG-аналітика, оптимізації.
9. **Vault v2 (після `ddf34dc`):** fast-forward у `dev`/`main`, атомарні ноди, 3-осьові теги, ADR, `Vault_Dashboard.base`, `validate-vault.ps1`, `.gitattributes`, ротація бекапів.

## Родовід гілок
```mermaid
flowchart LR
    init["f56db86 main"] --> core["f4ad6fc dev core"]
    core --> f60["671e70a fixed-60m"]
    core --> ratio["485c348 aux-ratio"]
    ratio --> af["eb53759 antifraud"]
    af --> rt["21bf9ba product-routes"]
    rt --> ux["ddf34dc roles-kiosk-ux"]
    ux --> v2["Vault v2 (dev & main)"]
```

## Таблиця гілок
| Гілка | Хеш | Статус |
| :--- | :--- | :--- |
| [[Branch_main]] | `ddf34dc`+v2 | Активна (очікує push у `origin/main`) |
| [[Branch_dev]] | `ddf34dc`+v2 | Активна інтеграційна (очікує push) |
| [[Branch_dev-roles-and-kiosk-ux]] | `ddf34dc` | Злита fast-forward у `dev` і `main` |
| [[Branch_dev-product-routes]] | `21bf9ba` | Злита в `dev` і `main` |
| [[Branch_dev-antifraud-strict-route]] | `eb53759` | Злита в `dev` і `main` |
| [[Branch_dev-kpi-aux-ratio]] | `485c348` | Злита в `dev` і `main` |
| [[Branch_dev-kpi-aux-fixed-60m]] | `671e70a` | Архів порівняння (60 хв) |
