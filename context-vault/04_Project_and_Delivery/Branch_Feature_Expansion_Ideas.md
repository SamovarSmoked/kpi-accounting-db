---
id: branch-feature-expansion-ideas
title: "Гілка project_feature_expansion_ideas"
kind: roadmap
status: active
area: [backend, frontend, database]
updated: 2026-12-24
summary: "Підсумок Stage 1–4 розширення функцій (політики, цехові операції, адаптивний SPA) та подальші ідеї"
tags:
  - kind/roadmap
  - status/active
  - area/backend
  - area/frontend
  - area/database
---

# Гілка `project_feature_expansion_ideas`

## Реалізовано
- **Stage 1 (Політики та профіль):** 5 інтерфейсів у `src/KpiSystem.Domain/Policies/`, пресети `StandardConveyor`, `LongBatchAssembly`, `SerializedQc`, `CustomPolicyRegistration`, read-only `GET /api/factory/profile` ([[Policy_Extension_Architecture]], [[ADR-005_TechSpecialist_Policy_Extensibility]]).
- **Stage 2 (Операції цеху, БД та інтеграції):**
  - Сторнування скану (`event_type = 'reversal'`, індекс `uq_scan_events_single_reversal`, `POST /api/scans/{id}/reverse`).
  - Персональний табель (`employee_shift_attendance`, `check-in/out`).
  - Простої цеху (`shop_downtime_logs`, Andon-події через SignalR).
  - Черга доопрацювання браку (`rework_queue`, статуси `pending`/`reworked`/`scrapped`).
  - Часткові скани палет (`GoodQty`), коди причин браку (`DefectReasonCode`).
  - `WebhookEventDispatcher` (`Webhooks:Endpoints`, `3 с` таймаут).
- **Stage 3 (Адаптивний SPA):** `/kiosk`, `/supervisor` та `/admin` читають `FactoryProfile` й показують лише активні можливості (профіль у `/admin` — лише для читання).
- **Stage 4 (Документація й QA):** `docs/FACTORY_CUSTOMIZATION_GUIDE.md` і синхронізація `context-vault/`.

## Відкладені ідеї (майбутні гілки)
- **Split-палети:** поділ фізичної палети на дочірні QR із успадкуванням маршруту.
- **Skill Matrix:** матриця допусків працівників до операцій і рівнів складності.
- **Offline-черга кіоску:** локальна буферизація сканів при короткій втраті мережі.
- **Автокалібрування норм:** статистична підказка перегляду `norm_time` за фактичними сканами.

## Зв'язки
- [[00_INDEX]]
- [[Current_Status_and_Roadmap]]
- [[Policy_Extension_Architecture]]
- [[ADR-005_TechSpecialist_Policy_Extensibility]]
- [[Branch_Future_Production_and_Integrations]]
