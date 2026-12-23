---
id: branch-dev-product-routes
type: git-branch
tags: [git-branch, git, kpi-system]
summary: "Гілка dev-product-routes: типи робочих місць, індивідуальні техмаршрути виробів та конструктор маршрутів у кабінеті майстра"
updated: 2026-12-23
---

# Гілка `dev-product-routes`

- **Статус:** синхронізована з `origin/dev-product-routes` і **fast-forward злита** у [[Branch_dev]] (2026-12-23).
- **Точка відгалуження:** `eb53759` ([[Branch_dev-antifraud-strict-route]]).
- **Роль:** розширення системи індивідуальними лінійними маршрутами для кожного виробу та довідником типів робочих місць, без втрати жорсткого антифрод-контролю.

## Що реалізовано на гілці
1. **Схема БД і домен (`b9f6d61`):**
   таблиці `workstation_types` і `product_routes`, прив'язка `operations.workstation_type_id`, оновлений тригер `fn_handle_pallet_stage_transition()`, чистий валідатор `ProductRouteValidator` і 6 юніт-тестів.
2. **Репозиторій, API й тести (`c6cbfe8`):**
   `RecordPalletScanAtomicAsync` із перевіркою власного маршруту виробу (і fallback на базовий `operations`), ендпоінти `/api/workstation-types`, `/api/products`, `/api/products/routes`, `/api/products/{id}/route` під захистом `X-Supervisor-Pin`, інтеграційні тести для кастомного маршруту з новою операцією `OP-LASER` / `WS-LASER`.
3. **React UI (`622a631`):**
   вкладка **«Виріб і маршрут»** (конструктор із готових і кастомних операцій, `↑`/`↓`/`×`), вкладка **«Робочі місця»**, вибір типу робочого місця у формі операції та фільтр типу робочого місця в кіоск-терміналі.
4. **Оновлення Obsidian (`c42985e`):**
   додано розділ про `dev-product-routes` у підгілку основного графа та цей вузол в окремому графі еволюції GitHub.
5. **Компактний пресет `TSPL2` `30×20 мм` (`036208c`):**
   додано `30x20` (`widthMm: 30`, `heightMm: 20`, компактна розкладка) і встановлено за замовчуванням у `SupervisorCabinetView`.
6. **Локальний автобекап (`.agents/`) і злиття в `dev` (2026-12-23):**
   зафіксовано хук автобекапу (`hooks.json`, `auto-backup.ps1`) та виконано fast-forward злиття у `dev`.

## Результати перевірок
- **React UI (`src/kpi-web`):** `tsc --noEmit`, `tsc -b`, `vite build` — **успішно**.
- **.NET 10 Release build:** `KpiSystem.slnx` — **0 попереджень, 0 помилок**.
- **UnitTests (Release):** **54 / 54 пройдено**.
- **Живий тест на реальній БД PostgreSQL 16 + Bluetooth `TSPL2` + телефон:** етикетки `30×20 мм` (`EMP-101`, `EMP-102`, `PLT-GPU-0001`, `PLT-GPU-0002`) надруковані рівно, скани `OP-PCB` збережено в `scan_events`, повторні скани (`DUPLICATE_SCAN`) і обхід маршруту (`ROUTE_VIOLATION`) заблоковані.

## Зв'язки
- [[Git_Evolution_Hub]]
- [[Branch_dev-antifraud-strict-route]]
- [[Branch_dev]]
