CREATE TABLE products (
    id          SERIAL PRIMARY KEY,
    sku         VARCHAR(64)    UNIQUE NOT NULL,
    name        TEXT           NOT NULL,
    unit_cost   NUMERIC(12, 2) NOT NULL CHECK (unit_cost >= 0),
    sale_price  NUMERIC(12, 2) NOT NULL CHECK (sale_price >= 0),
    is_active   BOOLEAN        NOT NULL DEFAULT TRUE,
    created_at  TIMESTAMPTZ    NOT NULL DEFAULT NOW()
);

CREATE TABLE shifts (
    id          SERIAL PRIMARY KEY,
    shift_order INT         NOT NULL,
    name        TEXT        NOT NULL,
    started_at  TIMESTAMPTZ NOT NULL,
    ended_at    TIMESTAMPTZ,
    is_active   BOOLEAN     NOT NULL DEFAULT FALSE
);

CREATE UNIQUE INDEX uq_shifts_single_active
    ON shifts (is_active)
    WHERE is_active = TRUE;

CREATE TABLE employees (
    id               SERIAL PRIMARY KEY,
    full_name        TEXT         NOT NULL,
    badge_code       VARCHAR(64)  UNIQUE NOT NULL,
    qr_token         VARCHAR(128) UNIQUE NOT NULL DEFAULT ('KPIW:' || UPPER(SUBSTRING(MD5(RANDOM()::TEXT || CLOCK_TIMESTAMP()::TEXT) FROM 1 FOR 12))),
    default_shift_id INT          REFERENCES shifts(id),
    role_title       TEXT         NOT NULL DEFAULT 'Оператор',
    system_role      VARCHAR(32)  NOT NULL DEFAULT 'worker'
                     CHECK (system_role IN ('worker', 'supervisor', 'admin', 'director')),
    is_active        BOOLEAN      NOT NULL DEFAULT TRUE,
    created_at       TIMESTAMPTZ  NOT NULL DEFAULT NOW()
);

CREATE TABLE workstation_types (
    id         SERIAL PRIMARY KEY,
    code       VARCHAR(64) UNIQUE NOT NULL,
    name       TEXT        NOT NULL,
    is_active  BOOLEAN     NOT NULL DEFAULT TRUE,
    created_at TIMESTAMPTZ NOT NULL DEFAULT NOW()
);

CREATE TABLE operations (
    id                  SERIAL PRIMARY KEY,
    code                VARCHAR(64)    UNIQUE NOT NULL,
    name                TEXT           NOT NULL,
    sequence_order      INT            NOT NULL DEFAULT 100 CHECK (sequence_order > 0),
    norm_per_hour       NUMERIC(10, 2) NOT NULL CHECK (norm_per_hour > 0),
    kpi_weight          NUMERIC(6, 3)  NOT NULL DEFAULT 1.000 CHECK (kpi_weight > 0),
    workstation_type_id INT            REFERENCES workstation_types(id),
    is_packing          BOOLEAN        NOT NULL DEFAULT FALSE,
    is_final_sale       BOOLEAN        NOT NULL DEFAULT FALSE,
    rules_json          JSONB          NOT NULL DEFAULT '{}'::jsonb,
    version             INT            NOT NULL DEFAULT 1,
    is_active           BOOLEAN        NOT NULL DEFAULT TRUE,
    created_at          TIMESTAMPTZ    NOT NULL DEFAULT NOW()
);

CREATE UNIQUE INDEX uq_operations_active_sequence
    ON operations (sequence_order)
    WHERE is_active = TRUE;

CREATE TABLE product_routes (
    id           SERIAL PRIMARY KEY,
    product_id   INT NOT NULL REFERENCES products(id) ON DELETE CASCADE,
    operation_id INT NOT NULL REFERENCES operations(id),
    step_order   INT NOT NULL CHECK (step_order > 0),
    UNIQUE (product_id, operation_id),
    UNIQUE (product_id, step_order)
);

CREATE INDEX idx_product_routes_product_step
    ON product_routes (product_id, step_order);

CREATE TABLE pallets (
    id                   SERIAL PRIMARY KEY,
    qr_code              VARCHAR(128)   UNIQUE NOT NULL,
    product_id           INT            NOT NULL REFERENCES products(id),
    planned_qty          NUMERIC(12, 2) NOT NULL CHECK (planned_qty > 0),
    available_qty        NUMERIC(12, 2) NOT NULL CHECK (available_qty >= 0),
    last_completed_order INT            NOT NULL DEFAULT 0 CHECK (last_completed_order >= 0),
    status               VARCHAR(32)    NOT NULL DEFAULT 'in_production'
                         CHECK (status IN ('in_production', 'packed', 'sold', 'scrapped')),
    created_at           TIMESTAMPTZ    NOT NULL DEFAULT NOW(),
    updated_at           TIMESTAMPTZ    NOT NULL DEFAULT NOW()
);

