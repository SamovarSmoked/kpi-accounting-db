---
id: tech-stack
type: architecture
tags: [architecture, stack, kpi-system]
summary: "Стек технологій: .NET 10, PostgreSQL 16 (Docker), Dapper, SignalR, React+TS+Vite+Tailwind SPA, Caddy/Nginx та Testcontainers"
updated: 2026-12-24
---

# Технічний стек (`kpi-system`)

## Основні технології
| Шар | Технологія / Деталі | Призначення |
| :--- | :--- | :--- |
| **Бекенд** | C# / .NET 10 (LTS, `KpiSystem.slnx`) | Бізнес-логіка, `decimal` для точності кількостей, КПІ та фінансів |
| **Конкурентність** | `async/await`, `ReaderWriterLockSlim`, `Task.WhenAll` | Потокобезпечний RAM-кеш зміни та паралельні запити до PostgreSQL |
| **База даних** | PostgreSQL 16 у Docker, `Npgsql` + `Dapper` | Єдине джерело істини, `append-only` журнал, `JSONB` для правил операцій |
| **Реалтайм API** | ASP.NET Core Minimal API + **SignalR** (WebSockets) | REST-контракти, RBAC (`X-Supervisor-Pin` / `X-Admin-Pin`) та миттєве оновлення екранів |
| **Фронтенд (UI)** | **React + TypeScript + Vite + Tailwind CSS (SPA)** (`src/kpi-web/`) | 4 розділені маршрути (`/kiosk`, `/supervisor`, `/admin`, `/tv`); збирається в `src/KpiSystem.Api/wwwroot` |
| **Деплой (Turnkey)** | **Docker Compose + Caddy / Nginx** (HTTPS reverse proxy) | Переносиме розгортання на будь-якому сервері з Docker |
| **Друк і периферія** | `TSPL2` (Windows Bluetooth RFCOMM, Web Bluetooth BLE, Web Serial, `.tspl`) | Автодрук бейджів працівників та етикеток палет (`30×20 мм` за замовчуванням) |
| **Тестування** | xUnit + **Testcontainers.PostgreSql** | Ізольовані unit- (`63`) та integration-тести (`20`) |
| **VCS** | Git (поточна гілка `dev-roles-and-kiosk-ux`) | Атомарні коміти та ізольовані гілки під альтернативні підходи |

## Принцип вибору інструментів
- Мінімум зовнішніх залежностей: `Dapper` + нативний SQL/тригери PostgreSQL у [[Postgres_Schema]], без важких зовнішніх рушіїв правил чи оркестраторів.
- Внутрішній стан зміни тримається в [[Shift_Board_Cache]], а жива синхронізація UI працює напряму через SignalR (див. [[Modules_and_Event_Flow]]).

## Зв'язки
- [[00_INDEX]]
- [[Modules_and_Event_Flow]]
- [[Postgres_Schema]]
- [[Shift_Board_Cache]]
- [[KPI_Decomposition_and_Formulas]]
- [[QR_Badges_and_TSPL_Printing]]
