---
id: branch-dev-kpi-aux-fixed-60m
title: "Гілка dev-kpi-aux-fixed-60m (архів)"
kind: git
status: archived
area: [kpi]
updated: 2026-12-24
summary: "Архівна гілка порівняння 671e70a: фіксований ліміт Time-Box 60 хвилин"
tags:
  - kind/git
  - status/archived
  - area/kpi
---

# Гілка `dev-kpi-aux-fixed-60m`

- **Коміт завершення:** `671e70a` (`origin/dev-kpi-aux-fixed-60m`, відгалужена від `f4ad6fc`).
- **Статус:** архів порівняння альтернативного підходу (не злита).

## Унікальні зміни
- `671e70a` — `FixedMinutesTimeBoxPolicy` із жорстким порогом `60 хв` незалежно від тривалості зміни (8 чи 12 год).

## Чому не злита
- Програла `ShiftRatioTimeBoxPolicy` (`15%`, [[Branch_dev-kpi-aux-ratio]]) за справедливістю для 12-годинних змін і відстала на весь шар веб-UI, QR, TSPL та антифроду.
- Режим лишається доступним через конфіг `AuxiliaryTimeBox:Mode = "fixed_minutes"`.

## Зв'язки
- [[Git_Evolution_Hub]]
- [[Branch_dev]]
- [[Branch_dev-kpi-aux-ratio]]
