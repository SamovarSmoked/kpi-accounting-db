---
id: current-status-and-roadmap
type: status
tags: [status, roadmap, kpi-system]
summary: "Головна карта поточного стану kpi-system та 4 виділених гілок розвитку: поточна (ролі/кіоск) + Варіант Б + Директор/Симулятор + Продакшн/ERP"
updated: 2026-12-24
---

# Поточний статус і Roadmap

**Поточний стан (2026-12-24):** завершено фундамент БД, розрахунку КПІ, жорстких індивідуальних техмаршрутів (`product_routes`), друку `TSPL2` `30×20 мм`, **розділення 3 ролей + слот `director`**, RBAC із rate-limit (`401`/`403`/`429`), спрощений ATM-кіоск `/kiosk`, SVG-аналітику ККД і перформанс-оптимізації на гілці **`dev-roles-and-kiosk-ux`**.

**Перевірка якості:** `63/63` unit-тестів, `20/20` інтеграційних тестів (`Testcontainers.PostgreSql`), `0` коментарів у коді й SQL, жива QA-перевірка у браузері на `http://localhost:5000`.

## Актуальна карта гілок розвитку
1. **Поточна (в роботі):** [[Branch_Current_Roles_and_Kiosk_UX]] — рольова модель (`worker` / `supervisor` / `admin` + резерв `director`), `/kiosk` / `/supervisor` / `/admin` / `/tv`, аналітика зміни та оптимізації швидкодії.
2. **Наступна (запланована):** [[Branch_Next_Hybrid_Tracking_Option_B]] — Варіант Б гібридного обліку (`production_batches`, `products.tracking_mode`, єдина таблиця `pallets` із `unit_kind`, `batch_id`, `parent_pallet_id`).
3. **Наступна (запланована):** [[Branch_Next_Director_Analytics_and_Simulator]] — окремий кабінет `/director` (read-only), Digital Twin / Chaos Simulator (`KpiSystem.Simulator`) і настільне тестування.
4. **Майбутня:** [[Branch_Future_Production_and_Integrations]] — `docker-compose.prod.yml` (Caddy + HTTPS), `defect_return`, `station_id`, `ITelemetryAdapter` та легкий Outbox для ERP.

## Зв'язки
- [[00_INDEX]]
- [[RULES]]
- [[Tech_Stack]]
- [[Modules_and_Event_Flow]]
- [[Postgres_Schema]]
- [[Antifraud_Controls]]
- [[KPI_Decomposition_and_Formulas]]
- [[Identification_and_Pallets]]
- [[QR_Badges_and_TSPL_Printing]]
- [[Branch_Current_Roles_and_Kiosk_UX]]
- [[Branch_Next_Hybrid_Tracking_Option_B]]
- [[Branch_Next_Director_Analytics_and_Simulator]]
- [[Branch_Future_Production_and_Integrations]]
