---
id: shift-board-cache
type: storage
tags: [storage, cache, concurrency, kpi-system]
summary: "RAM-кеш поточної зміни ShiftBoardCache: вкладена хеш-таблиця O(1), ReaderWriterLockSlim і прогрів із PostgreSQL"
updated: 2026-12-24
---

# RAM-кеш зміни (`ShiftBoardCache`)

## Структура в оперативній пам'яті («вкладена хеш-таблиця»)
- **Ієрархія:** `Робітник (EmployeeId) -> Операція (OperationId) -> OperationStats` для **поточної активної зміни** (`ShiftId`).
- **Реалізація в C# (`ShiftBoardCache.cs`):**
  - Вкладені словники під захистом **`ReaderWriterLockSlim`** (`TryApplyScan`, `ResetForShift`, `GetEmployeeStats`, `GetBoardSnapshot`).
  - Незмінні записи `OperationStats` (`GoodQty`, `DefectQty`, `PalletsCount`, `LastScanAt`).

## Ключові властивості та життєвий цикл
- **Динамічність за $O(1)$:** нові операції додаються без перезапуску сервісу; оновлення лічильників — $O(1)$.
- **Атомарний захист від перегонів (`TryApplyScan`):** перевіряє актуальний `ShiftId` під запис-локом, щоб скан попередньої зміни не потрапив у нову під час перемикання.
- **Прогрів при старті (`ShiftCacheWarmUpHostedService` → `KpiEngineService.WarmUpAsync`):** один агрегуючий SQL із `scan_events` по індексу `idx_scan_events_shift_emp_op` у [[Postgres_Schema]].
- **Межі зміни:** у RAM зберігається лише активна зміна; уся історія — у `scan_events`.

## Критичні інваріанти (детально в [[Technical_Nuances_and_Bugs]])
1. **Порядок запису БД → RAM:** кеш оновлюється **лише після** успішного commit у PostgreSQL (інакше дубль `23505` або `ROUTE_VIOLATION` зіпсує RAM).
2. **Паралельна безпека:** `GetBoardSnapshot()` повертає узгоджений знімок під read-lock, який безпечно передається в `/api/board`, `/api/payroll/shift` і `/api/analytics/shift`.

## Масштабування
- При переході на кілька інстансів API локальний кеш замінюється на **Redis Hash** (`HINCRBYFLOAT`).

## Зв'язки
- [[00_INDEX]]
- [[Postgres_Schema]]
- [[Modules_and_Event_Flow]]
- [[Technical_Nuances_and_Bugs]]
