using Microsoft.Data.Sqlite;
using Salryn.Api.Local.Services;
using Salryn.Core.Models;
using Salryn.Core.ReadModels;
using Salryn.Core.Services;
using Salryn.Infrastructure.Data;
using Salryn.Infrastructure.Data.Initialization;
using Salryn.Infrastructure.Data.Repositories;
using Salryn.Infrastructure.Paths;

internal static class CashierSessionReportSmokeChecks
{
    public static void Run(string projectRoot)
    {
        _ = projectRoot;

        Console.WriteLine("===== CAFE CASHIER SESSION REPORT SMOKE CHECKS =====");

        string isolatedRoot = Path.Combine(
            Path.GetTempPath(),
            "salryn-cafe-session-report-" + Guid.NewGuid().ToString("N"));

        try
        {
            DatabaseInitializationOrchestrator orchestrator =
                DefaultDatabaseInitializationFactory.CreateDevelopment(isolatedRoot);

            var init = orchestrator.InitializeDatabase();
            if (init.IsFailure)
            {
                throw new InvalidOperationException("Cafe session report database initialization failed: " + init.Error);
            }

            DbPaths paths = DbPaths.CreateDevelopment(isolatedRoot);
            SqliteConnectionFactory connectionFactory = new(paths);
            Guid cashierUserId = SeedCashier(connectionFactory);

            SqliteRepositoryFactory repositories = new(connectionFactory);
            CashierSessionService cashierSessions = new(
                repositories.CreateCashierSessionWriteRepository(),
                repositories.CreateCashierSessionReadRepository());

            HostOperatorShiftApiService hostShift = new(cashierSessions);

            HostOperatorShiftOperationResult opened = hostShift
                .OpenShiftAsync(cashierUserId, openingCashCents: 0)
                .GetAwaiter()
                .GetResult();

            Require(opened.Ok, "Cafe report smoke failed to open cashier session: " + opened.Message);
            Require(opened.Shift is not null, "Cafe report smoke expected open shift response.");
            Require(opened.Shift!.ShiftState == "Open", "Cafe report smoke expected Open shift state.");
            Require(opened.Report is null, "Open shift must not expose a finalized sales report.");

            Guid sessionId = Guid.Parse(opened.Shift.ShiftId!);

            InsertCompletedCashSale(
                connectionFactory,
                cashierUserId,
                sessionId,
                grossCents: 100_000,
                discountCents: 10_000,
                netCents: 90_000,
                tenderedCashCents: 100_000,
                changeCents: 10_000);

            HostOperatorShiftOperationResult live = hostShift
                .ReadShiftAsync(cashierUserId)
                .GetAwaiter()
                .GetResult();

            Require(live.Ok && live.Shift is not null, "Cafe report smoke could not read open shift.");
            Require(live.Report is null, "Blind close failed: live/open shift exposed report totals before declaration.");

            // Expected drawer cash is 900.00. The cashier declares 1,000.00 without seeing
            // the expected amount; the finalized report must then expose a +100.00 excess.
            HostOperatorShiftOperationResult closed = hostShift
                .CloseShiftAsync(
                    cashierUserId,
                    closingCashCents: 100_000,
                    notes: "Cafe M1 blind close smoke")
                .GetAwaiter()
                .GetResult();

            Require(closed.Ok, "Cafe report smoke failed to close cashier session: " + closed.Message);
            Require(closed.Report is not null, "Closed shift must return finalized cashier session report.");

            var report = closed.Report!;

            Require(report.ShiftId == sessionId.ToString("D"), "Final report session id mismatch.");
            Require(report.GrossSalesCents == 100_000, "Final report gross sales mismatch.");
            Require(report.DiscountTotalCents == 10_000, "Final report discount mismatch.");
            Require(report.NetSalesCents == 90_000, "Final report net sales mismatch.");
            Require(report.CashSalesCents == 90_000, "Final report cash sales mismatch.");
            Require(report.NonCashSalesCents == 0, "Final report non-cash sales mismatch.");
            Require(report.TransactionCount == 1, "Final report transaction count mismatch.");
            Require(report.ExpectedClosingCashCents == 90_000, "Final report expected cash mismatch.");
            Require(report.DeclaredClosingCashCents == 100_000, "Final report declared cash mismatch.");
            Require(report.VarianceCents == 10_000, "Final report variance should be +100.00 excess.");
            Require(!string.IsNullOrWhiteSpace(report.SnapshotHash), "Final report snapshot hash is required.");

            CashierSessionReportReadModel? stored = cashierSessions
                .FindReportBySessionIdAsync(sessionId)
                .GetAwaiter()
                .GetResult()
                .Value;

            Require(stored is not null, "Finalized cashier session report was not persisted.");
            Require(stored!.SnapshotHash == report.SnapshotHash, "Persisted report hash mismatch.");

            VerifyDatabaseImmutability(connectionFactory, sessionId);

            HostOperatorShiftOperationResult duplicateClose = hostShift
                .CloseShiftAsync(cashierUserId, 100_000, "duplicate close")
                .GetAwaiter()
                .GetResult();

            Require(!duplicateClose.Ok, "A finalized cashier session must not be closed twice.");
            Require(
                duplicateClose.Code == "HostOperator.Shift.NoneToClose",
                "Duplicate close returned unexpected code: " + duplicateClose.Code);

            Console.WriteLine("Cafe cashier session report smoke checks succeeded.");
            Console.WriteLine();
        }
        finally
        {
            try
            {
                if (Directory.Exists(isolatedRoot))
                {
                    Directory.Delete(isolatedRoot, recursive: true);
                }
            }
            catch
            {
                // Best-effort test cleanup only. The test result is determined by assertions above.
            }
        }
    }

