using Salryn.Composition.Local;
using Salryn.Core.Models;
using Salryn.Core.ValueObjects;
using Salryn.Infrastructure.Paths;
using Salryn.Infrastructure.Data.Repositories.Inventory;

var root = Path.Combine(
    Path.GetTempPath(),
    "salryn-inventory-qa-" + Guid.NewGuid().ToString("N"));

var composition = SalrynLocalComposition.Create(
    DbPaths.CreateDevelopment(root));

int checks = 0;

void Check(bool condition, string name)
{
    if (!condition)
        throw new Exception("FAIL: " + name);

    checks++;
    Console.WriteLine("PASS: " + name);
}

Check(composition.DatabaseInitialization
    .InitializeDatabase().IsSuccess,
    "Database initialization");

var product = Guid.NewGuid();
var actor = Guid.NewGuid();

var shop = Guid.Parse(
    "00000000-0000-0000-0000-000000000501");

var warehouse = Guid.Parse(
    "00000000-0000-0000-0000-000000000505");

var quarantine = Guid.Parse(
    "00000000-0000-0000-0000-000000000503");

using (var connection = composition.ConnectionFactory.CreateConnection())
{
    connection.Open();

    using var cmd = connection.CreateCommand();

    cmd.CommandText = """
        INSERT INTO users
            (id, username, display_name, password_hash,
             role_id, status, created_at)
        VALUES
            ($actor, 'qa-inventory', 'QA Operator', 'synthetic',
             (SELECT id FROM roles LIMIT 1), 1, $now);

        INSERT INTO products
            (id, name, unit_id, cost_price_cents,
             selling_price_cents, stock_on_hand_x1000,
             reorder_level_x1000, track_stock, is_active,
             created_at)
        VALUES
            ($product, 'QA Inventory Product',
             (SELECT id FROM units
              WHERE allows_decimal_quantity = 0 LIMIT 1),
             5000, 10000, 10000, 1000, 1, 1, $now);
        """;

    cmd.Parameters.AddWithValue("$actor", actor.ToString("D"));
    cmd.Parameters.AddWithValue("$product", product.ToString("D"));
    cmd.Parameters.AddWithValue("$now", DateTimeOffset.UtcNow.ToString("O"));

    cmd.ExecuteNonQuery();
}

var repository = new SqliteInventoryWriteRepository(
    composition.ConnectionFactory);

long Scalar(string sql, Guid? location = null, Guid? movement = null)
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

    if (movement.HasValue)
        cmd.Parameters.AddWithValue(
            "$movement", movement.Value.ToString("D"));

    return Convert.ToInt64(cmd.ExecuteScalar());
}

long Total() => Scalar("""
    SELECT stock_on_hand_x1000
    FROM products WHERE id = $product;
    """);

long Bucket(Guid location) => Scalar("""
    SELECT COALESCE(SUM(quantity_x1000), 0)
    FROM product_stock_buckets
    WHERE product_id = $product
      AND location_id = $location
      AND bucket_status = 'Available';
    """, location);

long MovementCount() => Scalar("""
    SELECT COUNT(*) FROM stock_movements
    WHERE product_id = $product;
    """);

StockMovement Movement(decimal quantity, Guid? location) => new()
{
    Id = Guid.NewGuid(),
    ProductId = product,
    UserId = actor,
    MovementType = StockMovementType.StockIn,
    QuantityChange = Quantity.FromUnits(quantity).Value,
    LocationId = location,
    Reason = "Synthetic warehouse regression",
    CreatedAt = DateTimeOffset.UtcNow
};

void Balance(long shopUnits, long warehouseUnits)
{
    Check(Bucket(shop) == shopUnits * 1000,
        $"Shop balance = {shopUnits}");

    Check(Bucket(warehouse) == warehouseUnits * 1000,
        $"Warehouse balance = {warehouseUnits}");

    Check(Total() == (shopUnits + warehouseUnits) * 1000,
        "Consolidated stock reconciles");
}

Check(Total() == 10000, "Legacy stock = 10");

var receive = Movement(100, warehouse);

Check((await repository.AddStockMovementAsync(receive)).IsSuccess,
    "Stock-In 100 units to warehouse");

Balance(10, 100);

Check(Scalar("""
    SELECT COUNT(*) FROM stock_movements
    WHERE product_id = $product
      AND id = $movement
      AND location_id = $location;
    """, warehouse, receive.Id) == 1,
    "Warehouse movement location persisted");

Check((await repository.AddStockMovementAsync(
    Movement(20, shop))).IsSuccess,
    "Stock-In 20 units to shop");

Balance(30, 100);

