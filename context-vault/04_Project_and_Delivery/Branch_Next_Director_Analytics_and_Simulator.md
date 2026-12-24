---
id: branch-next-director-analytics-and-simulator
title: "Roadmap: Директор /director і Симулятор цеху"
kind: roadmap
status: planned
area: [kpi, frontend, antifraud]
updated: 2026-12-24
summary: "Запланована гілка: read-only кабінет /director, KpiSystem.Simulator та детектор аномалій"
tags:
  - kind/roadmap
  - status/planned
  - area/kpi
  - area/frontend
  - area/antifraud
---

# Гілка (наступна): Кабінет Директора та Симулятор цеху

## 1. 4-та роль — Директор (`/director`, read-only)
- Окремий екран на базі зарезервованої ролі `director` у `employees.system_role` (`KPI_DIRECTOR_PIN` або персональний вхід).
- Мультизмінні тренди ККД, якості та простоїв.
- План-факт партій (після [[Branch_Next_Hybrid_Tracking_Option_B]]).
- Виручка, прибуток і фонд оплати праці за період (без прав редагування довідників).

## 2. Цифровий двійник цеху (`KpiSystem.Simulator`)
Консольний інструмент, що проганяє через реальний API прискорену 8-годинну зміну (`60×` — за 8 хв) із 10–30 віртуальними робітниками 4 архетипів:
- **новачок** (нижчий темп, більше браку);
- **профі** (стабільно вище норми);
- **універсал** (змінює 3 операції за зміну);
- **фродер** (спам, обхід маршруту, зависання на підсобних роботах, дубль-скани).

## 3. Детектор аномалій і фізичні прогони
- Виявлення підозрілого батчингу в кінці зміни та сплесків браку.
- Періодичний 15-хвилинний прогін із реальними етикетками `30×20 мм` і телефоном.

## Зв'язки
- [[Current_Status_and_Roadmap]]
- [[00_INDEX]]
- [[Antifraud_Controls]]
- [[Branch_Next_Hybrid_Tracking_Option_B]]
- [[Branch_Future_Production_and_Integrations]]
