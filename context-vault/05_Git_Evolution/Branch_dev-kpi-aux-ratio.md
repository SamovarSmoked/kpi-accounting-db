---
id: branch-dev-kpi-aux-ratio
type: git-branch
tags: [git-branch, git, kpi-system]
summary: "Гілка dev-kpi-aux-ratio: політика Time-Box 15%, React Web UI, QR-бейджі та Bluetooth TSPL (HEAD 485c348, злита в dev/main)"
updated: 2026-12-23
---

# Гілка `dev-kpi-aux-ratio`

- **Статус:** `dev-kpi-aux-ratio` і `origin/dev-kpi-aux-ratio` синхронізовані на коміті `485c348` (2026-12-22); **fast-forward злита** у `dev` та `main` (2026-12-23).
- **Точка відгалуження:** `f4ad6fc` (плюс merge з `dev` `b80decd`).
- **Роль:** переможець порівняння Time-Box і база для веб-інтерфейсу, QR-токенів і друку етикеток.

## Повний список комітів гілки (після `f4ad6fc`)
1. `2486fa2` — `Added features for shift ratio 15 percent auxiliary timebox policy` (`ShiftRatioTimeBoxPolicy`: 72 хв для 8-год зміни, 108 хв для 12-год).
2. `c3aae0e` — `Merge branch 'dev' into dev-kpi-aux-ratio` (підтягнуто `b80decd`).
3. `1a24e5b` — `Added features for worker qr generator and bluetooth hardware roadmap`.
4. `e048814` — `Added features for initial react web ui and spa integration` (`src/kpi-web/` + multi-stage `Dockerfile` + GitHub Actions CI).
5. `6b67ac1` — `Added features for employee qr token generation and regeneration` (`KPIW:<BADGE>:<12HEX>`).
6. `3fcbe37` — `Added features for qr code generator tspl printer sync and two beep terminal`.
7. `8e98ebd` — `Added features for server bluetooth rfcomm tspl printer endpoint and ui toggle` (перевірено на фізичному `TSPL2` Bluetooth-принтері).
8. `485c348` — `Added features for qr badges and tspl printing obsidian vault documentation`.

## Подальший розвиток
- Від цієї гілки створено [[Branch_dev-antifraud-strict-route]] для закриття дірок безпеки, знайдених під час аудиту коду.

## Зв'язки
- [[Git_Evolution_Hub]]
- [[Branch_dev]]
- [[Branch_dev-kpi-aux-fixed-60m]]
- [[Branch_dev-antifraud-strict-route]]
