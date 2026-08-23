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
using Salryn.Infrastructure.Data.Services;
using Salryn.Infrastructure.Paths;

internal static class CashMovementLedgerSmokeChecks
{
    public static void Run(string projectRoot)
    {
        _ = projectRoot;
        Console.WriteLine("===== CAFE M1A CASH MOVEMENT LEDGER HARDENING =====");

        string tempRoot = Path.Combine(Path.GetTempPath(), "salryn-cafe-m1a-hardening-" + Guid.NewGuid().ToString("N"));
        try
        {
            DbPaths paths = DbPaths.CreateDevelopment(tempRoot);
            SalrynLocalComposition composition = SalrynLocalComposition.Create(paths);
            composition.InitializeDatabaseAsync().GetAwaiter().GetResult();
            RequireSuccess(
                composition.DatabaseInitialization.CreateFirstAdmin(new AdminBootstrapRequest(
                    "Cafe M1A Store", null, null, null, null, 80,
                    "cafe-m1a-admin", "Cafe M1A Admin", "StrongAdmin123!")),
                "bootstrap");

            UserReadModel cashier = RequireValue(
                composition.UserReadRepository.FindByUsernameAsync("cafe-m1a-admin").GetAwaiter().GetResult(),
                "cashier lookup") ?? throw new InvalidOperationException("Cafe M1A cashier missing.");

            SqliteRepositoryFactory repositories = new(composition.ConnectionFactory);
            CashierSessionService sessions = new(
                repositories.CreateCashierSessionWriteRepository(),
                repositories.CreateCashierSessionReadRepository());
            PosCheckoutService checkout = new(composition.SaleWriteRepository, sessions);
            SqliteAccountsReceivableService receivables = new(composition.ConnectionFactory);

            SeedIds seed = GetSeedIds(composition);
            Product product = CreateProduct(seed);
            RequireSuccess(composition.ProductWriteRepository.AddAsync(product).GetAwaiter().GetResult(), "product");

            CashierSessionReadModel session1 = RequireValue(
                sessions.OpenAsync(new OpenCashierSessionRequest(
                    cashier.Id, Money.FromCents(100000), "M1A hardening session 1")).GetAwaiter().GetResult(),
                "open session 1");

            VerifySchema(paths.DatabasePath);

            SalePackage overTender = CreatePackage(
                product, seed.UnitName, cashier.Id, session1.Id,
                40500, 1000,
                new[] { new PaymentDraft(PaymentMethod.Cash, 100500) },
                null, 0, SalePaymentStatus.Paid, "M1A-OVERTENDER");
            RequireSuccess(checkout.CompleteSaleAsync(overTender.ToRequest()).GetAwaiter().GetResult(), "over-tender checkout");
            CashMovementRow overTenderMovement = RequireSaleMovement(
                paths.DatabasePath, overTender.Sale.Id, session1.Id, 40500, "over-tender movement");

            Require(checkout.CompleteSaleAsync(overTender.ToRequest()).GetAwaiter().GetResult().IsFailure,
                "duplicate checkout must fail");
            Require(CountSaleMovements(paths.DatabasePath, overTender.Sale.Id) == 1,
                "duplicate checkout created duplicate cash movement");

            Guid customerId = CreateCustomer(paths.DatabasePath, cashier.Id);

            SalePackage split = CreatePackage(
                product, seed.UnitName, cashier.Id, session1.Id,
                10000, 1000,
                new[]
                {
                    new PaymentDraft(PaymentMethod.Cash, 6000),
                    new PaymentDraft(PaymentMethod.AccountsReceivable, 4000)
                },
                customerId, 4000, SalePaymentStatus.Partial, "M1A-SPLIT");
            RequireSuccess(checkout.CompleteSaleAsync(split.ToRequest()).GetAwaiter().GetResult(), "split checkout");
            _ = RequireSaleMovement(paths.DatabasePath, split.Sale.Id, session1.Id, 6000, "split cash movement");
            Require(GetScalar(paths.DatabasePath,
                    "SELECT COUNT(*) FROM accounts_receivable_entries WHERE sale_id=$id AND entry_type='CreditSale';",
                    split.Sale.Id) == 1,
                "split checkout lost AR debit");

            SalePackage arOnly = CreatePackage(
                product, seed.UnitName, cashier.Id, session1.Id,
                8000, 1000,
                new[] { new PaymentDraft(PaymentMethod.AccountsReceivable, 8000) },
                customerId, 8000, SalePaymentStatus.Credit, "M1A-ARONLY");
            RequireSuccess(checkout.CompleteSaleAsync(arOnly.ToRequest()).GetAwaiter().GetResult(), "AR-only checkout");
            Require(CountSaleMovements(paths.DatabasePath, arOnly.Sale.Id) == 0,
                "AR-only sale affected drawer cash");

            SalePackage mismatched = CreatePackage(
                product, seed.UnitName, Guid.NewGuid(), session1.Id,
                5000, 1000,
                new[] { new PaymentDraft(PaymentMethod.Cash, 5000) },
                null, 0, SalePaymentStatus.Paid, "M1A-MISMATCH");
            Result mismatchResult = composition.SaleWriteRepository.AddCompletedSaleAsync(
                mismatched.Sale, new[] { mismatched.Item }, mismatched.Payments, new[] { mismatched.Stock })
                .GetAwaiter().GetResult();
            Require(mismatchResult.IsFailure, "session/user mismatch direct sale write must fail");
            Require(GetScalar(paths.DatabasePath, "SELECT COUNT(*) FROM sales WHERE id=$id;", mismatched.Sale.Id) == 0,
                "session/user mismatch persisted a sale");

            VerifySaleCashReceiptShape(paths.DatabasePath, cashier.Id, session1.Id);

            SalePackage rollback = CreatePackage(
                product, seed.UnitName, cashier.Id, session1.Id,
                9000, 2000000,
                new[] { new PaymentDraft(PaymentMethod.Cash, 9000) },
                null, 0, SalePaymentStatus.Paid, "M1A-ROLLBACK");
            Result rollbackResult = checkout.CompleteSaleAsync(rollback.ToRequest()).GetAwaiter().GetResult();
            Require(rollbackResult.IsFailure && rollbackResult.ErrorDetail.Code == "Sales.NegativeStockNotAllowed",
                "expected downstream stock failure");
            Require(GetScalar(paths.DatabasePath, "SELECT COUNT(*) FROM sales WHERE id=$id;", rollback.Sale.Id) == 0,
                "failed checkout left sale row");
            Require(GetScalar(paths.DatabasePath, "SELECT COUNT(*) FROM payments WHERE sale_id=$id;", rollback.Sale.Id) == 0,
                "failed checkout left payment row");
            Require(CountSaleMovements(paths.DatabasePath, rollback.Sale.Id) == 0,
                "failed checkout left cash movement");

            CashierSessionReadModel closed1 = RequireValue(
                sessions.CloseAsync(new CloseCashierSessionRequest(
                    session1.Id, cashier.Id, Money.FromCents(146500), "M1A hardening close 1"))
                    .GetAwaiter().GetResult(),
                "close session 1");
            Require(closed1.Status == CashierSessionStatus.Closed, "session 1 did not close");

            ExpectSqliteFailure(() => InsertManualCashMovement(
                paths.DatabasePath, session1.Id, cashier.Id,
                CashMovementType.CashIn, 100, "MANUAL", Guid.NewGuid()),
                "closed session accepted new cash movement");

            SalePackage closedCash = CreatePackage(
                product, seed.UnitName, cashier.Id, session1.Id,
                3000, 1000,
                new[] { new PaymentDraft(PaymentMethod.Cash, 3000) },
                null, 0, SalePaymentStatus.Paid, "M1A-CLOSED-CASH");
            Require(composition.SaleWriteRepository.AddCompletedSaleAsync(
                    closedCash.Sale, new[] { closedCash.Item }, closedCash.Payments, new[] { closedCash.Stock })
                    .GetAwaiter().GetResult().IsFailure,
                "closed session accepted direct cash sale");
            Require(GetScalar(paths.DatabasePath, "SELECT COUNT(*) FROM sales WHERE id=$id;", closedCash.Sale.Id) == 0,
                "closed session persisted direct cash sale");

            SalePackage closedAr = CreatePackage(
                product, seed.UnitName, cashier.Id, session1.Id,
                2000, 1000,
                new[] { new PaymentDraft(PaymentMethod.AccountsReceivable, 2000) },
                customerId, 2000, SalePaymentStatus.Credit, "M1A-CLOSED-AR");
            Require(composition.SaleWriteRepository.AddCompletedSaleAsync(
                    closedAr.Sale, new[] { closedAr.Item }, closedAr.Payments, new[] { closedAr.Stock })
                    .GetAwaiter().GetResult().IsFailure,
                "AR-only sale bypassed closed-session enforcement");
            Require(GetScalar(paths.DatabasePath, "SELECT COUNT(*) FROM sales WHERE id=$id;", closedAr.Sale.Id) == 0,
                "closed session persisted AR-only sale");

            long ledgerCountBeforeVoid = GetScalar(paths.DatabasePath,
                "SELECT COUNT(*) FROM cash_movements WHERE cashier_session_id=$id;", session1.Id);
            long ledgerSumBeforeVoid = GetScalar(paths.DatabasePath,
                "SELECT COALESCE(SUM(delta_cents),0) FROM cash_movements WHERE cashier_session_id=$id;", session1.Id);
            string reportHashBeforeVoid = GetTextScalar(paths.DatabasePath,
                "SELECT snapshot_hash FROM cashier_session_reports WHERE session_id=$id;", session1.Id);

            StockMovement voidStock = new()
            {
                Id = Guid.NewGuid(),
                ProductId = product.Id,
                MovementType = StockMovementType.VoidSale,
                QuantityChange = overTender.Item.Quantity,
                CostPrice = product.CostPrice,
                ReferenceType = "SALE",
                ReferenceId = overTender.Sale.Id,
                Reason = "M1A sale void is not cash refund",
                UserId = cashier.Id,
                CreatedAt = DateTimeOffset.UtcNow
            };
            RequireSuccess(composition.SaleWriteRepository.MarkVoidedAsync(
                    overTender.Sale.Id, cashier.Id, "Post-close sale void", new[] { voidStock })
                    .GetAwaiter().GetResult(),
                "post-close sale void");
            Require(GetScalar(paths.DatabasePath,
                    "SELECT COUNT(*) FROM cash_movements WHERE cashier_session_id=$id;", session1.Id) == ledgerCountBeforeVoid,
                "sale void fabricated a cash movement");
            Require(GetScalar(paths.DatabasePath,
                    "SELECT COALESCE(SUM(delta_cents),0) FROM cash_movements WHERE cashier_session_id=$id;", session1.Id) == ledgerSumBeforeVoid,
                "sale void changed closed-session cash total");
            Require(GetTextScalar(paths.DatabasePath,
                    "SELECT snapshot_hash FROM cashier_session_reports WHERE session_id=$id;", session1.Id) == reportHashBeforeVoid,
                "later sale void changed immutable closed report");
            Require(CountMovementType(paths.DatabasePath, overTender.Sale.Id, CashMovementType.CashRefund) == 0 &&
                    CountMovementType(paths.DatabasePath, overTender.Sale.Id, CashMovementType.Reversal) == 0,
                "sale void fabricated CashRefund/Reversal evidence");

            VerifyAppendOnlyProtection(paths.DatabasePath, overTenderMovement.Id);

            Result<AccountsReceivableCollection> noDrawerCollection = receivables.CollectAsync(
                new RecordReceivableCollectionRequest(
                    customerId, 1000, "Cash", null, cashier.Id, "M1A-AR-CASH-NO-DRAWER"))
                .GetAwaiter().GetResult();
            Require(noDrawerCollection.IsFailure &&
                    noDrawerCollection.ErrorDetail.Code == "Receivables.OpenCashierSessionRequired",
                "cash AR collection without open drawer was not rejected cleanly");

            CashierSessionReadModel session2 = RequireValue(
                sessions.OpenAsync(new OpenCashierSessionRequest(
                    cashier.Id, Money.Zero, "M1A AR collection drawer")).GetAwaiter().GetResult(),
                "open session 2");

            RecordReceivableCollectionRequest cashCollectionRequest = new(
                customerId, 1000, "Cash", "M1A cash collection", cashier.Id, "M1A-AR-CASH-1");
            AccountsReceivableCollection cashCollection = RequireValue(
                receivables.CollectAsync(cashCollectionRequest).GetAwaiter().GetResult(),
                "cash AR collection");
            CashMovementRow collectionMovement = RequireCollectionMovement(
                paths.DatabasePath, cashCollection.Id, session2.Id, 1000, "cash AR movement");

            AccountsReceivableCollection collectionRetry = RequireValue(
                receivables.CollectAsync(cashCollectionRequest).GetAwaiter().GetResult(),
                "cash AR retry");
            Require(collectionRetry.Id == cashCollection.Id, "cash AR retry returned different collection");
            Require(CountMovementType(paths.DatabasePath, cashCollection.Id,
                    CashMovementType.ReceivableCashCollection) == 1,
                "cash AR retry duplicated drawer movement");

            _ = RequireValue(
                sessions.CloseAsync(new CloseCashierSessionRequest(
                    session2.Id, cashier.Id, Money.FromCents(1000), "M1A close collection drawer"))
                    .GetAwaiter().GetResult(),
                "close session 2");

            RequireSuccess(receivables.VoidCollectionAsync(
                    cashCollection.Id, cashier.Id, "Incorrect AR collection entry").GetAwaiter().GetResult(),
                "void AR collection");
            CashMovementRow collectionMovementAfterVoid = RequireCollectionMovement(
                paths.DatabasePath, cashCollection.Id, session2.Id, 1000, "cash AR movement after void");
            Require(collectionMovementAfterVoid.Id == collectionMovement.Id,
                "AR collection void rewrote physical cash history");

            AccountsReceivableCollection nonCashCollection = RequireValue(
                receivables.CollectAsync(new RecordReceivableCollectionRequest(
                    customerId, 500, "BankTransfer", "Non-cash smoke", cashier.Id, "M1A-AR-NONCASH-1"))
                    .GetAwaiter().GetResult(),
                "non-cash AR collection");
            Require(CountMovementType(paths.DatabasePath, nonCashCollection.Id,
                    CashMovementType.ReceivableCashCollection) == 0,
                "non-cash AR collection affected drawer cash");

            Console.WriteLine("Cafe M1A hardening smoke checks succeeded.");
            Console.WriteLine();
        }
        finally
        {
            SqliteConnectionFactory.ClearAllPools();
            if (Directory.Exists(tempRoot)) Directory.Delete(tempRoot, true);
        }
    }

