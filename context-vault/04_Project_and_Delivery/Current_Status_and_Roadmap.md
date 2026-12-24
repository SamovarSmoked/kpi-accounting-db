---
id: current-status-and-roadmap
title: "Поточний статус і Roadmap"
kind: moc
status: active
area: [governance, kpi]
updated: 2026-12-24
summary: "Єдина стартова точка нового чату: поточний зріз main/dev, 7 островів розвитку та пріоритети P0/P1/P2"
tags:
  - kind/moc
  - status/active
  - area/governance
  - area/kpi
---

# Поточний статус і Roadmap (старт нового чату)

**Стан (2026-12-24):** `dev`, `main` і `dev-roles-and-kiosk-ux` синхронізовані локально (готові до `git push origin`); у робочій гілці `project_feature_expansion_ideas` завершено Stage 1–4 розширення політик, цехових операцій, адаптивного SPA й посібника ([[Branch_Feature_Expansion_Ideas]]).
**Якість:** `72/72` unit-тестів, `npm run build` OK (`Testcontainers.PostgreSql` потребує запущеного Docker для нового інтеграційного прогону), `0` коментарів у коді й SQL, `validate-vault.ps1` контролює Obsidian-базу.

## 7 вертикальних островів (`docs/kpi_divide_and_conquer_plan.html`)
1. **Ядро БД, RAM-кеш і КПІ** — **готово (100%)**.
2. **Залізні маршрути і QR/TSPL** — **готово (100%)**.
3. **Ролі, RBAC, ATM-кіоск і ККД-аналітика** — **95%** (фінальний живий прогін `/kiosk` із телефону).
4. **Варіант Б: партії + серійники** — [[Branch_Next_Hybrid_Tracking_Option_B]] (`P1`).
5. **Директор `/director` + `KpiSystem.Simulator`** — [[Branch_Next_Director_Analytics_and_Simulator]] (`P1/P2`).
6–7. **Розширений антифрод + продакшн-деплой і ERP** — [[Branch_Future_Production_and_Integrations]].

## Найближчі пріоритети (`P0 / P1 / P2`)
- **`P0` (зараз):** живий UX-прогін `/kiosk` із телефону (`UKR→ENG`, 30 с таймер, брак `- / +`) + `git push origin main dev dev-roles-and-kiosk-ux` ([[DevOps_Backups_and_Runbook]]).
- **`P1` (далі):** вибір першої гілки наступної хвилі — Варіант Б (бізнес-ROI) або `KpiSystem.Simulator` (інженерний ROI перевірки КПІ/антифроду).
- **`P2` (фон):** конкурентні тести `/api/analytics/shift`, санітизація TSPL і `X-Forwarded-For` для `PinAuthRateLimiter` ([[Known_Risks_and_Tech_Debt]]).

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
