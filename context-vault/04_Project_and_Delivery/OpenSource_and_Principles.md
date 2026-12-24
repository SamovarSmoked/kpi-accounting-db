---
id: opensource-and-principles
title: "Open-Source позиціонування та принципи"
kind: rules
status: active
area: [governance]
updated: 2026-12-24
summary: "Юридична чистота open-source без NDA та базові інженерні принципи проєктування"
tags:
  - kind/rules
  - status/active
  - area/governance
---

# Open-Source позиціонування та принципи

## Головна мета проєкту
Створити максимально гнучку й автоматизовану систему обліку виробітку та КПІ для виробництв, де робітники постійно змінюють тип робіт протягом однієї зміни (складання, пакування, налагодження), із чесним розрахунком КПІ.

## Юридична чистота
- **Формат:** незалежний open-source проєкт для виробничого/складського обліку та КПІ.
- **Правова межа:** розробка ведеться виключно у вільний час, на власному обладнанні, без NDA чи корпоративних даних будь-якого роботодавця.

## Інженерні принципи
- **Top-Down Design:** декомпозиція головної мети на незалежні підзадачі ([[KPI_Decomposition_and_Formulas]]).
- **Модульний підхід:** кожен крок життєвого циклу події ізольований ([[Backend_Modules_and_API]]).
- **Divide and Conquer:** поділ на 7 ізольованих вертикальних островів (`docs/kpi_divide_and_conquer_plan.html`).
- **MVP-first:** вертикальні зрізи з швидкою перевіркою ROI замість передчасного ускладнення ([[Current_Status_and_Roadmap]]).

## Зв'язки
- [[00_INDEX]]
- [[RULES]]
- [[Backend_Modules_and_API]]
- [[KPI_Decomposition_and_Formulas]]
- [[Current_Status_and_Roadmap]]
