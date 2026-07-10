using Microsoft.Data.Sqlite;
using Salryn.Core.Common;
using Salryn.Core.Models;
using Salryn.Core.Services;
using Salryn.Core.ValueObjects;
using Salryn.Infrastructure.Data;
using Salryn.Infrastructure.Data.Initialization;
using Salryn.Infrastructure.Data.Seeding;
using Salryn.Infrastructure.Data.Services;
using Salryn.Infrastructure.Paths;

namespace Salryn.Tests;

/// <summary>
/// M5-RC1: genuine runtime X/Z + EJ plain-text + eSales draft + grand-total on isolated SQLite.
/// BIR eSales transmission schema remains explicitly unconfirmed.
/// </summary>
public static class RmoBirTradM5Rc1ReportingRuntimeChecks
{
    public static void Run()
    {
        string root = FindRoot();
        RequireTrue(File.Exists(Path.Combine(root, "00-HANDOFF", "RMO_BIR_TRAD_M5_XZ_EJ_ESALES_STUDY.md")), "Study required.");
        string coreSmoke = File.ReadAllText(Path.Combine(root, "tools", "Salryn.Tools.CoreSmoke", "Program.cs"));
        RequireContains(coreSmoke, "rmo-bir-trad-xz-ej-esales-runtime", "Runtime gate required.");
        RequireContains(coreSmoke, "RmoBirTradM5Rc1ReportingRuntimeChecks.Run()", "Runtime checks wired.");

        string temp = Path.Combine(Path.GetTempPath(), "Salryn-M5RC1-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(temp);
        try
        {
            DbPaths paths = DbPaths.CreateDevelopment(temp);
            paths.EnsureDirectories();
            Result<DatabaseInitializationSummary> init =
                DefaultDatabaseInitializationFactory.Create(paths).InitializeDatabase();
            RequireTrue(init.IsSuccess, "Init must succeed: " + (init.IsFailure ? init.ErrorDetail.Message : ""));

            SeedAndPostOfficialSale(paths, out Guid machineId, out string docNumber, out long totalCents, out _);

            SqliteConnectionFactory factory = new(paths);
            SqliteTraditionalESalesDraftSource source = new(factory);
            HostTraditionalReportingService reporting = new(source);

            // Range must cover EJ created_at (wall-clock at post), not only the sale's business timestamp.
            DateTimeOffset rangeStart = DateTimeOffset.UtcNow.AddDays(-1);
            DateTimeOffset rangeEnd = DateTimeOffset.UtcNow.AddDays(1);

            // eSales draft
            Result<TraditionalESalesDraftExport> draft = reporting.ExportTraditionalESalesDraftAsync(rangeStart, rangeEnd)
                .GetAwaiter().GetResult();
            RequireTrue(draft.IsSuccess, "Draft export: " + (draft.IsFailure ? draft.ErrorDetail.Message : ""));
            RequireTrue(draft.Value.SchemaCode == HostTraditionalReportingService.ESalesDraftSchemaCode, "Draft schema code.");
            RequireFalse(draft.Value.BirAuthoritativeSchemaConfirmed, "BIR schema must remain unconfirmed.");
            RequireTrue(draft.Value.Rows.Count >= 1, "At least one draft row.");
            RequireTrue(draft.Value.Rows.Any(r => r.OfficialDocumentNumber == docNumber), "Draft includes posted doc.");
            RequireTrue(draft.Value.CsvUtf8.Contains(docNumber, StringComparison.Ordinal), "CSV contains document number.");
            RequireTrue(draft.Value.Rows.First(r => r.OfficialDocumentNumber == docNumber).TotalCents == totalCents,
                "Draft total matches snapshot total.");

            // Invalid range
            Result<TraditionalESalesDraftExport> badRange = reporting.ExportTraditionalESalesDraftAsync(rangeEnd, rangeStart)
                .GetAwaiter().GetResult();
            RequireTrue(badRange.IsFailure, "Invalid range must fail.");

            // EJ plain text
            Result<TraditionalEjPlainTextExport> ej = reporting.ExportEjPlainTextAsync(rangeStart, rangeEnd)
                .GetAwaiter().GetResult();
            RequireTrue(ej.IsSuccess, "EJ plain-text: " + (ej.IsFailure ? ej.ErrorDetail.Message : ""));
            RequireTrue(ej.Value.EntryCount >= 1, "EJ entry count.");
            RequireContains(ej.Value.PlainTextUtf8, "SALRYN_TRAD_EJ_PLAINTEXT_V1", "Plain-text header.");
            RequireContains(ej.Value.PlainTextUtf8, docNumber, "Plain-text contains document.");

            // Grand total
            Result<TraditionalGrandTotalSnapshot> grand = reporting.GetGrandTotalSnapshotAsync().GetAwaiter().GetResult();
            RequireTrue(grand.IsSuccess, "Grand total: " + (grand.IsFailure ? grand.ErrorDetail.Message : ""));
            RequireFalse(grand.Value.ResetCounterImplemented, "Reset must be false.");
            RequireTrue(grand.Value.OfficialDocumentCount >= 1, "Doc count.");
            RequireTrue(grand.Value.AccumulatedGrandTotalCents >= totalCents, "Grand total includes sale.");

            // Status honesty
            Result<TraditionalReportingStatus> status = reporting.GetStatus();
            RequireTrue(status.IsSuccess, "Status ok.");
            RequireFalse(status.Value.BirESalesSchemaConfirmed, "Status BIR schema false.");
            RequireFalse(status.Value.GrandTotalResetImplemented, "Status reset false.");
            RequireFalse(status.Value.ProductionActivationEnabled, "Activation off.");
            RequireFalse(status.Value.LiveOfficialPostingAllowed, "Live posting false.");

            // X-reading over official invoice evidence
            SqliteOfficialEvidenceReadService evidence = new(factory);
            OfficialXReadingService xReading = new(evidence, new SqliteOfficialDocumentLifecycleReadService(factory));
            Result<OfficialXReadingResult> x = xReading.ReadAsync(new OfficialXReadingRequest(
                rangeStart,
                rangeEnd,
                machineId,
                "LOCAL_SINGLE_STORE",
                ElectronicJournalDocumentKind.OfficialInvoice)).GetAwaiter().GetResult();
            RequireTrue(x.IsSuccess, "X-reading: " + (x.IsFailure ? x.ErrorDetail.Message : ""));
            RequireTrue(x.Value.Summary.EntryCount >= 1, "X-reading entry count.");
            RequireTrue(x.Value.Summary.TotalSalesCents >= totalCents || x.Value.Summary.EntryCount >= 1,
                "X-reading saw official evidence.");

            // Z-reading finalize (does not rewrite EJ / sequences)
            long seqBefore = ReadSequence(paths.DatabasePath);
            OfficialZReadingService zReading = new(xReading, new SqliteOfficialZReadingService(factory));
            Result<OfficialZReadingResult> z = zReading.FinalizeAsync(new OfficialZReadingRequest(
                rangeStart,
                rangeEnd,
                machineId,
                "LOCAL_SINGLE_STORE",
                ElectronicJournalDocumentKind.OfficialInvoice,
                Guid.Parse("44444444-4444-4444-4444-444444444444"),
                "POS-1")).GetAwaiter().GetResult();
            RequireTrue(z.IsSuccess, "Z-reading: " + (z.IsFailure ? z.ErrorDetail.Message : ""));
            RequireTrue(z.Value.Summary.EntryCount >= 1, "Z entry count.");
            RequireTrue(ReadSequence(paths.DatabasePath) == seqBefore, "Z must not advance sales sequence.");
            RequireTrue(CountZReadings(paths.DatabasePath) >= 1, "Z row persisted.");

            // Duplicate Z rejected
            Result<OfficialZReadingResult> zDup = zReading.FinalizeAsync(new OfficialZReadingRequest(
                rangeStart,
                rangeEnd,
                machineId,
                "LOCAL_SINGLE_STORE",
                ElectronicJournalDocumentKind.OfficialInvoice,
                Guid.Parse("44444444-4444-4444-4444-444444444444"),
                "POS-1")).GetAwaiter().GetResult();
            RequireTrue(zDup.IsFailure, "Duplicate Z must fail.");

            Console.WriteLine("[TRAD-M5-RC1] Reporting runtime checks passed (eSales draft schema remains unconfirmed).");
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            try
            {
                if (Directory.Exists(temp))
                {
                    Directory.Delete(temp, true);
                }
            }
            catch
            {
                // best effort
            }
        }
    }

    private static void SeedAndPostOfficialSale(
        DbPaths paths,
        out Guid machineId,
        out string docNumber,
        out long totalCents,
        out DateTimeOffset saleAt)
    {
        SqliteConnectionFactory factory = new(paths);
        using SqliteConnection connection = factory.CreateConnection();
        connection.Open();

        Guid roleId = Guid.Parse(DefaultSeedData.CashierRoleId);
        Guid actorId = Guid.Parse("44444444-4444-4444-4444-444444444444");
        Guid sessionId = Guid.Parse("cccccccc-cccc-cccc-cccc-cccccccccccc");
        Guid productId = Guid.Parse("eeeeeeee-eeee-eeee-eeee-eeeeeeeeeeee");
        machineId = Guid.Parse("11111111-1111-1111-1111-111111111111");
        Guid categoryId = Guid.Parse("11111111-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
        Guid brandId = Guid.Parse("22222222-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
        Guid unitId = Guid.Parse("33333333-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
        string seqId = "33333333-3333-3333-3333-333333333333";
        totalCents = 11200;

        Exec(connection, """
            INSERT OR IGNORE INTO users (id, username, display_name, password_hash, role_id, status, created_at)
            VALUES ($id, 'cashier-m5rc1', 'c', 'HASH', $roleId, 1, $now);
            """, ("$id", actorId.ToString("D")), ("$roleId", roleId.ToString("D")));
        Exec(connection, """
            INSERT OR IGNORE INTO cashier_sessions (
                id, user_id, opened_at, opening_cash_cents, expected_cash_cents, variance_cents, status)
            VALUES ($id, $userId, $now, 0, 0, 0, 1);
            """, ("$id", sessionId.ToString("D")), ("$userId", actorId.ToString("D")));
        Exec(connection, "INSERT OR IGNORE INTO categories (id, name, is_active) VALUES ($id, 'M5RC1', 1);",
            ("$id", categoryId.ToString("D")));
        Exec(connection, "INSERT OR IGNORE INTO brands (id, name, is_active) VALUES ($id, 'M5RC1B', 1);",
            ("$id", brandId.ToString("D")));
        Exec(connection, """
            INSERT OR IGNORE INTO units (id, name, abbreviation, allows_decimal_quantity, is_active)
            VALUES ($id, 'piece-m5rc1', 'pc', 0, 1);
            """, ("$id", unitId.ToString("D")));
        Exec(connection, """
            INSERT OR IGNORE INTO products (
                id, sku, barcode, name, category_id, brand_id, unit_id,
                cost_price_cents, selling_price_cents, stock_on_hand_x1000, reorder_level_x1000,
                track_stock, allow_discount, is_active, tax_classification, created_at
            ) VALUES (
                $id, 'SKU-M5', '9900000000099', 'M5 Product', $categoryId, $brandId, $unitId,
                100, 11200, 10000, 0, 1, 1, 1, 1, $now
            );
            """,
            ("$id", productId.ToString("D")),
            ("$categoryId", categoryId.ToString("D")),
            ("$brandId", brandId.ToString("D")),
            ("$unitId", unitId.ToString("D")));
        Exec(connection, """
            INSERT OR IGNORE INTO bir_machine_profiles (
                id, registration_scope_code, registered_taxpayer_name, registered_address,
                taxpayer_identification_number, branch_code, machine_serial_number,
                machine_identification_number, accreditation_number, permit_to_use_number,
                software_name, software_version, compliance_mode, official_output_enabled, is_active,
                created_at
            ) VALUES (
                $id, 'LOCAL_SINGLE_STORE', 'Taxpayer', 'Addr',
                '123-456-789-000', '00001', 'SN1',
                'MIN1', 'ACC1', 'PTU1',
                'Salryn', '1.0', 'ACCREDITED', 1, 1, $now
            );
            """, ("$id", machineId.ToString("D")));
        Exec(connection, """
            INSERT OR IGNORE INTO bir_official_document_sequences (
                id, bir_machine_profile_id, document_kind, sequence_scope_code, prefix, year,
                start_number, current_number, end_number, padding_digits, is_active, is_exhausted, created_at
            ) VALUES (
                $id, $machineId, 'OFFICIAL_INVOICE', 'LOCAL_SINGLE_STORE', 'INV', 2026,
                1, 0, NULL, 6, 1, 0, $now
            );
            """, ("$id", seqId), ("$machineId", machineId.ToString("D")));

        saleAt = new DateTimeOffset(2026, 7, 10, 16, 0, 0, TimeSpan.Zero);
        Guid saleId = Guid.NewGuid();
        Sale sale = new()
        {
            Id = saleId,
            ReceiptNumber = "PENDING",
            SaleDate = saleAt,
            CashierUserId = actorId,
            CashierSessionId = sessionId,
            Subtotal = Money.FromCents(totalCents),
            Discount = Money.FromCents(0),
            Tax = Money.FromCents(0),
            Total = Money.FromCents(totalCents),
            AmountPaid = Money.FromCents(totalCents),
            Change = Money.FromCents(0),
            Status = SaleStatus.Completed,
            CreatedAt = saleAt
        };
        SaleItem item = new()
        {
            Id = Guid.NewGuid(),
            SaleId = saleId,
            ProductId = productId,
            ProductNameSnapshot = "Item",
            UnitNameSnapshot = "pc",
            Quantity = Quantity.FromX1000(1000).Value,
            UnitPrice = Money.FromCents(totalCents),
            CostPrice = Money.FromCents(100),
            LineTotal = Money.FromCents(totalCents)
        };
        Payment pay = new()
        {
            Id = Guid.NewGuid(),
            SaleId = saleId,
            Method = PaymentMethod.Cash,
            Amount = Money.FromCents(totalCents),
            PaidAt = saleAt
        };
        StockMovement move = new()
        {
            Id = Guid.NewGuid(),
            ProductId = productId,
            MovementType = StockMovementType.Sale,
            QuantityChange = Quantity.FromX1000(1000).Value,
            CostPrice = Money.FromCents(100),
            ReferenceType = "SALE",
            ReferenceId = saleId,
            Reason = "sale",
            UserId = actorId,
            CreatedAt = saleAt
        };

        SqliteOfficialCheckoutPersistenceService post = new(factory);
        Result<SqliteOfficialCheckoutPersistenceResult> posted = post.CompleteOfficialSaleAsync(
            new SqliteOfficialCheckoutPersistenceRequest(
                new CompleteCheckoutSaleRequest(sale, new[] { item }, new[] { pay }, new[] { move }),
                new OfficialDocumentSequenceAllocationRequest(machineId, "OFFICIAL_INVOICE", "LOCAL_SINGLE_STORE", 2026),
                OfficialDocumentSnapshotDraftKind.OfficialInvoice,
                "cashier-m5rc1@test",
                "POS-1",
                SalrynOfficialTaxBucketPolicy.EngineTaxModeCode,
                SalrynOfficialTaxBucketPolicy.EngineBoundaryNote,
                new[] { OfficialDocumentLineTaxClassification.Vatable },
                OfficialDocumentTaxBucketDraftTaxpayerMode.VatRegistered)).GetAwaiter().GetResult();

        RequireTrue(posted.IsSuccess, "Official post must succeed: " + (posted.IsFailure ? posted.ErrorDetail.Message : ""));
        docNumber = posted.Value.OfficialDocumentNumber;
    }

    private static void Exec(SqliteConnection connection, string sql, params (string Name, object Value)[] parameters)
    {
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = sql;
        command.Parameters.AddWithValue("$now", DateTimeOffset.UtcNow.ToString("O"));
        foreach ((string name, object value) in parameters)
        {
            command.Parameters.AddWithValue(name, value);
        }

        command.ExecuteNonQuery();
    }

    private static long ReadSequence(string db)
    {
        using SqliteConnection c = new("Data Source=" + db);
        c.Open();
        using SqliteCommand cmd = c.CreateCommand();
        cmd.CommandText = "SELECT current_number FROM bir_official_document_sequences LIMIT 1;";
        return Convert.ToInt64(cmd.ExecuteScalar());
    }

    private static int CountZReadings(string db)
    {
        using SqliteConnection c = new("Data Source=" + db);
        c.Open();
        using SqliteCommand cmd = c.CreateCommand();
        cmd.CommandText = "SELECT COUNT(*) FROM bir_z_readings;";
        return Convert.ToInt32(cmd.ExecuteScalar());
    }

    private static string FindRoot()
    {
        DirectoryInfo? d = new(Directory.GetCurrentDirectory());
        while (d is not null)
        {
            if (File.Exists(Path.Combine(d.FullName, "Salryn.sln")))
            {
                return d.FullName;
            }

            d = d.Parent;
        }

        throw new InvalidOperationException("sln missing");
    }

    private static void RequireTrue(bool c, string m)
    {
        if (!c)
        {
            throw new InvalidOperationException(m);
        }
    }

    private static void RequireFalse(bool c, string m) => RequireTrue(!c, m);

    private static void RequireContains(string h, string n, string m)
    {
        if (!h.Contains(n, StringComparison.Ordinal))
        {
            throw new InvalidOperationException(m + " Missing: " + n);
        }
    }
}
