---
id: policy-extension-architecture
title: "Архітектура розширення через політики"
kind: arch
status: active
area: [backend, kpi]
updated: 2026-12-24
summary: "Stable Kernel + 5 інтерфейсів політик + FactoryPresets + CustomPolicyRegistration + webhook-події"
tags:
  - kind/arch
  - status/active
  - area/backend
  - area/kpi
---

# Архітектура розширення через політики

`kpi-system` відокремлює стабільне ядро (`scan_events`, `pallets`, [[Shift_Board_Cache]], SignalR, RBAC) від змінних правил підприємства через типізовані C#-політики у `src/KpiSystem.Domain/Policies/`.

## 5 інтерфейсів політик
- **`IKpiPayPolicy`** (`standard`, `progressive_tier`) — коефіцієнт КПІ та оплата зміни (`decimal`).
- **`IShiftTimePolicy`** (`global_shift`, `personal_attendance`) — глобальний відлік зміни або персональний `check-in/out`.
- **`IDefectDispositionPolicy`** (`scrap_only`, `rework_queue`) — списання браку або черга доопрацювання та вимога коду причини.
- **`IPalletFlowPolicy`** (`single_scan`, `partial_batch`) — повне або часткове закриття палети з залишком.
- **`IScanRulePolicy`** (`standard`) — валідація активності, кількостей і причини браку перед записом скану.

## Пресети, реєстрація та профіль
- **`FactoryPresets`** містить 3 готові профілі: `StandardConveyor`, `LongBatchAssembly`, `SerializedQc`; перевизначення читається з `KPI_FACTORY_PRESET` (пріоритет) або `FactoryProfile:*` у `appsettings.json`.
- **`FactoryPolicyRegistry`** реєструє вбудовані політики та викликає `CustomPolicyRegistration.Register(this)` з `Policies/Custom/` для розширень технічного спеціаліста.
- Невідомий ключ політики зупиняє старт API (`fail-fast`). Активний стан віддається лише для читання через **`GET /api/factory/profile`**.

## Доменні події (`IDomainEventDispatcher`)
- Якщо `Webhooks:Endpoints` непорожній, API підключає **`WebhookEventDispatcher`** (`POST` JSON, таймаут `3 с`, помилка доставки логується без блокування цеху); інакше працює `NoOpDomainEventDispatcher`.
- Події: `ScanRecorded`, `ScanReversed`, `DowntimeStarted`, `DowntimeStopped`.

## Посібник
Практичний рецепт додавання політики — у `docs/FACTORY_CUSTOMIZATION_GUIDE.md`.

## Зв'язки
- [[00_INDEX]]
- [[Backend_Modules_and_API]]
- [[ADR-005_TechSpecialist_Policy_Extensibility]]
- [[Branch_Feature_Expansion_Ideas]]
- [[Current_Status_and_Roadmap]]
