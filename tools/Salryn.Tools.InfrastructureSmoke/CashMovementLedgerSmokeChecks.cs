using Microsoft.Data.Sqlite;
using Salryn.Composition.Local;
using Salryn.Core.Common;
using Salryn.Core.Models;
using Salryn.Core.ReadModels;
using Salryn.Core.Services;
using Salryn.Core.ValueObjects;
using Salryn.Infrastructure.Data;
using Salryn.Infrastructure.Data.Bootstrap;
using Salryn.Infrastructure.Data.Repositories;
using Salryn.Infrastructure.Paths;

internal static class CashMovementLedgerSmokeChecks
{
    public static void Run(string projectRoot)
    {
        Console.WriteLine("===== CAFE M1A CASH MOVEMENT LEDGER SMOKE CHECKS =====");

        string tempRoot = Path.Combine(
            Path.GetTempPath(),
            "salryn-cafe-m1a-" + Guid.NewGuid().ToString("N"));

        try
        {
            DbPaths paths = DbPaths.CreateDevelopment(tempRoot);
            SalrynLocalComposition composition = SalrynLocalComposition.Create(paths);
            composition.InitializeDatabaseAsync().GetAwaiter().GetResult();

            RequireSuccess(
                composition.DatabaseInitialization.CreateFirstAdmin(new AdminBootstrapRequest(
                    "Cafe M1A Store",
                    null,
                    null,
                    null,
                    null,
                    80,
                    "cafe-m1a-admin",
                    "Cafe M1A Admin",
                    "StrongAdmin123!")),
                "CafeM1A.Bootstrap");

            UserReadModel cashier = RequireValue(
                composition.UserReadRepository.FindByUsernameAsync("cafe-m1a-admin")
                    .GetAwaiter().GetResult(),
                "CafeM1A.FindCashier")
                ?? throw new InvalidOperationException("CafeM1A cashier was not found after bootstrap.");

            SqliteRepositoryFactory repositories = new(composition.ConnectionFactory);
            CashierSessionService cashierSessions = new(
                repositories.CreateCashierSessionWriteRepository(),
                repositories.CreateCashierSessionReadRepository());
            PosCheckoutService checkout = new(composition.SaleWriteRepository, cashierSessions);

            SeedIds seedIds = GetSeedIds(composition);
            Product product = CreateProduct(seedIds);
            RequireSuccess(
                composition.ProductWriteRepository.AddAsync(product).GetAwaiter().GetResult(),
                "CafeM1A.AddProduct");

            CashierSessionReadModel session = RequireValue(
                cashierSessions.OpenAsync(new OpenCashierSessionRequest(
                    cashier.Id,
                    Money.FromCents(100000),
                    "Cafe M1A ledger smoke open")).GetAwaiter().GetResult(),
                "CafeM1A.OpenSession");

            VerifySchema(paths.DatabasePath);

            // ₱405 sale, ₱1,005 cash tender, ₱600 change => +₱405 drawer movement.
            SalePackage overTender = CreatePackage(
                product,
                seedIds.UnitName,
                cashier.Id,
                session.Id,
                totalCents: 40500,
                quantityX1000: 1000,
                payments: new[] { new PaymentDraft(PaymentMethod.Cash, 100500) },
                changeCents: 60000,
                customerId: null,
                balanceDueCents: 0,
                paymentStatus: SalePaymentStatus.Paid,
                receiptPrefix: "CAFE-M1A-OVERTENDER");

            RequireSuccess(
                checkout.CompleteSaleAsync(overTender.ToRequest()).GetAwaiter().GetResult(),
                "CafeM1A.OverTenderCheckout");

            CashMovementRow retained = RequireSingleSaleCashMovement(
                paths.DatabasePath,
                overTender.Sale.Id,
                expectedDeltaCents: 40500,
                expectedSessionId: session.Id,
                "CafeM1A.OverTenderMovement");

            // Retrying the identical sale cannot create a second sale or movement.
            Result duplicate = checkout.CompleteSaleAsync(overTender.ToRequest()).GetAwaiter().GetResult();
            Require(duplicate.IsFailure, "CafeM1A duplicate checkout must fail.");
            Require(
                CountSaleCashMovements(paths.DatabasePath, overTender.Sale.Id) == 1,
                "CafeM1A duplicate checkout created another cash movement.");

            // A void compensates cash instead of mutating the original movement.
            StockMovement reversalStock = new()
            {
                Id = Guid.NewGuid(),
                ProductId = product.Id,
                MovementType = StockMovementType.VoidSale,
                QuantityChange = QuantityX1000(1000),
                CostPrice = product.CostPrice,
                ReferenceType = "SALE",
                ReferenceId = overTender.Sale.Id,
                Reason = "Cafe M1A cash reversal smoke",
                UserId = cashier.Id,
                CreatedAt = DateTimeOffset.UtcNow
            };

            RequireSuccess(
                composition.SaleWriteRepository.MarkVoidedAsync(
                    overTender.Sale.Id,
                    cashier.Id,
                    "Cafe M1A void compensation",
                    new[] { reversalStock }).GetAwaiter().GetResult(),
                "CafeM1A.VoidCashSale");

            CashMovementRow compensation = RequireSingleReversal(
                paths.DatabasePath,
                retained.Id,
                expectedDeltaCents: -40500,
                expectedSessionId: session.Id,
                "CafeM1A.VoidCompensation");
            Require(
                compensation.ReferenceId == overTender.Sale.Id,
                "CafeM1A cash reversal must reference the voided sale.");
            VerifyAppendOnlyProtection(paths.DatabasePath, retained.Id);

            Guid customerId = CreateCustomer(paths.DatabasePath, cashier.Id);

            // ₱100 total split as ₱60 cash + ₱40 AR => +₱60 drawer movement only.
            SalePackage split = CreatePackage(
                product,
                seedIds.UnitName,
                cashier.Id,
                session.Id,
                totalCents: 10000,
                quantityX1000: 1000,
                payments: new[]
                {
                    new PaymentDraft(PaymentMethod.Cash, 6000),
                    new PaymentDraft(PaymentMethod.AccountsReceivable, 4000)
                },
                changeCents: 0,
                customerId: customerId,
                balanceDueCents: 4000,
                paymentStatus: SalePaymentStatus.Partial,
                receiptPrefix: "CAFE-M1A-SPLIT");

            RequireSuccess(
                checkout.CompleteSaleAsync(split.ToRequest()).GetAwaiter().GetResult(),
                "CafeM1A.SplitCheckout");
            _ = RequireSingleSaleCashMovement(
                paths.DatabasePath,
                split.Sale.Id,
                expectedDeltaCents: 6000,
                expectedSessionId: session.Id,
                "CafeM1A.SplitCashMovement");
            Require(
                GetScalar(paths.DatabasePath,
                    "SELECT COUNT(*) FROM accounts_receivable_entries WHERE sale_id=$id AND entry_type='CreditSale';",
                    split.Sale.Id) == 1,
                "CafeM1A split checkout must preserve one AR debit.");

            // AR-only sale creates no physical cash movement.
            SalePackage arOnly = CreatePackage(
                product,
                seedIds.UnitName,
                cashier.Id,
                session.Id,
                totalCents: 8000,
                quantityX1000: 1000,
                payments: new[] { new PaymentDraft(PaymentMethod.AccountsReceivable, 8000) },
                changeCents: 0,
                customerId: customerId,
                balanceDueCents: 8000,
                paymentStatus: SalePaymentStatus.Credit,
                receiptPrefix: "CAFE-M1A-ARONLY");

            RequireSuccess(
                checkout.CompleteSaleAsync(arOnly.ToRequest()).GetAwaiter().GetResult(),
                "CafeM1A.ArOnlyCheckout");
            Require(
                CountSaleCashMovements(paths.DatabasePath, arOnly.Sale.Id) == 0,
                "CafeM1A AR-only checkout must not affect drawer cash.");

            // Cash movement is inserted before stock mutation inside the same SQLite transaction.
            // A later stock failure must roll sale/payment/cash movement back together.
            SalePackage rollback = CreatePackage(
                product,
                seedIds.UnitName,
                cashier.Id,
                session.Id,
                totalCents: 9000,
                quantityX1000: 200000,
                payments: new[] { new PaymentDraft(PaymentMethod.Cash, 9000) },
                changeCents: 0,
                customerId: null,
                balanceDueCents: 0,
                paymentStatus: SalePaymentStatus.Paid,
                receiptPrefix: "CAFE-M1A-ROLLBACK");

            Result rollbackResult = checkout.CompleteSaleAsync(rollback.ToRequest()).GetAwaiter().GetResult();
            Require(
                rollbackResult.IsFailure && rollbackResult.ErrorDetail.Code == "Sales.NegativeStockNotAllowed",
                "CafeM1A expected negative-stock checkout failure.");
            Require(
                GetScalar(paths.DatabasePath, "SELECT COUNT(*) FROM sales WHERE id=$id;", rollback.Sale.Id) == 0,
                "CafeM1A failed checkout must roll back sale row.");
            Require(
                GetScalar(paths.DatabasePath, "SELECT COUNT(*) FROM payments WHERE sale_id=$id;", rollback.Sale.Id) == 0,
                "CafeM1A failed checkout must roll back payment rows.");
            Require(
                CountSaleCashMovements(paths.DatabasePath, rollback.Sale.Id) == 0,
                "CafeM1A failed checkout must roll back cash movement.");

            Console.WriteLine("Cafe M1A cash movement ledger smoke checks succeeded.");
            Console.WriteLine();
        }
        finally
        {
            SqliteConnectionFactory.ClearAllPools();
            if (Directory.Exists(tempRoot))
            {
                Directory.Delete(tempRoot, true);
            }
        }
    }

