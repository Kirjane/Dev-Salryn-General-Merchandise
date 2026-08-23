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
    internal static Result<Guid> RequireOpenCashierSessionForUser(
        SqliteConnection connection,
        SqliteTransaction transaction,
        Guid userId,
        string errorCode,
        string errorMessage)
    {
        if (userId == Guid.Empty)
        {
            return Result<Guid>.Fail(Error.Validation(
                errorCode,
                errorMessage));
        }

        using SqliteCommand command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            SELECT id
            FROM cashier_sessions
            WHERE user_id = $userId
              AND status = $openStatus
            LIMIT 1;
            """;
        command.Parameters.AddWithValue("$userId", userId.ToString("D"));
        command.Parameters.AddWithValue("$openStatus", Convert.ToInt32(CashierSessionStatus.Open));

        object? value = command.ExecuteScalar();
        if (value is null or DBNull)
        {
            return Result<Guid>.Fail(Error.Conflict(errorCode, errorMessage));
        }

        return Result<Guid>.Success(Guid.Parse(Convert.ToString(value)!));
    }

    internal static Result InsertSaleCashReceipt(
        SqliteConnection connection,
        SqliteTransaction transaction,
        Sale sale,
        IReadOnlyList<Payment> payments)
    {
        if (!sale.CashierSessionId.HasValue)
        {
            // Generic Salryn repository callers can intentionally persist non-session sales.
            // Session-bound POS checkout is separately protected at the repository and DB edges.
            return Result.Success();
        }

        if (sale.Status != SaleStatus.Completed)
        {
            return Result.Fail(Error.Validation(
                "CashMovements.CompletedSaleRequired",
                "Sale cash receipt requires a completed sale."));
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

    internal static Result InsertReceivableCashCollection(
        SqliteConnection connection,
        SqliteTransaction transaction,
        AccountsReceivableCollection collection,
        Guid cashierSessionId)
    {
        if (!IsCashMethod(collection.Method))
        {
            return Result.Success();
        }

        CashMovement movement = new()
        {
            Id = Guid.NewGuid(),
            CashierSessionId = cashierSessionId,
            ActorUserId = collection.CollectedByUserId,
            MovementType = CashMovementType.ReceivableCashCollection,
            Delta = Money.FromCents(collection.AmountCents),
            ReferenceType = "AR_COLLECTION",
            ReferenceId = collection.Id,
            ReversalOfMovementId = null,
            Reason = "Accounts receivable cash collection",
            CreatedAt = collection.CollectedAt
        };

        return Insert(connection, transaction, movement);
    }

    internal static bool IsCashMethod(string? method)
    {
        return string.Equals(
            NormalizeCollectionMethod(method),
            "Cash",
            StringComparison.OrdinalIgnoreCase);
    }

    internal static string NormalizeCollectionMethod(string? method)
    {
        return string.IsNullOrWhiteSpace(method)
            ? "Cash"
            : method.Trim();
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

        if (!IsSessionOpen(connection, transaction, movement.CashierSessionId))
        {
            return Result.Fail(Error.Conflict(
                "CashMovements.OpenCashierSessionRequired",
                "A new live cash movement requires an open cashier session."));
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

    private static bool IsSessionOpen(
        SqliteConnection connection,
        SqliteTransaction transaction,
        Guid sessionId)
    {
        using SqliteCommand command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            SELECT 1
            FROM cashier_sessions
            WHERE id = $sessionId
              AND status = $openStatus
            LIMIT 1;
            """;
        command.Parameters.AddWithValue("$sessionId", sessionId.ToString("D"));
        command.Parameters.AddWithValue("$openStatus", Convert.ToInt32(CashierSessionStatus.Open));
        return command.ExecuteScalar() is not null;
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

        if (movement.MovementType is CashMovementType.SaleCashReceipt or CashMovementType.ReceivableCashCollection &&
            movement.Delta.Cents <= 0)
        {
            return Result.Fail(Error.Validation(
                "CashMovements.PositiveReceiptRequired",
                "Cash receipt movements must have a positive delta."));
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