    private static void VerifySaleCashReceiptShape(string databasePath, Guid userId, Guid sessionId)
    {
        Guid draftSaleId = InsertRawSale(databasePath, userId, sessionId, SaleStatus.Draft, "M1A-SHAPE-DRAFT");
        ExpectSqliteFailure(() => InsertManualCashMovement(
            databasePath, sessionId, userId, CashMovementType.SaleCashReceipt,
            100, "SALE", draftSaleId),
            "SaleCashReceipt accepted non-Completed source sale");

        Guid completedSaleId = InsertRawSale(databasePath, userId, sessionId, SaleStatus.Completed, "M1A-SHAPE-NEGATIVE");
        ExpectSqliteFailure(() => InsertManualCashMovement(
            databasePath, sessionId, userId, CashMovementType.SaleCashReceipt,
            -100, "SALE", completedSaleId),
            "SaleCashReceipt accepted non-positive delta");

        using SqliteConnection connection = OpenConnection(databasePath);
        using SqliteCommand cleanup = connection.CreateCommand();
        cleanup.CommandText = "DELETE FROM sales WHERE id IN ($draft,$completed);";
        cleanup.Parameters.AddWithValue("$draft", draftSaleId.ToString("D"));
        cleanup.Parameters.AddWithValue("$completed", completedSaleId.ToString("D"));
        cleanup.ExecuteNonQuery();
    }

