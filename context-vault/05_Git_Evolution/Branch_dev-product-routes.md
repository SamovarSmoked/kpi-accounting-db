---
id: branch-dev-product-routes
type: git-branch
tags: [git-branch, git, kpi-system]
summary: "Гілка dev-product-routes: типи робочих місць, індивідуальні техмаршрути виробів та конструктор маршрутів у кабінеті майстра"
updated: 2026-12-23
---

# Гілка `dev-product-routes`

- **Статус:** поточна активна **локальна** гілка (ще не запушена в `origin`).
- **Точка відгалуження:** `eb53759` ([[Branch_dev-antifraud-strict-route]]).
- **Роль:** розширення системи індивідуальними лінійними маршрутами для кожного виробу та довідником типів робочих місць, без втрати жорсткого антифрод-контролю.

## Що реалізовано на гілці
1. **Схема БД і домен (`b9f6d61`):**
   таблиці `workstation_types` і `product_routes`, прив'язка `operations.workstation_type_id`, оновлений тригер `fn_handle_pallet_stage_transition()`, чистий валідатор `ProductRouteValidator` і 6 юніт-тестів.
2. **Репозиторій, API й тести (`c6cbfe8`):**
   `RecordPalletScanAtomicAsync` із перевіркою власного маршруту виробу (і fallback на базовий `operations`), ендпоінти `/api/workstation-types`, `/api/products`, `/api/products/routes`, `/api/products/{id}/route` під захистом `X-Supervisor-Pin`, інтеграційні тести для кастомного маршруту з новою операцією `OP-LASER` / `WS-LASER`.
3. **React UI:**
   вкладка **«Виріб і маршрут»** (конструктор із готових і кастомних операцій, `↑`/`↓`/`×`), вкладка **«Робочі місця»**, вибір типу робочого місця у формі операції та фільтр типу робочого місця в кіоск-терміналі.
4. **Оновлення Obsidian:**
   додано розділ про `dev-product-routes` у підгілку основного графа та цей вузол в окремому графі еволюції GitHub.

## Зв'язки
- [[Git_Evolution_Hub]]
- [[Branch_dev-antifraud-strict-route]]
