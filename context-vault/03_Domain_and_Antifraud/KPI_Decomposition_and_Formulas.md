---
id: kpi-decomposition-and-formulas
type: domain
tags: [domain, kpi, kpi-system]
summary: "Гібридна модель Earned Hours + Time-Box (15%), захист від фармінгу та фактичні інваріанти EarnedHoursCalculator"
updated: 2026-12-24
---

# Декомпозиція КПІ та зарплатна модель

## Обраний підхід: Гібрид (Earned Hours + Погодинний коефіцієнт + Time-Box)
- **Контур А (нормовані виробничі операції):** скани переводяться в нормо-години:
  $$\text{EarnedHours} = \sum \frac{\text{GoodQty}_i}{\text{NormPerHour}_i}$$
  **Важливе рішення:** `kpi_weight` навмисно **не** впливає на `KpiMultiplier` і зарплату, щоб робітники не «фармили» вигідніші задачі — складність роботи калібрується через чесний `norm_per_hour` або тарифний розряд.
- **Контур Б (`auxiliary_tasks` — допоміжні роботи):**
  - *Мікро-задачі* з фіксованим бюджетом хвилин (1 натиск на кіоску, захищено `PaceLimiter`).
  - *Погодинні сесії (Start/Stop)* за базовою ставкою `1.0x`.
  - **Time-Box `15%` від зміни:** при перевищенні ліміту сесія отримує статус `pending_approval` для підтвердження майстром (`supervisor`).

## Захисні інваріанти в `EarnedHoursCalculator`
- Тривалість зміни обмежується `CalculateElapsedShiftHours` у діапазоні `[1, standardShiftHours]`, щоб «забута» зміна не обнуляла КПІ.
- `approvedAuxiliaryHours <= shiftElapsedHours` — виключено подвійну оплату.
- При `productionHours > 0` та нульовому виробітку повертається `MinMultiplier` (`0.80x`) замість `1.00x`.
- Підсумок:
  - $\text{ProductionHours} = \text{ShiftHours} - \text{ApprovedAuxiliaryHours}$
  - $\text{ShiftEfficiency} = \frac{\text{EarnedHours}}{\text{ProductionHours}}$
  - $\text{Pay} = (\text{ApprovedAuxiliaryHours} \times \text{BaseRate}) + (\text{ProductionHours} \times \text{BaseRate} \times \text{KpiMultiplier}(\text{ShiftEfficiency}, \text{QualityFactor}))$

## Версіонування
- Правила операцій зберігаються в `operations.rules_json` разом із `operations.version`, а `scan_events` фіксує `operation_version`, щоб минулі зміни не перераховувались ([[Technical_Nuances_and_Bugs]]).

## Зв'язки
- [[00_INDEX]]
- [[Tech_Stack]]
- [[Postgres_Schema]]
- [[Antifraud_Controls]]
- [[Technical_Nuances_and_Bugs]]
