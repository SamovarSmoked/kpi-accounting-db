---
id: shift-board-cache
title: "RAM-кеш зміни (ShiftBoardCache)"
kind: arch
status: active
area: [backend, database]
updated: 2026-12-24
summary: "Вкладена хеш-таблиця O(1) у RAM під ReaderWriterLockSlim із прогрівом із PostgreSQL"
tags:
  - kind/arch
  - status/active
  - area/backend
  - area/database
---

# RAM-кеш зміни (`ShiftBoardCache`)

## Структура в оперативній пам'яті
- **Ієрархія:** `EmployeeId -> OperationId -> OperationStats` лише для **активної зміни** (`ShiftId`).
- **Реалізація (`ShiftBoardCache.cs`):** вкладені словники під **`ReaderWriterLockSlim`** (`TryApplyScan`, `ResetForShift`, `GetEmployeeStats`, `GetBoardSnapshot`) і незмінні записи `OperationStats` (`GoodQty`, `DefectQty`, `PalletsCount`, `LastScanAt`).

## Ключові властивості
- **Динамічність за $O(1)$:** нові операції додаються без перезапуску сервісу; оновлення лічильників — $O(1)$.
- **Захист від перегонів (`TryApplyScan`):** перевіряє актуальний `ShiftId` під write-lock, щоб скан попередньої зміни не потрапив у нову під час перемикання.
- **Прогрів при старті (`ShiftCacheWarmUpHostedService` → `KpiEngineService.WarmUpAsync`):** один агрегуючий SQL із `scan_events` по індексу `idx_scan_events_shift_emp_op`.
- **Межі зміни:** історія завжди живе у `scan_events` (`append-only`).

## Критичні інваріанти
1. **БД → RAM:** кеш оновлюється лише після commit у PostgreSQL (інакше `23505` чи `ROUTE_VIOLATION` зіпсує стан).
2. **Узгоджений знімок:** `GetBoardSnapshot()` читається під read-lock для `/api/board`, `/api/payroll/shift` і `/api/analytics/shift`.
3. **Масштабування:** при кількох інстансах API кеш замінюється на **Redis Hash** (`HINCRBYFLOAT`).

## Зв'язки
- [[00_INDEX]]
- [[Postgres_Tables_and_Model]]
- [[Scan_Event_Lifecycle]]
- [[Engineering_Invariants]]
