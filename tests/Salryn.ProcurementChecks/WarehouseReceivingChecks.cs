using Microsoft.Data.Sqlite;
using Salryn.Composition.Local;
using Salryn.Core.Common;
using Salryn.Core.Models.ProcureToPay;
using Salryn.Infrastructure.Data.Services;
using Salryn.Infrastructure.Paths;
using Salryn.Tests;

public static class WarehouseReceivingChecks
{
    public static async Task RunAsync()
    {
        var root = Path.Combine(
            Path.GetTempPath(),
            "salryn-warehouse-qa-" + Guid.NewGuid().ToString("N"));

        var paths = DbPaths.CreateDevelopment(root);
        var composition = SalrynLocalComposition.Create(paths);
        await composition.InitializeDatabaseAsync();

        var service = new SqliteProcureToPayService(
            composition.ConnectionFactory, TimeProvider.System);

        int checks = 0;

        void Check(bool condition, string message)
        {
            if (!condition)
                throw new Exception("FAIL: " + message);

            checks++;
            Console.WriteLine("PASS: " + message);
        }

        T Must<T>(Result<T> result)
        {
            if (result.IsFailure)
                throw new Exception(result.ErrorDetail.Message);

            return result.Value;
        }

        var requester = LpiProcureToPayRuntimeChecks.SeedUser(
            paths.DatabasePath, "qa-requester", "QA Requester");

        var approver = LpiProcureToPayRuntimeChecks.SeedUser(
            paths.DatabasePath, "qa-approver", "QA Approver");

        var receiver = LpiProcureToPayRuntimeChecks.SeedUser(
            paths.DatabasePath, "qa-receiver", "QA Receiver");

        var product = LpiProcureToPayRuntimeChecks.SeedProduct(
            paths.DatabasePath, "QA-WH-001", "9900009000001",
            "QA Warehouse Product", 5000, 10000, 20000, 1000);

        var foundation = Must(
            await service.GetFoundationCatalogAsync());

        var shop = foundation.Locations
            .Single(x => x.Code == "MAIN-STORE").Id;

        var warehouse = foundation.Locations
            .Single(x => x.Code == "WAREHOUSE").Id;

        var quarantine = foundation.Locations
            .Single(x => x.Code == "QUARANTINE-HOLD").Id;

        long Scalar(string sql, Guid? location = null)
        {
            using var connection =
                composition.ConnectionFactory.CreateConnection();
            connection.Open();

            using var cmd = connection.CreateCommand();
            cmd.CommandText = sql;
            cmd.Parameters.AddWithValue("$product", product.ToString("D"));

            if (location.HasValue)
                cmd.Parameters.AddWithValue(
                    "$location", location.Value.ToString("D"));

            return Convert.ToInt64(cmd.ExecuteScalar());
        }

        long Bucket(Guid location) => Scalar("""
            SELECT COALESCE(SUM(quantity_x1000), 0)
            FROM product_stock_buckets
            WHERE product_id = $product
              AND location_id = $location
              AND bucket_status = 'Available';
            """, location);

        long Total() => Scalar("""
            SELECT stock_on_hand_x1000
            FROM products WHERE id = $product;
            """);

        long Cost() => Scalar("""
            SELECT cost_price_cents
            FROM products WHERE id = $product;
            """);

        var supplier = Must(await service.CreateSupplierAsync(
            new CreateLpiSupplierRequest(
                "QA-SUP", "QA Supplier",
                null, null, null, null, null,
                30, 5, null, requester)));

        var po = Must(await service.CreatePurchaseOrderAsync(
            new CreatePurchaseOrderRequest(
                supplier.Id, null, new DateOnly(2026, 12, 20),
                warehouse, 30, 0, null, "QA procurement", false,
                new[]
                {
                    new CreatePurchaseOrderLineInput(
                        null, product, "QA-WH-001", "QA Warehouse Product",
                        "Resale", "pc", 120000, 8000, 0, 0, null)
                },
                requester)));

        po = Must(await service.TransitionPurchaseOrderStatusAsync(
            new PurchaseOrderStatusActionRequest(
                po.Id, "Submit", "QA submit", requester)));

        po = Must(await service.TransitionPurchaseOrderStatusAsync(
            new PurchaseOrderStatusActionRequest(
                po.Id, "Approve", "QA approve", approver)));

        Check(Total() == 20000 && Bucket(shop) == 20000,
            "PO creation preserves original inventory");

        CreateReceivingReportRequest Receipt(
            Guid destination, string key, long accepted, long rejected)
            => new(
                po.Id, destination, key, null, null,
                new DateOnly(2026, 12, 14),
                true, null, null, key, "QA receiving",
                new[]
                {
                    new CreateReceivingReportLineInput(
                        po.Lines.Single().Id,
                        accepted + rejected, accepted, rejected,
                        rejected > 0 ? "Damaged packaging" : null,
                        rejected > 0 ? "Quarantine" : null,
                        null, null)
                },
                receiver);

        Check((await service.CreateReceivingReportAsync(
            Receipt(quarantine, "qa-invalid", 10000, 0))).IsFailure,
            "Invalid sellable destination rejected");

        Check(Total() == 20000 && Cost() == 5000 &&
              Bucket(shop) == 20000 && Bucket(warehouse) == 0,
            "Invalid receiving preserves inventory and cost");

        var request = Receipt(warehouse, "qa-warehouse", 100000, 2000);

        var rr = Must(await service.CreateReceivingReportAsync(request));

        Check(rr.Status == "Posted", "Warehouse receiving posted");
        Check(Bucket(warehouse) == 100000, "Warehouse receives 100 units");
        Check(Bucket(shop) == 20000, "Shop remains at 20 units");
        Check(Total() == 120000, "Consolidated stock equals 120 units");
        Check(Cost() == 7500, "Weighted-average cost equals PHP 75");

        Check(Scalar("""
            SELECT COALESCE(SUM(quantity_x1000), 0)
            FROM product_stock_buckets
            WHERE product_id = $product
              AND location_id = $location
              AND bucket_status = 'Quarantine';
            """, quarantine) == 2000,
            "Two rejected units isolated in quarantine");

        Check(Scalar("""
            SELECT COUNT(*) FROM stock_movements
            WHERE product_id = $product
              AND location_id = $location
              AND reference_type = 'RECEIVING_REPORT'
              AND qty_change_x1000 = 100000;
            """, warehouse) == 1,
            "Receiving movement records warehouse identity");

        var replay = Must(await service.CreateReceivingReportAsync(request));

        Check(replay.Id == rr.Id, "Exact receiving replay returns original report");

        Check(Total() == 120000 &&
              Bucket(warehouse) == 100000 && Cost() == 7500,
            "Replay does not duplicate stock or cost");

        var second = Must(await service.CreateReceivingReportAsync(
            Receipt(shop, "qa-shop", 20000, 0)));

        Check(second.Status == "Posted", "Second delivery posted to shop");

        Check(Bucket(shop) == 40000 &&
              Bucket(warehouse) == 100000 && Total() == 140000,
            "Shop and warehouse stock reconcile");

        Check(Cost() == 7571, "Final weighted-average cost reconciles");

        po = Must(await service.GetPurchaseOrderByIdAsync(po.Id));

        Check(po.Status == "FullyReceived" &&
              po.Lines.Single().OutstandingQtyX1000 == 0,
            "Purchase order fully received");


        var invoice = Must(await service.CreateSupplierInvoiceAsync(
            new CreateSupplierInvoiceRequest(
                supplier.Id,
                "QA-WH-INVOICE",
                po.Id,
                rr.Id,
                new DateOnly(2026, 12, 14),
                new DateOnly(2027, 1, 14),
                0, 0, true,
                new[]
                {
                    new CreateSupplierInvoiceLineInput(
                        po.Lines.Single().Id,
                        rr.Lines.Single().Id,
                        product,
                        "QA Warehouse Product",
                        100000, 8000, 0)
                },
                requester)));

        Check(invoice.RemainingBalanceCents == 800000,
            "Warehouse invoice balance equals PHP 8000");

        CreateSupplierReturnRequest Return(long quantity) => new(
            rr.Id,
            invoice.Id,
            "QA supplier return",
            new[]
            {
                new CreateSupplierReturnLineInput(
                    rr.Lines.Single().Id,
                    quantity,
                    "Defective merchandise")
            },
            receiver,
            approver);

        var returned = Must(
            await service.CreateSupplierReturnAsync(Return(5000)));

        Check(returned.TotalReturnAmountCents == 40000,
            "Supplier return uses historical purchase cost");

        Check(Bucket(warehouse) == 95000,
            "Five returned units deducted from warehouse");

        Check(Bucket(shop) == 40000,
            "Supplier return preserves shop inventory");

        Check(Total() == 135000,
            "Supplier return consolidated stock reconciles");

        Check(Scalar("""
            SELECT COUNT(*) FROM stock_movements
            WHERE product_id = $product
              AND location_id = $location
              AND reference_type = 'SUPPLIER_RETURN'
              AND qty_change_x1000 = -5000;
            """, warehouse) == 1,
            "Supplier return movement retains warehouse identity");

        invoice = Must(
            await service.GetSupplierInvoiceByIdAsync(invoice.Id));

        Check(invoice.RemainingBalanceCents == 760000,
            "Supplier return credits AP by PHP 400");

        Check((await service.CreateSupplierReturnAsync(
            Return(96000))).IsFailure,
            "Return exceeding original accepted balance rejected");

        Check(Bucket(warehouse) == 95000 &&
              Bucket(shop) == 40000 &&
              Total() == 135000,
            "Rejected return preserves inventory balances");

        invoice = Must(
            await service.GetSupplierInvoiceByIdAsync(invoice.Id));

        Check(invoice.RemainingBalanceCents == 760000,
            "Rejected return preserves payable balance");


        // GM-01: Original-location stock protection.

        var inventory = new Salryn.Infrastructure.Data.Repositories.Inventory
            .SqliteInventoryWriteRepository(
                composition.ConnectionFactory);

        Check((await inventory.TransferStockAsync(
            Guid.NewGuid(),
            product,
            warehouse,
            shop,
            Salryn.Core.ValueObjects.Quantity.FromUnits(90).Value,
            receiver,
            "QA warehouse depletion")).IsSuccess,
            "Transfer 90 warehouse units to shop");

        Check(Bucket(warehouse) == 5000 &&
              Bucket(shop) == 130000 &&
              Total() == 135000,
            "Warehouse depleted while consolidated stock remains sufficient");

        long costBeforeRefusal = Cost();

        var unavailable = await service.CreateSupplierReturnAsync(
            Return(6000));

        Check(unavailable.IsFailure &&
              unavailable.ErrorDetail.Code ==
                  "Lpi.SupplierReturn.InsufficientStock",
            "Return blocked when original warehouse has insufficient stock");

        Check(Bucket(warehouse) == 5000 &&
              Bucket(shop) == 130000 &&
              Total() == 135000,
            "Rejected return cannot consume shop inventory");

        Check(Cost() == costBeforeRefusal,
            "Rejected return preserves weighted-average cost");

        Check(Scalar("""
            SELECT COUNT(*) FROM stock_movements
            WHERE product_id = $product
              AND reference_type = 'SUPPLIER_RETURN';
            """) == 1,
            "Rejected return creates no additional stock movement");

        invoice = Must(
            await service.GetSupplierInvoiceByIdAsync(invoice.Id));

        Check(invoice.RemainingBalanceCents == 760000,
            "Rejected return creates no supplier payable credit");

        Check((await inventory.TransferStockAsync(
            Guid.NewGuid(),
            product,
            shop,
            warehouse,
            Salryn.Core.ValueObjects.Quantity.FromUnits(90).Value,
            receiver,
            "QA restore warehouse distribution")).IsSuccess,
            "Restore original warehouse distribution");

        Check(Bucket(warehouse) == 95000 &&
              Bucket(shop) == 40000 &&
              Total() == 135000,
            "Final location balances fully reconcile");

        Console.WriteLine($"ALL {checks} WAREHOUSE RECEIVING CHECKS PASSED");
        Console.WriteLine("Disposable database: " + root);
    }
}
