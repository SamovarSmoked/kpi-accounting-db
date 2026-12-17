---
id: dev-log
type: status
tags: [status, devlog, kpi-system]
summary: "Хронологічний журнал змін проєкту (не читати без прямого запиту історії)"
updated: 2026-12-17
---

# Журнал змін (Dev Log)

> [!INFO] Правило для AI-агента
> Історичний журнал. AI-агент **НЕ читає** цей файл за замовчуванням — лише за прямим запитом історії змін.

## Записи
- **2026-12-17:** Зафіксовано архітектурний контекст у `PROJECT_CONTEXT.md`, визначено 3-рівневу стратегію тестування (Unit + Integration Postgres + Симулятор цеху), створено робочий трекер `PROJECT_STATUS.md`.
- **2026-12-17:** Встановлено `.NET SDK 10.0.405` та `Git 2.56.1`; піднято PostgreSQL 16 у Docker (`kpi-system-postgres`), перевірено seed-дані (30 палет відеокарт, 2 зміни по 8 людей) і тригер автоматичного обліку продажів `sales_ledger`.
- **2026-12-17:** Створено `KpiSystem.slnx` (.NET 10) у гілці `dev`: реалізовано `KpiSystem.Domain` (`Models`, `KpiCalculator`), `KpiSystem.Storage` (`ShiftBoardCache`), інтерактивну консоль `KpiSystem.Cli` з логами в реальному часі та `KpiSystem.UnitTests` (11/11 тестів пройдено).
- **2026-12-17:** Крок 2 виконано: додано `PostgresKpiRepository` (`Npgsql` + `Dapper`), `KpiEngineService`, підключено `KpiSystem.Cli` до живого PostgreSQL (прогрів кешу, QR-скани, `sales_ledger`, зміна прайсу, перемикання змін) та створено `KpiSystem.IntegrationTests` (`Testcontainers.PostgreSql`, 6/6 тестів пройдено).
- **2026-12-17:** Створено Obsidian-павутину `context-vault/` (14 нотаток + `graph.json`), зафіксовано робочі правила (`RULES.md`: self-documenting код без коментарів, мінімалістичні коміти `Added features for ...`, відповіді з варіантами/питаннями та оцінкою швидкодії й рентабельності), зафіксовано головну мету (гнучкий облік при постійній зміні типу робіт) і синхронізовано `PROJECT_CONTEXT.md` та `PROJECT_STATUS.md`.

## Зв'язки
- [[00_INDEX]]
- [[Current_Status_and_Roadmap]]
