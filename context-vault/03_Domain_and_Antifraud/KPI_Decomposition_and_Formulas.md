---
id: kpi-decomposition-and-formulas
type: domain
tags: [domain, kpi, kpi-system]
summary: "Порівняння 4 моделей КПІ/зарплати для змішаних і дрібних задач, гібрид Earned Hours + Time-Box та версіонування JSONB"
updated: 2026-12-17
---

# Декомпозиція КПІ та зарплатна модель

## 4 моделі розрахунку для змішаних і дрібних задач

| Метод | Суть | Плюси | Мінуси |
| :--- | :--- | :--- | :--- |
| **1. Погодинний коефіцієнт** | Базова ставка/год × мультиплікатор КПІ (`0.8x`–`1.4x`), дрібні задачі `1.0x` | Прозоро людям, гарантує базу | Важко зводити 3+ різні операції; ризик «фармінгу» `1.0x` |
| **2. Нормо-години (SMV / Earned Hours)** | $\text{EarnedHours} = \sum \frac{\text{GoodQty}_i}{\text{NormPerHour}_i}$ | Золотий стандарт MES: чесно складає будь-які операції без секундоміра | Не покриває ненормовані дрібні задачі |
| **3. Бально-тарифний каталог** | Кожна операція та мікро-задача коштує X балів | Гнучке додавання будь-яких дрібних робіт | Складне калібрування ціни бала та ризик «фармінгу» |
| **4. Гібрид (Рекомендований)** | **Earned Hours + Погодинний коефіцієнт + Time-Box дрібних задач** | Чесно рахує перемикання, оплачує корисні дрібні задачі (`1.0x`) і блокує накрутку | Потребує журналу `auxiliary_work_logs` |

## Механіка рекомендованого Гібриду
- **Контур А (виробничі нормовані операції):** скани переводяться в $\text{EarnedHours}$ із урахуванням `kpi_weight` та `QualityFactor` (брак знижує якість виконавця).
- **Контур Б (`auxiliary_tasks` — дрібні корисні задачі):**
  - *Каталожні мікро-задачі* з фіксованим бюджетом хвилин (1 клік / QR-картка).
  - *Погодинні сесії (Start/Stop)* за базовою ставкою `1.0x` (прибирання, допомога, ремонт).
  - **Time-Box запобіжник:** при перевищенні ліміту (наприклад, 15% зміни) сесія стає `pending_approval` для підтвердження майстром.
- **Підсумок зміни:**
  - $\text{ProductionHours} = \text{TotalShiftHours} - \text{ApprovedAuxiliaryHours}$
  - $\text{ShiftEfficiency} = \frac{\text{EarnedHours}}{\text{ProductionHours}}$
  - $\text{Pay} = (\text{ApprovedAuxiliaryHours} \times \text{BaseRate}) + (\text{ProductionHours} \times \text{BaseRate} \times \text{KpiMultiplier}(\text{ShiftEfficiency}, \text{QualityFactor}))$

## Динамічні формули та версіонування
- Правила операцій зберігаються в `operations.rules_json` (`JSONB`) разом із `operations.version`.
- При зміні нормативів чи формул створюється нова версія (`version + 1`), а `scan_events` фіксує `operation_version`, щоб минулі зміни не перераховувались ([[Technical_Nuances_and_Bugs]]).

## Зв'язки
- [[00_INDEX]]
- [[Tech_Stack]]
- [[Postgres_Schema]]
- [[Antifraud_Controls]]
- [[Technical_Nuances_and_Bugs]]