long countBefore = MovementCount();

Check((await repository.AddStockMovementAsync(
    Movement(10, quarantine))).IsFailure,
    "Quarantine destination rejected");

Check((await repository.AddStockMovementAsync(
    Movement(10, Guid.NewGuid()))).IsFailure,
    "Unknown destination rejected");

Check((await repository.AddStockMovementAsync(
    Movement(1.5m, warehouse))).IsFailure,
    "Fractional quantity rejected for discrete unit");

Check((await repository.AddStockMovementAsync(
    receive)).IsFailure,
    "Duplicate movement rejected");

Check(MovementCount() == countBefore,
    "Rejected operations create no stock movements");

Balance(30, 100);

Check((await repository.AddStockMovementAsync(
    Movement(5, null))).IsSuccess,
    "Legacy Stock-In without destination remains compatible");

Balance(35, 100);


long TransferCount() => Scalar("""
    SELECT COUNT(*) FROM stock_transfers
    WHERE product_id = $product;
    """);

var transferId = Guid.NewGuid();

var transferred = await repository.TransferStockAsync(
    transferId, product, warehouse, shop,
    Quantity.FromUnits(20).Value,
    actor, "Warehouse replenishment");

Check(transferred.IsSuccess,
    "Transfer 20 units from warehouse to shop");

Balance(55, 80);

Check(TransferCount() == 1,
    "Exactly one transfer record persisted");

Check(Scalar("""
    SELECT COUNT(*) FROM stock_transfers
    WHERE product_id = $product
      AND id = $movement
      AND source_before_x1000 = 100000
      AND source_after_x1000 = 80000
      AND destination_before_x1000 = 35000
      AND destination_after_x1000 = 55000;
    """, movement: transferId) == 1,
    "Transfer audit balances are correct");

Check((await repository.TransferStockAsync(
    transferId, product, warehouse, shop,
    Quantity.FromUnits(20).Value,
    actor, "Warehouse replenishment")).IsSuccess,
    "Identical request safely replayed");

Balance(55, 80);

Check(TransferCount() == 1,
    "Replay creates no duplicate transfer");

Check((await repository.TransferStockAsync(
    transferId, product, warehouse, shop,
    Quantity.FromUnits(25).Value,
    actor, "Warehouse replenishment")).IsFailure,
    "Modified duplicate request rejected");

Check((await repository.TransferStockAsync(
    Guid.NewGuid(), product, warehouse, shop,
    Quantity.FromUnits(81).Value,
    actor, "Excessive transfer")).IsFailure,
    "Insufficient source stock rejected");

Check((await repository.TransferStockAsync(
    Guid.NewGuid(), product, warehouse, warehouse,
    Quantity.FromUnits(1).Value,
    actor, "Invalid same-location transfer")).IsFailure,
    "Same-location transfer rejected");

Check((await repository.TransferStockAsync(
    Guid.NewGuid(), product, warehouse, quarantine,
    Quantity.FromUnits(1).Value,
    actor, "Invalid destination")).IsFailure,
    "Non-sellable destination rejected");

Check((await repository.TransferStockAsync(
    Guid.NewGuid(), product, warehouse, shop,
    Quantity.FromUnits(1.5m).Value,
    actor, "Invalid fractional quantity")).IsFailure,
    "Fractional transfer rejected");

Check((await repository.TransferStockAsync(
    Guid.NewGuid(), product, warehouse, shop,
    Quantity.FromUnits(5).Value,
    Guid.NewGuid(), "Invalid actor")).IsFailure,
    "Unknown actor causes transaction rejection");

Balance(55, 80);

Check(TransferCount() == 1,
    "Rejected transfers create no audit records");

Check((await repository.TransferStockAsync(
    Guid.NewGuid(), product, shop, warehouse,
    Quantity.FromUnits(10).Value,
    actor, "Return excess shop stock")).IsSuccess,
    "Reverse-direction transfer succeeds");

Balance(45, 90);

Check(TransferCount() == 2,
    "Exactly two successful transfers recorded");

Check(Scalar("""
    SELECT cost_price_cents FROM products
    WHERE id = $product;
    """) == 5000,
    "Product cost unchanged by transfers");


// GM-01 Fast Add location and atomicity regressions.

var fastAdd = new Salryn.Infrastructure.Data.Repositories.Products
    .SqliteFastAddProductWriteRepository(
        composition.ConnectionFactory);

Guid unitId;

