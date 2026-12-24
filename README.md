# `kpi-system` — Облік виробітку та КПІ в реальному часі

Open-source система виробничого обліку та розрахунку КПІ на базі **C# (.NET 10)**, **PostgreSQL 16**, **SignalR** та **React 18 + TypeScript + Tailwind SPA**. Головна мета — гнучкий та автоматизований облік для виробництв, де робітники постійно змінюють тип робіт протягом зміни.

## Ключові можливості
- **RAM-кеш зміни (`ShiftBoardCache`):** $O(1)$ лічильники під `ReaderWriterLockSlim` із прогрівом із PostgreSQL.
- **Жорсткий облік і антифрод:** `append-only` журнал `scan_events`, унікальні індекси (`23505`), індивідуальні техмаршрути (`product_routes`), контроль балансу `available_qty`, Time-Box `15%` та `PaceLimiter`.
- **Рольовий SPA (4 маршрути):** `/kiosk` (ATM-режим «2 піки» + `UKR→ENG`), `/supervisor`, `/admin` (маршрути, оплата, SVG-аналітика ККД), `/tv`.
- **Периферія:** персональні токени `KPIW:...` та 4 канали друку `TSPL2` (`30×20 мм` за замовчуванням).

## Швидкий старт
```bash
docker compose up -d
dotnet run --project src/KpiSystem.Api
npm --prefix src/kpi-web run dev
dotnet test KpiSystem.slnx -c Release
```
- Дефолтні dev PIN: майстер `1234` (`KPI_SUPERVISOR_PIN`), адмін `9999` (`KPI_ADMIN_PIN`).
- Деталі запуску, CI, автобекапу (ротація 5 архівів) і валідації бази знань — у ранбуку нижче.

## Навігація по контексту (єдине джерело правди)
- [Карта контексту Obsidian (`00_INDEX.md`)](./context-vault/00_INDEX.md)
- [Поточний статус і Roadmap (`Current_Status_and_Roadmap.md`)](./context-vault/04_Project_and_Delivery/Current_Status_and_Roadmap.md)
- [DevOps, автобекапи та ранбук (`DevOps_Backups_and_Runbook.md`)](./context-vault/04_Project_and_Delivery/DevOps_Backups_and_Runbook.md)
- [Інтерактивна карта 7 островів (`kpi_divide_and_conquer_plan.html`)](./docs/kpi_divide_and_conquer_plan.html)
