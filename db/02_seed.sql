INSERT INTO products (sku, name, unit_cost, sale_price) VALUES
    ('GPU-RX-600', 'NovaForce RX 600 8GB',  210.00, 349.00),
    ('GPU-RX-700', 'NovaForce RX 700 12GB', 340.00, 549.00),
    ('GPU-RX-800', 'NovaForce RX 800 16GB', 520.00, 849.00);

INSERT INTO shifts (shift_order, name, started_at, ended_at, is_active) VALUES
    (1, 'Зміна 1 (Денна 08:00–16:00)',   '2026-12-17 08:00:00+02', NULL, TRUE),
    (2, 'Зміна 2 (Вечірня 16:00–00:00)', '2026-12-17 16:00:00+02', NULL, FALSE);

INSERT INTO employees (full_name, badge_code, default_shift_id, role_title) VALUES
    ('Олександр Коваленко', 'EMP-101', 1, 'Монтажник SMT'),
    ('Дмитро Бондаренко',   'EMP-102', 1, 'Монтажник SMT'),
    ('Ірина Мельник',       'EMP-103', 1, 'Збиральник СО'),
    ('Сергій Шевченко',     'EMP-104', 1, 'Збиральник СО'),
    ('Наталія Ткаченко',    'EMP-105', 1, 'Інженер тестування'),
    ('Максим Кравченко',    'EMP-106', 1, 'Інженер тестування'),
    ('Олена Савченко',      'EMP-107', 1, 'Пакувальник'),
    ('Андрій Поліщук',      'EMP-108', 1, 'Логіст / Відвантаження'),
    ('Віктор Лисенко',      'EMP-201', 2, 'Монтажник SMT'),
    ('Тетяна Мороз',        'EMP-202', 2, 'Монтажник SMT'),
    ('Артем Руденко',       'EMP-203', 2, 'Збиральник СО'),
    ('Юлія Павленко',       'EMP-204', 2, 'Збиральник СО'),
    ('Роман Марченко',      'EMP-205', 2, 'Інженер тестування'),
    ('Марина Кузьменко',    'EMP-206', 2, 'Інженер тестування'),
    ('Денис Сидоренко',     'EMP-207', 2, 'Пакувальник'),
    ('Катерина Захаренко',  'EMP-208', 2, 'Логіст / Відвантаження');

INSERT INTO employees (full_name, badge_code, default_shift_id, role_title, system_role) VALUES
    ('Олег Самойленко', 'SUP-001', 1, 'Майстер зміни', 'supervisor'),
    ('Ігор Кравчук',    'ADM-001', 1, 'Адміністратор системи', 'admin');

INSERT INTO workstation_types (code, name) VALUES
    ('WS-SMT',  'Лінія SMT-монтажу'),
    ('WS-ASM',  'Дільниця механічної збірки'),
    ('WS-TEST', 'Стенд прошивки та тестування'),
    ('WS-PACK', 'Стіл пакування та пломбування'),
    ('WS-SHIP', 'Зона відвантаження');

INSERT INTO operations (code, name, sequence_order, norm_per_hour, kpi_weight, workstation_type_id, is_packing, is_final_sale, rules_json) VALUES
    ('OP-PCB',   'Монтаж плати (SMT)',           10, 20.00, 1.300, 1, FALSE, FALSE, '{"min_seconds_between_scans": 15}'),
    ('OP-COOL',  'Збірка охолодження і корпусу', 20, 25.00, 1.150, 2, FALSE, FALSE, '{"min_seconds_between_scans": 10}'),
    ('OP-FLASH', 'Прошивка BIOS і стрес-тест',   30, 18.00, 1.400, 3, FALSE, FALSE, '{"min_seconds_between_scans": 20}'),
    ('OP-PACK',  'Пакування та пломбування',     40, 40.00, 1.000, 4, TRUE,  FALSE, '{"min_seconds_between_scans": 5}'),
    ('OP-SOLD',  'ПРОДАНО (Відвантаження)',      50, 60.00, 1.000, 5, FALSE, TRUE,  '{"requires_packed": true}');

INSERT INTO pallets (qr_code, product_id, planned_qty, status)
SELECT
    'PLT-GPU-' || LPAD(pallet_number::text, 4, '0'),
    CASE
        WHEN pallet_number <= 10 THEN 1
        WHEN pallet_number <= 20 THEN 2
        ELSE 3
    END,
    CASE
        WHEN pallet_number <= 10 THEN 20
        WHEN pallet_number <= 20 THEN 15
        ELSE 10
    END,
    'in_production'
FROM generate_series(1, 30) AS pallet_number;

INSERT INTO auxiliary_task_catalog (code, name, is_micro_task, fixed_minutes, requires_approval) VALUES
    ('AUX-TRAY',  'Прийом та розкладання тари',   TRUE,  10.00, FALSE),
    ('AUX-SETUP', 'Переналагодження робочої лінії', TRUE,  15.00, FALSE),
    ('AUX-CLEAN', 'Прибирання робочого місця',      FALSE,  0.00, FALSE),
    ('AUX-HELP',  'Допомога інженеру / дрібний ремонт', FALSE, 0.00, FALSE);
