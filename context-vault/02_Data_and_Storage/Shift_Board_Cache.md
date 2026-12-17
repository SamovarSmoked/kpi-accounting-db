---
id: shift-board-cache
type: storage
tags: [storage, cache, concurrency, kpi-system]
summary: "RAM-кеш поточної зміни ShiftBoardCache: вкладена хеш-таблиця O(1), прогрів із PostgreSQL і шлях до Redis"
updated: 2026-12-17
---

# RAM-кеш зміни (`ShiftBoardCache`)

## Структура в оперативній пам'яті («потрійна хеш-таблиця»)
- **Ієрархія:** `Робітник (EmployeeId/PersonId) -> Операція (OperationId) -> OperationStats` для **поточної активної зміни** (`ShiftId`).
- **Реалізація в C# (`ShiftBoardCache.cs`):**
  ```csharp
  // PersonId -> (OperationId -> OperationStats)
  ConcurrentDictionary<int, ConcurrentDictionary<int, OperationStats>>
  // OperationStats: GoodQty, DefectQty, PalletsCount, LastScanAt
  ```
- **Альтернатива для часової деталізації:** 3-й рівень вкладеності за часовими слотами (`Робітник -> Операція -> Година/Дата -> Кількість`).

## Ключові властивості та життєвий цикл
- **Динамічність за $O(1)$:** нові типи операцій додаються в реальному часі без перезапуску сервісу; оновлення лічильників — $O(1)$.
- **Прогрів при старті (`KpiEngineService.WarmUpAsync`):** один агрегуючий SQL-запит із `scan_events` по індексу `idx_scan_events_shift_emp_op` у [[Postgres_Schema]].
- **Межі зміни:** у RAM зберігається лише активна зміна (`ShiftId`), щоб пам'ять не росла нескінченно; повна історія завжди лежить у PostgreSQL.

## Критичні інваріанти (детально в [[Technical_Nuances_and_Bugs]])
1. **Порядок запису:** кеш оновлюється **тільки після** успішного `INSERT` у `scan_events` (інакше дубль `23505` зіпсує RAM).
2. **Потокобезпека:** ніяких несинхронізованих `stats.Qty += x` — використовувати `lock` на ключ, незмінні `record` через `AddOrUpdate` або `System.Threading.Channels`.

## Горизонтальне масштабування
- При переході на кілька інстансів бекенду локальний `ConcurrentDictionary` замінюється на **Redis Hash** (`HINCRBYFLOAT`).

## Зв'язки
- [[00_INDEX]]
- [[Postgres_Schema]]
- [[Modules_and_Event_Flow]]
- [[Technical_Nuances_and_Bugs]]
- [[Realtime_Sync]]
