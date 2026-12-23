---
id: branch-dev-kpi-aux-fixed-60m
type: git-branch
tags: [git-branch, git, kpi-system]
summary: "Гілка dev-kpi-aux-fixed-60m: альтернативний варіант Time-Box із фіксованим лімітом 60 хвилин (HEAD 671e70a)"
updated: 2026-12-23
---

# Гілка `dev-kpi-aux-fixed-60m`

- **Статус:** `dev-kpi-aux-fixed-60m` і `origin/dev-kpi-aux-fixed-60m` синхронізовані на коміті `671e70a` (2026-12-22).
- **Точка відгалуження:** `f4ad6fc` (завершення Фази 1 КПІ на `dev`).
- **Роль:** гілка-експеримент для порівняння альтернативної політики автопідтвердження допоміжних задач.

## Унікальні зміни
- `671e70a` — `Added features for fixed 60 minute auxiliary timebox policy` (режим `FixedMinutesTimeBoxPolicy` із жорстким порогом `60 хв` незалежно від тривалості зміни — 8 або 12 год).

## Чому не злита в `dev`/`main`
- Відстає від [[Branch_dev-kpi-aux-ratio]] на всю веб-частину (`src/kpi-web/`), генерацію `qr_token`, TSPL/Bluetooth-друк, оновлену CI/Docker конфігурацію та антифрод-гартування.
- Залишена як довідковий архів на випадок, якщо бізнес обере фіксовану політику 60 хв (тоді її можна увімкнути конфігом `AuxiliaryTimeBox:Mode = "fixed_minutes"` без відкату гілки).

## Зв'язки
- [[Git_Evolution_Hub]]
- [[Branch_dev]]
- [[Branch_dev-kpi-aux-ratio]]
