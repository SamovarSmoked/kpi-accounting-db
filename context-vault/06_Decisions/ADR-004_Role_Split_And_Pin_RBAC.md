---
id: adr-004-role-split-and-pin-rbac
title: "ADR-004: Розділення 4 маршрутів і PIN RBAC"
kind: adr
status: active
area: [rbac, frontend, backend]
updated: 2026-12-24
summary: "Чому для MVP цеху обрано 4 окремі екрани та SHA-256 PIN RBAC із rate-limit замість OAuth"
tags:
  - kind/adr
  - status/active
  - area/rbac
  - area/frontend
  - area/backend
---

# ADR-004: Розділення 4 маршрутів і PIN-авторизація RBAC

## Контекст
Єдиний інтерфейс для робітників, майстрів і адміна створював ризик помилкових кліків, перевантаження UX та ескалації прав на спільному терміналі.

## Рішення
- 4 окремі маршрути SPA: `/kiosk`, `/supervisor`, `/admin`, `/tv` + `employees.system_role` (`worker | supervisor | admin | director`).
- Перевірка PIN через SHA-256 + `FixedTimeEquals` (`401`/`403`) та `PinAuthRateLimiter` (`429` після 5 невдач / 60 с).

## Відхилена альтернатива
- Повноцінна OAuth/JWT система з паролями для кожного працівника: надмірне тертя для цехового MVP.

## Наслідки
- Миттєвий UX «2 піки» на кіоску й чітка ізоляція зарплатних даних; персональний аудит майстра відкладено до prod-деплою ([[Known_Risks_and_Tech_Debt]]).

## Зв'язки
- [[00_INDEX]]
- [[Backend_Modules_and_API]]
- [[Frontend_SPA_and_Views]]
- [[Known_Risks_and_Tech_Debt]]
- [[Current_Status_and_Roadmap]]
