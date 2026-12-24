---
id: branch-dev-kpi-aux-ratio
title: "Гілка dev-kpi-aux-ratio (архів)"
kind: git
status: archived
area: [kpi, frontend, hardware]
updated: 2026-12-24
summary: "Завершена й злита у dev/main гілка 485c348: Time-Box 15%, React SPA, QR-токени та Bluetooth TSPL"
tags:
  - kind/git
  - status/archived
  - area/kpi
  - area/frontend
  - area/hardware
---

# Гілка `dev-kpi-aux-ratio`

- **Коміт завершення:** `485c348` (`origin/dev-kpi-aux-ratio`, відгалужена від `f4ad6fc`).
- **Статус:** переможець порівняння політик Time-Box; **злита** в [[Branch_dev]] і [[Branch_main]].

## Основні коміти
1. `2486fa2` — `ShiftRatioTimeBoxPolicy` (`15%`: `72 хв` / 8 год, `108 хв` / 12 год).
2. `c3aae0e` — merge з `dev` (`b80decd`).
3. `1a24e5b` — концепція генератора QR працівника та Bluetooth-друку.
4. `e048814` — перший React + TypeScript + Tailwind SPA, multi-stage `Dockerfile` і CI.
5. `6b67ac1` — персональні токени `KPIW:<BADGE>:<12HEX>` із перевипуском.
6. `3fcbe37` — генератор QR, синхронізація TSPL і режим «2 піки».
7. `8e98ebd` — серверний Windows Bluetooth Classic RFCOMM endpoint.
8. `485c348` — оновлення документації QR-бейджів і TSPL-друку.

## Зв'язки
- [[Git_Evolution_Hub]]
- [[Branch_dev]]
- [[Branch_dev-kpi-aux-fixed-60m]]
- [[Branch_dev-antifraud-strict-route]]
