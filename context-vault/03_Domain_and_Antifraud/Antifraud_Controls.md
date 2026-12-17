---
id: antifraud-controls
type: domain
tags: [domain, antifraud, kpi-system]
summary: "7 механізмів антифроду та чесного обліку: від UNIQUE-індексу в БД і append-only до PaceLimiter"
updated: 2026-12-17
---

# Антифрод і чесний облік

Система поєднує апаратно-базові обмеження та організаційні перевірки, щоб унеможливити накрутку виробітку.

| # | Механізм | Суть | Статус |
| :--- | :--- | :--- | :--- |
| 1 | **Anti-Double-Scan** | `UNIQUE (pallet_id, operation_id) WHERE event_type = 'scan'` у [[Postgres_Schema]] (`23505`) | **Реалізовано** |
| 2 | **Мінімізація ручного вводу** | Фіксація через QR-сканер, датчик або лог стенда ([[Identification_and_Pallets]]) | **У процесі (CLI + Web UI + API)** |
| 3 | **Pace Limiter** | Прив'язка до `timestamp`, відсікання фізично неможливих серій сканів (`SlidingWindowPaceLimiter`, HTTP `429`) | **Реалізовано** |
| 4 | **Append-Only журнал** | Жодних змін заднім числом; виправлення й брак — лише нові записи `correction` | **Реалізовано в схемі** |
| 5 | **Перехресна перевірка** | Статистика робітника підтверджується наступним етапом (ВТК, пакування, склад) | **Заплановано (v0.3+)** |
| 6 | **Баланс сировини** | Звірка виданих комплектуючих із сумою готових виробів, браку та залишків | **Заплановано (v0.3+)** |
| 7 | **Прив'язка до якості** | Брак (`defect_qty`) повертається конкретному виконавцю і знижує КПІ ([[KPI_Decomposition_and_Formulas]]) | **Модель + БД готові** |

## Зв'язки
- [[00_INDEX]]
- [[Postgres_Schema]]
- [[Identification_and_Pallets]]
- [[KPI_Decomposition_and_Formulas]]
- [[Current_Status_and_Roadmap]]
- [[Modules_and_Event_Flow]]