CREATE OR REPLACE FUNCTION fn_init_pallet_available_qty()
RETURNS TRIGGER AS $$
BEGIN
    IF NEW.available_qty IS NULL THEN
        NEW.available_qty := NEW.planned_qty;
    END IF;
    RETURN NEW;
END;
$$ LANGUAGE plpgsql;

CREATE TRIGGER trg_pallets_init_available_qty
    BEFORE INSERT ON pallets
    FOR EACH ROW
    EXECUTE FUNCTION fn_init_pallet_available_qty();

CREATE TABLE scan_events (
    id           BIGSERIAL PRIMARY KEY,
    shift_id     INT            NOT NULL REFERENCES shifts(id),
    employee_id  INT            NOT NULL REFERENCES employees(id),
    operation_id INT            NOT NULL REFERENCES operations(id),
    pallet_id         INT            NOT NULL REFERENCES pallets(id),
    operation_version INT            NOT NULL DEFAULT 1,
    good_qty          NUMERIC(12, 2) NOT NULL CHECK (good_qty >= 0),
    defect_qty   NUMERIC(12, 2) NOT NULL DEFAULT 0 CHECK (defect_qty >= 0),
    event_type        VARCHAR(32)    NOT NULL DEFAULT 'scan'
                      CHECK (event_type IN ('scan', 'partial_scan', 'rescan', 'correction', 'reversal', 'rework_return')),
    reversed_event_id BIGINT         REFERENCES scan_events(id),
    reason_code       VARCHAR(64),
    actor_name        TEXT,
    scanned_at        TIMESTAMPTZ    NOT NULL DEFAULT NOW()
);

CREATE UNIQUE INDEX uq_scan_pallet_operation
    ON scan_events (pallet_id, operation_id)
    WHERE event_type = 'scan';

CREATE UNIQUE INDEX uq_scan_events_single_reversal
    ON scan_events (reversed_event_id)
    WHERE event_type = 'reversal' AND reversed_event_id IS NOT NULL;

CREATE INDEX idx_scan_events_shift_emp_op
    ON scan_events (shift_id, employee_id, operation_id);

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

CREATE OR REPLACE FUNCTION fn_handle_pallet_stage_transition()
RETURNS TRIGGER AS $$
DECLARE
    v_sequence_order   INT;
    v_route_step_order INT;
    v_is_packing       BOOLEAN;
    v_is_final_sale    BOOLEAN;
    v_product_id       INT;
    v_unit_cost        NUMERIC(12, 2);
    v_sale_price       NUMERIC(12, 2);
BEGIN
    IF NEW.event_type NOT IN ('scan', 'rescan') THEN
        RETURN NEW;
    END IF;

    SELECT product_id
      INTO v_product_id
      FROM pallets
     WHERE id = NEW.pallet_id;

    SELECT step_order
      INTO v_route_step_order
      FROM product_routes
     WHERE product_id = v_product_id
       AND operation_id = NEW.operation_id;

    SELECT COALESCE(v_route_step_order, sequence_order), is_packing, is_final_sale
      INTO v_sequence_order, v_is_packing, v_is_final_sale
      FROM operations
     WHERE id = NEW.operation_id;

    IF NEW.good_qty = 0 THEN
        UPDATE pallets
           SET last_completed_order = v_sequence_order,
               available_qty = 0,
               status = 'scrapped',
               updated_at = NOW()
         WHERE id = NEW.pallet_id;
        RETURN NEW;
    END IF;

    IF v_is_final_sale THEN
        SELECT unit_cost, sale_price
          INTO v_unit_cost, v_sale_price
          FROM products
         WHERE id = v_product_id;

        UPDATE pallets
           SET last_completed_order = v_sequence_order,
               available_qty = NEW.good_qty,
               status = 'sold',
               updated_at = NOW()
         WHERE id = NEW.pallet_id;

        INSERT INTO sales_ledger (
            scan_event_id, pallet_id, product_id, shift_id,
            sold_qty, unit_cost, unit_price, sold_at
        ) VALUES (
            NEW.id, NEW.pallet_id, v_product_id, NEW.shift_id,
            NEW.good_qty, v_unit_cost, v_sale_price, NEW.scanned_at
        );
    ELSIF v_is_packing THEN
        UPDATE pallets
           SET last_completed_order = v_sequence_order,
               available_qty = NEW.good_qty,
               status = CASE WHEN status = 'in_production' THEN 'packed' ELSE status END,
               updated_at = NOW()
         WHERE id = NEW.pallet_id;
    ELSE
        UPDATE pallets
           SET last_completed_order = v_sequence_order,
               available_qty = NEW.good_qty,
               updated_at = NOW()
         WHERE id = NEW.pallet_id;
    END IF;

    RETURN NEW;
