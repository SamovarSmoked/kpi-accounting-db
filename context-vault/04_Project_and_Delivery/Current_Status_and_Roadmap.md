---
id: current-status-and-roadmap
title: "Поточний статус і Roadmap"
kind: moc
status: active
area: [governance, kpi]
updated: 2026-12-24
summary: "Єдина стартова точка нового чату: злитий зріз main/dev (128/128 тестів), 7 островів і P0/P1/P2"
tags:
  - kind/moc
  - status/active
  - area/governance
  - area/kpi
---

# Поточний статус і Roadmap (старт нового чату)

**Стан (2026-12-24):** гілку `project_feature_expansion_ideas` завершено, перевірено на живому PostgreSQL та злито в `dev` і `main` на GitHub ([[Branch_Feature_Expansion_Ideas]]). Додано `docs/USER_MANUAL.md`, `docs/FACTORY_CUSTOMIZATION_GUIDE.md` і застереження у `README.md` (активна розробка, AI-assisted, моделювання через ШІ).
**Якість:** `128/128` тестів (`95/95` unit + `33/33` `Testcontainers.PostgreSql`), `npm run build` OK, `0` коментарів у коді й SQL, `validate-vault.ps1` контролює Obsidian-базу.

## 7 вертикальних островів (`docs/kpi_divide_and_conquer_plan.html`)
1. **Ядро БД, RAM-кеш, КПІ та політики** — **готово (100%)** ([[Policy_Extension_Architecture]]).
2. **Залізні маршрути і QR/TSPL** — **готово (100%)**.
3. **Ролі, RBAC, ATM-кіоск, сторно/Andon/Rework** — **95%** (фінальний живий прогін `/kiosk` із телефону).
4. **Варіант Б: замовлення клієнтів + партії/серійники** — [[Branch_Next_Hybrid_Tracking_Option_B]] (`P1`).
5. **Директор `/director` + `KpiSystem.Simulator`** — [[Branch_Next_Director_Analytics_and_Simulator]] (`P1/P2`).
6–7. **Розширений антифрод + продакшн-деплой і ERP** — [[Branch_Future_Production_and_Integrations]].

## Найближчі пріоритети (`P0 / P1 / P2`)
- **`P0` (опційно):** живий UX-прогін `/kiosk` і `/supervisor` із фізичного телефону (`UKR→ENG`, 30 с таймер, брак, сторно, Andon).
- **`P1` (наступний новий чат):** **Замовлення клієнтів** (`customer_orders`, `customer_order_items`, `pallets.order_id` — багато товарів у замовленні, строго 1 вид у коробці, автоперевірка при пакуванні через `IScanRulePolicy`, переприв'язка у майстра) як перший крок [[Branch_Next_Hybrid_Tracking_Option_B]].
- **`P2` (перед продом):** фільтрація простоїв по `workstation_type_id`, персональний вхід майстра, `docker-compose.prod.yml` (`HTTPS`, бойові PIN) і фіксація ліцензії / авторського права ([[Known_Risks_and_Tech_Debt]]).

## Зв'язки
- [[00_INDEX]]
- [[RULES]]
- [[DevOps_Backups_and_Runbook]]
- [[Known_Risks_and_Tech_Debt]]
- [[Branch_Next_Hybrid_Tracking_Option_B]]
- [[Branch_Next_Director_Analytics_and_Simulator]]
- [[Branch_Feature_Expansion_Ideas]]
- [[Branch_Future_Production_and_Integrations]]
- [[Policy_Extension_Architecture]]
- [[ADR-001_TimeBox_ShiftRatio_15pct]]
- [[ADR-003_Hybrid_OptionB_Unified_Pallets]]
- [[ADR-004_Role_Split_And_Pin_RBAC]]
- [[ADR-005_TechSpecialist_Policy_Extensibility]]
