-- PL/SQL: one package and two protection triggers.
WHENEVER SQLERROR EXIT FAILURE
ALTER SESSION SET CONTAINER = FREEPDB1;
ALTER SESSION SET CURRENT_SCHEMA = TRIBUTA;

CREATE OR REPLACE PACKAGE PKG_COLLECTION AS
    -- Last day to pay with the 10% surcharge (LGT art. 62.5). Weekends move to Monday.
    FUNCTION REDUCED_DEADLINE(p_notified_on IN DATE) RETURN DATE;

    -- 0, 0.05, 0.10 or 0.20 (LGT art. 28). Must match SurchargeCalculator.cs.
    FUNCTION SURCHARGE_RATE(p_due_date IN DATE, p_notified_on IN DATE, p_today IN DATE) RETURN NUMBER;

    -- Marks all overdue bills as notified. The caller decides when to COMMIT.
    PROCEDURE NOTIFY_OVERDUE(p_today IN DATE, p_count OUT NUMBER);
END PKG_COLLECTION;
/

CREATE OR REPLACE PACKAGE BODY PKG_COLLECTION AS

    FUNCTION REDUCED_DEADLINE(p_notified_on IN DATE) RETURN DATE IS
        v_deadline DATE;
        v_weekday  PLS_INTEGER;
    BEGIN
        IF EXTRACT(DAY FROM p_notified_on) <= 15 THEN
            v_deadline := TRUNC(p_notified_on, 'MM') + 19;
        ELSE
            v_deadline := ADD_MONTHS(TRUNC(p_notified_on, 'MM'), 1) + 4;
        END IF;

        -- 'IW' is always the Monday of the week, in any language: 0 = Monday ... 6 = Sunday.
        v_weekday := v_deadline - TRUNC(v_deadline, 'IW');
        IF v_weekday = 5 THEN
            v_deadline := v_deadline + 2;
        ELSIF v_weekday = 6 THEN
            v_deadline := v_deadline + 1;
        END IF;
        RETURN v_deadline;
    END REDUCED_DEADLINE;

    FUNCTION SURCHARGE_RATE(p_due_date IN DATE, p_notified_on IN DATE, p_today IN DATE) RETURN NUMBER IS
        v_today DATE := TRUNC(p_today);
    BEGIN
        IF v_today <= p_due_date THEN
            RETURN 0;
        ELSIF p_notified_on IS NULL OR v_today < p_notified_on THEN
            RETURN 0.05;
        ELSIF v_today <= REDUCED_DEADLINE(p_notified_on) THEN
            RETURN 0.10;
        END IF;
        RETURN 0.20;
    END SURCHARGE_RATE;

    PROCEDURE NOTIFY_OVERDUE(p_today IN DATE, p_count OUT NUMBER) IS
    BEGIN
        -- One set-based UPDATE is much faster than a cursor loop.
        UPDATE BILLS
           SET ENFORCEMENT_NOTIFIED_ON = TRUNC(p_today),
               VERSION = VERSION + 1
         WHERE STATUS = 'Pending'
           AND DUE_DATE < TRUNC(p_today)
           AND ENFORCEMENT_NOTIFIED_ON IS NULL;
        p_count := SQL%ROWCOUNT;
    END NOTIFY_OVERDUE;

END PKG_COLLECTION;
/

-- A closed claim can never change, even if somebody writes SQL by hand.
CREATE OR REPLACE TRIGGER TRG_CLAIMS_CLOSED
BEFORE UPDATE OR DELETE ON CLAIMS
FOR EACH ROW
WHEN (OLD.STATUS = 'Closed')
BEGIN
    RAISE_APPLICATION_ERROR(-20001, 'A closed claim cannot be changed.');
END;
/

-- The history is an audit trail: rows can be added, but not changed or deleted.
CREATE OR REPLACE TRIGGER TRG_HISTORY_READ_ONLY
BEFORE UPDATE OR DELETE ON CLAIM_HISTORY
FOR EACH ROW
BEGIN
    RAISE_APPLICATION_ERROR(-20002, 'The claim history is read-only.');
END;
/

-- CREATE does not fail when PL/SQL has errors, so check it here.
DECLARE
    v_errors PLS_INTEGER;
BEGIN
    SELECT COUNT(*) INTO v_errors FROM ALL_ERRORS WHERE OWNER = 'TRIBUTA';
    IF v_errors > 0 THEN
        RAISE_APPLICATION_ERROR(-20003, 'PL/SQL objects have compilation errors.');
    END IF;
END;
/
