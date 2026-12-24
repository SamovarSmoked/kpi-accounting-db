---
id: index
title: "Карта контексту kpi-system (MOC)"
kind: moc
status: active
area: [governance]
updated: 2026-12-24
summary: "Головна точка входу context-vault v2: Progressive Disclosure, 37 атомарних нод та ізольований граф гілок"
tags:
  - kind/moc
  - status/active
  - area/governance
---

# `kpi-system` — Карта контексту (MOC)

Open-source облік виробітку й КПІ (.NET 10 + PostgreSQL 16 + React 18 SPA) для змінних типів робіт.

## Як читати (Progressive Disclosure)
1. На старті читай `00_INDEX.md`, [[RULES]] та [[Current_Status_and_Roadmap]].
2. Відкривай лише 1–2 атомарні нотатки, далі — 1 крок по посиланнях.
3. Не читай `05_Git_Evolution/` без запиту історії. Таблиці — у `Vault_Dashboard.base`.

## Правила та старт
- [[RULES|RULES.md]] — нуль коментарів, «що і чому», `P0/P1/P2`, ROI, валідатор.
- [[Current_Status_and_Roadmap]] — старт нового чату, 7 островів, `P0/P1/P2`.

## 01. Архітектура (`01_Architecture/`)
- [[Tech_Stack]] — стек .NET 10, PostgreSQL 16, Dapper, SignalR, React SPA, TSPL2.
- [[Backend_Modules_and_API]] — проєкти `KpiSystem.slnx`, Minimal API, RBAC і тести (`63` + `20`).
- [[Frontend_SPA_and_Views]] — 4 маршрути (`/kiosk`, `/supervisor`, `/admin`, `/tv`) і хуки.
- [[Scan_Event_Lifecycle]] — 6-кроковий потік QR-скану від кіоску до БД, RAM і SignalR.
- [[Policy_Extension_Architecture]] — 5 інтерфейсів політик, пресети, `CustomPolicyRegistration` і webhooks.

## 02. Дані та зберігання (`02_Data_and_Storage/`)
- [[Shift_Board_Cache]] — RAM-кеш зміни $O(1)$ під `ReaderWriterLockSlim`.
- [[Postgres_Tables_and_Model]] — 11 таблиць `db/01_init.sql`, ролі й seed-дані.
- [[Postgres_Triggers_Indexes_and_Queries]] — `UNIQUE`-індекси, route-aware тригер і SQL-агрегації.

## 03. Домен, КПІ та антифрод (`03_Domain_and_Antifraud/`)
- [[Pallet_Lifecycle_and_Routes]] — палети, `available_qty`, `product_routes`, `admin` перевипуск QR.
- [[Telemetry_and_Automation_Vision]] — 5 підходів ідентифікації та 4 рівні телеметрії (майбутнє).
- [[QR_Badges_and_TSPL_Printing]] — `KPIW:`, `/kiosk`, `UKR→ENG`, `30×20 мм` Bluetooth.
- [[Antifraud_Controls]] — матриця 10 векторів захисту (`7` реалізовано, `3` заплановано).
- [[KPI_Decomposition_and_Formulas]] — `EarnedHours` + Time-Box `15%` та інваріанти.

## 04. Статус, Ops і Roadmap (`04_Project_and_Delivery/`)
- [[DevOps_Backups_and_Runbook]] — запуск, CI, `auto-backup.ps1` (5 zip), `validate-vault.ps1`.
- [[Engineering_Invariants]] — 7 інваріантів коду й SQL.
- [[Known_Risks_and_Tech_Debt]] — 4 відкладені ризики перед prod і таблиця багів.
- [[OpenSource_and_Principles]] — open-source чистота без NDA.
- [[Branch_Next_Hybrid_Tracking_Option_B]] — партії + серійники в єдиній `pallets`.
- [[Branch_Next_Director_Analytics_and_Simulator]] — `/director` + `KpiSystem.Simulator`.
- [[Branch_Feature_Expansion_Ideas]] — політики, сторно, табель, простої, rework і адаптивний SPA.
- [[Branch_Future_Production_and_Integrations]] — HTTPS, `defect_return`, `station_id`, ERP Outbox.

## 06. Архітектурні рішення (`06_Decisions/`)
- [[ADR-001_TimeBox_ShiftRatio_15pct]] — чому `15%` зміни замість `60 хв`.
- [[ADR-002_Exclude_KpiWeight_From_Pay]] — чому `kpi_weight` не множить оплату.
- [[ADR-003_Hybrid_OptionB_Unified_Pallets]] — чому розширення `pallets` замість дублювання.
- [[ADR-004_Role_Split_And_Pin_RBAC]] — чому 4 маршрути й PIN RBAC замість OAuth.
- [[ADR-005_TechSpecialist_Policy_Extensibility]] — чому політики й `FactoryProfile` замість UI-перемикачів.

## 05. Ізольований граф Git-еволюції
Історія гілок лежить окремо у `05_Git_Evolution/Git_Evolution_Hub.md` (без wikilink для ізоляції графа).
