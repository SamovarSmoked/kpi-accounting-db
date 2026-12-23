---
id: branch-dev
type: git-branch
tags: [git-branch, git, kpi-system]
summary: "Гілка dev: інтеграційна гілка розробки (HEAD 485c348, CI green)"
updated: 2026-12-23
---

# Гілка `dev`

- **Статус:** `dev` і `origin/dev` синхронізовані на актуальній збірці після fast-forward злиття [[Branch_dev-product-routes]] (2026-12-23).
- **Попередній успішний CI на `485c348`:** run `51325653281` — `success`.
- **Попередні успішні CI-прогони:** `51004318021` (`b80decd`, 2026-12-22), `50086169653` (`193c4fb`, 2026-12-17).
- **Роль:** основна інтеграційна гілка, куди зливаються завершені функціональні гілки перед `main`.

## Основні етапи в історії `dev`
1. `1d69454` — .NET 10 Domain, `ShiftBoardCache`, CLI, UnitTests.
2. `607d2f9` — PostgreSQL Dapper repository, `KpiEngineService`, Testcontainers integration tests.
3. `8ad14c2` → `f208b64` — Obsidian context vault, чистий код без коментарів.
4. `024bc87` → `193c4fb` — `PaceLimiter`, Minimal API + SignalR, симулятор цеху (20 × 500), Dockerfile та GitHub Actions CI.
5. `7867b92` → `b80decd` — 5-фазний план, Фаза 1 КПІ (`EarnedHours`, `auxiliary_tasks`, `operation_version`) і оновлення бази знань.
6. Fast-forward до `485c348` — перенесено результати [[Branch_dev-kpi-aux-ratio]] (Time-Box 15%, React UI, QR-бейджі, Bluetooth TSPL).
7. Fast-forward злиття [[Branch_dev-antifraud-strict-route]] та [[Branch_dev-product-routes]] (2026-12-23) — суворий маршрут, типи робочих місць, маршрути виробів, кіоск «2 піки», PIN майстра, компактний друк `30×20 мм` і `.agents/` автобекап.

## Зв'язки
- [[Git_Evolution_Hub]]
- [[Branch_main]]
- [[Branch_dev-kpi-aux-ratio]]
- [[Branch_dev-kpi-aux-fixed-60m]]
- [[Branch_dev-antifraud-strict-route]]
- [[Branch_dev-product-routes]]
