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
            AdminBootstrapSummary admin = RequireValue(
                composition.DatabaseInitialization.CreateFirstAdmin(new AdminBootstrapRequest(
                    "Cafe M1A Store", null, null, null, null, 80,
                    "cafe-m1a-admin", "Cafe M1A Admin", "StrongAdmin123!")),
                "bootstrap");
            Guid cashierId = admin.AdminUserId;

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
                    cashierId, Money.FromCents(100000), "M1A hardening session 1")).GetAwaiter().GetResult(),
                "open session 1");
            VerifySchema(paths.DatabasePath);

            // ₱405 sale / ₱1,005 tender / ₱600 change = +₱405.
            SalePackage overTender = CreatePackage(
                product, seed.UnitName, cashierId, session1.Id, 40500, 1000,
                new[] { new PaymentDraft(PaymentMethod.Cash, 100500) },
                null, 0, SalePaymentStatus.Paid, "M1A-OVERTENDER");
            RequireSuccess(checkout.CompleteSaleAsync(overTender.ToRequest()).GetAwaiter().GetResult(), "over-tender checkout");
            CashMovementRow overTenderMovement = RequireMovement(
                paths.DatabasePath, overTender.Sale.Id, CashMovementType.SaleCashReceipt,
                session1.Id, 40500, "over-tender movement");

            Require(checkout.CompleteSaleAsync(overTender.ToRequest()).GetAwaiter().GetResult().IsFailure,
                "duplicate checkout must fail");
            Require(CountMovement(paths.DatabasePath, overTender.Sale.Id, CashMovementType.SaleCashReceipt) == 1,
                "duplicate checkout created duplicate cash movement");

            Guid customerId = CreateCustomer(paths.DatabasePath, cashierId);

            // ₱60 cash + ₱40 AR = +₱60.
            SalePackage split = CreatePackage(
                product, seed.UnitName, cashierId, session1.Id, 10000, 1000,
                new[]
                {
                    new PaymentDraft(PaymentMethod.Cash, 6000),
                    new PaymentDraft(PaymentMethod.AccountsReceivable, 4000)
                },
                customerId, 4000, SalePaymentStatus.Partial, "M1A-SPLIT");
            RequireSuccess(checkout.CompleteSaleAsync(split.ToRequest()).GetAwaiter().GetResult(), "split checkout");
            _ = RequireMovement(paths.DatabasePath, split.Sale.Id, CashMovementType.SaleCashReceipt,
                session1.Id, 6000, "split movement");
            Require(GetScalar(paths.DatabasePath,
                    "SELECT COUNT(*) FROM accounts_receivable_entries WHERE sale_id=$id AND entry_type='CreditSale';",
                    split.Sale.Id) == 1,
                "split checkout lost AR debit");

            // AR-only = no drawer movement.
            SalePackage arOnly = CreatePackage(
                product, seed.UnitName, cashierId, session1.Id, 8000, 1000,
                new[] { new PaymentDraft(PaymentMethod.AccountsReceivable, 8000) },
                customerId, 8000, SalePaymentStatus.Credit, "M1A-ARONLY");
            RequireSuccess(checkout.CompleteSaleAsync(arOnly.ToRequest()).GetAwaiter().GetResult(), "AR-only checkout");
            Require(CountMovement(paths.DatabasePath, arOnly.Sale.Id, CashMovementType.SaleCashReceipt) == 0,
                "AR-only checkout affected drawer cash");

            // Repository/DB boundary catches cashier-session ownership mismatch without the Core preflight.
            SalePackage mismatch = CreatePackage(
                product, seed.UnitName, Guid.NewGuid(), session1.Id, 5000, 1000,
                new[] { new PaymentDraft(PaymentMethod.Cash, 5000) },
                null, 0, SalePaymentStatus.Paid, "M1A-MISMATCH");
            Require(composition.SaleWriteRepository.AddCompletedSaleAsync(
                    mismatch.Sale, new[] { mismatch.Item }, mismatch.Payments, new[] { mismatch.Stock })
                    .GetAwaiter().GetResult().IsFailure,
                "session/user mismatch direct sale write must fail");
            Require(GetScalar(paths.DatabasePath, "SELECT COUNT(*) FROM sales WHERE id=$id;", mismatch.Sale.Id) == 0,
                "session/user mismatch persisted sale");

            VerifySaleCashReceiptShape(paths.DatabasePath, cashierId, session1.Id);

            // Payment trigger posts before stock mutation; later stock failure rolls sale/payment/cash back.
            SalePackage rollback = CreatePackage(
                product, seed.UnitName, cashierId, session1.Id, 9000, 2000000,
                new[] { new PaymentDraft(PaymentMethod.Cash, 9000) },
                null, 0, SalePaymentStatus.Paid, "M1A-ROLLBACK");
            Result rollbackResult = checkout.CompleteSaleAsync(rollback.ToRequest()).GetAwaiter().GetResult();
            Require(rollbackResult.IsFailure && rollbackResult.ErrorDetail.Code == "Sales.NegativeStockNotAllowed",
                "expected downstream stock failure");
            Require(GetScalar(paths.DatabasePath, "SELECT COUNT(*) FROM sales WHERE id=$id;", rollback.Sale.Id) == 0,
                "failed checkout left sale row");
            Require(GetScalar(paths.DatabasePath, "SELECT COUNT(*) FROM payments WHERE sale_id=$id;", rollback.Sale.Id) == 0,
                "failed checkout left payment row");
            Require(CountMovement(paths.DatabasePath, rollback.Sale.Id, CashMovementType.SaleCashReceipt) == 0,
                "failed checkout left cash movement");

            CashierSessionReadModel closed1 = RequireValue(
                sessions.CloseAsync(new CloseCashierSessionRequest(
                    session1.Id, cashierId, Money.FromCents(146500), "M1A close session 1"))
                    .GetAwaiter().GetResult(),
                "close session 1");
            Require(closed1.Status == CashierSessionStatus.Closed, "session 1 did not close");

            // Closed session cannot accept any new live cash movement.
            ExpectSqliteFailure(() => InsertRawMovement(
                paths.DatabasePath, session1.Id, cashierId,
                CashMovementType.CashIn, 100, "MANUAL", Guid.NewGuid()),
                "closed session accepted live cash movement");

            // Closed session rejects both cash and AR-only direct sale writes.
            SalePackage closedCash = CreatePackage(
                product, seed.UnitName, cashierId, session1.Id, 3000, 1000,
                new[] { new PaymentDraft(PaymentMethod.Cash, 3000) },
                null, 0, SalePaymentStatus.Paid, "M1A-CLOSED-CASH");
            Require(composition.SaleWriteRepository.AddCompletedSaleAsync(
                    closedCash.Sale, new[] { closedCash.Item }, closedCash.Payments, new[] { closedCash.Stock })
                    .GetAwaiter().GetResult().IsFailure,
                "closed session accepted cash sale");

            SalePackage closedAr = CreatePackage(
                product, seed.UnitName, cashierId, session1.Id, 2000, 1000,
                new[] { new PaymentDraft(PaymentMethod.AccountsReceivable, 2000) },
                customerId, 2000, SalePaymentStatus.Credit, "M1A-CLOSED-AR");
            Require(composition.SaleWriteRepository.AddCompletedSaleAsync(
                    closedAr.Sale, new[] { closedAr.Item }, closedAr.Payments, new[] { closedAr.Stock })
                    .GetAwaiter().GetResult().IsFailure,
                "AR-only sale bypassed closed-session enforcement");
            Require(GetScalar(paths.DatabasePath, "SELECT COUNT(*) FROM sales WHERE id=$id;", closedCash.Sale.Id) == 0 &&
                    GetScalar(paths.DatabasePath, "SELECT COUNT(*) FROM sales WHERE id=$id;", closedAr.Sale.Id) == 0,
                "closed-session sale row persisted");

            // Sale Void != Physical Cash Refund. Closed ledger/report remain unchanged.
            long ledgerCount = GetScalar(paths.DatabasePath,
                "SELECT COUNT(*) FROM cash_movements WHERE cashier_session_id=$id;", session1.Id);
            long ledgerSum = GetScalar(paths.DatabasePath,
                "SELECT COALESCE(SUM(delta_cents),0) FROM cash_movements WHERE cashier_session_id=$id;", session1.Id);
            string reportHash = GetTextScalar(paths.DatabasePath,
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
                Reason = "Sale void is not cash refund",
                UserId = cashierId,
                CreatedAt = DateTimeOffset.UtcNow
            };
            RequireSuccess(composition.SaleWriteRepository.MarkVoidedAsync(
                    overTender.Sale.Id, cashierId, "Post-close sale void", new[] { voidStock })
                    .GetAwaiter().GetResult(),
                "post-close sale void");
            Require(GetScalar(paths.DatabasePath,
                    "SELECT COUNT(*) FROM cash_movements WHERE cashier_session_id=$id;", session1.Id) == ledgerCount,
                "sale void fabricated cash row");
            Require(GetScalar(paths.DatabasePath,
                    "SELECT COALESCE(SUM(delta_cents),0) FROM cash_movements WHERE cashier_session_id=$id;", session1.Id) == ledgerSum,
                "sale void changed closed-session cash total");
            Require(GetTextScalar(paths.DatabasePath,
                    "SELECT snapshot_hash FROM cashier_session_reports WHERE session_id=$id;", session1.Id) == reportHash,
                "sale void changed immutable session report");
            Require(CountMovement(paths.DatabasePath, overTender.Sale.Id, CashMovementType.CashRefund) == 0 &&
                    CountMovement(paths.DatabasePath, overTender.Sale.Id, CashMovementType.Reversal) == 0,
                "sale void fabricated CashRefund/Reversal");
            VerifyAppendOnly(paths.DatabasePath, overTenderMovement.Id);

            // Cash AR collection now requires an active drawer.
            Result<AccountsReceivableCollection> noDrawer = receivables.CollectAsync(
                new RecordReceivableCollectionRequest(
                    customerId, 1000, "Cash", null, cashierId, "M1A-AR-CASH-NO-DRAWER"))
                .GetAwaiter().GetResult();
            Require(noDrawer.IsFailure && noDrawer.ErrorDetail.Code == "Receivables.OpenCashierSessionRequired",
                "cash AR collection without open drawer was not rejected");

            CashierSessionReadModel session2 = RequireValue(
                sessions.OpenAsync(new OpenCashierSessionRequest(
                    cashierId, Money.Zero, "M1A collection drawer")).GetAwaiter().GetResult(),
                "open session 2");
            RecordReceivableCollectionRequest cashRequest = new(
                customerId, 1000, "Cash", "Cash collection", cashierId, "M1A-AR-CASH-1");
            AccountsReceivableCollection cashCollection = RequireValue(
                receivables.CollectAsync(cashRequest).GetAwaiter().GetResult(), "cash AR collection");
            CashMovementRow arMovement = RequireMovement(
                paths.DatabasePath, cashCollection.Id, CashMovementType.ReceivableCashCollection,
                session2.Id, 1000, "cash AR movement");

            AccountsReceivableCollection retry = RequireValue(
                receivables.CollectAsync(cashRequest).GetAwaiter().GetResult(), "cash AR retry");
            Require(retry.Id == cashCollection.Id &&
                    CountMovement(paths.DatabasePath, cashCollection.Id, CashMovementType.ReceivableCashCollection) == 1,
                "cash AR idempotent retry duplicated drawer effect");

            _ = RequireValue(
                sessions.CloseAsync(new CloseCashierSessionRequest(
                    session2.Id, cashierId, Money.FromCents(1000), "M1A close collection drawer"))
                    .GetAwaiter().GetResult(),
                "close session 2");

            // AR collection void restores AR only; it does not infer cash physically left the drawer.
            RequireSuccess(receivables.VoidCollectionAsync(
                    cashCollection.Id, cashierId, "Incorrect collection entry").GetAwaiter().GetResult(),
                "void AR collection");
            CashMovementRow afterCollectionVoid = RequireMovement(
                paths.DatabasePath, cashCollection.Id, CashMovementType.ReceivableCashCollection,
                session2.Id, 1000, "cash AR movement after accounting void");
            Require(afterCollectionVoid.Id == arMovement.Id, "AR collection void rewrote physical cash history");

            // Method remains open text. Non-Cash values have no drawer effect and require no drawer in M1A.
            AccountsReceivableCollection nonCash = RequireValue(
                receivables.CollectAsync(new RecordReceivableCollectionRequest(
                    customerId, 500, "BankTransfer", "Non-cash smoke", cashierId, "M1A-AR-NONCASH-1"))
                    .GetAwaiter().GetResult(),
                "non-cash AR collection");
            Require(CountMovement(paths.DatabasePath, nonCash.Id, CashMovementType.ReceivableCashCollection) == 0,
                "non-cash AR collection affected drawer");

            // Raw DB edge must classify blank/whitespace as Cash even without service normalization.
            ExpectSqliteFailure(() => InsertRawCollection(
                    paths.DatabasePath, customerId, cashierId, "   ", 111),
                "whitespace AR Method bypassed open-session cash protection");

            CashierSessionReadModel session3 = RequireValue(
                sessions.OpenAsync(new OpenCashierSessionRequest(
                    cashierId, Money.Zero, "M1A DB-edge collection drawer")).GetAwaiter().GetResult(),
                "open session 3");
            VerifyArMethodNormalization(paths.DatabasePath, customerId, cashierId, session3.Id);
            VerifyReceivableCashCollectionAmount(paths.DatabasePath, customerId, cashierId, session3.Id);
            _ = RequireValue(
                sessions.CloseAsync(new CloseCashierSessionRequest(
                    session3.Id, cashierId, Money.Zero, "M1A close DB-edge drawer"))
                    .GetAwaiter().GetResult(),
                "close session 3");

            Console.WriteLine("Cafe M1A hardening smoke checks succeeded.");
            Console.WriteLine();
        }
        finally
        {
            SqliteConnectionFactory.ClearAllPools();
            if (Directory.Exists(tempRoot)) Directory.Delete(tempRoot, true);
        }
    }

    private static void VerifySaleCashReceiptShape(string db, Guid userId, Guid sessionId)
    {
        Guid draft = InsertRawSale(db, userId, sessionId, SaleStatus.Draft, "M1A-DRAFT");
        ExpectSqliteFailure(() => InsertRawMovement(
            db, sessionId, userId, CashMovementType.SaleCashReceipt, 100, "SALE", draft),
            "SaleCashReceipt accepted non-Completed source");

        Guid completed = InsertRawSale(db, userId, sessionId, SaleStatus.Completed, "M1A-SHAPE");
        ExpectSqliteFailure(() => InsertRawMovement(
            db, sessionId, userId, CashMovementType.SaleCashReceipt, -100, "SALE", completed),
            "SaleCashReceipt accepted non-positive delta");
        ExpectSqliteFailure(() => InsertRawMovement(
            db, sessionId, userId, CashMovementType.SaleCashReceipt, 100, "NOT_SALE", completed),
            "SaleCashReceipt accepted wrong reference type");
        ExpectSqliteFailure(() => InsertRawMovement(
            db, sessionId, Guid.NewGuid(), CashMovementType.SaleCashReceipt, 100, "SALE", completed),
            "SaleCashReceipt accepted wrong actor");

        // Otherwise-valid completed source with complete persisted payment set, but wrong retained-cash delta.
        Guid wrongAmount = InsertRawSale(db, userId, sessionId, SaleStatus.Draft, "M1A-WRONG-AMOUNT");
        InsertRawPayment(db, wrongAmount, PaymentMethod.Cash, 100);
        UpdateRawSaleStatus(db, wrongAmount, SaleStatus.Completed);
        ExpectSqliteFailure(() => InsertRawMovement(
            db, sessionId, userId, CashMovementType.SaleCashReceipt, 99, "SALE", wrongAmount),
            "SaleCashReceipt accepted wrong source amount");
        InsertRawMovement(db, sessionId, userId, CashMovementType.SaleCashReceipt, 100, "SALE", wrongAmount);
        _ = RequireMovement(db, wrongAmount, CashMovementType.SaleCashReceipt,
            sessionId, 100, "correct direct SaleCashReceipt after wrong-amount rejection");

        // Retained-cash math may match the rows that exist, but an incomplete payment set is not authoritative.
        Guid incomplete = InsertRawSale(db, userId, sessionId, SaleStatus.Draft, "M1A-INCOMPLETE-PAYMENTS");
        InsertRawPayment(db, incomplete, PaymentMethod.Cash, 60);
        UpdateRawSaleStatus(db, incomplete, SaleStatus.Completed);
        ExpectSqliteFailure(() => InsertRawMovement(
            db, sessionId, userId, CashMovementType.SaleCashReceipt, 60, "SALE", incomplete),
            "SaleCashReceipt accepted incomplete payment set");

        using SqliteConnection connection = Open(db);
        using SqliteCommand cleanup = connection.CreateCommand();
        cleanup.CommandText = """
            DELETE FROM payments WHERE sale_id IN ($draft,$completed,$incomplete);
            DELETE FROM sales WHERE id IN ($draft,$completed,$incomplete);
            """;
        cleanup.Parameters.AddWithValue("$draft", draft.ToString("D"));
        cleanup.Parameters.AddWithValue("$completed", completed.ToString("D"));
        cleanup.Parameters.AddWithValue("$incomplete", incomplete.ToString("D"));
        cleanup.ExecuteNonQuery();
    }

    private static void VerifyArMethodNormalization(
        string db, Guid customerId, Guid userId, Guid sessionId)
    {
        string[] cashMethods = { "", "   ", "Cash", "cash", " CASH " };
        for (int index = 0; index < cashMethods.Length; index++)
        {
            long amount = 120 + index;
            Guid collectionId = InsertRawCollection(
                db, customerId, userId, cashMethods[index], amount);
            _ = RequireMovement(
                db, collectionId, CashMovementType.ReceivableCashCollection,
                sessionId, amount, $"AR Method normalization '{cashMethods[index]}'");
        }
    }

    private static void VerifyReceivableCashCollectionAmount(
        string db, Guid customerId, Guid userId, Guid sessionId)
    {
        Guid collectionId = InsertRawCollection(db, customerId, userId, "BankTransfer", 777);
        UpdateRawCollectionMethod(db, collectionId, "Cash");

        ExpectSqliteFailure(() => InsertRawMovement(
            db, sessionId, userId, CashMovementType.ReceivableCashCollection,
            776, "AR_COLLECTION", collectionId),
            "ReceivableCashCollection accepted wrong source amount");

        InsertRawMovement(
            db, sessionId, userId, CashMovementType.ReceivableCashCollection,
            777, "AR_COLLECTION", collectionId);
        _ = RequireMovement(
            db, collectionId, CashMovementType.ReceivableCashCollection,
            sessionId, 777, "correct direct ReceivableCashCollection after wrong-amount rejection");
    }

    private static Guid InsertRawSale(string db, Guid userId, Guid sessionId, SaleStatus status, string prefix)
    {
        Guid id = Guid.NewGuid();
        using SqliteConnection connection = Open(db);
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO sales (
                id,receipt_no,sale_date,cashier_user_id,cashier_session_id,
                subtotal_cents,discount_cents,tax_cents,total_cents,amount_paid_cents,
                change_cents,status,receipt_snapshot,created_at,payment_status,balance_due_cents)
            VALUES ($id,$receipt,$at,$user,$session,100,0,0,100,100,0,$status,'shape',$at,'Paid',0);
            """;
        command.Parameters.AddWithValue("$id", id.ToString("D"));
        command.Parameters.AddWithValue("$receipt", prefix + "-" + Guid.NewGuid().ToString("N")[..8]);
        command.Parameters.AddWithValue("$at", DateTimeOffset.UtcNow.ToString("O"));
        command.Parameters.AddWithValue("$user", userId.ToString("D"));
        command.Parameters.AddWithValue("$session", sessionId.ToString("D"));
        command.Parameters.AddWithValue("$status", Convert.ToInt32(status));
        command.ExecuteNonQuery();
        return id;
    }

    private static void InsertRawPayment(string db, Guid saleId, PaymentMethod method, long amountCents)
    {
        using SqliteConnection connection = Open(db);
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO payments (id,sale_id,method,amount_cents,paid_at)
            VALUES ($id,$sale,$method,$amount,$at);
            """;
        command.Parameters.AddWithValue("$id", Guid.NewGuid().ToString("D"));
        command.Parameters.AddWithValue("$sale", saleId.ToString("D"));
        command.Parameters.AddWithValue("$method", Convert.ToInt32(method));
        command.Parameters.AddWithValue("$amount", amountCents);
        command.Parameters.AddWithValue("$at", DateTimeOffset.UtcNow.ToString("O"));
        command.ExecuteNonQuery();
    }

    private static void UpdateRawSaleStatus(string db, Guid saleId, SaleStatus status)
    {
        using SqliteConnection connection = Open(db);
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = "UPDATE sales SET status=$status WHERE id=$id;";
        command.Parameters.AddWithValue("$status", Convert.ToInt32(status));
        command.Parameters.AddWithValue("$id", saleId.ToString("D"));
        command.ExecuteNonQuery();
    }

    private static Guid InsertRawCollection(
        string db, Guid customerId, Guid userId, string method, long amountCents)
    {
        Guid id = Guid.NewGuid();
        using SqliteConnection connection = Open(db);
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO accounts_receivable_collections
                (id,customer_id,amount_cents,method,note,collected_by_user_id,collected_at)
            VALUES ($id,$customer,$amount,$method,'DB-edge smoke',$user,$at);
            """;
        command.Parameters.AddWithValue("$id", id.ToString("D"));
        command.Parameters.AddWithValue("$customer", customerId.ToString("D"));
        command.Parameters.AddWithValue("$amount", amountCents);
        command.Parameters.AddWithValue("$method", method);
        command.Parameters.AddWithValue("$user", userId.ToString("D"));
        command.Parameters.AddWithValue("$at", DateTimeOffset.UtcNow.ToString("O"));
        command.ExecuteNonQuery();
        return id;
    }

    private static void UpdateRawCollectionMethod(string db, Guid collectionId, string method)
    {
        using SqliteConnection connection = Open(db);
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = "UPDATE accounts_receivable_collections SET method=$method WHERE id=$id;";
        command.Parameters.AddWithValue("$method", method);
        command.Parameters.AddWithValue("$id", collectionId.ToString("D"));
        command.ExecuteNonQuery();
    }

    private static void InsertRawMovement(
        string db, Guid sessionId, Guid userId, CashMovementType type,
        long delta, string referenceType, Guid referenceId)
    {
        using SqliteConnection connection = Open(db);
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO cash_movements (
                id,cashier_session_id,actor_user_id,movement_type,delta_cents,
                reference_type,reference_id,reversal_of_movement_id,reason,created_at_utc)
            VALUES ($id,$session,$user,$type,$delta,$reference,$referenceId,NULL,'smoke',$at);
            """;
        command.Parameters.AddWithValue("$id", Guid.NewGuid().ToString("D"));
        command.Parameters.AddWithValue("$session", sessionId.ToString("D"));
        command.Parameters.AddWithValue("$user", userId.ToString("D"));
        command.Parameters.AddWithValue("$type", Convert.ToInt32(type));
        command.Parameters.AddWithValue("$delta", delta);
        command.Parameters.AddWithValue("$reference", referenceType);
        command.Parameters.AddWithValue("$referenceId", referenceId.ToString("D"));
        command.Parameters.AddWithValue("$at", DateTimeOffset.UtcNow.ToString("O"));
        command.ExecuteNonQuery();
    }

    private static void VerifyAppendOnly(string db, Guid movementId)
    {
        ExpectSqliteFailure(() => Mutate(db, "UPDATE cash_movements SET reason='tamper' WHERE id=$id;", movementId),
            "cash movement UPDATE allowed");
        ExpectSqliteFailure(() => Mutate(db, "DELETE FROM cash_movements WHERE id=$id;", movementId),
            "cash movement DELETE allowed");
    }

    private static void Mutate(string db, string sql, Guid id)
    {
        using SqliteConnection connection = Open(db);
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = sql;
        command.Parameters.AddWithValue("$id", id.ToString("D"));
        command.ExecuteNonQuery();
    }

    private static void ExpectSqliteFailure(Action action, string message)
    {
        try { action(); }
        catch (SqliteException) { return; }
        throw new InvalidOperationException(message);
    }

    private static void VerifySchema(string db)
    {
        string[] triggers =
        {
            "trg_cash_movements_no_update",
            "trg_cash_movements_no_delete",
            "trg_cash_movements_sale_receipt_shape",
            "trg_cash_movements_receivable_collection_shape",
            "trg_cash_movements_live_open_session",
            "trg_sales_session_must_be_open_on_insert",
            "trg_payments_complete_sale_posts_cash_movement",
            "trg_receivable_cash_collection_requires_open_session",
            "trg_receivable_cash_collection_posts_movement"
        };
        Require(GetScalar(db, "SELECT COUNT(*) FROM sqlite_master WHERE type='table' AND name='cash_movements';") == 1,
            "cash_movements table missing");
        foreach (string trigger in triggers)
        {
            using SqliteConnection connection = Open(db);
            using SqliteCommand command = connection.CreateCommand();
            command.CommandText = "SELECT COUNT(*) FROM sqlite_master WHERE type='trigger' AND name=$name;";
            command.Parameters.AddWithValue("$name", trigger);
            Require(Convert.ToInt64(command.ExecuteScalar() ?? 0) == 1, $"missing trigger: {trigger}");
        }
    }

    private static CashMovementRow RequireMovement(
        string db, Guid referenceId, CashMovementType type,
        Guid expectedSessionId, long expectedDelta, string area)
    {
        using SqliteConnection connection = Open(db);
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = """
            SELECT id,cashier_session_id,delta_cents,reference_id
            FROM cash_movements WHERE reference_id=$id AND movement_type=$type;
            """;
        command.Parameters.AddWithValue("$id", referenceId.ToString("D"));
        command.Parameters.AddWithValue("$type", Convert.ToInt32(type));
        using SqliteDataReader reader = command.ExecuteReader();
        Require(reader.Read(), $"{area}: movement missing");
        CashMovementRow row = new(
            Guid.Parse(reader.GetString(0)), Guid.Parse(reader.GetString(1)),
            reader.GetInt64(2), Guid.Parse(reader.GetString(3)));
        Require(!reader.Read(), $"{area}: duplicate movement");
        Require(row.CashierSessionId == expectedSessionId && row.DeltaCents == expectedDelta,
            $"{area}: movement mismatch");
        return row;
    }

    private static long CountMovement(string db, Guid referenceId, CashMovementType type)
    {
        using SqliteConnection connection = Open(db);
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = "SELECT COUNT(*) FROM cash_movements WHERE reference_id=$id AND movement_type=$type;";
        command.Parameters.AddWithValue("$id", referenceId.ToString("D"));
        command.Parameters.AddWithValue("$type", Convert.ToInt32(type));
        return Convert.ToInt64(command.ExecuteScalar() ?? 0L);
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
        Product product, string unitName, Guid cashierUserId, Guid cashierSessionId,
        long totalCents, long quantityX1000, IReadOnlyList<PaymentDraft> drafts,
        Guid? customerId, long balanceDueCents, SalePaymentStatus paymentStatus, string prefix)
    {
        Guid saleId = Guid.NewGuid();
        Quantity quantity = QuantityX1000(quantityX1000);
        long unitPriceCents = checked((long)Math.Round(totalCents / (quantityX1000 / 1000m), 0, MidpointRounding.AwayFromZero));
        Require(checked((long)Math.Round(unitPriceCents * (quantityX1000 / 1000m), 0, MidpointRounding.AwayFromZero)) == totalCents,
            "test total is not exactly representable");

        List<Payment> payments = new();
        long amountPaid = 0;
        foreach (PaymentDraft draft in drafts)
        {
            amountPaid = checked(amountPaid + draft.AmountCents);
            payments.Add(new Payment
            {
                Id = Guid.NewGuid(), SaleId = saleId, Method = draft.Method,
                Amount = Money.FromCents(draft.AmountCents), PaidAt = DateTimeOffset.UtcNow
            });
        }

        Sale sale = new()
        {
            Id = saleId,
            ReceiptNumber = prefix + "-" + Guid.NewGuid().ToString("N")[..8],
            SaleDate = DateTimeOffset.UtcNow,
            CashierUserId = cashierUserId,
            CashierSessionId = cashierSessionId,
            Subtotal = Money.FromCents(totalCents),
            Total = Money.FromCents(totalCents),
            AmountPaid = Money.FromCents(amountPaid),
            Change = Money.FromCents(checked(amountPaid - totalCents)),
            CustomerId = customerId,
            PaymentStatus = paymentStatus,
            BalanceDue = Money.FromCents(balanceDueCents),
            Status = SaleStatus.Completed,
            ReceiptSnapshot = "Cafe M1A hardening receipt",
            CreatedAt = DateTimeOffset.UtcNow
        };
        SaleItem item = new()
        {
            Id = Guid.NewGuid(), SaleId = saleId, ProductId = product.Id,
            ProductNameSnapshot = product.Name, UnitNameSnapshot = unitName,
            Quantity = quantity, UnitPrice = Money.FromCents(unitPriceCents),
            CostPrice = product.CostPrice, LineTotal = Money.FromCents(totalCents)
        };
        StockMovement stock = new()
        {
            Id = Guid.NewGuid(), ProductId = product.Id, MovementType = StockMovementType.Sale,
            QuantityChange = quantity, CostPrice = product.CostPrice,
            ReferenceType = "SALE", ReferenceId = saleId,
            Reason = "Cafe M1A hardening sale", UserId = cashierUserId, CreatedAt = DateTimeOffset.UtcNow
        };
        return new SalePackage(sale, item, payments, stock);
    }

    private static Guid CreateCustomer(string db, Guid userId)
    {
        Guid id = Guid.NewGuid();
        string now = DateTimeOffset.UtcNow.ToString("O");
        using SqliteConnection connection = Open(db);
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO customers
            (id,full_name,credit_limit_cents,is_active,created_by_user_id,created_at,updated_at)
            VALUES ($id,'Cafe M1A Customer',NULL,1,$user,$now,$now);
            """;
        command.Parameters.AddWithValue("$id", id.ToString("D"));
        command.Parameters.AddWithValue("$user", userId.ToString("D"));
        command.Parameters.AddWithValue("$now", now);
        command.ExecuteNonQuery();
        return id;
    }

    private static SqliteConnection Open(string db)
    {
        SqliteConnection connection = new($"Data Source={db}");
        connection.Open();
        return connection;
    }

    private static long GetScalar(string db, string sql, Guid? id = null)
    {
        using SqliteConnection connection = Open(db);
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = sql;
        if (id.HasValue) command.Parameters.AddWithValue("$id", id.Value.ToString("D"));
        return Convert.ToInt64(command.ExecuteScalar() ?? 0L);
    }

    private static string GetTextScalar(string db, string sql, Guid id)
    {
        using SqliteConnection connection = Open(db);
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