using (var connection = composition.ConnectionFactory.CreateConnection())
{
    connection.Open();
    using var cmd = connection.CreateCommand();
    cmd.CommandText = """
        SELECT id FROM units
        WHERE allows_decimal_quantity = 0 LIMIT 1;
        """;
    unitId = Guid.Parse(Convert.ToString(cmd.ExecuteScalar())!);
}

Product NewProduct(string barcode) => new()
{
    Id = Guid.NewGuid(),
    Barcode = Barcode.Create(barcode).Value,
    Name = "Fast Add QA " + barcode,
    UnitId = unitId,
    SellingPrice = Money.FromCents(1250),
    StockOnHand = Quantity.Zero,
    ReorderLevel = Quantity.Zero,
    TrackStock = true,
    AllowDiscount = true,
    TaxClassification = ProductTaxClassification.Vatable,
    IsActive = true,
    CreatedAt = DateTimeOffset.UtcNow
};

long FastScalar(string sql, Guid id, Guid? location = null)
{
    using var connection =
        composition.ConnectionFactory.CreateConnection();

    connection.Open();

    using var cmd = connection.CreateCommand();
    cmd.CommandText = sql;
    cmd.Parameters.AddWithValue("$id", id.ToString("D"));

    if (location.HasValue)
        cmd.Parameters.AddWithValue(
            "$location", location.Value.ToString("D"));

    return Convert.ToInt64(cmd.ExecuteScalar());
}

long FastBucket(Guid id, Guid location) => FastScalar("""
    SELECT COALESCE(SUM(quantity_x1000), 0)
    FROM product_stock_buckets
    WHERE product_id = $id
      AND location_id = $location
      AND bucket_status = 'Available';
    """, id, location);

void CheckAbsent(Guid id)
{
    Check(FastScalar("""
        SELECT COUNT(*) FROM products WHERE id = $id;
        """, id) == 0, "Rejected Fast Add leaves no product");

    Check(FastScalar("""
        SELECT COUNT(*) FROM product_stock_buckets
        WHERE product_id = $id;
        """, id) == 0, "Rejected Fast Add leaves no bucket");

    Check(FastScalar("""
        SELECT COUNT(*) FROM stock_movements
        WHERE product_id = $id;
        """, id) == 0, "Rejected Fast Add leaves no movement");

    Check(FastScalar("""
        SELECT COUNT(*) FROM audit_logs WHERE entity_id = $id;
        """, id) == 0, "Rejected Fast Add leaves no creation audit");
}

var warehouseProduct = NewProduct("QA-FAST-WAREHOUSE");

Check((await fastAdd.CreateAsync(
    warehouseProduct, Quantity.FromUnits(100).Value,
    actor, destinationLocationId: warehouse)).IsSuccess,
    "Fast Add with 100 warehouse units succeeds");

Check(FastBucket(warehouseProduct.Id, warehouse) == 100000,
    "Fast Add warehouse quantity correct");

Check(FastBucket(warehouseProduct.Id, shop) == 0,
    "Warehouse Fast Add creates no shop stock");

Check(FastScalar("""
    SELECT stock_on_hand_x1000 FROM products WHERE id = $id;
    """, warehouseProduct.Id) == 100000,
    "Fast Add consolidated stock correct");

Check(FastScalar("""
    SELECT COUNT(*) FROM stock_movements
    WHERE product_id = $id
      AND location_id = $location
      AND qty_change_x1000 = 100000
      AND reference_type = 'POS_M4_FAST_ADD';
    """, warehouseProduct.Id, warehouse) == 1,
    "Fast Add records exact warehouse movement");

Check(FastScalar("""
    SELECT COUNT(*) FROM audit_logs
    WHERE entity_id = $id
      AND action = 'PRODUCT_CREATED';
    """, warehouseProduct.Id) == 1,
    "Fast Add records creation audit");

var shopProduct = NewProduct("QA-FAST-SHOP");

Check((await fastAdd.CreateAsync(
    shopProduct, Quantity.FromUnits(20).Value,
    actor, destinationLocationId: shop)).IsSuccess,
    "Fast Add with explicit shop destination succeeds");

Check(FastBucket(shopProduct.Id, shop) == 20000,
    "Explicit shop stock correct");

Check(FastBucket(shopProduct.Id, warehouse) == 0,
    "Explicit shop Fast Add leaves warehouse unchanged");

var legacyProduct = NewProduct("QA-FAST-LEGACY");

Check((await fastAdd.CreateAsync(
    legacyProduct, Quantity.FromUnits(5).Value,
    actor)).IsSuccess,
    "Legacy Fast Add remains compatible");

Check(FastBucket(legacyProduct.Id, shop) == 5000,
    "Legacy Fast Add retains MAIN-STORE destination");

