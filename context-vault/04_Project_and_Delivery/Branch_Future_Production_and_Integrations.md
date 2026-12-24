---
id: branch-future-production-and-integrations
title: "Roadmap: Продакшн-деплой, антифрод і ERP"
kind: roadmap
status: future
area: [devops, antifraud, hardware]
updated: 2026-12-24
summary: "Майбутня гілка: docker-compose.prod.yml з Caddy/HTTPS, defect_return, station_id і ERP Outbox"
tags:
  - kind/roadmap
  - status/future
  - area/devops
  - area/antifraud
  - area/hardware
---

# Гілка (майбутня): Продакшн-деплой, розширений антифрод і ERP

## 1. Turnkey-деплой (`docker-compose.prod.yml`)
- Reverse proxy (`Caddy` / `Nginx` з HTTPS) і коректна обробка `X-Forwarded-For` для `PinAuthRateLimiter`.
- `.env.example` із обов'язковими не-дефолтними `KPI_SUPERVISOR_PIN`, `KPI_ADMIN_PIN`, `KPI_DIRECTOR_PIN` і паролями БД.
- Персональний вхід (логін + пароль / бейдж + PIN) для аудиту кожного майстра ([[Known_Risks_and_Tech_Debt]]).

## 2. Розширений антифрод
- **`defect_return` (`append-only`):** атрибуція браку етапу `N` виконавцю етапу `N-1`.
- **`station_id` + `CONCURRENT_STATIONS`:** виявлення передачі бейджа між станціями в короткому вікні.

## 3. Інтеграції та телеметрія
- `POST /api/telemetry` + `ITelemetryAdapter` із ідемпотентністю по `external_event_id` ([[Telemetry_and_Automation_Vision]]).
- Поля `external_id` у довідниках під ERP/1C/Odoo/SAP.
- Легкий **Transactional Outbox** (`outbox_events` + `LISTEN/NOTIFY` + `FOR UPDATE SKIP LOCKED`) та SQL-вітрини (`v_shift_payroll_summary`, `v_antifraud_alerts`).
- Розширення друку на `ESC/POS` / `ZPL` за потреби.

## Зв'язки
- [[Current_Status_and_Roadmap]]
- [[00_INDEX]]
- [[Antifraud_Controls]]
- [[Scan_Event_Lifecycle]]
- [[Telemetry_and_Automation_Vision]]
- [[Known_Risks_and_Tech_Debt]]
- [[Branch_Next_Director_Analytics_and_Simulator]]
