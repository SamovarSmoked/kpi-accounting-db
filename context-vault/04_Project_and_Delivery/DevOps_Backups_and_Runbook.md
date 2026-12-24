---
id: devops-backups-and-runbook
title: "DevOps, автобекапи та ранбук запуску"
kind: ops
status: active
area: [devops, hardware]
updated: 2026-12-24
summary: "Команди запуску PostgreSQL/API/UI/тестів, змінні середовища, CI, хук автобекапу (5 zip) та валідатор vault"
tags:
  - kind/ops
  - status/active
  - area/devops
  - area/hardware
---

# DevOps, автобекапи та ранбук запуску

## Локальний запуск і тести
- **БД PostgreSQL 16:** `docker compose up -d` (БД `kpi_system`, користувач `kpi_user`, пароль `kpi_password`, автоініціалізація `db/01_init.sql` і `db/02_seed.sql`).
- **Бекенд + зібраний UI:** `dotnet run --project src/KpiSystem.Api` (порт `5000` у dev; `8080` у контейнері).
- **Фронтенд (dev):** `npm --prefix src/kpi-web run dev` (продакшн-збірка: `npm --prefix src/kpi-web run build`).
- **Тести:** `dotnet test KpiSystem.slnx -c Release` (інтеграційні тести автоматично піднімають `Testcontainers.PostgreSql`).

## Змінні середовища та периферія
- `KPI_SUPERVISOR_PIN` (dev-дефолт `1234`) та `KPI_ADMIN_PIN` (dev-дефолт `9999`).
- Фізичний Bluetooth-принтер `TSPL2`: MAC `66:32:03:25:46:FC`, пресет `30×20 мм` ([[QR_Badges_and_TSPL_Printing]]).

## Контейнер і CI
- `Dockerfile`: multi-stage (`node:22-alpine` → `dotnet/sdk:10.0` → `aspnet:10.0`, порт `8080`).
- `.github/workflows/ci.yml`: автоматична збірка React UI, .NET Release, тести та Docker build на `push`/`PR` у `main` і `dev`.

## Автоматизація `.agents/` та артефакти
- **Автобекап:** `.agents/hooks.json` викликає `.agents/scripts/auto-backup.ps1` кожні **5 запитів** (архівує проєкт + `pg_dump`, якщо БД запущена, у `G:\My Drive\kpi-system-backups` і `~\Backups\kpi-system`). Зберігається **ротація 5 останніх `.zip`**.
- **Валідатор Obsidian:** `powershell -NoProfile -ExecutionPolicy Bypass -File .agents/scripts/validate-vault.ps1` перевіряє YAML, теги, ліміт слів, wikilinks, ізоляцію `05_Git_Evolution/` і LF.
- **Візуальний план:** `docs/kpi_divide_and_conquer_plan.html` (інтерактивна карта 7 островів).

## Зв'язки
- [[00_INDEX]]
- [[Tech_Stack]]
- [[QR_Badges_and_TSPL_Printing]]
- [[Known_Risks_and_Tech_Debt]]
- [[Current_Status_and_Roadmap]]
- [[RULES]]