var zeroProduct = NewProduct("QA-FAST-ZERO");

Check((await fastAdd.CreateAsync(
    zeroProduct, Quantity.Zero,
    actor, destinationLocationId: warehouse)).IsSuccess,
    "Zero-stock warehouse Fast Add succeeds");

Check(FastScalar("""
    SELECT COUNT(*) FROM stock_movements
    WHERE product_id = $id;
    """, zeroProduct.Id) == 0,
    "Zero-stock Fast Add creates no fabricated movement");

Check(FastScalar("""
    SELECT COUNT(*) FROM product_stock_buckets
    WHERE product_id = $id
      AND location_id = $location
      AND quantity_x1000 = 0;
    """, zeroProduct.Id, warehouse) == 1,
    "Zero-stock warehouse bucket initialized");

var rejectedProduct = NewProduct("QA-FAST-QUARANTINE");

Check((await fastAdd.CreateAsync(
    rejectedProduct, Quantity.FromUnits(10).Value,
    actor, destinationLocationId: quarantine)).IsFailure,
    "Fast Add rejects non-sellable destination");

CheckAbsent(rejectedProduct.Id);

var unknownProduct = NewProduct("QA-FAST-UNKNOWN");

Check((await fastAdd.CreateAsync(
    unknownProduct, Quantity.FromUnits(10).Value,
    actor, destinationLocationId: Guid.NewGuid())).IsFailure,
    "Fast Add rejects unknown destination");

CheckAbsent(unknownProduct.Id);

var duplicateProduct = NewProduct("QA-FAST-WAREHOUSE");

Check((await fastAdd.CreateAsync(
    duplicateProduct, Quantity.FromUnits(10).Value,
    actor, destinationLocationId: shop)).IsFailure,
    "Fast Add rejects duplicate barcode across locations");

CheckAbsent(duplicateProduct.Id);

Check(FastBucket(warehouseProduct.Id, warehouse) == 100000,
    "Duplicate barcode rejection preserves original stock");

var invalidActorProduct = NewProduct("QA-FAST-INVALID-ACTOR");

Check((await fastAdd.CreateAsync(
    invalidActorProduct, Quantity.FromUnits(10).Value,
    Guid.NewGuid(), destinationLocationId: warehouse)).IsFailure,
    "Invalid actor rejects Fast Add transaction");

CheckAbsent(invalidActorProduct.Id);


// GM-01 Fast Add destination authorization regressions.

var restrictedProduct = NewProduct("QA-FAST-RESTRICTED");

var restrictedResult = await fastAdd.CreateAsync(
    restrictedProduct,
    Quantity.FromUnits(10).Value,
    actor,
    destinationLocationId: warehouse,
    allowOtherLocations: false);

Check(restrictedResult.IsFailure &&
    restrictedResult.ErrorDetail.Code ==
        "FastAdd.DestinationPermissionDenied",
    "Restricted operator cannot create warehouse stock");

CheckAbsent(restrictedProduct.Id);

var restrictedShop = NewProduct("QA-FAST-RESTRICTED-SHOP");

Check((await fastAdd.CreateAsync(
    restrictedShop,
    Quantity.FromUnits(10).Value,
    actor,
    destinationLocationId: shop,
    allowOtherLocations: false)).IsSuccess,
    "Restricted operator retains shop Fast Add");

Check(FastBucket(restrictedShop.Id, shop) == 10000,
    "Restricted operator shop stock correct");

Check(FastBucket(restrictedShop.Id, warehouse) == 0,
    "Restricted operator creates no warehouse stock");

var authorizedProduct = NewProduct("QA-FAST-AUTHORIZED");

Check((await fastAdd.CreateAsync(
    authorizedProduct,
    Quantity.FromUnits(15).Value,
    actor,
    destinationLocationId: warehouse,
    allowOtherLocations: true)).IsSuccess,
    "Authorized inventory operator can create warehouse stock");

Check(FastBucket(authorizedProduct.Id, warehouse) == 15000,
    "Authorized warehouse stock correct");

Check(FastBucket(authorizedProduct.Id, shop) == 0,
    "Authorized warehouse creation leaves shop unchanged");


// GM-01: Shop-specific availability read-model qualification.

var productReader = new Salryn.Infrastructure.Data.Repositories.Products
    .SqliteProductReadRepository(composition.ConnectionFactory);

