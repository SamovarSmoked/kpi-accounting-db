---
id: branch-future-production-and-integrations
type: branch-future
tags: [branch-future, deploy, erp, antifraud, kpi-system]
summary: "Майбутня гілка: продакшн-деплой (Caddy + HTTPS), розширений антифрод (defect_return, station_id) та інтеграція з ERP/телеметрією"
updated: 2026-12-24
---

# Гілка (майбутня): Продакшн-деплой, розширений антифрод і ERP

## 1. Turnkey-деплой (`docker-compose.prod.yml`)
- Reverse proxy (`Caddy` / `Nginx` з HTTPS) для роботи на будь-якому сервері чи ПК цеху.
- `.env.example` з обов'язковими не-дефолтними `KPI_SUPERVISOR_PIN`, `KPI_ADMIN_PIN`, `KPI_DIRECTOR_PIN` та паролями БД.
- Персональний вхід (логін + пароль / бейдж + PIN) для аудиту дій кожного майстра.

## 2. Розширений антифрод
- **`defect_return` (`append-only`):** атрибуція виявленого на етапі `N` браку конкретному виконавцю етапу `N-1`.
- **`station_id` + `CONCURRENT_STATIONS`:** виявлення передачі бейджа між фізичними терміналами в короткому часовому вікні.

## 3. Зовнішні інтеграції та телеметрія
- Уніфікований `POST /api/telemetry` + `ITelemetryAdapter` із ідемпотентністю по `external_event_id` (ваги, стенди прошивки, електровикрутки ESP32).
- Поля `external_id` у довідниках для мапінгу з ERP/1C/Odoo/SAP.
- Легкий **Transactional Outbox** (`outbox_events` + `LISTEN/NOTIFY` + `FOR UPDATE SKIP LOCKED`) та SQL-вітрини (`v_shift_payroll_summary`, `v_antifraud_alerts`).
- Розширення друку на `ESC/POS` / `ZPL` за потреби.

## Зв'язки
- [[Current_Status_and_Roadmap]]
- [[00_INDEX]]
- [[Antifraud_Controls]]
- [[Modules_and_Event_Flow]]
- [[Branch_Next_Director_Analytics_and_Simulator]]
