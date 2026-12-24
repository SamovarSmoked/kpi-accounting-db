---
id: adr-002-exclude-kpi-weight-from-pay
title: "ADR-002: Виключення kpi_weight із зарплати"
kind: adr
status: active
area: [kpi, antifraud]
updated: 2026-12-24
summary: "Чому kpi_weight не впливає на KpiMultiplier і оплату праці"
tags:
  - kind/adr
  - status/active
  - area/kpi
  - area/antifraud
---

# ADR-002: Виключення `kpi_weight` із розрахунку оплати

## Контекст
На виробництвах із постійним перемиканням робіт працівники шукають «найвигідніші» задачі, якщо вага операції напряму множить премію.

## Рішення
Поле `operations.kpi_weight` **навмисно виключено** з `KpiMultiplier` та фінального розрахунку зарплати в `EarnedHoursCalculator`.

## Відхилена альтернатива
- Множити виробіток на `kpi_weight`: це провокує фармінг важких операцій та ігнорування простих, але критичних етапів.

## Наслідки
- Складність і трудомісткість роботи чесно калібруються через `norm_per_hour` або тарифний розряд; `kpi_weight` лишається лише аналітичним орієнтиром.

## Зв'язки
- [[00_INDEX]]
- [[KPI_Decomposition_and_Formulas]]
- [[Antifraud_Controls]]
