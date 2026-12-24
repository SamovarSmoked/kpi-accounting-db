---
id: frontend-spa-and-views
title: "Фронтенд SPA та маршрути (React 18)"
kind: arch
status: active
area: [frontend, rbac]
updated: 2026-12-24
summary: "React 18 + TypeScript + Vite + Tailwind SPA з 4 розділеними маршрутами та спільними хуками"
tags:
  - kind/arch
  - status/active
  - area/frontend
  - area/rbac
---

# Фронтенд SPA та маршрути (`src/kpi-web/`)

Веб-інтерфейс побудовано на **React 18 + TypeScript + Vite + Tailwind CSS**. Продакшн-збірка потрапляє в `src/KpiSystem.Api/wwwroot` та віддається бекендом.

## 4 розділені маршрути
| Маршрут | Компонент | Роль | Призначення |
| :--- | :--- | :--- | :--- |
| `/kiosk` | `KioskTerminalView.tsx` | Робітник | Повноекранний ATM-режим «2 піки» без верхнього меню та `datalist` |
| `/supervisor` | `SupervisorView.tsx` | Майстер | Операційна зміна, підтвердження доп. задач, палети, друк QR, ККД без зарплат |
| `/admin` | `AdminView.tsx` | Адмін | Прев'ю «Аналітика · Директор» (`ShiftAnalyticsPanel.tsx`), оплата, маршрути, робочі місця, персонал і ролі |
| `/tv` | `ShopBoardView.tsx` | Публічний | Адаптивне TV-табло показників цеху (без обрізання на `794px`) |

## Спільні модулі та оптимізації
- **Хуки:** `useTsplPrinter.ts` (єдине підключення принтера), `useAppRoute.ts`, `useKpiHub.ts` (SignalR із дебаунсом `150 мс`).
- **Компоненти:** `RoleHeaderBar.tsx`, `RolePinGate.tsx` (захищений вхід за PIN), `TsplPrinterControls.tsx`, `QrLabelModal.tsx`.
- **Утиліти:** `scannerInput.ts` (глобальне перехоплення keyboard-wedge і `UKR→ENG`), `qrTargets.ts`, `tsplPrinter.ts`.
- **Перформанс:** `useMemo` для SVG-графіків в `ShiftAnalyticsPanel.tsx`, `useCallback` для колбеків `RolePinGate`, розділені `loadPayroll`/`hourlyRateRef` і відсутність подвійного запиту на «Оновити».

## Зв'язки
- [[00_INDEX]]
- [[Backend_Modules_and_API]]
- [[QR_Badges_and_TSPL_Printing]]
- [[Scan_Event_Lifecycle]]
- [[ADR-004_Role_Split_And_Pin_RBAC]]