    private static Guid InsertRawSale(
        string databasePath,
        Guid userId,
        Guid sessionId,
        SaleStatus status,
        string receiptPrefix)
    {
        Guid id = Guid.NewGuid();
        string now = DateTimeOffset.UtcNow.ToString("O");
        using SqliteConnection connection = OpenConnection(databasePath);
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO sales (
                id, receipt_no, sale_date, cashier_user_id, cashier_session_id,
                subtotal_cents, discount_cents, tax_cents, total_cents,
                amount_paid_cents, change_cents, status, receipt_snapshot, created_at,
                payment_status, balance_due_cents)
            VALUES ($id,$receipt,$at,$user,$session,100,0,0,100,100,0,$status,'shape smoke',$at,'Paid',0);
            """;
        command.Parameters.AddWithValue("$id", id.ToString("D"));
        command.Parameters.AddWithValue("$receipt", receiptPrefix + "-" + Guid.NewGuid().ToString("N")[..8]);
        command.Parameters.AddWithValue("$at", now);
        command.Parameters.AddWithValue("$user", userId.ToString("D"));
        command.Parameters.AddWithValue("$session", sessionId.ToString("D"));
        command.Parameters.AddWithValue("$status", Convert.ToInt32(status));
        command.ExecuteNonQuery();
        return id;
    }

    private static void InsertManualCashMovement(
        string databasePath,
        Guid sessionId,
        Guid userId,
        CashMovementType type,
        long deltaCents,
        string referenceType,
        Guid referenceId)
    {
        using SqliteConnection connection = OpenConnection(databasePath);
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO cash_movements (
                id,cashier_session_id,actor_user_id,movement_type,delta_cents,
                reference_type,reference_id,reversal_of_movement_id,reason,created_at_utc)
            VALUES ($id,$session,$user,$type,$delta,$referenceType,$referenceId,NULL,'manual smoke',$at);
            """;
        command.Parameters.AddWithValue("$id", Guid.NewGuid().ToString("D"));
        command.Parameters.AddWithValue("$session", sessionId.ToString("D"));
        command.Parameters.AddWithValue("$user", userId.ToString("D"));
        command.Parameters.AddWithValue("$type", Convert.ToInt32(type));
        command.Parameters.AddWithValue("$delta", deltaCents);
        command.Parameters.AddWithValue("$referenceType", referenceType);
        command.Parameters.AddWithValue("$referenceId", referenceId.ToString("D"));
        command.Parameters.AddWithValue("$at", DateTimeOffset.UtcNow.ToString("O"));
        command.ExecuteNonQuery();
    }