async Task CheckAvailability(
    Guid id,
    string name,
    long consolidated,
    long? shopAvailable,
    string scenario)
{
    var detail = await productReader.FindDetailByIdAsync(id);

    Check(detail.IsSuccess && detail.Value is not null,
        scenario + ": product detail loaded");

    Check(detail.Value!.StockOnHand.ValueX1000 == consolidated,
        scenario + ": detail consolidated stock correct");

    Check(detail.Value!.ShopStockOnHand?.ValueX1000 == shopAvailable,
        scenario + ": detail shop availability correct");

    var search = await productReader.SearchAsync(
        new Salryn.Core.ReadModels.ProductSearchFilter(
            name,
            null,
            null,
            true,
            false,
            new Salryn.Core.ReadModels.PageRequest(1, 50)));

    Check(search.IsSuccess,
        scenario + ": catalog search succeeds");

    var item = search.Value.Items.SingleOrDefault(x => x.Id == id);

    Check(item is not null &&
          item.StockOnHand.ValueX1000 == consolidated,
        scenario + ": catalog consolidated stock correct");

    Check(item is not null &&
          item.ShopStockOnHand?.ValueX1000 == shopAvailable,
        scenario + ": catalog shop availability correct");
}

await CheckAvailability(
    warehouseProduct.Id,
    warehouseProduct.Name,
    100000,
    0,
    "Warehouse-only inventory");

Check((await repository.TransferStockAsync(
    Guid.NewGuid(),
    warehouseProduct.Id,
    warehouse,
    shop,
    Quantity.FromUnits(20).Value,
    actor,
    "QA checkout replenishment")).IsSuccess,
    "Transfer makes warehouse stock available at shop");

await CheckAvailability(
    warehouseProduct.Id,
    warehouseProduct.Name,
    100000,
    20000,
    "Inventory after transfer");

await CheckAvailability(
    shopProduct.Id,
    shopProduct.Name,
    20000,
    20000,
    "Shop-only inventory");

// Synthetic legacy fixture in disposable QA database only.

var availabilityLegacy = NewProduct("QA-AVAILABILITY-LEGACY");

Check((await fastAdd.CreateAsync(
    availabilityLegacy,
    Quantity.FromUnits(7).Value,
    actor)).IsSuccess,
    "Legacy availability fixture created");

using (var connection = composition.ConnectionFactory.CreateConnection())
{
    connection.Open();
    using var cmd = connection.CreateCommand();

    cmd.CommandText = """
        DELETE FROM product_stock_buckets
        WHERE product_id = $id;
        """;

    cmd.Parameters.AddWithValue(
        "$id", availabilityLegacy.Id.ToString("D"));

    Check(cmd.ExecuteNonQuery() == 1,
        "Synthetic legacy fixture has no location buckets");
}

await CheckAvailability(
    availabilityLegacy.Id,
    availabilityLegacy.Name,
    7000,
    7000,
    "Legacy inventory compatibility");

// Intentionally inconsistent synthetic fixture.
// Unknown availability must not be presented as sellable stock.

using (var connection = composition.ConnectionFactory.CreateConnection())
{
    connection.Open();
    using var cmd = connection.CreateCommand();

    cmd.CommandText = """
        INSERT INTO product_stock_buckets
            (id, product_id, location_id, bucket_status,
             quantity_x1000, updated_at)
        VALUES
            ($bucket, $product, $location,
             'Available', 3000, $now);
        """;

    cmd.Parameters.AddWithValue(
        "$bucket", Guid.NewGuid().ToString("D"));
    cmd.Parameters.AddWithValue(
        "$product", availabilityLegacy.Id.ToString("D"));
    cmd.Parameters.AddWithValue(
        "$location", shop.ToString("D"));
    cmd.Parameters.AddWithValue(
        "$now", DateTimeOffset.UtcNow.ToString("O"));

    Check(cmd.ExecuteNonQuery() == 1,
        "Synthetic unreconciled inventory fixture created");
}

await CheckAvailability(
    availabilityLegacy.Id,
    availabilityLegacy.Name,
    7000,
    null,
    "Unreconciled inventory");


// GM-01: Actual sale and void location conservation.

var saleProduct = NewProduct("QA-SALE-LOCATION");

Check((await fastAdd.CreateAsync(
    saleProduct,
    Quantity.FromUnits(100).Value,
    actor,
    destinationLocationId: warehouse)).IsSuccess,
    "Sale fixture receives 100 warehouse units");

void CheckSaleStock(long shopQty, long warehouseQty, long total)
{
    Check(FastBucket(saleProduct.Id, shop) == shopQty,
        $"Sale fixture shop stock = {shopQty / 1000}");

    Check(FastBucket(saleProduct.Id, warehouse) == warehouseQty,
        $"Sale fixture warehouse stock = {warehouseQty / 1000}");

    Check(FastScalar("""
        SELECT stock_on_hand_x1000
        FROM products WHERE id = $id;
        """, saleProduct.Id) == total,
        $"Sale fixture consolidated stock = {total / 1000}");
}

