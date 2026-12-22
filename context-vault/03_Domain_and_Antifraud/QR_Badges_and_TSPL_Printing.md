---
id: qr-badges-and-tspl-printing
type: domain
tags: [domain, qr, tspl, bluetooth, antifraud, kpi-system]
summary: "Персональні QR-токени робітників (KPIW), режим «2 піки» та 4 канали друку TSPL2-етикеток включно з Windows Bluetooth RFCOMM"
updated: 2026-12-22
---

# QR-бейджі працівників та TSPL-друк

Механізм швидкої та захищеної ідентифікації робітника на лінії з миттєвим друком етикеток для людей і палет.

## 1. Персональний QR-токен (`WorkerQrTokenGenerator`)
- **Формат:** `KPIW:<BADGE>:<12HEX>` (криптостійка генерація через `RandomNumberGenerator.GetHexString`).
- **Зберігання в БД:** колонка `employees.qr_token` (`UNIQUE NOT NULL`) у [[Postgres_Schema]].
- **Автогенерація при створенні:** `POST /api/employees` одразу створює токен і повертає його у відповіді для миттєвого показу та автодруку бейджа.
- **Перевипуск (відкликання):** `POST /api/employees/{id}/regenerate-qr` миттєво замінює токен — старий паперовий або сфотографований бейдж перестає проходити авторизацію.
- **Універсальний пошук:** `GET /api/employees/resolve?code=...` і `GetEmployeeByBadgeAsync` підтримують пошук як по `badge_code`, так і по `qr_token`.

## 2. Режим «2 піки» та стимул першого скану
У `WorkerTerminalView` реалізовано сценарій для HID/Bluetooth QR-сканера з автофокусом:
1. **Пік 1:** сканування персонального бейджа `KPIW:...` автоматично авторизує робітника без кліків мишкою (недійсний/перевипущений `KPIW:` одразу відхиляється).
2. **Пік 2:** сканування QR палети миттєво записує виробіток і `EarnedHours` на авторизованого робітника.
- **Механіка «хто перший відсканував»:** жорстке обмеження `UNIQUE (pallet_id, operation_id)` у [[Postgres_Schema]] мотивує робітників фіксувати палету одразу після завершення роботи (див. [[Antifraud_Controls]]).
- **Спільний термінал:** прапорець **«Скидати після скану»** очищає активного робітника після кожної палети, щоб наступний працівник обов'язково відсканував свій бейдж.

## 3. 4 канали друку TSPL2-етикеток (`src/kpi-web/` + `KpiSystem.Api`)
У `tsplPrinter.ts` генеруються команди `TSPL2` (`SIZE`, `GAP`, `DIRECTION 1`, `CLS`, `TEXT`, `QRCODE`, `PRINT 1,1`) для розмірів `58×40 мм`, `50×30 мм`, `40×30 мм` із транслітерацією кирилиці в ASCII (щоб вбудовані шрифти термопринтера друкували без спотворень):
1. **Серверний Bluetooth Classic (RFCOMM / SPP_SDP):** `BluetoothTsplPrinterService` + ендпоінти `GET /api/printers/tspl/status` і `POST /api/printers/tspl/print` (Winsock2 `ws2_32.dll`, `AF_BTH`, `BTHPROTO_RFCOMM`, пауза `500 ms` на буфер). У UI керується окремим перемикачем **«Серверний BT (RFCOMM)»**, полем MAC-адреси (`localStorage` або `TsplPrinter:DefaultBluetoothMac`) і кнопкою **«Друк BT (Сервер)»** / **«Тест BT (Сервер)»**. Перевірено наживо на фізичному `TSPL2` Bluetooth-принтері.
2. **Web Bluetooth (BLE):** прямий друк із Chrome/Edge (`localhost`/`HTTPS`) по GATT-характеристикам пакетами по 100 байт.
3. **Web Serial (COM / USB-Serial):** прямий друк для Bluetooth Classic віртуальних COM-портів та USB-принтерів (`9600` бод).
4. **Браузерний друк (`@media print`) та `.tspl` файл:** універсальний fallback для будь-якої моделі.

## Зв'язки
- [[00_INDEX]]
- [[Identification_and_Pallets]]
- [[Antifraud_Controls]]
- [[Modules_and_Event_Flow]]
- [[Postgres_Schema]]
- [[Current_Status_and_Roadmap]]