    private static void VerifyAppendOnlyProtection(string databasePath, Guid movementId)
    {
        ExpectSqliteFailure(() => ExecuteMovementMutation(
            databasePath, "UPDATE cash_movements SET reason='tamper' WHERE id=$id;", movementId),
            "cash movement UPDATE was allowed");
        ExpectSqliteFailure(() => ExecuteMovementMutation(
            databasePath, "DELETE FROM cash_movements WHERE id=$id;", movementId),
            "cash movement DELETE was allowed");
    }

    private static void ExecuteMovementMutation(string databasePath, string sql, Guid id)
    {
        using SqliteConnection connection = OpenConnection(databasePath);
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = sql;
        command.Parameters.AddWithValue("$id", id.ToString("D"));
        command.ExecuteNonQuery();
    }

    private static void ExpectSqliteFailure(Action action, string message)
    {
        try
        {
            action();
        }
        catch (SqliteException)
        {
            return;
        }
        throw new InvalidOperationException(message);
    }

    private static void VerifySchema(string databasePath)
    {
        string[] required =
        {
            "trg_cash_movements_no_update",
            "trg_cash_movements_no_delete",
            "trg_cash_movements_sale_receipt_shape",
            "trg_cash_movements_live_open_session",
            "trg_sales_session_must_be_open_on_insert",
            "trg_payments_complete_sale_posts_cash_movement",
            "trg_receivable_cash_collection_requires_open_session",
            "trg_receivable_cash_collection_posts_movement"
        };
        Require(GetScalar(databasePath,
            "SELECT COUNT(*) FROM sqlite_master WHERE type='table' AND name='cash_movements';") == 1,
            "cash_movements table missing");
        foreach (string trigger in required)
        {
            using SqliteConnection connection = OpenConnection(databasePath);
            using SqliteCommand command = connection.CreateCommand();
            command.CommandText = "SELECT COUNT(*) FROM sqlite_master WHERE type='trigger' AND name=$name;";
            command.Parameters.AddWithValue("$name", trigger);
            Require(Convert.ToInt64(command.ExecuteScalar() ?? 0) == 1, $"required trigger missing: {trigger}");
        }
    }