    private static Guid SeedCashier(SqliteConnectionFactory connectionFactory)
    {
        Guid roleId = Guid.NewGuid();
        Guid userId = Guid.NewGuid();
        DateTimeOffset now = DateTimeOffset.UtcNow;

        using SqliteConnection connection = connectionFactory.CreateConnection();
        connection.Open();

        using SqliteTransaction transaction = connection.BeginTransaction();

        using (SqliteCommand role = connection.CreateCommand())
        {
            role.Transaction = transaction;
            role.CommandText = """
                INSERT INTO roles (id, name, is_system_role, created_at)
                VALUES ($id, $name, 0, $createdAt);
                """;
            role.Parameters.AddWithValue("$id", roleId.ToString("D"));
            role.Parameters.AddWithValue("$name", "Cafe M1 Smoke Cashier");
            role.Parameters.AddWithValue("$createdAt", now.ToString("O"));
            role.ExecuteNonQuery();
        }

        using (SqliteCommand user = connection.CreateCommand())
        {
            user.Transaction = transaction;
            user.CommandText = """
                INSERT INTO users (
                    id, username, display_name, password_hash, role_id, status, created_at, updated_at
                ) VALUES (
                    $id, $username, $displayName, $passwordHash, $roleId, $status, $createdAt, NULL
                );
                """;
            user.Parameters.AddWithValue("$id", userId.ToString("D"));
            user.Parameters.AddWithValue("$username", "cafe-m1-smoke-" + Guid.NewGuid().ToString("N"));
            user.Parameters.AddWithValue("$displayName", "Cafe M1 Smoke Cashier");
            user.Parameters.AddWithValue("$passwordHash", "not-used-by-smoke");
            user.Parameters.AddWithValue("$roleId", roleId.ToString("D"));
            user.Parameters.AddWithValue("$status", Convert.ToInt32(UserStatus.Active));
            user.Parameters.AddWithValue("$createdAt", now.ToString("O"));
            user.ExecuteNonQuery();
        }

        transaction.Commit();
        return userId;
    }

