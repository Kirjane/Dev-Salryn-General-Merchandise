using Microsoft.Data.Sqlite;
using Salryn.Core.Common;
using Salryn.Core.Models;
using Salryn.Core.ValueObjects;

namespace Salryn.Infrastructure.Data.Repositories.Sales;

/// <summary>
/// Shared low-level persistence boundary for append-only cash movements that must participate
/// in an owning financial SQLite transaction. It never opens or commits a transaction itself.
/// </summary>
internal static class SqliteCashMovementPersistence
{
    internal static Result InsertSaleCashReceipt(
        SqliteConnection connection,
        SqliteTransaction transaction,
        Sale sale,
        IReadOnlyList<Payment> payments)
    {
        if (!sale.CashierSessionId.HasValue)
        {
            // Generic Salryn repository callers can still write non-session sales.
            // Cafe checkout itself enforces an open session before reaching this boundary.
            return Result.Success();
        }

        long cashTenderCents = 0;

        foreach (Payment payment in payments)
        {
            if (payment.Method == PaymentMethod.Cash)
            {
                cashTenderCents = checked(cashTenderCents + payment.Amount.Cents);
            }
        }

        long retainedCashCents = checked(cashTenderCents - sale.Change.Cents);

        if (retainedCashCents < 0)
        {
            return Result.Fail(Error.Validation(
                "Sales.CashChangeExceedsCashTender",
                "Sale change cannot exceed the cash tender allocated to the sale."));
        }

        if (retainedCashCents == 0)
        {
            return Result.Success();
        }

        CashMovement movement = new()
        {
            Id = Guid.NewGuid(),
            CashierSessionId = sale.CashierSessionId.Value,
            ActorUserId = sale.CashierUserId,
            MovementType = CashMovementType.SaleCashReceipt,
            Delta = Money.FromCents(retainedCashCents),
            ReferenceType = "SALE",
            ReferenceId = sale.Id,
            ReversalOfMovementId = null,
            Reason = "POS checkout retained cash",
            CreatedAt = sale.CreatedAt
        };

        return Insert(connection, transaction, movement);
    }

    internal static Result InsertSaleCashReversalIfPresent(
        SqliteConnection connection,
        SqliteTransaction transaction,
        Guid saleId,
        Guid actorUserId,
        string reason)
    {
        using SqliteCommand read = connection.CreateCommand();
        read.Transaction = transaction;
        read.CommandText = """
            SELECT id, cashier_session_id, delta_cents
            FROM cash_movements
            WHERE reference_type = 'SALE'
              AND reference_id = $saleId
              AND movement_type = $movementType
            LIMIT 1;
            """;
        read.Parameters.AddWithValue("$saleId", saleId.ToString("D"));
        read.Parameters.AddWithValue("$movementType", Convert.ToInt32(CashMovementType.SaleCashReceipt));

        using SqliteDataReader reader = read.ExecuteReader();

        if (!reader.Read())
        {
            return Result.Success();
        }

        Guid originalMovementId = Guid.Parse(reader.GetString(0));
        Guid cashierSessionId = Guid.Parse(reader.GetString(1));
        long originalDeltaCents = reader.GetInt64(2);
        reader.Close();

        CashMovement reversal = new()
        {
            Id = Guid.NewGuid(),
            CashierSessionId = cashierSessionId,
            ActorUserId = actorUserId,
            MovementType = CashMovementType.Reversal,
            Delta = Money.FromCents(checked(-originalDeltaCents)),
            ReferenceType = "SALE_VOID",
            ReferenceId = saleId,
            ReversalOfMovementId = originalMovementId,
            Reason = reason.Trim(),
            CreatedAt = DateTimeOffset.UtcNow
        };

        return Insert(connection, transaction, reversal);
    }

    internal static Result Insert(
        SqliteConnection connection,
        SqliteTransaction transaction,
        CashMovement movement)
    {
        Result validation = Validate(movement);

        if (validation.IsFailure)
        {
            return validation;
        }

        using SqliteCommand command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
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
            VALUES (
                $id,
                $cashierSessionId,
                $actorUserId,
                $movementType,
                $deltaCents,
                $referenceType,
                $referenceId,
                $reversalOfMovementId,
                $reason,
                $createdAtUtc
            );
            """;

        command.Parameters.AddWithValue("$id", movement.Id.ToString("D"));
        command.Parameters.AddWithValue("$cashierSessionId", movement.CashierSessionId.ToString("D"));
        command.Parameters.AddWithValue("$actorUserId", movement.ActorUserId.ToString("D"));
        command.Parameters.AddWithValue("$movementType", Convert.ToInt32(movement.MovementType));
        command.Parameters.AddWithValue("$deltaCents", movement.Delta.Cents);
        command.Parameters.AddWithValue("$referenceType", movement.ReferenceType.Trim());
        command.Parameters.AddWithValue("$referenceId", movement.ReferenceId.ToString("D"));
        command.Parameters.AddWithValue(
            "$reversalOfMovementId",
            movement.ReversalOfMovementId.HasValue
                ? movement.ReversalOfMovementId.Value.ToString("D")
                : DBNull.Value);
        command.Parameters.AddWithValue(
            "$reason",
            string.IsNullOrWhiteSpace(movement.Reason)
                ? DBNull.Value
                : movement.Reason.Trim());
        command.Parameters.AddWithValue("$createdAtUtc", movement.CreatedAt.ToString("O"));

        command.ExecuteNonQuery();
        return Result.Success();
    }

    private static Result Validate(CashMovement movement)
    {
        if (movement.Id == Guid.Empty)
        {
            return Result.Fail(Error.Validation(
                "CashMovements.InvalidMovementId",
                "Cash movement ID is required."));
        }

        if (movement.CashierSessionId == Guid.Empty)
        {
            return Result.Fail(Error.Validation(
                "CashMovements.InvalidCashierSessionId",
                "Cash movement cashier session ID is required."));
        }

        if (movement.ActorUserId == Guid.Empty)
        {
            return Result.Fail(Error.Validation(
                "CashMovements.InvalidActorUserId",
                "Cash movement actor user ID is required."));
        }

        if (!Enum.IsDefined(typeof(CashMovementType), movement.MovementType))
        {
            return Result.Fail(Error.Validation(
                "CashMovements.InvalidMovementType",
                "Cash movement type is invalid."));
        }

        if (movement.Delta.Cents == 0)
        {
            return Result.Fail(Error.Validation(
                "CashMovements.ZeroDeltaNotAllowed",
                "Cash movement delta cannot be zero."));
        }

        if (string.IsNullOrWhiteSpace(movement.ReferenceType))
        {
            return Result.Fail(Error.Validation(
                "CashMovements.ReferenceTypeRequired",
                "Cash movement reference type is required."));
        }

        if (movement.ReferenceId == Guid.Empty)
        {
            return Result.Fail(Error.Validation(
                "CashMovements.ReferenceIdRequired",
                "Cash movement reference ID is required."));
        }

        if (movement.MovementType == CashMovementType.Reversal && !movement.ReversalOfMovementId.HasValue)
        {
            return Result.Fail(Error.Validation(
                "CashMovements.ReversalSourceRequired",
                "Cash reversal must reference the original cash movement."));
        }

        if (movement.MovementType != CashMovementType.Reversal && movement.ReversalOfMovementId.HasValue)
        {
            return Result.Fail(Error.Validation(
                "CashMovements.UnexpectedReversalSource",
                "Only reversal cash movements may reference an original cash movement."));
        }

        return Result.Success();
    }
}