    private static CashMovementRow RequireSaleMovement(
        string databasePath, Guid saleId, Guid sessionId, long deltaCents, string area) =>
        RequireMovement(databasePath, saleId, CashMovementType.SaleCashReceipt, sessionId, deltaCents, area);

    private static CashMovementRow RequireCollectionMovement(
        string databasePath, Guid collectionId, Guid sessionId, long deltaCents, string area) =>
        RequireMovement(databasePath, collectionId, CashMovementType.ReceivableCashCollection, sessionId, deltaCents, area);

    private static CashMovementRow RequireMovement(
        string databasePath,
        Guid referenceId,
        CashMovementType type,
        Guid expectedSessionId,
        long expectedDeltaCents,
        string area)
    {
        using SqliteConnection connection = OpenConnection(databasePath);
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = """
            SELECT id,cashier_session_id,delta_cents,reference_id
            FROM cash_movements
            WHERE reference_id=$reference AND movement_type=$type;
            """;
        command.Parameters.AddWithValue("$reference", referenceId.ToString("D"));
        command.Parameters.AddWithValue("$type", Convert.ToInt32(type));
        using SqliteDataReader reader = command.ExecuteReader();
        Require(reader.Read(), $"{area}: movement missing");
        CashMovementRow row = new(
            Guid.Parse(reader.GetString(0)),
            Guid.Parse(reader.GetString(1)),
            reader.GetInt64(2),
            Guid.Parse(reader.GetString(3)));
        Require(!reader.Read(), $"{area}: duplicate movements found");
        Require(row.CashierSessionId == expectedSessionId, $"{area}: wrong session");
        Require(row.DeltaCents == expectedDeltaCents, $"{area}: wrong delta");
        return row;
    }

