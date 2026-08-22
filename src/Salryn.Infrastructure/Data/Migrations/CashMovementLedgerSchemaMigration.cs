using Microsoft.Data.Sqlite;
using Salryn.Core.Models;

namespace Salryn.Infrastructure.Data.Migrations;

/// <summary>
/// Cafe M1A: authoritative append-only physical cash movement ledger.
/// Existing completed session sales are backfilled from persisted cash tender minus persisted change.
/// </summary>
public sealed class CashMovementLedgerSchemaMigration : IDatabaseMigration
{
    public int Version => 26;

    public string Name => "Cafe cash movement ledger foundation";

    public void Up(SqliteConnection connection, SqliteTransaction transaction)
    {
        Execute(connection, transaction, """
            CREATE TABLE cash_movements (
                id TEXT PRIMARY KEY,
                cashier_session_id TEXT NOT NULL,
                actor_user_id TEXT NOT NULL,
                movement_type INTEGER NOT NULL CHECK (movement_type BETWEEN 1 AND 8),
                delta_cents INTEGER NOT NULL CHECK (delta_cents <> 0),
                reference_type TEXT NOT NULL,
                reference_id TEXT NOT NULL,
                reversal_of_movement_id TEXT NULL,
                reason TEXT NULL,
                created_at_utc TEXT NOT NULL,
                FOREIGN KEY (cashier_session_id) REFERENCES cashier_sessions(id) ON DELETE RESTRICT,
                FOREIGN KEY (actor_user_id) REFERENCES users(id) ON DELETE RESTRICT,
                FOREIGN KEY (reversal_of_movement_id) REFERENCES cash_movements(id) ON DELETE RESTRICT
            );
            """);

        Execute(connection, transaction, """
            CREATE INDEX idx_cash_movements_session_created
            ON cash_movements(cashier_session_id, created_at_utc, id);
            """);

        Execute(connection, transaction, """
            CREATE INDEX idx_cash_movements_reference
            ON cash_movements(reference_type, reference_id);
            """);

        // One original retained-cash movement per sale regardless of caller-provided reference text.
        Execute(connection, transaction, $"""
            CREATE UNIQUE INDEX idx_cash_movements_sale_cash_receipt
            ON cash_movements(reference_id)
            WHERE movement_type = {Convert.ToInt32(CashMovementType.SaleCashReceipt)};
            """);

        Execute(connection, transaction, """
            CREATE UNIQUE INDEX idx_cash_movements_single_reversal
            ON cash_movements(reversal_of_movement_id)
            WHERE reversal_of_movement_id IS NOT NULL;
            """);

        Execute(connection, transaction, """
            CREATE TRIGGER trg_cash_movements_no_update
            BEFORE UPDATE ON cash_movements
            BEGIN
                SELECT RAISE(ABORT, 'cash movements are append-only');
            END;
            """);

        Execute(connection, transaction, """
            CREATE TRIGGER trg_cash_movements_no_delete
            BEFORE DELETE ON cash_movements
            BEGIN
                SELECT RAISE(ABORT, 'cash movements are append-only');
            END;
            """);

        // A SaleCashReceipt is not a generic cash entry. It must point to the exact persisted
        // sale/cashier/session that owns the physical drawer effect.
        Execute(connection, transaction, $"""
            CREATE TRIGGER trg_cash_movements_sale_receipt_shape
            BEFORE INSERT ON cash_movements
            WHEN NEW.movement_type = {Convert.ToInt32(CashMovementType.SaleCashReceipt)}
            BEGIN
                SELECT CASE
                    WHEN UPPER(TRIM(NEW.reference_type)) <> 'SALE'
                    THEN RAISE(ABORT, 'sale cash movement reference type must be SALE')
                END;

                SELECT CASE
                    WHEN NOT EXISTS (
                        SELECT 1
                        FROM sales source_sale
                        WHERE source_sale.id = NEW.reference_id
                          AND source_sale.cashier_session_id = NEW.cashier_session_id
                          AND source_sale.cashier_user_id = NEW.actor_user_id
                    )
                    THEN RAISE(ABORT, 'sale cash movement must match source sale cashier session and actor')
                END;
            END;
            """);

        Execute(connection, transaction, $"""
            CREATE TRIGGER trg_cash_movements_reversal_shape
            BEFORE INSERT ON cash_movements
            WHEN NEW.movement_type = {Convert.ToInt32(CashMovementType.Reversal)}
            BEGIN
                SELECT CASE
                    WHEN NEW.reversal_of_movement_id IS NULL
                    THEN RAISE(ABORT, 'cash reversal requires original movement')
                END;

                SELECT CASE
                    WHEN NOT EXISTS (
                        SELECT 1
                        FROM cash_movements original
                        WHERE original.id = NEW.reversal_of_movement_id
                          AND original.movement_type <> {Convert.ToInt32(CashMovementType.Reversal)}
                          AND original.cashier_session_id = NEW.cashier_session_id
                          AND NEW.delta_cents = -original.delta_cents
                    )
                    THEN RAISE(ABORT, 'cash reversal must exactly compensate original movement in same session')
                END;
            END;
            """);

        Execute(connection, transaction, $"""
            CREATE TRIGGER trg_cash_movements_nonreversal_has_no_source
            BEFORE INSERT ON cash_movements
            WHEN NEW.movement_type <> {Convert.ToInt32(CashMovementType.Reversal)}
             AND NEW.reversal_of_movement_id IS NOT NULL
            BEGIN
                SELECT RAISE(ABORT, 'only reversal cash movements may reference an original movement');
            END;
            """);

        EnsureHistoricalCashCanBeBackfilled(connection, transaction);

        Execute(connection, transaction, $"""
            INSERT INTO cash_movements (
                id,
                cashier_session_id,
                actor_user_id,
                movement_type,
                delta_cents,
                reference_type,
                reference_id,
                reversal_of_movement_id,
                reason,
                created_at_utc
            )
            SELECT
                s.id,
                s.cashier_session_id,
                s.cashier_user_id,
                {Convert.ToInt32(CashMovementType.SaleCashReceipt)},
                SUM(CASE WHEN p.method = {Convert.ToInt32(PaymentMethod.Cash)} THEN p.amount_cents ELSE 0 END) - s.change_cents,
                'SALE',
                s.id,
                NULL,
                'Backfilled retained cash from completed sale',
                s.created_at
            FROM sales s
            INNER JOIN payments p ON p.sale_id = s.id
            WHERE s.status = {Convert.ToInt32(SaleStatus.Completed)}
              AND s.cashier_session_id IS NOT NULL
            GROUP BY
                s.id,
                s.cashier_session_id,
                s.cashier_user_id,
                s.change_cents,
                s.created_at
            HAVING SUM(CASE WHEN p.method = {Convert.ToInt32(PaymentMethod.Cash)} THEN p.amount_cents ELSE 0 END) - s.change_cents > 0;
            """);
    }

    private static void EnsureHistoricalCashCanBeBackfilled(
        SqliteConnection connection,
        SqliteTransaction transaction)
    {
        using SqliteCommand command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = $"""
            SELECT COUNT(*)
            FROM (
                SELECT s.id
                FROM sales s
                INNER JOIN payments p ON p.sale_id = s.id
                WHERE s.status = {Convert.ToInt32(SaleStatus.Completed)}
                  AND s.cashier_session_id IS NOT NULL
                GROUP BY s.id, s.change_cents
                HAVING SUM(CASE WHEN p.method = {Convert.ToInt32(PaymentMethod.Cash)} THEN p.amount_cents ELSE 0 END) - s.change_cents < 0
            ) invalid_cash_history;
            """;

        long invalidCount = Convert.ToInt64(command.ExecuteScalar() ?? 0L);

        if (invalidCount > 0)
        {
            throw new InvalidOperationException(
                "Cash movement migration stopped because historical completed sales contain change greater than cash tender.");
        }
    }

    private static void Execute(
        SqliteConnection connection,
        SqliteTransaction transaction,
        string sql)
    {
        using SqliteCommand command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = sql;
        command.ExecuteNonQuery();
    }
}