async Task<(Guid Id, Salryn.Core.Common.Result Result)> Sell(int units)
{
    Guid saleId = Guid.NewGuid();
    Quantity quantity = Quantity.FromUnits(units).Value;
    Money total = Money.FromCents(
        saleProduct.SellingPrice.Cents * units);

    var sale = new Sale
    {
        Id = saleId,
        ReceiptNumber = "QA-" + saleId.ToString("N"),
        CashierUserId = actor,
        Subtotal = total,
        Total = total,
        AmountPaid = total,
        Change = Money.Zero,
        Status = SaleStatus.Completed,
        ReceiptSnapshot = "QA location sale receipt"
    };

    var item = new SaleItem
    {
        SaleId = saleId,
        ProductId = saleProduct.Id,
        ProductNameSnapshot = saleProduct.Name,
        BarcodeSnapshot = saleProduct.Barcode?.Value,
        UnitNameSnapshot = "pc",
        Quantity = quantity,
        UnitPrice = saleProduct.SellingPrice,
        CostPrice = saleProduct.CostPrice,
        LineTotal = total
    };

    var payment = new Payment
    {
        SaleId = saleId,
        Method = PaymentMethod.Cash,
        Amount = total
    };

    var movement = new StockMovement
    {
        ProductId = saleProduct.Id,
        MovementType = StockMovementType.Sale,
        QuantityChange = quantity,
        CostPrice = saleProduct.CostPrice,
        ReferenceType = "SALE",
        ReferenceId = saleId,
        UserId = actor,
        Reason = "QA location sale"
    };

    var result = await composition.SaleWriteRepository
        .AddCompletedSaleAsync(
            sale,
            new[] { item },
            new[] { payment },
            new[] { movement });

    return (saleId, result);
}

void CheckRejectedSale(Guid id)
{
    Check(FastScalar("""
        SELECT COUNT(*) FROM sales WHERE id = $id;
        """, id) == 0,
        "Rejected sale leaves no receipt");

    Check(FastScalar("""
        SELECT COUNT(*) FROM payments WHERE sale_id = $id;
        """, id) == 0,
        "Rejected sale leaves no payment");

    Check(FastScalar("""
        SELECT COUNT(*) FROM sale_items WHERE sale_id = $id;
        """, id) == 0,
        "Rejected sale leaves no sale items");

    Check(FastScalar("""
        SELECT COUNT(*) FROM stock_movements
        WHERE reference_id = $id;
        """, id) == 0,
        "Rejected sale leaves no stock movement");
}

CheckSaleStock(0, 100000, 100000);

var warehouseOnly = await Sell(1);

Check(warehouseOnly.Result.IsFailure &&
      warehouseOnly.Result.ErrorDetail.Code ==
          "Sales.InsufficientLocationStock",
      "Warehouse-only sale refused by backend");

CheckRejectedSale(warehouseOnly.Id);
CheckSaleStock(0, 100000, 100000);

Check((await repository.TransferStockAsync(
    Guid.NewGuid(),
    saleProduct.Id,
    warehouse,
    shop,
    Quantity.FromUnits(20).Value,
    actor,
    "QA sale replenishment")).IsSuccess,
    "Transfer 20 units to shop");

CheckSaleStock(20000, 80000, 100000);

var excessive = await Sell(21);

Check(excessive.Result.IsFailure &&
      excessive.Result.ErrorDetail.Code ==
          "Sales.InsufficientLocationStock",
      "Sale exceeding shop stock refused");

CheckRejectedSale(excessive.Id);
CheckSaleStock(20000, 80000, 100000);

var completed = await Sell(5);

Check(completed.Result.IsSuccess,
    "Five-unit sale completed");

CheckSaleStock(15000, 80000, 95000);

Check(FastScalar("""
    SELECT COUNT(*) FROM payments
    WHERE sale_id = $id;
    """, completed.Id) == 1,
    "Completed sale records exactly one payment");

Check(FastScalar("""
    SELECT COUNT(*) FROM stock_movements
    WHERE reference_id = $id
      AND qty_change_x1000 = -5000;
    """, completed.Id) == 1,
    "Completed sale records exact deduction");

StockMovement ReverseSale() => new()
{
    ProductId = saleProduct.Id,
    MovementType = StockMovementType.VoidSale,
    QuantityChange = Quantity.FromUnits(5).Value,
    CostPrice = saleProduct.CostPrice,
    ReferenceType = "SALE",
    ReferenceId = completed.Id,
    UserId = actor,
    Reason = "QA sale reversal"
};