    private static long CountSaleMovements(string databasePath, Guid saleId) =>
        CountMovementType(databasePath, saleId, CashMovementType.SaleCashReceipt);

    private static long CountMovementType(string databasePath, Guid referenceId, CashMovementType type)
    {
        using SqliteConnection connection = OpenConnection(databasePath);
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = "SELECT COUNT(*) FROM cash_movements WHERE reference_id=$id AND movement_type=$type;";
        command.Parameters.AddWithValue("$id", referenceId.ToString("D"));
        command.Parameters.AddWithValue("$type", Convert.ToInt32(type));
        return Convert.ToInt64(command.ExecuteScalar() ?? 0);
    }

    private static SeedIds GetSeedIds(SalrynLocalComposition composition)
    {
        IReadOnlyList<CategoryReadModel> categories = RequireValue(
            composition.CatalogReadRepository.GetCategoriesAsync().GetAwaiter().GetResult(), "categories");
        IReadOnlyList<BrandReadModel> brands = RequireValue(
            composition.CatalogReadRepository.GetBrandsAsync().GetAwaiter().GetResult(), "brands");
        IReadOnlyList<UnitReadModel> units = RequireValue(
            composition.CatalogReadRepository.GetUnitsAsync().GetAwaiter().GetResult(), "units");
        Require(categories.Count > 0 && brands.Count > 0 && units.Count > 0, "seed catalog incomplete");
        return new SeedIds(categories[0].Id, brands[0].Id, units[0].Id, units[0].Name);
    }

    private static Product CreateProduct(SeedIds ids) => new()
    {
        Id = Guid.NewGuid(),
        Sku = "CAFE-M1A-HARDENING",
        Name = "Cafe M1A Hardening Product",
        CategoryId = ids.CategoryId,
        BrandId = ids.BrandId,
        UnitId = ids.UnitId,
        CostPrice = Money.FromCents(1000),
        SellingPrice = Money.FromCents(5000),
        StockOnHand = QuantityX1000(1000000),
        ReorderLevel = Quantity.Zero,
        TrackStock = true,
        AllowDiscount = true,
        IsActive = true,
        CreatedAt = DateTimeOffset.UtcNow
    };