    private static SeedIds GetSeedIds(SalrynLocalComposition composition)
    {
        IReadOnlyList<CategoryReadModel> categories = RequireValue(
            composition.CatalogReadRepository.GetCategoriesAsync().GetAwaiter().GetResult(),
            "CafeM1A.Categories");
        IReadOnlyList<BrandReadModel> brands = RequireValue(
            composition.CatalogReadRepository.GetBrandsAsync().GetAwaiter().GetResult(),
            "CafeM1A.Brands");
        IReadOnlyList<UnitReadModel> units = RequireValue(
            composition.CatalogReadRepository.GetUnitsAsync().GetAwaiter().GetResult(),
            "CafeM1A.Units");

        Require(categories.Count > 0 && brands.Count > 0 && units.Count > 0,
            "CafeM1A seed catalog is incomplete.");

        return new SeedIds(categories[0].Id, brands[0].Id, units[0].Id, units[0].Name);
    }

    private static Product CreateProduct(SeedIds ids)
    {
        return new Product
        {
            Id = Guid.NewGuid(),
            Sku = "CAFE-M1A-LEDGER",
            Barcode = null,
            Name = "Cafe M1A Ledger Product",
            CategoryId = ids.CategoryId,
            BrandId = ids.BrandId,
            UnitId = ids.UnitId,
            CostPrice = Money.FromCents(1000),
            SellingPrice = Money.FromCents(40500),
            StockOnHand = QuantityX1000(100000),
            ReorderLevel = Quantity.Zero,
            TrackStock = true,
            AllowDiscount = true,
            IsActive = true,
            CreatedAt = DateTimeOffset.UtcNow
        };
    }

