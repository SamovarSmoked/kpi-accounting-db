---
id: qr-badges-and-tspl-printing
type: domain
tags: [domain, qr, tspl, bluetooth, antifraud, kpi-system]
summary: "Персональні QR-токени KPIW, спрощений ATM-кіоск /kiosk («2 піки»), нормалізація UKR->ENG та TSPL2-друк 30×20 мм"
updated: 2026-12-24
---

# QR-бейджі працівників, кіоск і TSPL-друк

## 1. Персональний QR-токен (`WorkerQrTokenGenerator`)
- **Формат:** `KPIW:<BADGE>:<12HEX>` (криптостійка генерація через `RandomNumberGenerator.GetHexString`).
- **Захист витоку:** публічні `GET /api/employees` та `GET /api/employees/resolve` повертають `PublicEmployeeDto` **без** `qrToken`; SignalR `ScanRecorded` транслює лише `BadgeCode`.
- **Перевипуск (відкликання):** `POST /api/employees/{id}/regenerate-qr` (доступно лише `admin`) миттєво робить старий бейдж недійсним.

## 2. Спрощений ATM-кіоск `/kiosk` (`KioskTerminalView.tsx`)
- **Принцип «банкомат»:** немає верхнього меню, немає `<select>` робітників, немає `datalist` палет, технічні коди сховані.
- **Стан 1 (Очікування):** велика підказка **«ВІДСКАНУЙТЕ ВАШ БЕЙДЖ»**.
- **Стан 2 (30 с сесія):** привітання, зроблені штуки й темп у %, велике поле **«ВІДСКАНУЙТЕ ПАЛЕТУ»** і лише 2 сенсорні кнопки (**«Є брак»** `- / +` та **«Інша робота»**).
- **Сканер без проблем:** глобальне перехоплення keyboard-wedge подій, автонормалізація розкладки `UKR→ENG` (`scannerInput.ts`), звуковий фідбек і людські пояснення помилок.
- **Налаштування дільниці:** сховані за іконкою шестерні під PIN майстра (`1234` / `KPI_SUPERVISOR_PIN`).

## 3. TSPL2-друк етикеток (`useTsplPrinter.ts` + `tsplPrinter.ts` + `BluetoothTsplPrinterService`)
- **Формат за замовчуванням:** компактний **`30×20 мм`** (перевірено на фізичному Bluetooth-принтері `66:32:03:25:46:FC`), також доступні `40×30`, `50×30`, `58×40`.
- **Безпека:** санітизація TSPL-рядків (видалення керівних символів і заміна `"` на `'`), таймаути Winsock `5000 мс` і ліміт розміру `8192` символи.
- **4 канали:** Windows Bluetooth Classic (`RFCOMM`), Web Bluetooth (`BLE`), Web Serial (`COM/USB`), браузерний друк / `.tspl`.

## Зв'язки
- [[00_INDEX]]
- [[Identification_and_Pallets]]
- [[Antifraud_Controls]]
- [[Modules_and_Event_Flow]]
- [[Postgres_Schema]]
- [[Branch_Current_Roles_and_Kiosk_UX]]