    private static SalePackage CreatePackage(
        Product product,
        string unitName,
        Guid cashierUserId,
        Guid cashierSessionId,
        long totalCents,
        long quantityX1000,
        IReadOnlyList<PaymentDraft> paymentDrafts,
        Guid? customerId,
        long balanceDueCents,
        SalePaymentStatus paymentStatus,
        string receiptPrefix)
    {
        Guid saleId = Guid.NewGuid();
        Quantity quantity = QuantityX1000(quantityX1000);
        long unitPriceCents = checked((long)Math.Round(totalCents / (quantityX1000 / 1000m), 0, MidpointRounding.AwayFromZero));
        long lineTotalCents = checked((long)Math.Round(unitPriceCents * (quantityX1000 / 1000m), 0, MidpointRounding.AwayFromZero));
        Require(lineTotalCents == totalCents, "smoke package total is not exactly representable");

        List<Payment> payments = new();
        long amountPaidCents = 0;
        foreach (PaymentDraft draft in paymentDrafts)
        {
            amountPaidCents = checked(amountPaidCents + draft.AmountCents);
            payments.Add(new Payment
            {
                Id = Guid.NewGuid(),
                SaleId = saleId,
                Method = draft.Method,
                Amount = Money.FromCents(draft.AmountCents),
                PaidAt = DateTimeOffset.UtcNow
            });
        }

        long changeCents = checked(amountPaidCents - totalCents);
        Sale sale = new()
        {
            Id = saleId,
            ReceiptNumber = receiptPrefix + "-" + Guid.NewGuid().ToString("N")[..8],
            SaleDate = DateTimeOffset.UtcNow,
            CashierUserId = cashierUserId,
            CashierSessionId = cashierSessionId,
            Subtotal = Money.FromCents(totalCents),
            Total = Money.FromCents(totalCents),
            AmountPaid = Money.FromCents(amountPaidCents),
            Change = Money.FromCents(changeCents),
            CustomerId = customerId,
            PaymentStatus = paymentStatus,
            BalanceDue = Money.FromCents(balanceDueCents),
            Status = SaleStatus.Completed,
            ReceiptSnapshot = "Cafe M1A hardening smoke receipt",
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
            Reason = "Cafe M1A hardening sale",
            UserId = cashierUserId,
            CreatedAt = DateTimeOffset.UtcNow
        };
        return new SalePackage(sale, item, payments, stock);
    }

    private static Guid CreateCustomer(string databasePath, Guid userId)
    {
        Guid id = Guid.NewGuid();
        string now = DateTimeOffset.UtcNow.ToString("O");
        using SqliteConnection connection = OpenConnection(databasePath);
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO customers
            (id,full_name,phone,address,note,credit_limit_cents,is_active,created_by_user_id,created_at,updated_at)
            VALUES ($id,'Cafe M1A Customer',NULL,NULL,NULL,NULL,1,$user,$now,$now);
            """;
        command.Parameters.AddWithValue("$id", id.ToString("D"));
        command.Parameters.AddWithValue("$user", userId.ToString("D"));
        command.Parameters.AddWithValue("$now", now);
        command.ExecuteNonQuery();
        return id;
    }

    private static SqliteConnection OpenConnection(string databasePath)
    {
        SqliteConnection connection = new($"Data Source={databasePath}");
        connection.Open();
        return connection;
    }

    private static long GetScalar(string databasePath, string sql, Guid? id = null)
    {
        using SqliteConnection connection = OpenConnection(databasePath);
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = sql;
        if (id.HasValue) command.Parameters.AddWithValue("$id", id.Value.ToString("D"));
        return Convert.ToInt64(command.ExecuteScalar() ?? 0L);
    }

    private static string GetTextScalar(string databasePath, string sql, Guid id)
    {
        using SqliteConnection connection = OpenConnection(databasePath);
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = sql;
        command.Parameters.AddWithValue("$id", id.ToString("D"));
        return Convert.ToString(command.ExecuteScalar()) ?? throw new InvalidOperationException("expected text scalar");
    }

    private static Quantity QuantityX1000(long value) => RequireValue(Quantity.FromX1000(value), "quantity");

    private static void RequireSuccess(Result result, string area)
    {
        if (result.IsFailure) throw new InvalidOperationException($"{area}: {result.Error}");
    }

    private static T RequireValue<T>(Result<T> result, string area)
    {
        if (result.IsFailure) throw new InvalidOperationException($"{area}: {result.Error}");
        return result.Value;
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    private sealed record SeedIds(Guid CategoryId, Guid BrandId, Guid UnitId, string UnitName);
    private sealed record PaymentDraft(PaymentMethod Method, long AmountCents);
    private sealed record CashMovementRow(Guid Id, Guid CashierSessionId, long DeltaCents, Guid ReferenceId);
    private sealed record SalePackage(Sale Sale, SaleItem Item, IReadOnlyList<Payment> Payments, StockMovement Stock)
    {
        public CompleteCheckoutSaleRequest ToRequest() => new(Sale, new[] { Item }, Payments, new[] { Stock });
    }
}
