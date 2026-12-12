CREATE TABLE IF NOT EXISTS branches (
    id integer PRIMARY KEY CHECK (id BETWEEN 1 AND 999),
    name text NOT NULL,
    last_receipt integer NOT NULL DEFAULT 0 CHECK (last_receipt BETWEEN 0 AND 9999999)
);

CREATE UNIQUE INDEX IF NOT EXISTS branch_name_ci ON branches (lower(name));

CREATE TABLE IF NOT EXISTS programs (
    id integer GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    name text NOT NULL
);

CREATE UNIQUE INDEX IF NOT EXISTS program_name_ci ON programs (lower(name));

CREATE TABLE IF NOT EXISTS courses (
    id integer GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    program_id integer NOT NULL REFERENCES programs,
    name text NOT NULL,
    fee integer NOT NULL CHECK (fee BETWEEN 0 AND 10000000)
);

CREATE UNIQUE INDEX IF NOT EXISTS course_name_ci ON courses (program_id, lower(name));

CREATE TABLE IF NOT EXISTS students (
    id integer GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    branch_id integer NOT NULL REFERENCES branches,
    program_id integer NOT NULL REFERENCES programs,
    name text NOT NULL,
    mobile text NOT NULL,
    discount_percent numeric(5, 2) NOT NULL CHECK (discount_percent BETWEEN 0 AND 100)
);

CREATE INDEX IF NOT EXISTS students_branch_program ON students (branch_id, program_id);

-- Admission freezes these values for the lifetime of the ledger.
CREATE TABLE IF NOT EXISTS enrollment_lines (
    student_id integer NOT NULL REFERENCES students,
    course_id integer NOT NULL REFERENCES courses,
    course_name text NOT NULL,
    fee integer NOT NULL,
    discount integer NOT NULL CHECK (discount BETWEEN 0 AND fee),
    PRIMARY KEY (student_id, course_id)
);

CREATE TABLE IF NOT EXISTS payments (
    id bigint GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    student_id integer NOT NULL REFERENCES students,
    branch_id integer NOT NULL REFERENCES branches,
    receipt text NOT NULL UNIQUE CHECK (receipt ~ '^[0-9]{10}$'),
    amount integer NOT NULL CHECK (amount > 0),
    received_at timestamptz NOT NULL,
    request_id uuid NOT NULL,
    request_signature text NOT NULL,
    UNIQUE (student_id, request_id)
);

CREATE INDEX IF NOT EXISTS payments_branch_time ON payments (branch_id, received_at);

CREATE TABLE IF NOT EXISTS reversals (
    payment_id bigint PRIMARY KEY REFERENCES payments,
    reason text NOT NULL CHECK (length(trim(reason)) > 0),
    reversed_at timestamptz NOT NULL DEFAULT clock_timestamp()
);

CREATE INDEX IF NOT EXISTS reversal_time ON reversals (reversed_at);

CREATE OR REPLACE FUNCTION keep_ledger_entry() RETURNS trigger LANGUAGE plpgsql AS $$
BEGIN
    RAISE EXCEPTION 'Ledger entries are immutable';
END;
$$;

DROP TRIGGER IF EXISTS immutable_payment ON payments;
CREATE TRIGGER immutable_payment
BEFORE UPDATE OR DELETE ON payments
FOR EACH ROW EXECUTE FUNCTION keep_ledger_entry();

DROP TRIGGER IF EXISTS immutable_reversal ON reversals;
CREATE TRIGGER immutable_reversal
BEFORE UPDATE OR DELETE ON reversals
FOR EACH ROW EXECUTE FUNCTION keep_ledger_entry();

-- Aggregate fees and payments separately. Joining both sets of rows directly
-- would count a payment once per course and a course once per payment.
CREATE OR REPLACE VIEW balances AS
SELECT
    student.id,
    student.name,
    student.mobile,
    student.discount_percent AS "discountPercent",
    student.branch_id AS "branchId",
    branch.name AS branch,
    student.program_id AS "programId",
    program.name AS program,
    admission.fees AS "totalFee",
    admission.discount AS "totalDiscount",
    admission.payable AS "totalPayable",
    collected.paid AS "totalPaid",
    admission.payable - collected.paid AS due
FROM students AS student
JOIN branches AS branch ON branch.id = student.branch_id
JOIN programs AS program ON program.id = student.program_id
CROSS JOIN LATERAL (
    SELECT
        coalesce(sum(fee), 0) AS fees,
        coalesce(sum(discount), 0) AS discount,
        coalesce(sum(fee - discount), 0) AS payable
    FROM enrollment_lines
    WHERE student_id = student.id
) AS admission
CROSS JOIN LATERAL (
    SELECT coalesce(sum(payment.amount), 0) AS paid
    FROM payments AS payment
    WHERE payment.student_id = student.id
      AND NOT EXISTS (
          SELECT 1 FROM reversals WHERE payment_id = payment.id
      )
) AS collected;

-- Reversals belong to the original counter and the day of the reversal.
CREATE OR REPLACE VIEW collection_events AS
SELECT
    branch_id,
    student_id,
    id AS payment_id,
    receipt,
    amount,
    'Payment'::text AS kind,
    received_at AS event_time,
    NULL::text AS reason
FROM payments

UNION ALL

SELECT
    payment.branch_id,
    payment.student_id,
    payment.id,
    payment.receipt,
    -payment.amount,
    'Reversal'::text,
    reversal.reversed_at,
    reversal.reason
FROM reversals AS reversal
JOIN payments AS payment ON payment.id = reversal.payment_id;

CREATE TABLE IF NOT EXISTS ledger_identity (
    singleton boolean PRIMARY KEY CHECK (singleton),
    cache_namespace uuid NOT NULL DEFAULT gen_random_uuid()
);

INSERT INTO ledger_identity (singleton) VALUES (true) ON CONFLICT DO NOTHING;