    private static void InsertCompletedCashSale(
        SqliteConnectionFactory connectionFactory,
        Guid cashierUserId,
        Guid sessionId,
        long grossCents,
        long discountCents,
        long netCents,
        long tenderedCashCents,
        long changeCents)
    {
        Guid saleId = Guid.NewGuid();
        DateTimeOffset now = DateTimeOffset.UtcNow;

        using SqliteConnection connection = connectionFactory.CreateConnection();
        connection.Open();
        using SqliteTransaction transaction = connection.BeginTransaction();

        using (SqliteCommand sale = connection.CreateCommand())
        {
            sale.Transaction = transaction;
            sale.CommandText = """
                INSERT INTO sales (
                    id,
                    receipt_no,
                    sale_date,
                    cashier_user_id,
                    cashier_session_id,
                    subtotal_cents,
                    discount_cents,
                    tax_cents,
                    total_cents,
                    amount_paid_cents,
                    change_cents,
                    status,
                    voided_by_user_id,
                    void_reason,
                    voided_at,
                    receipt_snapshot,
                    created_at
                ) VALUES (
                    $id,
                    $receiptNo,
                    $saleDate,
                    $cashierUserId,
                    $cashierSessionId,
                    $subtotalCents,
                    $discountCents,
                    0,
                    $totalCents,
                    $amountPaidCents,
                    $changeCents,
                    $status,
                    NULL,
                    NULL,
                    NULL,
                    $receiptSnapshot,
                    $createdAt
                );
                """;
            sale.Parameters.AddWithValue("$id", saleId.ToString("D"));
            sale.Parameters.AddWithValue("$receiptNo", "CAFE-M1-" + Guid.NewGuid().ToString("N"));
            sale.Parameters.AddWithValue("$saleDate", now.ToString("O"));
            sale.Parameters.AddWithValue("$cashierUserId", cashierUserId.ToString("D"));
            sale.Parameters.AddWithValue("$cashierSessionId", sessionId.ToString("D"));
            sale.Parameters.AddWithValue("$subtotalCents", grossCents);
            sale.Parameters.AddWithValue("$discountCents", discountCents);
            sale.Parameters.AddWithValue("$totalCents", netCents);
            sale.Parameters.AddWithValue("$amountPaidCents", tenderedCashCents);
            sale.Parameters.AddWithValue("$changeCents", changeCents);
            sale.Parameters.AddWithValue("$status", Convert.ToInt32(SaleStatus.Completed));
            sale.Parameters.AddWithValue("$receiptSnapshot", "Cafe M1 session report smoke receipt");
            sale.Parameters.AddWithValue("$createdAt", now.ToString("O"));
            sale.ExecuteNonQuery();
        }

        using (SqliteCommand payment = connection.CreateCommand())
        {
            payment.Transaction = transaction;
            payment.CommandText = """
                INSERT INTO payments (id, sale_id, method, amount_cents, paid_at)
                VALUES ($id, $saleId, $method, $amountCents, $paidAt);
                """;
            payment.Parameters.AddWithValue("$id", Guid.NewGuid().ToString("D"));
            payment.Parameters.AddWithValue("$saleId", saleId.ToString("D"));
            payment.Parameters.AddWithValue("$method", Convert.ToInt32(PaymentMethod.Cash));
            payment.Parameters.AddWithValue("$amountCents", tenderedCashCents);
            payment.Parameters.AddWithValue("$paidAt", now.ToString("O"));
            payment.ExecuteNonQuery();
        }

        transaction.Commit();
    }

    private static void VerifyDatabaseImmutability(
        SqliteConnectionFactory connectionFactory,
        Guid sessionId)
    {
        using SqliteConnection connection = connectionFactory.CreateConnection();
        connection.Open();

        bool updateBlocked = false;
        try
        {
            using SqliteCommand update = connection.CreateCommand();
            update.CommandText = """
                UPDATE cashier_session_reports
                SET gross_sales_cents = gross_sales_cents + 1
                WHERE session_id = $sessionId;
                """;
            update.Parameters.AddWithValue("$sessionId", sessionId.ToString("D"));
            update.ExecuteNonQuery();
        }
        catch (SqliteException ex) when (
            ex.Message.Contains("immutable", StringComparison.OrdinalIgnoreCase))
        {
            updateBlocked = true;
        }

        Require(updateBlocked, "Database allowed mutation of finalized cashier session report.");

        bool deleteBlocked = false;
        try
        {
            using SqliteCommand delete = connection.CreateCommand();
            delete.CommandText = "DELETE FROM cashier_session_reports WHERE session_id = $sessionId;";
            delete.Parameters.AddWithValue("$sessionId", sessionId.ToString("D"));
            delete.ExecuteNonQuery();
        }
        catch (SqliteException ex) when (
            ex.Message.Contains("immutable", StringComparison.OrdinalIgnoreCase))
        {
            deleteBlocked = true;
        }

        Require(deleteBlocked, "Database allowed deletion of finalized cashier session report.");
    }

    private static void Require(bool condition, string message)
    {
        if (!condition)
        {
            throw new InvalidOperationException(message);
        }
    }
}