END;
$$ LANGUAGE plpgsql;

CREATE TRIGGER trg_scan_events_stage_transition
    AFTER INSERT ON scan_events
    FOR EACH ROW
    EXECUTE FUNCTION fn_handle_pallet_stage_transition();

CREATE TABLE auxiliary_task_catalog (
    id                SERIAL PRIMARY KEY,
    code              VARCHAR(64)   UNIQUE NOT NULL,
    name              TEXT          NOT NULL,
    is_micro_task     BOOLEAN       NOT NULL DEFAULT FALSE,
    fixed_minutes     NUMERIC(8, 2) NOT NULL DEFAULT 0 CHECK (fixed_minutes >= 0),
    requires_approval BOOLEAN       NOT NULL DEFAULT FALSE,
    is_active         BOOLEAN       NOT NULL DEFAULT TRUE,
    created_at        TIMESTAMPTZ   NOT NULL DEFAULT NOW()
);

CREATE TABLE auxiliary_work_logs (
    id               BIGSERIAL PRIMARY KEY,
    shift_id         INT           NOT NULL REFERENCES shifts(id),
    employee_id      INT           NOT NULL REFERENCES employees(id),
    task_id          INT           NOT NULL REFERENCES auxiliary_task_catalog(id),
    started_at       TIMESTAMPTZ   NOT NULL,
    ended_at         TIMESTAMPTZ,
    duration_minutes NUMERIC(8, 2) NOT NULL DEFAULT 0 CHECK (duration_minutes >= 0),
    status           VARCHAR(32)   NOT NULL DEFAULT 'in_progress'
                     CHECK (status IN ('in_progress', 'auto_approved', 'pending_approval', 'approved', 'rejected')),
    approved_by      TEXT,
    created_at       TIMESTAMPTZ   NOT NULL DEFAULT NOW()
);

CREATE INDEX idx_auxiliary_work_logs_shift_emp
    ON auxiliary_work_logs (shift_id, employee_id);

CREATE UNIQUE INDEX uq_aux_logs_active_session
    ON auxiliary_work_logs (shift_id, employee_id)
    WHERE status = 'in_progress';

CREATE TABLE employee_shift_attendance (
    id             BIGSERIAL PRIMARY KEY,
    shift_id       INT         NOT NULL REFERENCES shifts(id),
    employee_id    INT         NOT NULL REFERENCES employees(id),
    checked_in_at  TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    checked_out_at TIMESTAMPTZ,
    UNIQUE (shift_id, employee_id)
);

CREATE TABLE shop_downtime_logs (
    id                  BIGSERIAL PRIMARY KEY,
    shift_id            INT         NOT NULL REFERENCES shifts(id),
    workstation_type_id INT         REFERENCES workstation_types(id),
    reason_code         VARCHAR(64) NOT NULL,
    reason_text         TEXT        NOT NULL,
    started_at          TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    ended_at            TIMESTAMPTZ,
    started_by          TEXT        NOT NULL,
    ended_by            TEXT,
    status              VARCHAR(32) NOT NULL DEFAULT 'active'
                        CHECK (status IN ('active', 'resolved'))
);

CREATE INDEX idx_shop_downtime_logs_shift_status
    ON shop_downtime_logs (shift_id, status);

CREATE TABLE rework_queue (
    id                   BIGSERIAL PRIMARY KEY,
    pallet_id            INT            NOT NULL REFERENCES pallets(id),
    source_scan_event_id BIGINT         NOT NULL REFERENCES scan_events(id),
    operation_id         INT            NOT NULL REFERENCES operations(id),
    qty                  NUMERIC(12, 2) NOT NULL CHECK (qty > 0),
    defect_reason_code   VARCHAR(64),
    status               VARCHAR(32)    NOT NULL DEFAULT 'pending'
                         CHECK (status IN ('pending', 'reworked', 'scrapped')),
    resolved_by          TEXT,
    created_at           TIMESTAMPTZ    NOT NULL DEFAULT NOW(),
    resolved_at          TIMESTAMPTZ
);

CREATE INDEX idx_rework_queue_status_created
    ON rework_queue (status, created_at);
