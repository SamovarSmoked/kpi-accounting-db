---
id: branch-dev-roles-and-kiosk-ux
type: git-branch
tags: [git-branch, git, kpi-system]
summary: "Гілка dev-roles-and-kiosk-ux: розділення ролей, RBAC + PinAuthRateLimiter, маршрути /kiosk /supervisor /admin /tv та SVG-аналітика ККД"
updated: 2026-12-24
---

# Гілка `dev-roles-and-kiosk-ux`

- **Базова точка:** відгалужена від `dev` (`21bf9ba`).
- **Стан:** локальна активна гілка (Шлях 1).
- **Призначення:** розділення ролей та прав доступу, спрощення UX робочого кіоску, виокремлення кабінетів і додавання погодинної аналітики ККД.

## Основний обсяг змін
1. **Рольова модель і сіди:** додано `employees.system_role` (`worker`, `supervisor`, `admin` + зарезервований read-only слот `director`), передзаповнені `SUP-001` (`supervisor`) та `ADM-001` (`admin`).
2. **Бекенд-RBAC і захист PIN:** розділено Supervisor PIN (`X-Supervisor-Pin` / `X-Role-Pin`, `KPI_SUPERVISOR_PIN`, default `1234`) і Admin PIN (`X-Admin-Pin` / `X-Role-Pin`, `KPI_ADMIN_PIN`, default `9999`), повернення `403 Forbidden` при ескалації прав та `PinAuthRateLimiter` (`429 Too Many Requests`, 5 невдалих спроб / 60 с).
3. **Розділені маршрути UI:**
   - `/kiosk` — ATM-термінал у 2 кроки без верхньої навігації, налаштування за Supervisor PIN, нормалізація `UKR→ENG`, глобальне перехоплення keyboard-wedge, без `datalist` палет, зрозумілі помилки, сенсорний stepper браку та aux overlay;
   - `/supervisor` — операційний кабінет цеху (зміна, aux-підтвердження, палети/QR, огляд і ККД без зарплат);
   - `/admin` — довідники, маршрути, робочі місця, працівники й ролі, принтер, прев'ю «Аналітика · Директор» із SVG-графіками та payroll;
   - `/tv` — read-only табло цеху.
4. **Аналітика зміни:** новий ендпоінт `GET /api/analytics/shift` (погодинні кошики сканів, загальний ККД, воронка палет, розріз за операціями).
5. **Оптимізації аудиту швидкодії (застосовано):** `LoadShiftContextAsync` + `Task.WhenAll`, SQL `GetPalletStatusSummaryAsync`, кешовані SHA-256 хеші у `RoleAuthHelper`, `PruneStaleKeys` у `PinAuthRateLimiter`, спільний хук `useTsplPrinter`, розділений `loadPayroll`/`hourlyRateRef`, `useCallback` у `App.tsx`, `useMemo` у `ShiftAnalyticsPanel`, фікси `/kiosk` і адаптивний `/tv`.
6. **Очищення основного графу:** видалено застарілі вузли (`Realtime_Sync`, `Strict_Route_and_Kiosk_Hardening`, `Roles_Kiosk_UX_and_Hybrid_Tracking_Plan`), актуалізовано базові нотатки та створено 4 чіткі гілки розвитку.
7. **Перевірки:** `63/63` unit-тестів, `20/20` `Testcontainers.PostgreSql`, QA-перевірка у браузері на `http://localhost:5000`.

## Запланована наступна гілка
- **Варіант Б — гібридний облік (партії + серійні одиниці):** таблиця `production_batches`, `products.tracking_mode` (`batch_container` | `serialized_unit`) та розширення `pallets` полями `unit_kind`, `batch_id`, `parent_pallet_id` без дублювання маршрутів, `scan_events` чи кешу зміни.

## Зв'язки
- [[Git_Evolution_Hub]]
- [[Branch_dev]]
