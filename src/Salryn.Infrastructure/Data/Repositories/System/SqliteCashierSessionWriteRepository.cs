using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Data.Sqlite;
using Salryn.Core.Common;
using Salryn.Core.Models;
using Salryn.Core.Repositories;
using Salryn.Core.ValueObjects;

namespace Salryn.Infrastructure.Data.Repositories.System;

public sealed class SqliteCashierSessionWriteRepository :
    SqliteRepositoryBase,
    ICashierSessionWriteRepository
{
    public SqliteCashierSessionWriteRepository(SqliteConnectionFactory connectionFactory)
        : base(connectionFactory)
    {
    }

    public Task<Result> OpenAsync(
        CashierSession session,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        Result validation = ValidateOpenSession(session);

        if (validation.IsFailure)
        {
            return Task.FromResult(validation);
        }

        try
        {
            using var connection = CreateOpenConnection();
            using var transaction = connection.BeginTransaction();

            if (HasOpenSession(connection, transaction, session.UserId))
            {
                transaction.Rollback();

                return Task.FromResult(Result.Fail(Error.Conflict(
                    "CashierSessions.OpenSessionExists",
                    "User already has an open cashier session.")));
            }

            InsertSession(connection, transaction, session);

            transaction.Commit();

            return Task.FromResult(Result.Success());
        }
        catch (SqliteException ex) when (IsUniqueConstraintViolation(ex))
        {
            return Task.FromResult(Result.Fail(Error.Conflict(
                "CashierSessions.DuplicateSessionId",
                "Cashier session ID already exists.")));
        }
        catch (SqliteException ex) when (IsForeignKeyConstraintViolation(ex))
        {
            return Task.FromResult(Result.Fail(Error.Validation(
                "CashierSessions.InvalidReference",
                "Cashier session contains an invalid user reference.")));
        }
        catch (Exception ex) when (ex is SqliteException or InvalidOperationException or OverflowException)
        {
            return Task.FromResult(Unexpected("CashierSessions.OpenFailed", ex));
        }
    }

    public Task<Result> CloseAsync(
        Guid sessionId,
        Guid userId,
        Money countedCash,
        string? notes,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        Result validation = ValidateCloseRequest(sessionId, userId, countedCash);

        if (validation.IsFailure)
        {
            return Task.FromResult(validation);
        }

        try
        {
            using var connection = CreateOpenConnection();
            using var transaction = connection.BeginTransaction();

            SessionSource? source = ReadOpenSessionSource(
                connection,
                transaction,
                sessionId,
                userId);

            if (source is null)
            {
                transaction.Rollback();
                return Task.FromResult(Result.Fail(Error.NotFound(
                    "CashierSessions.NotFoundOrNotOpen",
                    "Cashier session was not found or is not open.")));
            }

            DateTimeOffset closedAt = DateTimeOffset.UtcNow;
            SessionFinancialSnapshot snapshot = BuildFinancialSnapshot(
                connection,
                transaction,
                source,
                countedCash,
                CashierSessionStatus.Closed,
                notes,
                closedAt);

            int affectedRows = FinalizeSession(
                connection,
                transaction,
                source,
                snapshot,
                countedCash,
                notes,
                CashierSessionStatus.Closed);

            if (affectedRows == 0)
            {
                transaction.Rollback();
                return Task.FromResult(Result.Fail(Error.Conflict(
                    "CashierSessions.ConcurrentClose",
                    "Cashier session was closed by another operation.")));
            }

            InsertImmutableReport(connection, transaction, source, snapshot);
            InsertCloseAudit(connection, transaction, source, snapshot, userId);

            transaction.Commit();
            return Task.FromResult(Result.Success());
        }
        catch (SqliteException ex) when (IsForeignKeyConstraintViolation(ex))
        {
            return Task.FromResult(Result.Fail(Error.Validation(
                "CashierSessions.InvalidReference",
                "Cashier session close contains an invalid user reference.")));
        }
        catch (SqliteException ex) when (IsUniqueConstraintViolation(ex))
        {
            return Task.FromResult(Result.Fail(Error.Conflict(
                "CashierSessionReports.AlreadyFinalized",
                "This cashier session already has a finalized report.")));
        }
        catch (Exception ex) when (ex is SqliteException or InvalidOperationException or OverflowException)
        {
            return Task.FromResult(Unexpected("CashierSessions.CloseFailed", ex));
        }
    }

    public Task<Result> ForceCloseAsync(
        Guid sessionId,
        Guid userId,
        Money? countedCash,
        string reason,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        Result validation = ValidateForceCloseRequest(sessionId, userId, countedCash, reason);

        if (validation.IsFailure)
        {
            return Task.FromResult(validation);
        }

        try
        {
            using var connection = CreateOpenConnection();
            using var transaction = connection.BeginTransaction();

            SessionSource? source = ReadOpenSessionSource(
                connection,
                transaction,
                sessionId,
                userId);

            if (source is null)
            {
                transaction.Rollback();
                return Task.FromResult(Result.Fail(Error.NotFound(
                    "CashierSessions.NotFoundOrNotOpen",
                    "Cashier session was not found or is not open.")));
            }

            DateTimeOffset closedAt = DateTimeOffset.UtcNow;
            SessionFinancialSnapshot snapshot = BuildFinancialSnapshot(
                connection,
                transaction,
                source,
                countedCash,
                CashierSessionStatus.ForceClosed,
                reason,
                closedAt);

            int affectedRows = FinalizeSession(
                connection,
                transaction,
                source,
                snapshot,
                countedCash,
                reason,
                CashierSessionStatus.ForceClosed);

            if (affectedRows == 0)
            {
                transaction.Rollback();
                return Task.FromResult(Result.Fail(Error.Conflict(
                    "CashierSessions.ConcurrentClose",
                    "Cashier session was closed by another operation.")));
            }

            InsertImmutableReport(connection, transaction, source, snapshot);
            InsertCloseAudit(connection, transaction, source, snapshot, userId);

            transaction.Commit();
            return Task.FromResult(Result.Success());
        }
        catch (SqliteException ex) when (IsForeignKeyConstraintViolation(ex))
        {
            return Task.FromResult(Result.Fail(Error.Validation(
                "CashierSessions.InvalidReference",
                "Cashier session force close contains an invalid user reference.")));
        }
        catch (SqliteException ex) when (IsUniqueConstraintViolation(ex))
        {
            return Task.FromResult(Result.Fail(Error.Conflict(
                "CashierSessionReports.AlreadyFinalized",
                "This cashier session already has a finalized report.")));
        }
        catch (Exception ex) when (ex is SqliteException or InvalidOperationException or OverflowException)
        {
            return Task.FromResult(Unexpected("CashierSessions.ForceCloseFailed", ex));
        }
    }

    private static bool HasOpenSession(
        SqliteConnection connection,
        SqliteTransaction transaction,
        Guid userId)
    {
        using var command = connection.CreateCommand();

        command.Transaction = transaction;
        command.CommandText = """
            SELECT COUNT(*)
            FROM cashier_sessions
            WHERE user_id = $userId
              AND status = $openStatus;
            """;

        command.Parameters.AddWithValue("$userId", userId.ToString("D"));
        command.Parameters.AddWithValue("$openStatus", Convert.ToInt32(CashierSessionStatus.Open));

        return Convert.ToInt32(command.ExecuteScalar() ?? 0) > 0;
    }

    private static void InsertSession(
        SqliteConnection connection,
        SqliteTransaction transaction,
        CashierSession session)
    {
        using var command = connection.CreateCommand();

        command.Transaction = transaction;
        command.CommandText = """
            INSERT INTO cashier_sessions (
                id,
                user_id,
                opened_at,
                closed_at,
                opening_cash_cents,
                expected_cash_cents,
                counted_cash_cents,
                variance_cents,
                status,
                notes
            )
            VALUES (
                $id,
                $userId,
                $openedAt,
                $closedAt,
                $openingCashCents,
                $expectedCashCents,
                $countedCashCents,
                $varianceCents,
                $status,
                $notes
            );
            """;

        command.Parameters.AddWithValue("$id", session.Id.ToString("D"));
        command.Parameters.AddWithValue("$userId", session.UserId.ToString("D"));
        command.Parameters.AddWithValue("$openedAt", session.OpenedAt.ToString("O"));
        command.Parameters.AddWithValue("$closedAt", DBNull.Value);
        command.Parameters.AddWithValue("$openingCashCents", session.OpeningCash.Cents);
        command.Parameters.AddWithValue("$expectedCashCents", session.ExpectedCash.Cents);
        command.Parameters.AddWithValue("$countedCashCents", DBNull.Value);
        command.Parameters.AddWithValue("$varianceCents", session.Variance.Cents);
        command.Parameters.AddWithValue("$status", Convert.ToInt32(CashierSessionStatus.Open));
        command.Parameters.AddWithValue("$notes", DbNullableText(session.Notes));

        command.ExecuteNonQuery();
    }

    private static SessionSource? ReadOpenSessionSource(
        SqliteConnection connection,
        SqliteTransaction transaction,
        Guid sessionId,
        Guid userId)
    {
        using SqliteCommand command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            SELECT id, user_id, opened_at, opening_cash_cents
            FROM cashier_sessions
            WHERE id = $id
              AND user_id = $userId
              AND status = $openStatus
            LIMIT 1;
            """;
        command.Parameters.AddWithValue("$id", sessionId.ToString("D"));
        command.Parameters.AddWithValue("$userId", userId.ToString("D"));
        command.Parameters.AddWithValue("$openStatus", Convert.ToInt32(CashierSessionStatus.Open));

        using SqliteDataReader reader = command.ExecuteReader();
        if (!reader.Read())
        {
            return null;
        }

        return new SessionSource(
            Guid.Parse(reader.GetString(0)),
            Guid.Parse(reader.GetString(1)),
            DateTimeOffset.Parse(reader.GetString(2)),
            reader.GetInt64(3));
    }

    private static SessionFinancialSnapshot BuildFinancialSnapshot(
        SqliteConnection connection,
        SqliteTransaction transaction,
        SessionSource source,
        Money? declaredCash,
        CashierSessionStatus closeStatus,
        string? closeNotes,
        DateTimeOffset closedAt)
    {
        long grossSalesCents;
        long discountTotalCents;
        long netSalesCents;
        long totalChangeCents;
        int transactionCount;

        using (SqliteCommand sales = connection.CreateCommand())
        {
            sales.Transaction = transaction;
            sales.CommandText = """
                SELECT
                    COALESCE(SUM(
                        s.total_cents
                        + s.discount_cents
                        + COALESCE(line_discounts.line_discount_cents, 0)
                    ), 0),
                    COALESCE(SUM(
                        s.discount_cents
                        + COALESCE(line_discounts.line_discount_cents, 0)
                    ), 0),
                    COALESCE(SUM(s.total_cents), 0),
                    COALESCE(SUM(s.change_cents), 0),
                    COUNT(*)
                FROM sales s
                LEFT JOIN (
                    SELECT sale_id, SUM(discount_cents) AS line_discount_cents
                    FROM sale_items
                    GROUP BY sale_id
                ) line_discounts ON line_discounts.sale_id = s.id
                WHERE s.cashier_session_id = $sessionId
                  AND s.status = $completedStatus;
                """;
            sales.Parameters.AddWithValue("$sessionId", source.SessionId.ToString("D"));
            sales.Parameters.AddWithValue("$completedStatus", Convert.ToInt32(SaleStatus.Completed));

            using SqliteDataReader reader = sales.ExecuteReader();
            reader.Read();
            grossSalesCents = reader.GetInt64(0);
            discountTotalCents = reader.GetInt64(1);
            netSalesCents = reader.GetInt64(2);
            totalChangeCents = reader.GetInt64(3);
            transactionCount = checked((int)reader.GetInt64(4));
        }

        long cashTenderCents;
        using (SqliteCommand cash = connection.CreateCommand())
        {
            cash.Transaction = transaction;
            cash.CommandText = """
                SELECT COALESCE(SUM(p.amount_cents), 0)
                FROM payments p
                INNER JOIN sales s ON s.id = p.sale_id
                WHERE s.cashier_session_id = $sessionId
                  AND s.status = $completedStatus
                  AND p.method = $cashMethod;
                """;
            cash.Parameters.AddWithValue("$sessionId", source.SessionId.ToString("D"));
            cash.Parameters.AddWithValue("$completedStatus", Convert.ToInt32(SaleStatus.Completed));
            cash.Parameters.AddWithValue("$cashMethod", Convert.ToInt32(PaymentMethod.Cash));
            cashTenderCents = Convert.ToInt64(cash.ExecuteScalar() ?? 0L);
        }

        // Payment rows store tendered cash; change leaves the drawer immediately.
        long cashSalesCents = Math.Max(0L, checked(cashTenderCents - totalChangeCents));
        long nonCashSalesCents = Math.Max(0L, checked(netSalesCents - cashSalesCents));
        long expectedClosingCashCents = checked(source.OpeningCashCents + cashSalesCents);
        long? varianceCents = declaredCash.HasValue
            ? checked(declaredCash.Value.Cents - expectedClosingCashCents)
            : null;

        int snapshotVersion = 1;
        DateTimeOffset createdAt = DateTimeOffset.UtcNow;
        string normalizedCloseNotes = string.IsNullOrWhiteSpace(closeNotes)
            ? string.Empty
            : closeNotes.Trim();

        string[] canonicalFields =
        {
            source.SessionId.ToString("D"),
            source.UserId.ToString("D"),
            source.OpenedAtUtc.ToString("O"),
            closedAt.ToString("O"),
            source.OpeningCashCents.ToString(),
            grossSalesCents.ToString(),
            discountTotalCents.ToString(),
            netSalesCents.ToString(),
            cashSalesCents.ToString(),
            nonCashSalesCents.ToString(),
            transactionCount.ToString(),
            expectedClosingCashCents.ToString(),
            declaredCash?.Cents.ToString() ?? "NULL",
            varianceCents?.ToString() ?? "NULL",
            Convert.ToInt32(closeStatus).ToString(),
            normalizedCloseNotes,
            snapshotVersion.ToString()
        };

        string canonical = string.Join("|", canonicalFields);
        string snapshotHash = Convert.ToHexString(
            SHA256.HashData(Encoding.UTF8.GetBytes(canonical))).ToLowerInvariant();

        return new SessionFinancialSnapshot(
            closedAt,
            source.OpeningCashCents,
            grossSalesCents,
            discountTotalCents,
            netSalesCents,
            cashSalesCents,
            nonCashSalesCents,
            transactionCount,
            expectedClosingCashCents,
            declaredCash?.Cents,
            varianceCents,
            closeStatus,
            string.IsNullOrEmpty(normalizedCloseNotes) ? null : normalizedCloseNotes,
            snapshotVersion,
            snapshotHash,
            createdAt);
    }

    private static int FinalizeSession(
        SqliteConnection connection,
        SqliteTransaction transaction,
        SessionSource source,
        SessionFinancialSnapshot snapshot,
        Money? countedCash,
        string? notes,
        CashierSessionStatus status)
    {
        using SqliteCommand command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            UPDATE cashier_sessions
            SET
                closed_at = $closedAt,
                expected_cash_cents = $expectedCashCents,
                counted_cash_cents = $countedCashCents,
                variance_cents = CASE
                    WHEN $countedCashCents IS NULL THEN 0
                    ELSE $countedCashCents - $expectedCashCents
                END,
                status = $status,
                notes = $notes
            WHERE id = $id
              AND user_id = $userId
              AND status = $openStatus;
            """;

        command.Parameters.AddWithValue("$id", source.SessionId.ToString("D"));
        command.Parameters.AddWithValue("$userId", source.UserId.ToString("D"));
        command.Parameters.AddWithValue("$closedAt", snapshot.ClosedAtUtc.ToString("O"));
        command.Parameters.AddWithValue("$expectedCashCents", snapshot.ExpectedClosingCashCents);
        command.Parameters.AddWithValue("$countedCashCents", DbNullableMoney(countedCash));
        command.Parameters.AddWithValue("$status", Convert.ToInt32(status));
        command.Parameters.AddWithValue("$notes", DbNullableText(notes));
        command.Parameters.AddWithValue("$openStatus", Convert.ToInt32(CashierSessionStatus.Open));
        return command.ExecuteNonQuery();
    }

    private static void InsertImmutableReport(
        SqliteConnection connection,
        SqliteTransaction transaction,
        SessionSource source,
        SessionFinancialSnapshot snapshot)
    {
        using SqliteCommand command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            INSERT INTO cashier_session_reports (
                session_id,
                cashier_user_id,
                opened_at_utc,
                closed_at_utc,
                opening_cash_cents,
                gross_sales_cents,
                discount_total_cents,
                net_sales_cents,
                cash_sales_cents,
                noncash_sales_cents,
                transaction_count,
                expected_closing_cash_cents,
                declared_closing_cash_cents,
                variance_cents,
                close_status,
                close_notes,
                snapshot_version,
                snapshot_hash,
                created_at_utc
            ) VALUES (
                $sessionId,
                $cashierUserId,
                $openedAtUtc,
                $closedAtUtc,
                $openingCashCents,
                $grossSalesCents,
                $discountTotalCents,
                $netSalesCents,
                $cashSalesCents,
                $noncashSalesCents,
                $transactionCount,
                $expectedClosingCashCents,
                $declaredClosingCashCents,
                $varianceCents,
                $closeStatus,
                $closeNotes,
                $snapshotVersion,
                $snapshotHash,
                $createdAtUtc
            );
            """;

        command.Parameters.AddWithValue("$sessionId", source.SessionId.ToString("D"));
        command.Parameters.AddWithValue("$cashierUserId", source.UserId.ToString("D"));
        command.Parameters.AddWithValue("$openedAtUtc", source.OpenedAtUtc.ToString("O"));
        command.Parameters.AddWithValue("$closedAtUtc", snapshot.ClosedAtUtc.ToString("O"));
        command.Parameters.AddWithValue("$openingCashCents", snapshot.OpeningCashCents);
        command.Parameters.AddWithValue("$grossSalesCents", snapshot.GrossSalesCents);
        command.Parameters.AddWithValue("$discountTotalCents", snapshot.DiscountTotalCents);
        command.Parameters.AddWithValue("$netSalesCents", snapshot.NetSalesCents);
        command.Parameters.AddWithValue("$cashSalesCents", snapshot.CashSalesCents);
        command.Parameters.AddWithValue("$noncashSalesCents", snapshot.NonCashSalesCents);
        command.Parameters.AddWithValue("$transactionCount", snapshot.TransactionCount);
        command.Parameters.AddWithValue("$expectedClosingCashCents", snapshot.ExpectedClosingCashCents);
        command.Parameters.AddWithValue(
            "$declaredClosingCashCents",
            snapshot.DeclaredClosingCashCents.HasValue
                ? snapshot.DeclaredClosingCashCents.Value
                : DBNull.Value);
        command.Parameters.AddWithValue(
            "$varianceCents",
            snapshot.VarianceCents.HasValue
                ? snapshot.VarianceCents.Value
                : DBNull.Value);
        command.Parameters.AddWithValue("$closeStatus", Convert.ToInt32(snapshot.CloseStatus));
        command.Parameters.AddWithValue("$closeNotes", DbNullableText(snapshot.CloseNotes));
        command.Parameters.AddWithValue("$snapshotVersion", snapshot.SnapshotVersion);
        command.Parameters.AddWithValue("$snapshotHash", snapshot.SnapshotHash);
        command.Parameters.AddWithValue("$createdAtUtc", snapshot.CreatedAtUtc.ToString("O"));
        command.ExecuteNonQuery();
    }

    private static void InsertCloseAudit(
        SqliteConnection connection,
        SqliteTransaction transaction,
        SessionSource source,
        SessionFinancialSnapshot snapshot,
        Guid actingUserId)
    {
        using SqliteCommand command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            INSERT INTO audit_logs (
                id, user_id, action, entity_type, entity_id,
                old_value_json, new_value_json, reason, created_at
            ) VALUES (
                $id, $userId, $action, $entityType, $entityId,
                NULL, $newValueJson, $reason, $createdAt
            );
            """;

        string payload = JsonSerializer.Serialize(new
        {
            sessionId = source.SessionId,
            closeStatus = snapshot.CloseStatus.ToString(),
            grossSalesCents = snapshot.GrossSalesCents,
            netSalesCents = snapshot.NetSalesCents,
            expectedClosingCashCents = snapshot.ExpectedClosingCashCents,
            declaredClosingCashCents = snapshot.DeclaredClosingCashCents,
            varianceCents = snapshot.VarianceCents,
            snapshotHash = snapshot.SnapshotHash
        });

        command.Parameters.AddWithValue("$id", Guid.NewGuid().ToString("D"));
        command.Parameters.AddWithValue("$userId", actingUserId.ToString("D"));
        command.Parameters.AddWithValue("$action", snapshot.CloseStatus == CashierSessionStatus.ForceClosed
            ? "CashierSession.ForceClose"
            : "CashierSession.Close");
        command.Parameters.AddWithValue("$entityType", "CashierSession");
        command.Parameters.AddWithValue("$entityId", source.SessionId.ToString("D"));
        command.Parameters.AddWithValue("$newValueJson", payload);
        command.Parameters.AddWithValue("$reason", DbNullableText(snapshot.CloseNotes));
        command.Parameters.AddWithValue("$createdAt", snapshot.CreatedAtUtc.ToString("O"));
        command.ExecuteNonQuery();
    }

    private static Result ValidateOpenSession(CashierSession session)
    {
        if (session.Id == Guid.Empty)
        {
            return Result.Fail(Error.Validation(
                "CashierSessions.InvalidSessionId",
                "Cashier session ID is required."));
        }

        if (session.UserId == Guid.Empty)
        {
            return Result.Fail(Error.Validation(
                "CashierSessions.InvalidUserId",
                "Cashier session user ID is required."));
        }

        if (session.Status != CashierSessionStatus.Open)
        {
            return Result.Fail(Error.Validation(
                "CashierSessions.OpenStatusRequired",
                "Opening a cashier session requires Open status."));
        }

        if (session.ClosedAt.HasValue || session.CountedCash.HasValue)
        {
            return Result.Fail(Error.Validation(
                "CashierSessions.OpenSessionCannotHaveCloseData",
                "Opening a cashier session cannot include close data."));
        }

        if (session.OpeningCash.Cents < 0 ||
            session.ExpectedCash.Cents < 0 ||
            session.Variance.Cents < 0)
        {
            return Result.Fail(Error.Validation(
                "CashierSessions.InvalidMoneyAmount",
                "Cashier session money amounts cannot be negative when opening."));
        }

        if (session.ExpectedCash.Cents != session.OpeningCash.Cents)
        {
            return Result.Fail(Error.Validation(
                "CashierSessions.ExpectedCashMustMatchOpeningCash",
                "Expected cash must match opening cash when opening a cashier session."));
        }

        if (session.Variance.Cents != 0)
        {
            return Result.Fail(Error.Validation(
                "CashierSessions.OpenVarianceMustBeZero",
                "Variance must be zero when opening a cashier session."));
        }

        return Result.Success();
    }

    private static Result ValidateCloseRequest(
        Guid sessionId,
        Guid userId,
        Money countedCash)
    {
        if (sessionId == Guid.Empty)
        {
            return Result.Fail(Error.Validation(
                "CashierSessions.InvalidSessionId",
                "Cashier session ID is required."));
        }

        if (userId == Guid.Empty)
        {
            return Result.Fail(Error.Validation(
                "CashierSessions.InvalidUserId",
                "Cashier session user ID is required."));
        }

        if (countedCash.Cents < 0)
        {
            return Result.Fail(Error.Validation(
                "CashierSessions.InvalidMoneyAmount",
                "Counted cash cannot be negative."));
        }

        return Result.Success();
    }

    private static Result ValidateForceCloseRequest(
        Guid sessionId,
        Guid userId,
        Money? countedCash,
        string reason)
    {
        if (sessionId == Guid.Empty)
        {
            return Result.Fail(Error.Validation(
                "CashierSessions.InvalidSessionId",
                "Cashier session ID is required."));
        }

        if (userId == Guid.Empty)
        {
            return Result.Fail(Error.Validation(
                "CashierSessions.InvalidUserId",
                "Cashier session user ID is required."));
        }

        if (countedCash is Money money && money.Cents < 0)
        {
            return Result.Fail(Error.Validation(
                "CashierSessions.InvalidMoneyAmount",
                "Counted cash cannot be negative."));
        }

        if (string.IsNullOrWhiteSpace(reason))
        {
            return Result.Fail(Error.Validation(
                "CashierSessions.ForceCloseReasonRequired",
                "A reason is required when force closing a cashier session."));
        }

        return Result.Success();
    }

    private static object DbNullableText(string? value)
    {
        return string.IsNullOrWhiteSpace(value)
            ? DBNull.Value
            : value.Trim();
    }

    private static object DbNullableMoney(Money? value)
    {
        return value is Money money
            ? money.Cents
            : DBNull.Value;
    }

    private static bool IsUniqueConstraintViolation(SqliteException exception)
    {
        return exception.SqliteExtendedErrorCode is 1555 or 2067 ||
            exception.Message.Contains("UNIQUE constraint failed", StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsForeignKeyConstraintViolation(SqliteException exception)
    {
        return exception.SqliteExtendedErrorCode == 787 ||
            exception.Message.Contains("FOREIGN KEY constraint failed", StringComparison.OrdinalIgnoreCase);
    }

    private sealed record SessionSource(
        Guid SessionId,
        Guid UserId,
        DateTimeOffset OpenedAtUtc,
        long OpeningCashCents);

    private sealed record SessionFinancialSnapshot(
        DateTimeOffset ClosedAtUtc,
        long OpeningCashCents,
        long GrossSalesCents,
        long DiscountTotalCents,
        long NetSalesCents,
        long CashSalesCents,
        long NonCashSalesCents,
        int TransactionCount,
        long ExpectedClosingCashCents,
        long? DeclaredClosingCashCents,
        long? VarianceCents,
        CashierSessionStatus CloseStatus,
        string? CloseNotes,
        int SnapshotVersion,
        string SnapshotHash,
        DateTimeOffset CreatedAtUtc);
}
