---
id: branch-current-roles-and-kiosk-ux
type: branch-active
tags: [branch-active, roles, kiosk-ux, kpi-system]
summary: "Поточна гілка dev-roles-and-kiosk-ux: 3 ролі + слот director, RBAC/rate-limit, ATM-кіоск /kiosk, /supervisor, /admin, /tv та оптимізації швидкодії"
updated: 2026-12-24
---

# Гілка (поточна): Ролі, ATM-кіоск і аналітика зміни (`dev-roles-and-kiosk-ux`)

## Що зроблено в цій гілці
- **Ролі в БД і домені:** `employees.system_role` (`worker`, `supervisor`, `admin`, резерв `director`), сіди `SUP-001` та `ADM-001`.
- **RBAC і захист від підбору PIN:**
  - `RoleAuthHelper.cs` (предзахешовані SHA-256 + `FixedTimeEquals`): майстер (`1234`, `KPI_SUPERVISOR_PIN`) vs адмін (`9999`, `KPI_ADMIN_PIN`), ескалація повертає `403 Forbidden`.
  - `PinAuthRateLimiter.cs`: `429 Too Many Requests` після 5 помилок за 60 с із автоочищенням старих ключів.
- **4 розділені екрани SPA:**
  - **`/kiosk`** — повноекранний режим «2 піки» без меню й `datalist`, `UKR→ENG` нормалізація, глобальне перехоплення сканера, кнопки «Є брак» та «Інша робота», налаштування дільниці під PIN майстра.
  - **`/supervisor`** — зміна, погодження доп. робіт, створення палет і друк QR `30×20 мм`, операційний ККД без зарплат.
  - **`/admin`** — прев'ю **«Аналітика · Директор»** (SVG-графіки), розрахунок оплати, конструктор виробів/маршрутів, робочі місця, персонал і ролі.
  - **`/tv`** — адаптивне публічне табло зміни (без обрізання `KPI коеф.` на `794px`).
- **Оптимізації швидкодії (за аудитом):**
  - Паралельні запити `Task.WhenAll` + спільний `LoadShiftContextAsync` + SQL-агрегація `GetPalletStatusSummaryAsync` (`COUNT(*) FILTER`) замість вичитки всіх палет.
  - Єдиний хук `useTsplPrinter` (виправлено `[serverBtMac]` refetch), розділено `loadPayroll`/`hourlyRateRef`, прибрано подвійний запит на «Оновити», `useCallback` для `RolePinGate`, `useMemo` в `ShiftAnalyticsPanel`.
- **Тестування:** `63/63` unit, `20/20` `Testcontainers.PostgreSql`, жива QA-перевірка у браузері на `http://localhost:5000`.

## Зв'язки
- [[Current_Status_and_Roadmap]]
- [[00_INDEX]]
- [[Modules_and_Event_Flow]]
- [[QR_Badges_and_TSPL_Printing]]
- [[Antifraud_Controls]]
- [[Branch_Next_Hybrid_Tracking_Option_B]]