    private static SalePackage CreatePackage(
        Product product,
        string unitName,
        Guid cashierUserId,
        Guid cashierSessionId,
        long totalCents,
        long quantityX1000,
        IReadOnlyList<PaymentDraft> payments,
        long changeCents,
        Guid? customerId,
        long balanceDueCents,
        SalePaymentStatus paymentStatus,
        string receiptPrefix)
    {
        Guid saleId = Guid.NewGuid();
        Quantity quantity = QuantityX1000(quantityX1000);
        long unitPriceCents = checked((long)Math.Round(
            totalCents / (quantityX1000 / 1000m),
            0,
            MidpointRounding.AwayFromZero));
        long calculatedLineTotal = checked((long)Math.Round(
            unitPriceCents * (quantityX1000 / 1000m),
            0,
            MidpointRounding.AwayFromZero));

        Require(calculatedLineTotal == totalCents,
            $"CafeM1A test package cannot represent total {totalCents} at quantity {quantityX1000}.");

        long amountPaidCents = 0;
        List<Payment> paymentRows = new();
        foreach (PaymentDraft payment in payments)
        {
            amountPaidCents = checked(amountPaidCents + payment.AmountCents);
            paymentRows.Add(new Payment
            {
                Id = Guid.NewGuid(),
                SaleId = saleId,
                Method = payment.Method,
                Amount = Money.FromCents(payment.AmountCents),
                PaidAt = DateTimeOffset.UtcNow
            });
        }

        Sale sale = new()
        {
            Id = saleId,
            ReceiptNumber = receiptPrefix + "-" + Guid.NewGuid().ToString("N")[..10],
            SaleDate = DateTimeOffset.UtcNow,
            CashierUserId = cashierUserId,
            CashierSessionId = cashierSessionId,
            Subtotal = Money.FromCents(totalCents),
            Discount = Money.Zero,
            Tax = Money.Zero,
            Total = Money.FromCents(totalCents),
            AmountPaid = Money.FromCents(amountPaidCents),
            Change = Money.FromCents(changeCents),
            CustomerId = customerId,
            PaymentStatus = paymentStatus,
            BalanceDue = Money.FromCents(balanceDueCents),
            Status = SaleStatus.Completed,
            ReceiptSnapshot = "Cafe M1A immutable smoke receipt",
            CreatedAt = DateTimeOffset.UtcNow
        };

        SaleItem item = new()
        {
            Id = Guid.NewGuid(),
            SaleId = saleId,
            ProductId = product.Id,
            ProductNameSnapshot = product.Name,
            UnitNameSnapshot = unitName,
            Quantity = quantity,
            UnitPrice = Money.FromCents(unitPriceCents),
            CostPrice = product.CostPrice,
            Discount = Money.Zero,
            LineTotal = Money.FromCents(totalCents)
        };

        StockMovement stock = new()
        {
            Id = Guid.NewGuid(),
            ProductId = product.Id,
            MovementType = StockMovementType.Sale,
            QuantityChange = quantity,
            CostPrice = product.CostPrice,
            ReferenceType = "SALE",
            ReferenceId = saleId,
            Reason = "Cafe M1A ledger smoke sale",
            UserId = cashierUserId,
            CreatedAt = DateTimeOffset.UtcNow
        };

        return new SalePackage(sale, item, paymentRows, stock);
    }

