---
id: adr-001-timebox-shift-ratio-15pct
title: "ADR-001: Політика Time-Box 15% зміни"
kind: adr
status: active
area: [kpi, antifraud]
updated: 2026-12-24
summary: "Чому обрано пропорційний ліміт 15% зміни замість фіксованих 60 хв для допоміжних робіт"
tags:
  - kind/adr
  - status/active
  - area/kpi
  - area/antifraud
---

# ADR-001: Політика Time-Box `15%` від тривалості зміни

## Контекст
Допоміжні (підсобні) роботи оплачуються за ставкою `1.0x`, тому без автоматичного ліміту робітники можуть затягувати сесії замість основної нормованої роботи.

## Рішення
Прийнято **`ShiftRatioTimeBoxPolicy` (15% зміни)**: автопідтверджується до `72 хв` на 8-год зміні та `108 хв` на 12-год зміні; перевищення йде у `pending_approval` до майстра (`supervisor`).

## Відхилена альтернатива
- `FixedMinutesTimeBoxPolicy` (`60 хв` незалежно від тривалості зміни, гілка `dev-kpi-aux-fixed-60m`) несправедливо обмежувала 12-годинні зміни.

## Наслідки
- Політика залишається конфігурованою через `AuxiliaryTimeBox:Mode`, тому фіксований режим можна увімкнути без переписування коду.

## Зв'язки
- [[00_INDEX]]
- [[KPI_Decomposition_and_Formulas]]
- [[Antifraud_Controls]]
- [[Current_Status_and_Roadmap]]
