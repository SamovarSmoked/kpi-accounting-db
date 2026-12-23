---
id: branch-main
type: git-branch
tags: [git-branch, git, kpi-system]
summary: "Гілка main: головна стабільна гілка GitHub-репозиторію (HEAD 485c348, CI green)"
updated: 2026-12-23
---

# Гілка `main`

- **Статус:** `main` і `origin/main` синхронізовані на коміті `485c348` (2026-12-22, запушено 2026-12-23).
- **GitHub Actions CI:** run `51325663944` — `success` (збірка React UI, .NET 10 Release, `Testcontainers`-тести та Docker image).
- **Роль:** головна стабільна версія проєкту.

## Історія змін на `main`
- **Старт (`f56db86`, 2026-12-17):** початкова схема PostgreSQL 16, тестові GPU-дані та базовий контекст проєкту.
- **Fast-forward до `485c348` (2026-12-23):** перенесено всі 25 комітів із розробки (`dev` + `dev-kpi-aux-ratio`):
  - .NET 10 Domain, `ShiftBoardCache`, `PostgresKpiRepository` (`Dapper`), CLI;
  - `PaceLimiter`, Minimal API, SignalR `KpiBoardHub`, симулятор цеху, Dockerfile + CI;
  - Фаза 1 КПІ (`EarnedHoursCalculator`, `KpiMultiplier`, `auxiliary_tasks`, `operation_version`);
  - Політика Time-Box `15%` зміни (`shift_ratio`);
  - React + TypeScript + Tailwind SPA (Термінал, Табло, Кабінет майстра);
  - Персональні QR-токени `KPIW:...`, режим «2 піки» та 4 канали друку `TSPL2` (включно з Windows Bluetooth RFCOMM).

## Що ще НЕ в `main`
- Зміни безпеки, залізного маршруту палет, кіоск-режиму та PIN-доступу майстра зараз готуються у локальній гілці [[Branch_dev-antifraud-strict-route]].

## Зв'язки
- [[Git_Evolution_Hub]]
- [[Branch_dev]]
