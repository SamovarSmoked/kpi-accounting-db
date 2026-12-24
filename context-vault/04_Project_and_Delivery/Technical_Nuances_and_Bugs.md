---
id: technical-nuances-and-bugs
type: status
tags: [status, nuances, bugs, kpi-system]
summary: "7 критичних інваріантів розробки (конкурентність, порядок БД->RAM, тести в Testcontainers) та таблиця багів"
updated: 2026-12-24
---

# Технічні нюанси та баги

## Критичні технічні нюанси (тримати в голові при кодуванні)
1. **Паралелізм (Race Conditions):** у `ShiftBoardCache` використовувати `ReaderWriterLockSlim` і незмінні `record` через `TryApplyScan` ([[Shift_Board_Cache]]).
2. **Порядок запису БД → RAM:** захист від подвійного скану й обходу маршруту закріплено в [[Postgres_Schema]]. Хеш-таблиця оновлюється **лише після** успішного commit у БД.
3. **Межі зміни:** у RAM тримається лише поточна зміна (`ShiftId`); історія завжди у `scan_events` (`append-only`).
4. **Dapper і PostgreSQL `COUNT`:** завжди явно приводити `COUNT(*)::int`, якщо C#-модель очікує `int` (PostgreSQL повертає `bigint`).
5. **Часткова палета / брак:** зберігати `GoodQty` і `DefectQty` окремо та контролювати `available_qty` ([[KPI_Decomposition_and_Formulas]]).
6. **Версіонування формул:** при зміні формули КПІ створювати нову версію (`version + 1`), щоб не зламати минулі зміни.
7. **Ізоляція тестів:** інтеграційні тести **ніколи** не запускаються на dev-БД — лише на контейнері `Testcontainers.PostgreSql`.
8. **Юридична чистота:** розробка лише у вільний час без NDA чи специфіки роботодавця ([[OpenSource_and_Principles]]).

## Проблеми та баги (Issues & Bugs)
| ID | Статус | Модуль | Опис проблеми / бага | Причина / Рішення |
| :--- | :--- | :--- | :--- | :--- |
| — | — | — | *Наразі відкритих багів немає* | — |

## Зв'язки
- [[00_INDEX]]
- [[RULES]]
- [[Shift_Board_Cache]]
- [[Postgres_Schema]]
- [[KPI_Decomposition_and_Formulas]]
- [[Current_Status_and_Roadmap]]
