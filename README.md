# `kpi-system` — Облік виробітку та КПІ в реальному часі

> [!WARNING]
> **Статус проєкту та важливе застереження:** цей проєкт перебуває в активній розробці та **не є фінальним продуктом, готовим до промислової експлуатації**. У проєктуванні, написанні коду та документації активно використовувався **ШІ (AI-assisted development)**. У системі можуть виникати невиявлені або ще не виправлені баги, оскільки в розробника немає достатньої кількості фізичних пристроїв (сканерів, терміналів, термопринтерів, стендів) для повноцінного польового тестування. Перевірка логіки на цьому етапі виконується через автоматизовані тести (`95` модульних + `33` `Testcontainers.PostgreSql` інтеграційних) та **моделювання виробничих ситуацій за допомогою ШІ**.
>
> *Примітка:* ліцензія та формальна фіксація авторського права будуть додані окремо на наступному етапі.

Open-source система виробничого обліку та розрахунку КПІ на базі **C# (.NET 10)**, **PostgreSQL 16**, **SignalR** та **React 18 + TypeScript + Tailwind SPA**. Головна мета — гнучкий та автоматизований облік для виробництв, де робітники постійно змінюють тип робіт протягом зміни.

## Ключові можливості
- **RAM-кеш зміни (`ShiftBoardCache`):** $O(1)$ лічильники під `ReaderWriterLockSlim` із прогрівом із PostgreSQL.
- **Жорсткий облік і антифрод:** `append-only` журнал `scan_events`, унікальні індекси (`23505`), індивідуальні техмаршрути (`product_routes`), контроль балансу `available_qty`, Time-Box `15%` та `PaceLimiter`.
- **Гнучкість без форків (`FactoryProfile` + `Policies/Custom/`):** 3 вбудовані пресети (`StandardConveyor`, `LongBatchAssembly`, `SerializedQc`), 5 точок розширення політик для техспеціаліста й необов'язкові вебхуки.
- **Цехова стійкість:** сторно помилкових сканів (`reversal`/`rescan`), персональний табель Check-in/out, системні простої (**Andon**), черга ремонту браку (**Rework**) та часткові скани палет.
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

## Документація та навігація
- [Посібник користувача (`docs/USER_MANUAL.md`)](./docs/USER_MANUAL.md)
- [Посібник техспеціаліста з кастомізації (`docs/FACTORY_CUSTOMIZATION_GUIDE.md`)](./docs/FACTORY_CUSTOMIZATION_GUIDE.md)
- [Карта контексту Obsidian (`00_INDEX.md`)](./context-vault/00_INDEX.md)
- [Поточний статус і Roadmap (`Current_Status_and_Roadmap.md`)](./context-vault/04_Project_and_Delivery/Current_Status_and_Roadmap.md)
- [DevOps, автобекапи та ранбук (`DevOps_Backups_and_Runbook.md`)](./context-vault/04_Project_and_Delivery/DevOps_Backups_and_Runbook.md)
- [Інтерактивна карта 7 островів (`kpi_divide_and_conquer_plan.html`)](./docs/kpi_divide_and_conquer_plan.html)
