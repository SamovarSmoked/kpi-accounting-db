---
id: tech-stack
title: "Технічний стек kpi-system"
kind: arch
status: active
area: [backend, frontend, database, devops]
updated: 2026-12-24
summary: "Стек технологій: .NET 10, PostgreSQL 16 (Docker), Dapper, SignalR, React 18 SPA, TSPL2 та Testcontainers"
tags:
  - kind/arch
  - status/active
  - area/backend
  - area/frontend
  - area/database
  - area/devops
---

# Технічний стек (`kpi-system`)

## Основні технології
| Шар | Технологія / Деталі | Призначення |
| :--- | :--- | :--- |
| **Бекенд** | C# / .NET 10 (LTS, `KpiSystem.slnx`) | Бізнес-логіка, `decimal` для точності кількостей, КПІ та фінансів |
| **Конкурентність** | `async/await`, `ReaderWriterLockSlim`, `Task.WhenAll` | Потокобезпечний RAM-кеш зміни та паралельні запити до PostgreSQL |
| **База даних** | PostgreSQL 16 у Docker, `Npgsql` + `Dapper` | Єдине джерело істини, `append-only` журнал, `JSONB` для правил |
| **Реалтайм API** | ASP.NET Core Minimal API + **SignalR** | REST-контракти, RBAC (`X-Supervisor-Pin` / `X-Admin-Pin`) та push у UI |
| **Фронтенд** | React 18 + TypeScript + Vite + Tailwind CSS (`src/kpi-web/`) | 4 маршрути (`/kiosk`, `/supervisor`, `/admin`, `/tv`), збірка у `wwwroot` |
| **Деплой** | Docker Compose (PostgreSQL 16) + Dockerfile; Caddy / Nginx (HTTPS reverse proxy — заплановано) | Локальний запуск і переносиме розгортання |
| **Друк** | `TSPL2` (Windows BT RFCOMM, Web BLE, Web Serial, `.tspl`) | Автодрук бейджів і палет (`30×20 мм` за замовчуванням) |
| **Тестування** | xUnit + **Testcontainers.PostgreSql** | Ізольовані unit (`63`) та integration (`20`) тести |
| **VCS** | Git (синхронізовані `main` і `dev`) | Атомарні коміти й окремі гілки для порівнянь |

## Принцип вибору інструментів
- Мінімум зовнішніх залежностей: `Dapper` і нативний SQL/тригери PostgreSQL ([[Postgres_Tables_and_Model]]) без важких зовнішніх рушіїв правил.
- Стан активної зміни тримається в [[Shift_Board_Cache]], живий UI синхронізується через SignalR ([[Backend_Modules_and_API]], [[Frontend_SPA_and_Views]]).

## Зв'язки
- [[00_INDEX]]
- [[Backend_Modules_and_API]]
- [[Frontend_SPA_and_Views]]
- [[Postgres_Tables_and_Model]]
- [[Shift_Board_Cache]]
- [[DevOps_Backups_and_Runbook]]
