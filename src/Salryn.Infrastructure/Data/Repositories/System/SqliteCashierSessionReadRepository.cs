using Microsoft.Data.Sqlite;
using Salryn.Core.Common;
using Salryn.Core.Models;
using Salryn.Core.ReadModels;
using Salryn.Core.Repositories;

namespace Salryn.Infrastructure.Data.Repositories.System;

public sealed class SqliteCashierSessionReadRepository :
    SqliteRepositoryBase,
    ICashierSessionReadRepository
{
    public SqliteCashierSessionReadRepository(SqliteConnectionFactory connectionFactory)
        : base(connectionFactory)
    {
    }

    public Task<Result<CashierSessionReadModel?>> FindOpenSessionByUserIdAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        try
        {
            using var connection = CreateOpenConnection();
            using var command = connection.CreateCommand();

            command.CommandText = CashierSessionSelectSql + Environment.NewLine + """
                WHERE cs.user_id = $userId
                  AND cs.status = $openStatus
                ORDER BY cs.opened_at DESC
                LIMIT 1;
                """;

            command.Parameters.AddWithValue("$userId", userId.ToString("D"));
            command.Parameters.AddWithValue("$openStatus", Convert.ToInt32(CashierSessionStatus.Open));

            using var reader = command.ExecuteReader();

            CashierSessionReadModel? session = reader.Read()
                ? MapSession(reader)
                : null;

            return Task.FromResult(Result<CashierSessionReadModel?>.Success(session));
        }
        catch (Exception ex) when (ex is SqliteException or InvalidOperationException or FormatException or OverflowException)
        {
            return Task.FromResult(Unexpected<CashierSessionReadModel?>(
                "CashierSessions.FindOpenByUserFailed",
                ex));
        }
    }

    public Task<Result<CashierSessionReadModel?>> FindByIdAsync(
        Guid sessionId,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        try
        {
            using var connection = CreateOpenConnection();
            using var command = connection.CreateCommand();

            command.CommandText = CashierSessionSelectSql + Environment.NewLine + """
                WHERE cs.id = $sessionId
                LIMIT 1;
                """;

            command.Parameters.AddWithValue("$sessionId", sessionId.ToString("D"));

            using var reader = command.ExecuteReader();

            CashierSessionReadModel? session = reader.Read()
                ? MapSession(reader)
                : null;

            return Task.FromResult(Result<CashierSessionReadModel?>.Success(session));
        }
        catch (Exception ex) when (ex is SqliteException or InvalidOperationException or FormatException or OverflowException)
        {
            return Task.FromResult(Unexpected<CashierSessionReadModel?>(
                "CashierSessions.FindByIdFailed",
                ex));
        }
    }

    public Task<Result<CashierSessionReportReadModel?>> FindReportBySessionIdAsync(
        Guid sessionId,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (sessionId == Guid.Empty)
        {
            return Task.FromResult(Result<CashierSessionReportReadModel?>.Fail(Error.Validation(
                "CashierSessionReports.InvalidSessionId",
                "Cashier session ID is required.")));
        }

        try
        {
            using var connection = CreateOpenConnection();
            using var command = connection.CreateCommand();

            command.CommandText = """
                SELECT
                    r.session_id,
                    r.cashier_user_id,
                    u.display_name AS cashier_display_name,
                    r.opened_at_utc,
                    r.closed_at_utc,
                    r.opening_cash_cents,
                    r.gross_sales_cents,
                    r.discount_total_cents,
                    r.net_sales_cents,
                    r.cash_sales_cents,
                    r.noncash_sales_cents,
                    r.transaction_count,
                    r.expected_closing_cash_cents,
                    r.declared_closing_cash_cents,
                    r.variance_cents,
                    r.close_status,
                    r.close_notes,
                    r.snapshot_version,
                    r.snapshot_hash,
                    r.created_at_utc
                FROM cashier_session_reports r
                INNER JOIN users u ON u.id = r.cashier_user_id
                WHERE r.session_id = $sessionId
                LIMIT 1;
                """;

            command.Parameters.AddWithValue("$sessionId", sessionId.ToString("D"));

            using var reader = command.ExecuteReader();
            CashierSessionReportReadModel? report = reader.Read()
                ? MapReport(reader)
                : null;

            return Task.FromResult(Result<CashierSessionReportReadModel?>.Success(report));
        }
        catch (Exception ex) when (ex is SqliteException or InvalidOperationException or FormatException or OverflowException)
        {
            return Task.FromResult(Unexpected<CashierSessionReportReadModel?>(
                "CashierSessionReports.FindBySessionFailed",
                ex));
        }
    }

    private static CashierSessionReadModel MapSession(SqliteDataReader reader)
    {
        return new CashierSessionReadModel(
            reader.GetGuidValue("id"),
            reader.GetGuidValue("user_id"),
            reader.GetStringValue("user_display_name"),
            reader.GetDateTimeOffsetValue("opened_at"),
            reader.GetNullableDateTimeOffsetValue("closed_at"),
            reader.GetMoneyValue("opening_cash_cents"),
            reader.GetMoneyValue("expected_cash_cents"),
            reader.GetNullableMoneyValue("counted_cash_cents"),
            reader.GetMoneyValue("variance_cents"),
            reader.GetEnumValue<CashierSessionStatus>("status"),
            reader.GetNullableString("notes"));
    }

    private static CashierSessionReportReadModel MapReport(SqliteDataReader reader)
    {
        return new CashierSessionReportReadModel(
            reader.GetGuidValue("session_id"),
            reader.GetGuidValue("cashier_user_id"),
            reader.GetStringValue("cashier_display_name"),
            reader.GetDateTimeOffsetValue("opened_at_utc"),
            reader.GetDateTimeOffsetValue("closed_at_utc"),
            reader.GetMoneyValue("opening_cash_cents"),
            reader.GetMoneyValue("gross_sales_cents"),
            reader.GetMoneyValue("discount_total_cents"),
            reader.GetMoneyValue("net_sales_cents"),
            reader.GetMoneyValue("cash_sales_cents"),
            reader.GetMoneyValue("noncash_sales_cents"),
            checked((int)reader.GetInt64(reader.GetOrdinal("transaction_count"))),
            reader.GetMoneyValue("expected_closing_cash_cents"),
            reader.GetNullableMoneyValue("declared_closing_cash_cents"),
            reader.GetNullableMoneyValue("variance_cents"),
            reader.GetEnumValue<CashierSessionStatus>("close_status"),
            reader.GetNullableString("close_notes"),
            checked((int)reader.GetInt64(reader.GetOrdinal("snapshot_version"))),
            reader.GetStringValue("snapshot_hash"),
            reader.GetDateTimeOffsetValue("created_at_utc"));
    }

    private const string CashierSessionSelectSql = """
        SELECT
            cs.id,
            cs.user_id,
            u.display_name AS user_display_name,
            cs.opened_at,
            cs.closed_at,
            cs.opening_cash_cents,
            cs.expected_cash_cents,
            cs.counted_cash_cents,
            cs.variance_cents,
            cs.status,
            cs.notes
        FROM cashier_sessions cs
        INNER JOIN users u ON u.id = cs.user_id
        """;
}
