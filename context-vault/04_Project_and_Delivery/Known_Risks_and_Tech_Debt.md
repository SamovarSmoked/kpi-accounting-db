---
id: known-risks-and-tech-debt
title: "Відомі ризики, техборг і баги"
kind: ops
status: active
area: [devops, rbac, antifraud]
updated: 2026-12-24
summary: "Живий реєстр 4 відкладених ризиків/техборгу перед продакшном та таблиця відкритих runtime-багів"
tags:
  - kind/ops
  - status/active
  - area/devops
  - area/rbac
  - area/antifraud
---

# Відомі ризики, техборг і баги

## Відкладені ризики та техборг (не баги MVP)
| ID | Рівень | Зона | Опис ризику | Цільове закриття |
| :--- | :--- | :--- | :--- | :--- |
| `RISK-01` | Високий (prod) | RBAC | Dev-дефолтні PIN (`1234` / `9999`) у конфігу | Обов'язкові змінні середовища у `docker-compose.prod.yml` ([[Branch_Future_Production_and_Integrations]]) |
| `RISK-02` | Середній | Аудит | Спільний PIN майстра не показує, **хто саме** схвалив задачу | Персональний вхід майстра (логін/бейдж + PIN) |
| `RISK-03` | Середній | Мережа | Немає HTTPS reverse proxy; `PinAuthRateLimiter` потребує довіреного `X-Forwarded-For` за Caddy/Nginx | Налаштування reverse proxy + forwarded headers (`P2`) |
| `RISK-04` | Низький | Бекап чатів | `antigravity-chat-sync` не синхронізує чати `kpi-system` (останній синк `2026-12-15`) | За потреби — додати фільтр/зірочки в конфіг синку |

## Відкриті runtime-баги
| ID | Статус | Модуль | Опис | Рішення |
| :--- | :--- | :--- | :--- | :--- |
| — | — | — | *Відкритих багів не зафіксовано* | — |

## Зв'язки
- [[00_INDEX]]
- [[Engineering_Invariants]]
- [[DevOps_Backups_and_Runbook]]
- [[Current_Status_and_Roadmap]]
- [[Branch_Future_Production_and_Integrations]]
