---
id: realtime-sync
type: architecture
tags: [architecture, realtime, kpi-system]
summary: "Асинхронна синхронізація: Transactional Outbox + LISTEN/NOTIFY + SKIP LOCKED, SignalR та CDC"
updated: 2026-12-17
---

# Синхронізація в реальному часі (Real-Time Sync)

## Надійна доставка подій (PostgreSQL → C#-воркери)
- **Transactional Outbox:** подія виробітку пишеться в `outbox_events` у тій самій транзакції, що й `scan_events` у [[Postgres_Schema]] — жодної втрати подій між БД і чергою.
- **`LISTEN / NOTIFY`:** тригер або запис викликає `pg_notify`, що миттєво будить фоновий C#-воркер без частого холостого опитування (polling).
- **`FOR UPDATE SKIP LOCKED`:** гарантує відсутність дублів і блокувань при паралельній роботі кількох воркерів.

## Оновлення інтерфейсу в реальному часі
- **WebSockets (SignalR):** після фіксації події в [[Modules_and_Event_Flow]] сервер пушить оновлені показники з [[Shift_Board_Cache]] на особистий екран робітника та дашборд цеху.

## Майбутня інтеграція із зовнішніми системами / DWH
- **CDC (Debezium + Kafka / RabbitMQ)** або нативна **Logical Replication** PostgreSQL для передачі потоку фактів у зовнішні облікові системи та аналітику без навантаження на основний API.

## Зв'язки
- [[00_INDEX]]
- [[Tech_Stack]]
- [[Postgres_Schema]]
- [[Shift_Board_Cache]]
- [[Modules_and_Event_Flow]]
- [[Current_Status_and_Roadmap]]
