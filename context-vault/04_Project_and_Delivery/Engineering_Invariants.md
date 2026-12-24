---
id: engineering-invariants
title: "Інженерні інваріанти розробки"
kind: rules
status: active
area: [backend, database]
updated: 2026-12-24
summary: "7 обов'язкових інваріантів: потокобезпека, БД->RAM, append-only, COUNT(*)::int, баланс палети, версії, Testcontainers"
tags:
  - kind/rules
  - status/active
  - area/backend
  - area/database
---

# Інженерні інваріанти розробки

Ці 7 правил обов'язкові при будь-якій зміні коду або SQL-схеми:

1. **Паралелізм (Race Conditions):** у `ShiftBoardCache` використовувати `ReaderWriterLockSlim` і незмінні `record` через `TryApplyScan` ([[Shift_Board_Cache]]).
2. **Порядок запису БД → RAM:** захист від дубля (`23505`) та обходу маршруту виконується в PostgreSQL ([[Postgres_Triggers_Indexes_and_Queries]]); RAM оновлюється **лише після** commit.
3. **Межі зміни:** у RAM зберігається лише активна зміна (`ShiftId`); уся історія живе в `scan_events` (`append-only`).
4. **Dapper і PostgreSQL `COUNT`:** завжди явно приводити `COUNT(*)::int`, якщо C#-модель очікує `int` (PostgreSQL повертає `bigint`).
5. **Часткова палета / брак:** зберігати `GoodQty` і `DefectQty` окремо та жорстко контролювати `available_qty`.
6. **Версіонування формул:** при зміні правил КПІ підвищувати `operations.version`, щоб не перераховувати минулі зміни ([[KPI_Decomposition_and_Formulas]]).
7. **Ізоляція тестів:** інтеграційні тести **ніколи** не запускаються на dev-БД — лише на контейнері `Testcontainers.PostgreSql`.

## Зв'язки
- [[00_INDEX]]
- [[RULES]]
- [[Shift_Board_Cache]]
- [[Postgres_Triggers_Indexes_and_Queries]]
- [[KPI_Decomposition_and_Formulas]]
- [[Known_Risks_and_Tech_Debt]]
