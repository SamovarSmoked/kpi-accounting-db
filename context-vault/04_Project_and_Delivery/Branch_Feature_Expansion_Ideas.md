---
id: branch-feature-expansion-ideas
title: "Гілка project_feature_expansion_ideas"
kind: roadmap
status: active
area: [backend, frontend, database]
updated: 2026-12-24
summary: "Підсумок Stage 1–5 розширення функцій (політики, цехові операції, SPA, QA 128/128, мануал) і злиття в main/dev"
tags:
  - kind/roadmap
  - status/active
  - area/backend
  - area/frontend
  - area/database
---

# Гілка `project_feature_expansion_ideas`

## Реалізовано та змерджено у `dev` і `main`
- **Stage 1 (Політики та профіль):** 5 інтерфейсів у `src/KpiSystem.Domain/Policies/`, пресети `StandardConveyor`, `LongBatchAssembly`, `SerializedQc`, `CustomPolicyRegistration`, read-only `GET /api/factory/profile` ([[Policy_Extension_Architecture]], [[ADR-005_TechSpecialist_Policy_Extensibility]]).
- **Stage 2 (Операції цеху, БД та інтеграції):**
  - Сторно скану (`reversal`/`rescan`, `uq_scan_events_single_reversal`, `POST /api/scans/{id}/reverse`).
  - Персональний табель (`employee_shift_attendance`, `check-in/out`), простої (`shop_downtime_logs`, Andon + SignalR), ремонт браку (`rework_queue`), часткові скани (`GoodQty`), причини браку (`DefectReasonCode`), `WebhookEventDispatcher`.
- **Stage 3 (Адаптивний SPA):** `/kiosk`, `/supervisor` та `/admin` (read-only профіль) адаптуються до `FactoryProfile`.
- **Stage 4 (Документація й QA):** `docs/FACTORY_CUSTOMIZATION_GUIDE.md`, `docs/USER_MANUAL.md`, застереження в `README.md`, синхронізація `context-vault/`.
- **Stage 5 (QA-прогін `128/128`):** додано 23 unit edge-case тести й 8 інтеграційних цехових сценаріїв (`Testcontainers.PostgreSql`); виправлено 2 реальні баги (автозакриття `pending` ремонту при сторно й включення працівників із чекіном у звіт/оплату навіть без сканів).

## Відкладені ідеї (майбутні гілки)
- **Замовлення клієнтів (`P1`):** багато товарів у замовленні, строго 1 товар у коробці, автоперевірка при пакуванні та переприв'язка у майстра.
- **Split-палети, Skill Matrix, Offline-черга кіоску, автокалібрування норм.**
- **Фільтрація простоїв по `workstation_type_id` і фіксація авторського права / ліцензії (`P2`).**

## Зв'язки
- [[00_INDEX]]
- [[Current_Status_and_Roadmap]]
- [[Policy_Extension_Architecture]]
- [[ADR-005_TechSpecialist_Policy_Extensibility]]
- [[Branch_Future_Production_and_Integrations]]
