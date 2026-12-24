---
id: index
type: moc
tags: [moc, kpi-system]
summary: "Головна карта контексту kpi-system — єдина точка входу для економії токенів"
updated: 2026-12-24
---

# `kpi-system` — Карта контексту (MOC)

Open-source система виробничого обліку та розрахунку КПІ в реальному часі (C# / .NET 10 + PostgreSQL 16 + React 18 SPA).
**Головна мета:** максимально гнучка та автоматизована система обліку й КПІ для виробництв, де робітники постійно змінюють тип робіт протягом зміни.

## Як читати цю базу (Progressive Disclosure)
1. Спочатку читай **тільки** `00_INDEX.md` та [[RULES|RULES.md]].
2. Відкривай лише 1–2 нотатки, які прямо стосуються поточної задачі, і за потреби переходь на 1 крок по `[[зв'язках]]`.
3. Не читай [[Dev_Log]] без прямого запиту історії.

## Правила роботи
- [[RULES|Правила проєкту та AI-агента]] — код без коментарів, коміти `Added features for ...`, відповіді з варіантами/ROI-оцінкою та економія токенів.

## 01. Архітектура (`01_Architecture/`)
- [[Tech_Stack|Технічний стек]] — .NET 10, PostgreSQL 16, Dapper, SignalR, React SPA, TSPL2, `Testcontainers`.
- [[Modules_and_Event_Flow|Модулі, потік події та SignalR]] — структура коду, RBAC, 6-кроковий потік QR-скану та SignalR.

## 02. Дані та зберігання (`02_Data_and_Storage/`)
- [[Shift_Board_Cache|RAM-кеш зміни (вкладена хеш-таблиця)]] — `ReaderWriterLockSlim`, `TryApplyScan`, $O(1)$ лічильники.
- [[Postgres_Schema|Схема PostgreSQL та тригери]] — 11 таблиць, `system_role`, `product_routes`, `available_qty`, аналітичні SQL.

## 03. Домен, КПІ та антифрод (`03_Domain_and_Antifraud/`)
- [[Identification_and_Pallets|Ідентифікація та QR-палети]] — 5 підходів групової ідентифікації та 4 рівні автоматизації.
- [[QR_Badges_and_TSPL_Printing|QR-бейджі, кіоск і TSPL-друк]] — `KPIW:`, `/kiosk` «2 піки», `UKR→ENG`, `30×20 мм` Bluetooth.
- [[Antifraud_Controls|Антифрод і чесний облік]] — актуальна матриця 10 векторів захисту (7 реалізовано, 3 заплановано).
- [[KPI_Decomposition_and_Formulas|Декомпозиція КПІ та формули]] — `EarnedHours` + `Time-Box 15%`, без фармінгу через `kpi_weight`.

## 04. Гілки розвитку (Поточна та майбутні) (`04_Project_and_Delivery/`)
- [[Current_Status_and_Roadmap|Поточний статус і Roadmap]] — центральна точка актуального стану й карти гілок.
- [[Branch_Current_Roles_and_Kiosk_UX|Поточна гілка: ролі, ATM-кіоск і аналітика зміни]] — `dev-roles-and-kiosk-ux`.
- [[Branch_Next_Hybrid_Tracking_Option_B|Наступна гілка: Варіант Б (партії + серійники)]] — `production_batches` + `unit_kind`.
- [[Branch_Next_Director_Analytics_and_Simulator|Наступна гілка: кабінет Директора та Симулятор цеху]] — `/director` + `KpiSystem.Simulator`.
- [[Branch_Future_Production_and_Integrations|Майбутня гілка: продакшн-деплой, антифрод і ERP]] — Caddy/HTTPS, `defect_return`, `station_id`, телеметрія.
- [[OpenSource_and_Principles|Open-Source та принципи]] — юридична чистота без NDA.
- [[Technical_Nuances_and_Bugs|Технічні нюанси та інваріанти]] — паралелізм, БД → RAM, `COUNT(*)::int`, `Testcontainers`.
- [[Dev_Log|Журнал змін (Dev Log)]] — історичний лог; відкривати **лише** при запиті хронології.

## 05. Окремий граф GitHub-гілок та еволюції
Окремий ізольований граф історії гілок і еволюції проєкту зберігається у `05_Git_Evolution/Git_Evolution_Hub.md` (навмисно без wikilink, щоб у Obsidian Graph View відображався окремим графом).