var voided = await composition.SaleWriteRepository
    .MarkVoidedAsync(
        completed.Id,
        actor,
        "QA sale reversal",
        new[] { ReverseSale() });

Check(voided.IsSuccess,
    "Completed sale successfully voided");

CheckSaleStock(20000, 80000, 100000);

Check(FastScalar("""
    SELECT COUNT(*) FROM stock_movements
    WHERE reference_id = $id
      AND qty_change_x1000 = 5000;
    """, completed.Id) == 1,
    "Void records exactly one restoration");

var duplicateVoid = await composition.SaleWriteRepository
    .MarkVoidedAsync(
        completed.Id,
        actor,
        "QA duplicate reversal",
        new[] { ReverseSale() });

Check(duplicateVoid.IsFailure,
    "Duplicate void refused");

CheckSaleStock(20000, 80000, 100000);

Check(FastScalar("""
    SELECT COUNT(*) FROM payments
    WHERE sale_id = $id;
    """, completed.Id) == 1,
    "Void preserves original payment");

// Diagnostic only: explicit location lineage is not yet implemented.

long recordedLocations = FastScalar("""
    SELECT COUNT(*) FROM stock_movements
    WHERE reference_id = $id
      AND location_id = $location;
    """, completed.Id, shop);

Check(recordedLocations == 2,
    "Sale and void persist the original selling location");

Console.WriteLine(
    $"LOCATION LINEAGE VERIFIED: {recordedLocations}/2");


Check(FastScalar("""
    SELECT COUNT(*) FROM stock_movements
    WHERE reference_id = $id
      AND location_id = $location
      AND qty_change_x1000 = -5000;
    """, completed.Id, shop) == 1,
    "Completed sale persists exact selling location");


// GM-01: Historical reversal qualification.

var historicalSale = await Sell(5);

Check(historicalSale.Result.IsSuccess,
    "Historical location sale completed");

CheckSaleStock(15000, 80000, 95000);

StockMovement HistoricalReverse(
    Guid saleId, int units, Money? cost) => new()
{
    ProductId = saleProduct.Id,
    MovementType = StockMovementType.VoidSale,
    QuantityChange = Quantity.FromUnits(units).Value,
    CostPrice = cost,
    ReferenceType = "SALE",
    ReferenceId = saleId,
    UserId = actor,
    Reason = "QA historical reversal"
};

async Task CheckInvalidReversal(
    StockMovement[] movements, string scenario)
{
    var rejected = await composition.SaleWriteRepository
        .MarkVoidedAsync(
            historicalSale.Id,
            actor,
            scenario,
            movements);

    Check(rejected.IsFailure &&
          rejected.ErrorDetail.Code ==
              "Sales.VoidMovementMismatch",
          scenario + ": reversal rejected");

    CheckSaleStock(15000, 80000, 95000);

    Check(FastScalar("""
        SELECT COUNT(*) FROM sales
        WHERE id = $id AND status = 2;
        """, historicalSale.Id) == 1,
        scenario + ": sale remains completed");

    Check(FastScalar("""
        SELECT COUNT(*) FROM stock_movements
        WHERE reference_id = $id
          AND qty_change_x1000 > 0;
        """, historicalSale.Id) == 0,
        scenario + ": no restoration persisted");

    Check(FastScalar("""
        SELECT COUNT(*) FROM payments
        WHERE sale_id = $id;
        """, historicalSale.Id) == 1,
        scenario + ": payment preserved");
}

await CheckInvalidReversal(
    new[] {
        HistoricalReverse(
            historicalSale.Id, 6, saleProduct.CostPrice)
    },
    "Excessive reversal quantity");

await CheckInvalidReversal(
    new[] {
        HistoricalReverse(
            historicalSale.Id, 4, saleProduct.CostPrice)
    },
    "Incomplete reversal quantity");

await CheckInvalidReversal(
    new[] {
        HistoricalReverse(
            historicalSale.Id, 5, Money.FromCents(999999))
    },
    "Incorrect historical cost");

await CheckInvalidReversal(
    Array.Empty<StockMovement>(),
    "Missing reversal movements");

// Simulate a changed selling-location configuration.
// These changes occur ONLY in the disposable test database.

