---
id: kpi-decomposition-and-formulas
title: "Декомпозиція КПІ та формули"
kind: domain
status: active
area: [kpi, backend]
updated: 2026-12-24
summary: "Гібридна модель EarnedHours + Time-Box 15% та захисні інваріанти EarnedHoursCalculator"
aliases: [EarnedHours, TimeBox]
tags:
  - kind/domain
  - status/active
  - area/kpi
  - area/backend
---

# Декомпозиція КПІ та зарплатна модель

## Обраний підхід: Гібрид (Earned Hours + Time-Box 15%)
- **Контур А (нормовані операції):** скани переводяться в нормо-години:
  $$\text{EarnedHours} = \sum \frac{\text{GoodQty}_i}{\text{NormPerHour}_i}$$
  `kpi_weight` навмисно виключено з `KpiMultiplier` і зарплати ([[ADR-002_Exclude_KpiWeight_From_Pay]]).
- **Контур Б (`auxiliary_tasks` — допоміжні роботи):**
  - *Мікро-задачі* з фіксованим бюджетом хвилин (1 натиск на кіоску, захищено `PaceLimiter`).
  - *Погодинні сесії (Start/Stop)* за базовою ставкою `1.0x`.
  - **Time-Box `15%` зміни** ([[ADR-001_TimeBox_ShiftRatio_15pct]]): при перевищенні ліміту сесія йде в `pending_approval` для майстра (`supervisor`).

## Захисні інваріанти в `EarnedHoursCalculator`
- Тривалість зміни обмежується `CalculateElapsedShiftHours` у діапазоні `[1, standardShiftHours]`, щоб «забута» зміна не обнуляла КПІ.
- `approvedAuxiliaryHours <= shiftElapsedHours` — виключено подвійну оплату.
- При `productionHours > 0` та нульовому виробітку повертається `MinMultiplier` (`0.80x`) замість `1.00x`.
- Підсумок:
  - $\text{ProductionHours} = \text{ShiftHours} - \text{ApprovedAuxiliaryHours}$
  - $\text{ShiftEfficiency} = \frac{\text{EarnedHours}}{\text{ProductionHours}}$
  - $\text{Pay} = (\text{ApprovedAuxiliaryHours} \times \text{BaseRate}) + (\text{ProductionHours} \times \text{BaseRate} \times \text{KpiMultiplier}(\text{ShiftEfficiency}, \text{QualityFactor}))$

## Версіонування
- Правила зберігаються в `operations.rules_json` разом із `operations.version`, а `scan_events` фіксує `operation_version`, щоб минулі зміни не перераховувались ([[Engineering_Invariants]]).

## Зв'язки
- [[00_INDEX]]
- [[Tech_Stack]]
- [[Postgres_Tables_and_Model]]
- [[Antifraud_Controls]]
- [[Engineering_Invariants]]
- [[ADR-001_TimeBox_ShiftRatio_15pct]]
- [[ADR-002_Exclude_KpiWeight_From_Pay]]