    private static Guid CreateCustomer(string databasePath, Guid userId)
    {
        Guid id = Guid.NewGuid();
        string now = DateTimeOffset.UtcNow.ToString("O");

        using SqliteConnection connection = OpenConnection(databasePath);
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO customers (
                id, full_name, phone, address, note, credit_limit_cents,
                is_active, created_by_user_id, created_at, updated_at
            )
            VALUES ($id, 'Cafe M1A Customer', NULL, NULL, NULL, NULL, 1, $user, $now, $now);
            """;
        command.Parameters.AddWithValue("$id", id.ToString("D"));
        command.Parameters.AddWithValue("$user", userId.ToString("D"));
        command.Parameters.AddWithValue("$now", now);
        command.ExecuteNonQuery();
        return id;
    }

    private static void VerifySchema(string databasePath)
    {
        Require(
            GetScalar(databasePath,
                "SELECT COUNT(*) FROM sqlite_master WHERE type='table' AND name='cash_movements';") == 1,
            "CafeM1A cash_movements table is missing.");
        Require(
            GetScalar(databasePath,
                "SELECT COUNT(*) FROM sqlite_master WHERE type='trigger' AND name='trg_cash_movements_no_update';") == 1,
            "CafeM1A cash movement update protection trigger is missing.");
        Require(
            GetScalar(databasePath,
                "SELECT COUNT(*) FROM sqlite_master WHERE type='trigger' AND name='trg_cash_movements_no_delete';") == 1,
            "CafeM1A cash movement delete protection trigger is missing.");
    }

    private static CashMovementRow RequireSingleSaleCashMovement(
        string databasePath,
        Guid saleId,
        long expectedDeltaCents,
        Guid expectedSessionId,
        string area)
    {
        using SqliteConnection connection = OpenConnection(databasePath);
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = """
            SELECT id, cashier_session_id, movement_type, delta_cents,
                   reference_type, reference_id, reversal_of_movement_id
            FROM cash_movements
            WHERE reference_type='SALE'
              AND reference_id=$sale
              AND movement_type=$type;
            """;
        command.Parameters.AddWithValue("$sale", saleId.ToString("D"));
        command.Parameters.AddWithValue("$type", Convert.ToInt32(CashMovementType.SaleCashReceipt));

        using SqliteDataReader reader = command.ExecuteReader();
        Require(reader.Read(), $"{area} expected one sale cash movement.");
        CashMovementRow row = ReadMovement(reader);
        Require(!reader.Read(), $"{area} found duplicate sale cash movements.");
        Require(row.DeltaCents == expectedDeltaCents,
            $"{area} expected delta {expectedDeltaCents}, got {row.DeltaCents}.");
        Require(row.CashierSessionId == expectedSessionId,
            $"{area} movement is linked to the wrong cashier session.");
        Require(row.ReversalOfMovementId is null,
            $"{area} original sale movement must not be a reversal.");
        return row;
    }

    private static CashMovementRow RequireSingleReversal(
        string databasePath,
        Guid originalMovementId,
        long expectedDeltaCents,
        Guid expectedSessionId,
        string area)
    {
        using SqliteConnection connection = OpenConnection(databasePath);
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = """
            SELECT id, cashier_session_id, movement_type, delta_cents,
                   reference_type, reference_id, reversal_of_movement_id
            FROM cash_movements
            WHERE reversal_of_movement_id=$original;
            """;
        command.Parameters.AddWithValue("$original", originalMovementId.ToString("D"));

        using SqliteDataReader reader = command.ExecuteReader();
        Require(reader.Read(), $"{area} expected one reversal cash movement.");
        CashMovementRow row = ReadMovement(reader);
        Require(!reader.Read(), $"{area} found duplicate reversals.");
        Require(row.MovementType == CashMovementType.Reversal,
            $"{area} movement type must be Reversal.");
        Require(row.DeltaCents == expectedDeltaCents,
            $"{area} expected delta {expectedDeltaCents}, got {row.DeltaCents}.");
        Require(row.CashierSessionId == expectedSessionId,
            $"{area} reversal is linked to the wrong cashier session.");
        return row;
    }

    private static CashMovementRow ReadMovement(SqliteDataReader reader)
    {
        return new CashMovementRow(
            Guid.Parse(reader.GetString(0)),
            Guid.Parse(reader.GetString(1)),
            (CashMovementType)reader.GetInt32(2),
            reader.GetInt64(3),
            reader.GetString(4),
            Guid.Parse(reader.GetString(5)),
            reader.IsDBNull(6) ? null : Guid.Parse(reader.GetString(6)));
    }

    private static long CountSaleCashMovements(string databasePath, Guid saleId)
    {
        return GetScalar(databasePath,
            $"SELECT COUNT(*) FROM cash_movements WHERE reference_type='SALE' AND reference_id=$id AND movement_type={Convert.ToInt32(CashMovementType.SaleCashReceipt)};",
            saleId);
    }

    private static void VerifyAppendOnlyProtection(string databasePath, Guid movementId)
    {
        using SqliteConnection connection = OpenConnection(databasePath);

        using (SqliteCommand update = connection.CreateCommand())
        {
            update.CommandText = "UPDATE cash_movements SET reason='tamper' WHERE id=$id;";
            update.Parameters.AddWithValue("$id", movementId.ToString("D"));
            ExpectSqliteFailure(update, "CafeM1A cash movement UPDATE must be blocked.");
        }

        using (SqliteCommand delete = connection.CreateCommand())
        {
            delete.CommandText = "DELETE FROM cash_movements WHERE id=$id;";
            delete.Parameters.AddWithValue("$id", movementId.ToString("D"));
            ExpectSqliteFailure(delete, "CafeM1A cash movement DELETE must be blocked.");
        }
    }

    private static void ExpectSqliteFailure(SqliteCommand command, string message)
    {
        try
        {
            command.ExecuteNonQuery();
            throw new InvalidOperationException(message);
        }
        catch (SqliteException)
        {
            // Expected database-level integrity protection.
        }
    }

    private static SqliteConnection OpenConnection(string databasePath)
    {
        SqliteConnection connection = new($"Data Source={databasePath}");
        connection.Open();
        using SqliteCommand foreignKeys = connection.CreateCommand();
        foreignKeys.CommandText = "PRAGMA foreign_keys=ON;";
        foreignKeys.ExecuteNonQuery();
        return connection;
    }

    private static long GetScalar(string databasePath, string sql, Guid? id = null)
    {
        using SqliteConnection connection = OpenConnection(databasePath);
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = sql;
        if (id.HasValue)
        {
            command.Parameters.AddWithValue("$id", id.Value.ToString("D"));
        }
        return Convert.ToInt64(command.ExecuteScalar() ?? 0L);
    }

    private static Quantity QuantityX1000(long value)
    {
        return RequireValue(Quantity.FromX1000(value), $"CafeM1A.Quantity.{value}");
    }

    private static T RequireValue<T>(Result<T> result, string area)
    {
        if (result.IsFailure)
        {
            throw new InvalidOperationException($"{area} failed: {result.Error}");
        }
        return result.Value;
    }

    private static void RequireSuccess(Result result, string area)
    {
        if (result.IsFailure)
        {
            throw new InvalidOperationException($"{area} failed: {result.Error}");
        }
    }

    private static T RequireSuccess<T>(Result<T> result, string area)
    {
        if (result.IsFailure)
        {
            throw new InvalidOperationException($"{area} failed: {result.Error}");
        }
        return result.Value;
    }

    private static void Require(bool condition, string message)
    {
        if (!condition)
        {
            throw new InvalidOperationException(message);
        }
    }

    private sealed record SeedIds(Guid CategoryId, Guid BrandId, Guid UnitId, string UnitName);
    private sealed record PaymentDraft(PaymentMethod Method, long AmountCents);
    private sealed record CashMovementRow(
        Guid Id,
        Guid CashierSessionId,
        CashMovementType MovementType,
        long DeltaCents,
        string ReferenceType,
        Guid ReferenceId,
        Guid? ReversalOfMovementId);

    private sealed record SalePackage(
        Sale Sale,
        SaleItem Item,
        IReadOnlyList<Payment> Payments,
        StockMovement StockMovement)
    {
        public CompleteCheckoutSaleRequest ToRequest()
        {
            return new CompleteCheckoutSaleRequest(
                Sale,
                new[] { Item },
                Payments,
                new[] { StockMovement });
        }
    }
}