void SetSellingLocation(bool changed)
{
    using var connection =
        composition.ConnectionFactory.CreateConnection();

    connection.Open();

    using var transaction = connection.BeginTransaction();
    using var cmd = connection.CreateCommand();

    cmd.Transaction = transaction;

    cmd.Parameters.AddWithValue(
        "$shop", shop.ToString("D"));

    cmd.Parameters.AddWithValue(
        "$warehouse", warehouse.ToString("D"));

    cmd.CommandText = changed
        ? """
          UPDATE inventory_locations
          SET code = 'QA-HISTORICAL-SHOP'
          WHERE id = $shop;

          UPDATE inventory_locations
          SET code = 'MAIN-STORE'
          WHERE id = $warehouse;
          """
        : """
          UPDATE inventory_locations
          SET code = 'WAREHOUSE'
          WHERE id = $warehouse;

          UPDATE inventory_locations
          SET code = 'MAIN-STORE'
          WHERE id = $shop;
          """;

    if (cmd.ExecuteNonQuery() != 2)
        throw new Exception("Location fixture update failed.");

    transaction.Commit();
}

SetSellingLocation(true);

try
{
    var historicalVoid = await composition.SaleWriteRepository
        .MarkVoidedAsync(
            historicalSale.Id,
            actor,
            "QA original location restoration",
            new[] {
                HistoricalReverse(
                    historicalSale.Id,
                    5,
                    saleProduct.CostPrice)
            });

    Check(historicalVoid.IsSuccess,
        "Void succeeds after selling-location change");

    CheckSaleStock(20000, 80000, 100000);

    Check(FastScalar("""
        SELECT COUNT(*) FROM stock_movements
        WHERE reference_id = $id
          AND location_id = $location
          AND qty_change_x1000 = 5000;
        """, historicalSale.Id, shop) == 1,
        "Void restores historical location identity");

    Check(FastScalar("""
        SELECT COUNT(*) FROM stock_movements
        WHERE reference_id = $id
          AND location_id = $location
          AND qty_change_x1000 > 0;
        """, historicalSale.Id, warehouse) == 0,
        "Void does not restore to newly configured shop");
}
finally
{
    SetSellingLocation(false);
}

// Simulate a pre-GM-R1 location-less sale movement.

var legacySale = await Sell(2);

Check(legacySale.Result.IsSuccess,
    "Legacy sale fixture completed");

CheckSaleStock(18000, 80000, 98000);

using (var connection =
    composition.ConnectionFactory.CreateConnection())
{
    connection.Open();
    using var cmd = connection.CreateCommand();

    cmd.CommandText = """
        UPDATE stock_movements
        SET location_id = NULL
        WHERE reference_id = $sale
          AND qty_change_x1000 < 0;
        """;

    cmd.Parameters.AddWithValue(
        "$sale", legacySale.Id.ToString("D"));

    Check(cmd.ExecuteNonQuery() == 1,
        "Legacy location-less movement simulated");
}

var legacyVoid = await composition.SaleWriteRepository
    .MarkVoidedAsync(
        legacySale.Id,
        actor,
        "QA legacy sale reversal",
        new[] {
            HistoricalReverse(
                legacySale.Id,
                2,
                saleProduct.CostPrice)
        });

Check(legacyVoid.IsSuccess,
    "Legacy location-less sale remains voidable");

CheckSaleStock(20000, 80000, 100000);

Check(FastScalar("""
    SELECT COUNT(*) FROM stock_movements
    WHERE reference_id = $id
      AND location_id = $location
      AND qty_change_x1000 = 2000;
    """, legacySale.Id, shop) == 1,
    "Legacy reversal records original shop identity");

// Deliberately create inconsistent stock in the
// disposable QA database, never in production.

using (var connection = composition.ConnectionFactory.CreateConnection())
{
    connection.Open();
    using var cmd = connection.CreateCommand();

    cmd.CommandText = """
        UPDATE product_stock_buckets
        SET quantity_x1000 = 19000
        WHERE product_id = $product
          AND location_id = $location
          AND bucket_status = 'Available';
        """;

    cmd.Parameters.AddWithValue(
        "$product", saleProduct.Id.ToString("D"));

    cmd.Parameters.AddWithValue(
        "$location", shop.ToString("D"));

    Check(cmd.ExecuteNonQuery() == 1,
        "Unreconciled sale fixture created");
}

var unreconciledSale = await Sell(1);

Check(unreconciledSale.Result.IsFailure &&
      unreconciledSale.Result.ErrorDetail.Code ==
          "Inventory.StockLocationMismatch",
      "Backend rejects unreconciled inventory");

CheckRejectedSale(unreconciledSale.Id);

CheckSaleStock(19000, 80000, 100000);

Console.WriteLine($"ALL {checks} INVENTORY LOCATION CHECKS PASSED");
Console.WriteLine("Disposable database: " + root);
