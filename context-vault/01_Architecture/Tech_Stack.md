---
id: tech-stack
type: architecture
tags: [architecture, stack, kpi-system]
summary: "Стек технологій: .NET 10, PostgreSQL 16 (Docker), Dapper, SignalR, React+TS+Vite+Tailwind SPA, Caddy/Nginx та Testcontainers"
updated: 2026-12-22
---

# Технічний стек (`kpi-system`)

## Основні технології
| Шар | Технологія / Деталі | Призначення |
| :--- | :--- | :--- |
| **Бекенд** | C# / .NET 10 (SDK `10.0.405` LTS, `KpiSystem.slnx`) | Бізнес-логіка, `decimal` для точності кількостей і фінансів |
| **Конкурентність** | `async/await`, `ConcurrentDictionary`, `System.Threading.Channels`, `BackgroundService` / Hangfire | Реалтайм-кеш зміни, черга подій, фонові воркери |
| **База даних** | PostgreSQL 16 у Docker (`29.10.1`, Compose `v5.8.1`), `Npgsql` + `Dapper` | Єдине джерело істини, `append-only` журнал, `JSONB` для правил |
| **Реалтайм API** | ASP.NET Core Minimal API + **SignalR** (WebSockets) | REST-контракти (OpenAPI/Swagger) та миттєве push-оновлення через WebSockets |
| **Фронтенд (UI)** | **React + TypeScript + Vite + Tailwind CSS (SPA)** (`src/kpi-web/`) | 3 робочі екрани (Термінал робітника, TV-табло, Кабінет майстра); збирається в статику всередину `KpiSystem.Api` (Node.js лише на етапі build) |
| **Деплой (Turnkey)** | **Docker Compose + Caddy / Nginx** (HTTPS reverse proxy) | Готовий до запуску на будь-якому сервері з .NET 10 / PostgreSQL 16 / Docker без прив'язки до хмарного провайдера |
| **Формули КПІ** | **NCalc** / **DynamicExpresso** / **Microsoft RulesEngine** | Виконання версіонованих формул із `JSONB` без перезапуску коду |
| **Тестування** | xUnit + **Testcontainers.PostgreSql** | Ізольовані unit- та integration-тести |
| **VCS** | Git `2.56.1.windows.2` (поточна гілка розробки `dev`) | Версіонування коду |

## Принцип вибору інструментів
- Мінімум зовнішніх залежностей на старті (MVP через `Dapper` + нативний SQL/тригери PostgreSQL у [[Postgres_Schema]]).
- Внутрішній стан тримається в [[Shift_Board_Cache]], а міжпроцесна асинхронність будується на [[Realtime_Sync]].

## Зв'язки
- [[00_INDEX]]
- [[Modules_and_Event_Flow]]
- [[Realtime_Sync]]
- [[Postgres_Schema]]
- [[Shift_Board_Cache]]
- [[KPI_Decomposition_and_Formulas]]
