-- ============================================================================
-- KPI System MVP — Initial PostgreSQL Schema (GPU Manufacturing + Sales)
-- ============================================================================

-- 1. Products (моделі відеокарт, собівартість та ціна продажу)
CREATE TABLE products (
    id          SERIAL PRIMARY KEY,
    sku         VARCHAR(64)    UNIQUE NOT NULL,
    name        TEXT           NOT NULL,
    unit_cost   NUMERIC(12, 2) NOT NULL CHECK (unit_cost >= 0),
    sale_price  NUMERIC(12, 2) NOT NULL CHECK (sale_price >= 0),
    is_active   BOOLEAN        NOT NULL DEFAULT TRUE,
    created_at  TIMESTAMPTZ    NOT NULL DEFAULT NOW()
);

-- 2. Shifts (зміни, що працюють по порядку)
CREATE TABLE shifts (
    id          SERIAL PRIMARY KEY,
    shift_order INT         NOT NULL,
    name        TEXT        NOT NULL,
    started_at  TIMESTAMPTZ NOT NULL,
    ended_at    TIMESTAMPTZ,
    is_active   BOOLEAN     NOT NULL DEFAULT FALSE
);

-- 3. Employees (робітники, прив'язані до своєї зміни)
CREATE TABLE employees (
    id               SERIAL PRIMARY KEY,
    full_name        TEXT        NOT NULL,
    badge_code       VARCHAR(64) UNIQUE NOT NULL,
    default_shift_id INT         REFERENCES shifts(id),
    role_title       TEXT        NOT NULL DEFAULT 'Оператор',
    is_active        BOOLEAN     NOT NULL DEFAULT TRUE,
    created_at       TIMESTAMPTZ NOT NULL DEFAULT NOW()
);

-- 4. Operations (робочий цикл + можливість додавати нові операції в реальному часі)
CREATE TABLE operations (
    id             SERIAL PRIMARY KEY,
    code           VARCHAR(64)    UNIQUE NOT NULL,
    name           TEXT           NOT NULL,
    sequence_order INT            NOT NULL DEFAULT 100,
    norm_per_hour  NUMERIC(10, 2) NOT NULL CHECK (norm_per_hour > 0),
    kpi_weight     NUMERIC(6, 3)  NOT NULL DEFAULT 1.000,
    is_packing     BOOLEAN        NOT NULL DEFAULT FALSE,
    is_final_sale  BOOLEAN        NOT NULL DEFAULT FALSE,
    rules_json     JSONB          NOT NULL DEFAULT '{}'::jsonb,
    version        INT            NOT NULL DEFAULT 1,
    is_active      BOOLEAN        NOT NULL DEFAULT TRUE,
    created_at     TIMESTAMPTZ    NOT NULL DEFAULT NOW()
);

-- 5. Pallets (палети з QR-кодами)
CREATE TABLE pallets (
    id           SERIAL PRIMARY KEY,
    qr_code      VARCHAR(128)   UNIQUE NOT NULL,
    product_id   INT            NOT NULL REFERENCES products(id),
    planned_qty  NUMERIC(12, 2) NOT NULL CHECK (planned_qty > 0),
    status       VARCHAR(32)    NOT NULL DEFAULT 'in_production'
                 CHECK (status IN ('in_production', 'packed', 'sold', 'scrapped')),
    created_at   TIMESTAMPTZ    NOT NULL DEFAULT NOW(),
    updated_at   TIMESTAMPTZ    NOT NULL DEFAULT NOW()
);

-- 6. Scan Events (append-only журнал усіх виробничих подій та продажів)
CREATE TABLE scan_events (
    id           BIGSERIAL PRIMARY KEY,
    shift_id     INT            NOT NULL REFERENCES shifts(id),
    employee_id  INT            NOT NULL REFERENCES employees(id),
    operation_id INT            NOT NULL REFERENCES operations(id),
    pallet_id    INT            NOT NULL REFERENCES pallets(id),
    good_qty     NUMERIC(12, 2) NOT NULL CHECK (good_qty >= 0),
    defect_qty   NUMERIC(12, 2) NOT NULL DEFAULT 0 CHECK (defect_qty >= 0),
    event_type   VARCHAR(32)    NOT NULL DEFAULT 'scan'
                 CHECK (event_type IN ('scan', 'correction')),
    scanned_at   TIMESTAMPTZ    NOT NULL DEFAULT NOW()
);

-- Анти-дубль: одну палету не можна двічі провести по одній і тій самій операції
CREATE UNIQUE INDEX uq_scan_pallet_operation
    ON scan_events (pallet_id, operation_id)
    WHERE event_type = 'scan';

-- Швидкий прогрів вкладеної хеш-таблиці (PersonId -> OperationId -> Stats) за зміну
CREATE INDEX idx_scan_events_shift_emp_op
    ON scan_events (shift_id, employee_id, operation_id);

-- 7. Sales Ledger (автоматичний облік продажів, виручки та прибутку після етапу ПРОДАНО)
CREATE TABLE sales_ledger (
    id            BIGSERIAL PRIMARY KEY,
    scan_event_id BIGINT         UNIQUE NOT NULL REFERENCES scan_events(id),
    pallet_id     INT            UNIQUE NOT NULL REFERENCES pallets(id),
    product_id    INT            NOT NULL REFERENCES products(id),
    shift_id      INT            NOT NULL REFERENCES shifts(id),
    sold_qty      NUMERIC(12, 2) NOT NULL CHECK (sold_qty > 0),
    unit_cost     NUMERIC(12, 2) NOT NULL,
    unit_price    NUMERIC(12, 2) NOT NULL,
    revenue       NUMERIC(14, 2) GENERATED ALWAYS AS (sold_qty * unit_price) STORED,
    profit        NUMERIC(14, 2) GENERATED ALWAYS AS (sold_qty * (unit_price - unit_cost)) STORED,
    sold_at       TIMESTAMPTZ    NOT NULL DEFAULT NOW()
);

-- ============================================================================
-- Автоматизація переходів: Пакування -> packed, ПРОДАНО -> sold + sales_ledger
-- ============================================================================
CREATE OR REPLACE FUNCTION fn_handle_pallet_stage_transition()
RETURNS TRIGGER AS $$
DECLARE
    v_is_packing    BOOLEAN;
    v_is_final_sale BOOLEAN;
    v_product_id    INT;
    v_unit_cost     NUMERIC(12, 2);
    v_sale_price    NUMERIC(12, 2);
BEGIN
    IF NEW.event_type <> 'scan' THEN
        RETURN NEW;
    END IF;

    SELECT is_packing, is_final_sale
      INTO v_is_packing, v_is_final_sale
      FROM operations
     WHERE id = NEW.operation_id;

    -- Якщо пройдено етап пакування -> палета готова до продажу
    IF v_is_packing THEN
        UPDATE pallets
           SET status = 'packed',
               updated_at = NOW()
         WHERE id = NEW.pallet_id
           AND status = 'in_production';
    END IF;

    -- Якщо пройдено фінальний етап ПРОДАНО -> оновлюємо статус і фіксуємо заробіток
    IF v_is_final_sale THEN
        SELECT p.product_id, pr.unit_cost, pr.sale_price
          INTO v_product_id, v_unit_cost, v_sale_price
          FROM pallets p
          JOIN products pr ON pr.id = p.product_id
         WHERE p.id = NEW.pallet_id;

        UPDATE pallets
           SET status = 'sold',
               updated_at = NOW()
         WHERE id = NEW.pallet_id;

        IF NEW.good_qty > 0 THEN
            INSERT INTO sales_ledger (
                scan_event_id, pallet_id, product_id, shift_id,
                sold_qty, unit_cost, unit_price, sold_at
            ) VALUES (
                NEW.id, NEW.pallet_id, v_product_id, NEW.shift_id,
                NEW.good_qty, v_unit_cost, v_sale_price, NEW.scanned_at
            );
        END IF;
    END IF;

    RETURN NEW;
END;
$$ LANGUAGE plpgsql;

CREATE TRIGGER trg_scan_events_stage_transition
    AFTER INSERT ON scan_events
    FOR EACH ROW
    EXECUTE FUNCTION fn_handle_pallet_stage_transition();
