---
id: scan-event-lifecycle
title: "Життєвий цикл події QR-скану"
kind: arch
status: active
area: [backend, database, antifraud]
updated: 2026-12-24
summary: "6-кроковий транзакційний потік QR-скану від кіоску до PostgreSQL, RAM-кешу та SignalR"
tags:
  - kind/arch
  - status/active
  - area/backend
  - area/database
  - area/antifraud
---

# Життєвий цикл події QR-скану

## 6 кроків обробки одного скану палети
1. **Сканування в UI:** `/kiosk` зчитує персональний токен `KPIW:...` і QR палети (нормалізація `UKR→ENG` та глобальне перехоплення keyboard-wedge).
2. **Антиспам і темп:** `ScanIngestionService` знаходить працівника й операцію та перевіряє темп у `SlidingWindowPaceLimiter` по канонічному `employee.BadgeCode` і `rules_json.min_seconds_between_scans`.
3. **Атомарна валідація у БД:** `PostgresKpiRepository.RecordPalletScanAtomicAsync` у транзакції (`FOR UPDATE` на палеті) перевіряє відсутність активної доп. сесії, статус палети, суворий наступний крок маршруту (`product_routes` або глобальний `operations.sequence_order`) та баланс `good + defect <= available_qty`.
4. **Запис факту та тригер:** `INSERT` у `scan_events` (`append-only`) запускає `fn_handle_pallet_stage_transition()` (оновлення `last_completed_order`, `available_qty`, перехід `packed`/`sold`/`scrapped` і запис у `sales_ledger`).
5. **Оновлення RAM:** **лише після commit** у PostgreSQL виконується `ShiftBoardCache.TryApplyScan` за $O(1)$.
6. **Реалтайм-розсилка:** SignalR `KpiBoardHub` розсилає `ScanRecorded` (без `qrToken`); фронтенд оновлює стан із дебаунсом `150 мс`.

## Синхронізація та майбутній ERP Outbox
- Зараз синхронізація UI працює напряму через SignalR WebSockets + `ShiftBoardCache` для активної зміни.
- Для майбутньої інтеграції з ERP заплановано легкий Transactional Outbox (`outbox_events` + `LISTEN/NOTIFY` + `FOR UPDATE SKIP LOCKED`), див. [[Branch_Future_Production_and_Integrations]].

## Зв'язки
- [[00_INDEX]]
- [[Backend_Modules_and_API]]
- [[Postgres_Triggers_Indexes_and_Queries]]
- [[Shift_Board_Cache]]
- [[Antifraud_Controls]]
- [[Branch_Future_Production_and_Integrations]]
