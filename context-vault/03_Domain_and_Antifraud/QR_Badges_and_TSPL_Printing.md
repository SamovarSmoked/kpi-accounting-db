---
id: qr-badges-and-tspl-printing
title: "QR-бейджі, ATM-кіоск і TSPL-друк"
kind: domain
status: active
area: [hardware, frontend, rbac]
updated: 2026-12-24
summary: "Токени KPIW, спрощений ATM-кіоск /kiosk («2 піки»), UKR->ENG та TSPL2-друк 30×20 мм"
aliases: [TSPL2, RFCOMM, KPIW]
tags:
  - kind/domain
  - status/active
  - area/hardware
  - area/frontend
  - area/rbac
---

# QR-бейджі працівників, кіоск і TSPL-друк

## 1. Персональний QR-токен (`WorkerQrTokenGenerator`)
- **Формат:** `KPIW:<BADGE>:<12HEX>` (криптостійка генерація через `RandomNumberGenerator.GetHexString`).
- **Захист витоку:** публічні `GET /api/employees` та `GET /api/employees/resolve` повертають `PublicEmployeeDto` **без** `qrToken`; SignalR `ScanRecorded` транслює лише `BadgeCode`.
- **Перевипуск (відкликання):** `POST /api/employees/{id}/regenerate-qr` (доступно лише `admin`) миттєво робить старий бейдж недійсним.

## 2. Спрощений ATM-кіоск `/kiosk` (`KioskTerminalView.tsx`)
- **Принцип «банкомат»:** немає верхнього меню, `<select>` робітників, `datalist` палет чи технічних кодів.
- **Стан 1 (Очікування):** підказка **«ВІДСКАНУЙТЕ ВАШ БЕЙДЖ»**.
- **Стан 2 (30 с сесія):** привітання, зроблені штуки й темп у %, поле **«ВІДСКАНУЙТЕ ПАЛЕТУ»** і 2 кнопки (**«Є брак»** `- / +` та **«Інша робота»**).
- **Сканер:** глобальне перехоплення keyboard-wedge, автонормалізація `UKR→ENG` (`scannerInput.ts`), звук і людські помилки.
- **Налаштування дільниці:** сховані за іконкою шестерні під PIN майстра (`KPI_SUPERVISOR_PIN`, dev-дефолт `1234`).

## 3. TSPL2-друк етикеток (`useTsplPrinter.ts` + `BluetoothTsplPrinterService`)
- **Формат за замовчуванням:** **`30×20 мм`** (перевірено на Bluetooth-принтері `66:32:03:25:46:FC`), також є `40×30`, `50×30`, `58×40`.
- **Безпека:** санітизація TSPL-рядків (видалення керівних символів, `"` → `'`), таймаути Winsock `5000 мс` і ліміт `8192` символи.
- **4 канали:** Windows BT Classic (`RFCOMM`), Web Bluetooth (`BLE`), Web Serial (`COM/USB`), браузерний друк / `.tspl`.

## Зв'язки
- [[00_INDEX]]
- [[Pallet_Lifecycle_and_Routes]]
- [[Antifraud_Controls]]
- [[Frontend_SPA_and_Views]]
- [[DevOps_Backups_and_Runbook]]
