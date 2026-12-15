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


// GM-02: Inventory on Hand dataset qualification.

var snapshotTime = DateTimeOffset.UtcNow;

var reportService =
    new Salryn.Infrastructure.Reports.PreCrystalReportDatasetService(
        new Salryn.Infrastructure.Data.Services
            .SqliteOfficialReportingProjectionService(
                composition.ConnectionFactory),
        clock: () => snapshotTime,
        inventoryConnectionFactory: composition.ConnectionFactory);

var reportRequest =
    new Salryn.Core.Services.Reports.ProductionReportDatasetRequest(
        "inventory-on-hand",
        snapshotTime.AddDays(-1),
        snapshotTime,
        null,
        "LOCAL_SINGLE_STORE",
        null,
        actor,
        null);

var reportWarehouse = NewProduct("QA-REPORT-WAREHOUSE");

Check((await fastAdd.CreateAsync(
    reportWarehouse,
    Quantity.FromUnits(50).Value,
    actor,
    destinationLocationId: warehouse)).IsSuccess,
    "Warehouse-only report fixture created");

var reportLegacy = NewProduct("QA-REPORT-LEGACY");

Check((await fastAdd.CreateAsync(
    reportLegacy,
    Quantity.FromUnits(8).Value,
    actor)).IsSuccess,
    "Legacy report fixture created");

// Remove buckets only in the disposable QA database.

using (var connection =
    composition.ConnectionFactory.CreateConnection())
{
    connection.Open();
    using var cmd = connection.CreateCommand();

    cmd.CommandText = """
        DELETE FROM product_stock_buckets
        WHERE product_id = $id;
        """;

    cmd.Parameters.AddWithValue(
        "$id", reportLegacy.Id.ToString("D"));

    Check(cmd.ExecuteNonQuery() == 1,
        "Legacy report fixture has no buckets");
}

var reportResult =
    await reportService.BuildDatasetAsync(reportRequest);

Check(reportResult.IsSuccess,
    "Inventory on Hand dataset generated");

var snapshot = reportResult.Value;

Check(snapshot.SafetyFlags.DatasetAvailable,
    "Inventory dataset is available");

Check(!snapshot.SafetyFlags.UsesCanonicalM5Projection,
    "Inventory report remains separate from fiscal projection");

Check(snapshot.Scope.RangeStart == snapshotTime &&
      snapshot.Scope.RangeEnd == snapshotTime,
    "Report identifies current snapshot time");

Check(snapshot.Scope.DocumentKind == "INVENTORY_SNAPSHOT",
    "Report explicitly identifies inventory snapshot");

Check(snapshot.ContentSha256.Length == 64 &&
      snapshot.DatasetSha256.Length == 64,
    "Report contains integrity hashes");

Check(snapshot.ControlTotals.Count == 0,
    "Report does not aggregate incompatible units");

Check(snapshot.Rows.Select(
    r => r.Values["productId"]).Distinct().Count()
        == snapshot.Rows.Count,
    "Each product appears exactly once");

IReadOnlyDictionary<string, string> ReportRow(Guid id) =>
    snapshot.Rows.Single(
        row => row.Values["productId"] == id.ToString("D")
    ).Values;

void CheckReportRow(
    Guid id,
    string expectedShop,
    string expectedWarehouse,
    string expectedTotal,
    string expectedStatus)
{
    var row = ReportRow(id);

    Check(row["shopQuantity"] == expectedShop,
        "Report shop quantity = " + expectedShop);

    Check(row["warehouseQuantity"] == expectedWarehouse,
        "Report warehouse quantity = " + expectedWarehouse);

    Check(row["recordedTotalQuantity"] == expectedTotal,
        "Report recorded total = " + expectedTotal);

    Check(row["sellableTotalQuantity"] == expectedTotal,
        "Report sellable total reconciles");

    Check(row["reconciliationStatus"] == expectedStatus,
        "Report status = " + expectedStatus);

    Check(!string.IsNullOrWhiteSpace(row["uom"]),
        "Report preserves product UOM");
}

CheckReportRow(
    reportWarehouse.Id,
    "0", "50", "50", "RECONCILED");

CheckReportRow(
    warehouseProduct.Id,
    "20", "80", "100", "RECONCILED");

CheckReportRow(
    shopProduct.Id,
    "20", "0", "20", "RECONCILED");

CheckReportRow(
    zeroProduct.Id,
    "0", "0", "0", "RECONCILED");

CheckReportRow(
    reportLegacy.Id,
    "8", "0", "8", "LEGACY_SHOP_POLICY");

var inconsistentRow = ReportRow(saleProduct.Id);

Check(inconsistentRow["recordedTotalQuantity"] == "100",
    "Unreconciled report preserves recorded aggregate");

Check(inconsistentRow["reconciliationStatus"] ==
    "RECONCILIATION_REQUIRED",
    "Report flags inconsistent inventory");

Check(inconsistentRow["shopQuantity"] == "" &&
      inconsistentRow["warehouseQuantity"] == "" &&
      inconsistentRow["sellableTotalQuantity"] == "",
    "Report does not fabricate unreconciled quantities");

CheckSaleStock(19000, 80000, 100000);

Check(FastScalar("""
    SELECT COUNT(*) FROM product_stock_buckets
    WHERE product_id = $id;
    """, reportLegacy.Id) == 0,
    "Report does not mutate legacy stock allocation");

var repeatedReport =
    await reportService.BuildDatasetAsync(reportRequest);

Check(repeatedReport.IsSuccess &&
      repeatedReport.Value.ContentSha256 ==
          snapshot.ContentSha256 &&
      repeatedReport.Value.DatasetSha256 ==
          snapshot.DatasetSha256,
    "Unchanged snapshot produces deterministic hashes");

var invalidScope = await reportService.BuildDatasetAsync(
    reportRequest with
    {
        RegistrationScopeCode = "QA-INVALID-SCOPE"
    });

Check(invalidScope.IsFailure &&
      invalidScope.ErrorDetail.Code ==
          "Reports.InvalidInventoryScope",
    "Inventory report rejects unsupported scope");


// GM-02: Non-sellable inventory isolation.

var damagedLocation = Guid.Parse(
    "00000000-0000-0000-0000-000000000504");

var reportProtected = NewProduct("QA-REPORT-PROTECTED");

Check((await fastAdd.CreateAsync(
    reportProtected,
    Quantity.FromUnits(25).Value,
    actor,
    destinationLocationId: warehouse)).IsSuccess,
    "Non-sellable report fixture created");

// Synthetic quarantine and damaged stock.
// This operates exclusively on the disposable QA database.

using (var connection =
    composition.ConnectionFactory.CreateConnection())
{
    connection.Open();

    using var cmd = connection.CreateCommand();

    cmd.CommandText = """
        INSERT INTO product_stock_buckets
            (id, product_id, location_id, bucket_status,
             quantity_x1000, updated_at)
        VALUES
            ($qId, $product, $quarantine,
             'Quarantine', 3000, $now),
            ($dId, $product, $damaged,
             'Damaged', 2000, $now);
        """;

    cmd.Parameters.AddWithValue(
        "$qId", Guid.NewGuid().ToString("D"));

    cmd.Parameters.AddWithValue(
        "$dId", Guid.NewGuid().ToString("D"));

    cmd.Parameters.AddWithValue(
        "$product", reportProtected.Id.ToString("D"));

    cmd.Parameters.AddWithValue(
        "$quarantine", quarantine.ToString("D"));

    cmd.Parameters.AddWithValue(
        "$damaged", damagedLocation.ToString("D"));

    cmd.Parameters.AddWithValue(
        "$now", DateTimeOffset.UtcNow.ToString("O"));

    Check(cmd.ExecuteNonQuery() == 2,
        "Quarantine and damaged fixtures created");
}

var protectedReport =
    await reportService.BuildDatasetAsync(reportRequest);

Check(protectedReport.IsSuccess,
    "Non-sellable inventory report generated");

var protectedRow = protectedReport.Value.Rows.Single(
    row => row.Values["productId"] ==
        reportProtected.Id.ToString("D")).Values;

Check(protectedRow["shopQuantity"] == "0",
    "Non-sellable inventory does not enter shop");

Check(protectedRow["warehouseQuantity"] == "25",
    "Warehouse sellable stock remains 25");

Check(protectedRow["nonSellableQuantity"] == "5",
    "Three quarantine and two damaged units isolated");

Check(protectedRow["recordedTotalQuantity"] == "25",
    "Consolidated recorded inventory remains 25");

Check(protectedRow["sellableTotalQuantity"] == "25",
    "Non-sellable stock excluded from sellable total");

Check(protectedRow["reconciliationStatus"] == "RECONCILED",
    "Non-sellable inventory reconciles correctly");

Check(FastScalar("""
    SELECT stock_on_hand_x1000 FROM products
    WHERE id = $id;
    """, reportProtected.Id) == 25000,
    "Report leaves persisted consolidated stock unchanged");

Console.WriteLine("NON-SELLABLE INVENTORY ISOLATION VERIFIED");

Console.WriteLine("INVENTORY ON HAND DATASET VERIFIED");


// GM-02: Stock movement report qualification.

var movementRequest = reportRequest with
{
    ReportKind = Salryn.Core.Services.Reports
        .ProductionReportKinds.StockMovement,
    RangeStart = snapshotTime.AddDays(-1),
    RangeEnd = DateTimeOffset.UtcNow.AddMinutes(1)
};

var movementReport =
    await reportService.BuildDatasetAsync(movementRequest);

Check(movementReport.IsSuccess,
    "Stock movement dataset generated");

var movementDataset = movementReport.Value;

Check(movementDataset.SafetyFlags.DatasetAvailable,
    "Stock movement dataset available");

Check(!movementDataset.SafetyFlags.UsesCanonicalM5Projection,
    "Stock movements remain separate from fiscal projection");

Check(movementDataset.Scope.DocumentKind ==
    "INVENTORY_MOVEMENTS",
    "Stock movement scope correctly identified");

Check(movementDataset.Scope.RangeStart ==
          movementRequest.RangeStart &&
      movementDataset.Scope.RangeEnd ==
          movementRequest.RangeEnd,
    "Stock movement date range preserved");

Check(movementDataset.ContentSha256.Length == 64 &&
      movementDataset.DatasetSha256.Length == 64,
    "Stock movement dataset contains integrity hashes");

Check(movementDataset.ControlTotals.Count == 0,
    "Movement report avoids incompatible UOM totals");

var movementRows = movementDataset.Rows;

Check(movementRows.Select(
    r => (r.RowType, r.Values["eventId"]))
    .Distinct().Count() == movementRows.Count,
    "Each movement and transfer appears exactly once");

var transferRow = movementRows.Single(
    r => r.RowType == "stock-transfer" &&
         r.Values["eventId"] == transferId.ToString("D"));

Check(transferRow.Values["quantity"] == "20",
    "Transfer quantity correctly reported");

Check(transferRow.Values["consolidatedQuantityChange"] == "0",
    "Transfer creates no consolidated stock increase");

Check(transferRow.Values["sourceLocationId"] ==
    warehouse.ToString("D"),
    "Transfer preserves warehouse source");

Check(transferRow.Values["destinationLocationId"] ==
    shop.ToString("D"),
    "Transfer preserves shop destination");

Check(transferRow.Values["actorUserId"] ==
    actor.ToString("D"),
    "Transfer preserves responsible operator");

Check(transferRow.Values["referenceType"] ==
    "STOCK_TRANSFER",
    "Transfer classified separately from ordinary movements");

var saleMovementRows = movementRows.Where(
    r => r.RowType == "stock-movement" &&
         r.Values["referenceId"] == completed.Id.ToString("D"))
    .ToArray();

Check(saleMovementRows.Length == 2,
    "Sale and void produce exactly two report records");

var saleMovementRow = saleMovementRows.Single(
    r => r.Values["movementType"] == "Sale");

var voidMovementRow = saleMovementRows.Single(
    r => r.Values["movementType"] == "VoidSale");

Check(saleMovementRow.Values["consolidatedQuantityChange"] == "-5",
    "Sale reports signed stock deduction");

Check(voidMovementRow.Values["consolidatedQuantityChange"] == "5",
    "Void reports signed stock restoration");

Check(saleMovementRow.Values["locationId"] ==
    shop.ToString("D"),
    "Sale report preserves selling location");

Check(voidMovementRow.Values["locationId"] ==
    shop.ToString("D"),
    "Void report preserves historical location");

Check(saleMovementRow.Values["locationStatus"] == "RECORDED" &&
      voidMovementRow.Values["locationStatus"] == "RECORDED",
    "Recorded location lineage correctly classified");

var legacyMovementRow = movementRows.Single(
    r => r.RowType == "stock-movement" &&
         r.Values["referenceId"] ==
             legacySale.Id.ToString("D") &&
         r.Values["movementType"] == "Sale");

Check(legacyMovementRow.Values["locationId"] == "",
    "Legacy report does not invent historical location");

Check(legacyMovementRow.Values["locationStatus"] ==
    "NOT_RECORDED",
    "Legacy missing location explicitly identified");

Check(!movementRows.Any(
    r => r.Values["referenceId"] ==
        unreconciledSale.Id.ToString("D")),
    "Rejected transaction absent from report");

Check(movementRows.Any(
    r => r.RowType == "stock-movement" &&
         r.Values["productId"] ==
             reportWarehouse.Id.ToString("D") &&
         r.Values["quantity"] == "50" &&
         r.Values["locationId"] == warehouse.ToString("D")),
    "Warehouse stock-in appears in actual movement report");

// Verify exact date boundaries with a persisted event.

var eventTime = DateTimeOffset.Parse(
    transferRow.Values["createdAtUtc"],
    System.Globalization.CultureInfo.InvariantCulture);

var inclusiveReport =
    await reportService.BuildDatasetAsync(
        movementRequest with
        {
            RangeStart = eventTime,
            RangeEnd = eventTime.AddTicks(1)
        });

Check(inclusiveReport.IsSuccess,
    "Inclusive boundary dataset generated");

Check(inclusiveReport.Value.Rows.Any(
    r => r.RowType == "stock-transfer" &&
         r.Values["eventId"] == transferId.ToString("D")),
    "Range start includes exact event timestamp");

var exclusiveReport =
    await reportService.BuildDatasetAsync(
        movementRequest with
        {
            RangeStart = eventTime.AddSeconds(-1),
            RangeEnd = eventTime
        });

Check(exclusiveReport.IsSuccess,
    "Exclusive boundary dataset generated");

Check(!exclusiveReport.Value.Rows.Any(
    r => r.RowType == "stock-transfer" &&
         r.Values["eventId"] == transferId.ToString("D")),
    "Range end excludes exact event timestamp");

var equivalentOffsetReport =
    await reportService.BuildDatasetAsync(
        movementRequest with
        {
            RangeStart = eventTime.ToOffset(
                TimeSpan.FromHours(8)),
            RangeEnd = eventTime.AddTicks(1).ToOffset(
                TimeSpan.FromHours(8))
        });

Check(equivalentOffsetReport.IsSuccess &&
      equivalentOffsetReport.Value.Rows
          .Select(r => (r.RowType, r.Values["eventId"]))
          .SequenceEqual(
              inclusiveReport.Value.Rows.Select(
                  r => (r.RowType, r.Values["eventId"]))),
    "Philippine time offset resolves equivalent events");

var repeatedMovements =
    await reportService.BuildDatasetAsync(movementRequest);

Check(repeatedMovements.IsSuccess &&
      repeatedMovements.Value.ContentSha256 ==
          movementDataset.ContentSha256 &&
      repeatedMovements.Value.DatasetSha256 ==
          movementDataset.DatasetSha256,
    "Unchanged movement report produces deterministic hashes");

CheckSaleStock(19000, 80000, 100000);

Console.WriteLine("STOCK MOVEMENT DATASET VERIFIED");


// GM-02: Low Stock / Reorder qualification.
// All fixture modifications target the disposable QA database.

void SetReportReorder(
    Guid id,
    long threshold,
    bool active = true,
    bool tracked = true)
{
    using var connection =
        composition.ConnectionFactory.CreateConnection();

    connection.Open();
    using var cmd = connection.CreateCommand();

    cmd.CommandText = """
        UPDATE products
        SET reorder_level_x1000 = $threshold,
            is_active = $active,
            track_stock = $tracked
        WHERE id = $id;
        """;

    cmd.Parameters.AddWithValue(
        "$threshold", threshold);

    cmd.Parameters.AddWithValue(
        "$active", active ? 1 : 0);

    cmd.Parameters.AddWithValue(
        "$tracked", tracked ? 1 : 0);

    cmd.Parameters.AddWithValue(
        "$id", id.ToString("D"));

    Check(cmd.ExecuteNonQuery() == 1,
        "Reorder fixture configuration saved");
}

SetReportReorder(warehouseProduct.Id, 100000);
SetReportReorder(reportWarehouse.Id, 60000);
SetReportReorder(zeroProduct.Id, 5000);
SetReportReorder(reportProtected.Id, 25000);
SetReportReorder(reportLegacy.Id, 8000);
SetReportReorder(availabilityLegacy.Id, 1000);
SetReportReorder(shopProduct.Id, 19000);
SetReportReorder(authorizedProduct.Id, 100000, active: false);
SetReportReorder(restrictedShop.Id, 0);

var nonTrackedReportProduct =
    NewProduct("QA-REPORT-NONTRACKED");

Check((await fastAdd.CreateAsync(
    nonTrackedReportProduct,
    Quantity.Zero,
    actor)).IsSuccess,
    "Non-stock report fixture created");

SetReportReorder(
    nonTrackedReportProduct.Id,
    5000,
    tracked: false);

var reorderRequest = reportRequest with
{
    ReportKind = Salryn.Core.Services.Reports
        .ProductionReportKinds.LowStockReorder
};

var reorderResult =
    await reportService.BuildDatasetAsync(reorderRequest);

Check(reorderResult.IsSuccess,
    "Low Stock / Reorder dataset generated");

var reorderDataset = reorderResult.Value;

Check(reorderDataset.SafetyFlags.DatasetAvailable,
    "Reorder dataset available");

Check(!reorderDataset.SafetyFlags.UsesCanonicalM5Projection,
    "Reorder report remains non-fiscal");

Check(reorderDataset.Scope.DocumentKind ==
    "INVENTORY_REORDER_SNAPSHOT",
    "Reorder report identifies snapshot scope");

Check(reorderDataset.Scope.RangeStart == snapshotTime &&
      reorderDataset.Scope.RangeEnd == snapshotTime,
    "Reorder report uses current snapshot time");

Check(reorderDataset.ControlTotals.Count == 0,
    "Reorder report avoids incompatible UOM totals");

Check(reorderDataset.ContentSha256.Length == 64 &&
      reorderDataset.DatasetSha256.Length == 64,
    "Reorder report contains integrity hashes");

IReadOnlyDictionary<string, string> ReorderRow(Guid id) =>
    reorderDataset.Rows.Single(
        row => row.Values["productId"] ==
            id.ToString("D")).Values;

void CheckReorder(
    Guid id, string status, string shortfall)
{
    var row = ReorderRow(id);

    Check(row["lowStockStatus"] == status,
        "Reorder status = " + status);

    Check(row["shortfallToReorderLevel"] == shortfall,
        "Reorder shortfall = " + shortfall);
}

CheckReorder(
    warehouseProduct.Id,
    "AT_REORDER_LEVEL", "0");

CheckReorder(
    reportWarehouse.Id,
    "LOW_STOCK", "10");

CheckReorder(
    zeroProduct.Id,
    "OUT_OF_STOCK", "5");

CheckReorder(
    reportProtected.Id,
    "AT_REORDER_LEVEL", "0");

CheckReorder(
    reportLegacy.Id,
    "AT_REORDER_LEVEL", "0");

CheckReorder(
    availabilityLegacy.Id,
    "RECONCILIATION_REQUIRED", "");

var warehouseReorderRow = ReorderRow(reportWarehouse.Id);

Check(warehouseReorderRow["shopQuantity"] == "0" &&
      warehouseReorderRow["warehouseQuantity"] == "50" &&
      warehouseReorderRow["sellableTotalQuantity"] == "50",
    "Reorder report preserves location balances");

Check(warehouseReorderRow["shopStockStatus"] ==
    "OUT_OF_STOCK",
    "Warehouse inventory does not imply available shop stock");

Check(ReorderRow(reportProtected.Id)["nonSellableQuantity"] == "5",
    "Reorder report excludes quarantine and damaged stock");

Check(ReorderRow(availabilityLegacy.Id)["shopStockStatus"] ==
    "UNKNOWN",
    "Unreconciled stock does not produce false availability");

foreach (var excluded in new[]
{
    shopProduct.Id,
    authorizedProduct.Id,
    restrictedShop.Id,
    nonTrackedReportProduct.Id
})
{
    Check(!reorderDataset.Rows.Any(
        row => row.Values["productId"] ==
            excluded.ToString("D")),
        "Healthy, inactive, disabled or non-stock fixture excluded");
}

Check(reorderDataset.Rows.Select(
    row => row.Values["productId"]).Distinct().Count()
        == reorderDataset.Rows.Count,
    "Each reorder product appears exactly once");

var repeatedReorder =
    await reportService.BuildDatasetAsync(reorderRequest);

Check(repeatedReorder.IsSuccess &&
      repeatedReorder.Value.ContentSha256 ==
          reorderDataset.ContentSha256 &&
      repeatedReorder.Value.DatasetSha256 ==
          reorderDataset.DatasetSha256,
    "Unchanged reorder snapshot produces deterministic hashes");

CheckSaleStock(19000, 80000, 100000);

Console.WriteLine("LOW STOCK REORDER DATASET VERIFIED");


// GM-02: Inventory CSV export qualification.

List<Dictionary<string, string>> ParseInventoryCsv(byte[] bytes)
{
    using var stream = new MemoryStream(bytes);

    using var parser =
        new Microsoft.VisualBasic.FileIO.TextFieldParser(stream);

    parser.SetDelimiters(",");
    parser.HasFieldsEnclosedInQuotes = true;
    parser.TrimWhiteSpace = false;

    string[] headers = parser.ReadFields()
        ?? throw new Exception("CSV header missing.");

    var records = new List<Dictionary<string, string>>();

    while (!parser.EndOfData)
    {
        string[] fields = parser.ReadFields()
            ?? throw new Exception("CSV row missing.");

        if (fields.Length != headers.Length)
            throw new Exception("CSV column count mismatch.");

        records.Add(headers.Zip(fields)
            .ToDictionary(x => x.First, x => x.Second));
    }

    return records;
}

List<Dictionary<string, string>> VerifyInventoryCsv(
    Salryn.Core.Services.Reports
        .ProductionReportDatasetEnvelope dataset)
{
    byte[] bytes =
        Salryn.Infrastructure.Reports
            .InventoryReportCsvExporter.Export(dataset);

    Check(bytes.Take(3).SequenceEqual(
        new byte[] { 0xEF, 0xBB, 0xBF }),
        dataset.ReportKind + ": UTF-8 BOM preserved");

    var records = ParseInventoryCsv(bytes);

    Check(records.Count == dataset.Rows.Count,
        dataset.ReportKind + ": exported row count reconciles");

    Check(records.All(r =>
        r["datasetSha256"] == dataset.DatasetSha256),
        dataset.ReportKind + ": source dataset hash preserved");

    Check(records.All(r =>
        r["reportKind"] == dataset.ReportKind),
        dataset.ReportKind + ": report identity preserved");

    Check(records.All(r =>
        r["rangeStartUtc"] ==
            dataset.Scope.RangeStart
                .ToUniversalTime().ToString("O") &&
        r["rangeEndUtc"] ==
            dataset.Scope.RangeEnd
                .ToUniversalTime().ToString("O")),
        dataset.ReportKind + ": report date scope preserved");

    Check(records.Zip(dataset.Rows).All(pair =>
        pair.First["rowType"] == pair.Second.RowType &&
        pair.Second.Values.All(value =>
            pair.First.TryGetValue(value.Key, out var actual) &&
            actual == value.Value)),
        dataset.ReportKind + ": every exported field reconciles");

    Check(bytes.SequenceEqual(
        Salryn.Infrastructure.Reports
            .InventoryReportCsvExporter.Export(dataset)),
        dataset.ReportKind + ": deterministic CSV bytes");

    return records;
}

var inventoryCsv = VerifyInventoryCsv(snapshot);
var movementCsv = VerifyInventoryCsv(movementDataset);
var reorderCsv = VerifyInventoryCsv(reorderDataset);

var csvWarehouse = inventoryCsv.Single(
    row => row["productId"] ==
        reportWarehouse.Id.ToString("D"));

Check(csvWarehouse["shopQuantity"] == "0" &&
      csvWarehouse["warehouseQuantity"] == "50" &&
      csvWarehouse["sellableTotalQuantity"] == "50",
    "CSV warehouse-only stock reconciles");

var csvTransfer = movementCsv.Single(
    row => row["eventId"] == transferId.ToString("D"));

Check(csvTransfer["quantity"] == "20" &&
      csvTransfer["consolidatedQuantityChange"] == "0",
    "CSV transfer preserves consolidated conservation");

var csvSale = movementCsv.Single(
    row => row["referenceId"] ==
        completed.Id.ToString("D") &&
        row["movementType"] == "Sale");

Check(csvSale["consolidatedQuantityChange"] == "-5",
    "CSV negative stock movement remains numeric");

var csvVoid = movementCsv.Single(
    row => row["referenceId"] ==
        completed.Id.ToString("D") &&
        row["movementType"] == "VoidSale");

Check(csvVoid["consolidatedQuantityChange"] == "5",
    "CSV positive void restoration preserved");

var csvReorder = reorderCsv.Single(
    row => row["productId"] ==
        reportWarehouse.Id.ToString("D"));

Check(csvReorder["shortfallToReorderLevel"] == "10",
    "CSV reorder shortfall reconciles");

var csvUnknown = reorderCsv.Single(
    row => row["productId"] ==
        availabilityLegacy.Id.ToString("D"));

Check(csvUnknown["shopQuantity"] == "" &&
      csvUnknown["sellableTotalQuantity"] == "" &&
      csvUnknown["shortfallToReorderLevel"] == "",
    "CSV unknown quantities remain blank rather than zero");

// Actual empty dataset from a future transaction range.

var emptyMovementResult =
    await reportService.BuildDatasetAsync(
        movementRequest with
        {
            RangeStart = snapshotTime.AddDays(10),
            RangeEnd = snapshotTime.AddDays(11)
        });

Check(emptyMovementResult.IsSuccess &&
      emptyMovementResult.Value.Rows.Count == 0,
    "Empty movement dataset generated");

var emptyCsv = ParseInventoryCsv(
    Salryn.Infrastructure.Reports.InventoryReportCsvExporter
        .Export(emptyMovementResult.Value));

Check(emptyCsv.Count == 1 &&
      emptyCsv[0]["recordKind"] == "EMPTY",
    "Empty export explicitly identified");

Check(emptyCsv[0]["datasetSha256"] ==
    emptyMovementResult.Value.DatasetSha256,
    "Empty export retains dataset identity");

// Isolated serialization fixtures only.
// These do not constitute persisted report evidence.

var csvFixtureValues = snapshot.Rows[0].Values
    .ToDictionary(x => x.Key, x => x.Value);

csvFixtureValues["productName"] =
    "QA Product, \"quoted\"\nSecond line";

csvFixtureValues["sku"] = "=1+1";

var csvFixture = snapshot with
{
    Rows = new[]
    {
        snapshot.Rows[0] with
        {
            Values = csvFixtureValues
        }
    }
};

var escapedCsv = ParseInventoryCsv(
    Salryn.Infrastructure.Reports.InventoryReportCsvExporter
        .Export(csvFixture));

Check(escapedCsv[0]["productName"] ==
    csvFixtureValues["productName"],
    "CSV commas, quotes and line breaks round-trip");

Check(escapedCsv[0]["sku"] == "'=1+1",
    "Spreadsheet formula-like text exported as text");

bool unsupportedRejected = false;

try
{
    Salryn.Infrastructure.Reports.InventoryReportCsvExporter
        .Export(snapshot with
        {
            ReportKind = "qa-unsupported-report"
        });
}
catch (ArgumentException)
{
    unsupportedRejected = true;
}

Check(unsupportedRejected,
    "Unsupported CSV report kind rejected");

bool unavailableRejected = false;

try
{
    Salryn.Infrastructure.Reports.InventoryReportCsvExporter
        .Export(snapshot with
        {
            SafetyFlags = snapshot.SafetyFlags with
            {
                DatasetAvailable = false
            }
        });
}
catch (ArgumentException)
{
    unavailableRejected = true;
}

Check(unavailableRejected,
    "Unavailable dataset cannot be exported");

CheckSaleStock(19000, 80000, 100000);

Console.WriteLine("INVENTORY CSV EXPORT RECONCILIATION VERIFIED");


// GM-02: Native inventory PDF artifact proof.

var pdfOutput =
    Environment.GetEnvironmentVariable("GM_PDF_OUTPUT");

if (!string.IsNullOrWhiteSpace(pdfOutput))
{
    if (OperatingSystem.IsLinux())
    {
        PdfSharp.Fonts.GlobalFontSettings.FontResolver =
            new InventoryQaFontResolver();

        Console.WriteLine(
            "QA ONLY: Linux font resolver enabled.");
    }

    foreach (var dataset in new[]
    {
        snapshot,
        movementDataset,
        reorderDataset,
        emptyMovementResult.Value
    })
    {
        byte[] pdfBytes =
            Salryn.Infrastructure.Reports.NativePdf
                .NativePdfDocumentBuilder.BuildPdfBytes(dataset);

        Check(pdfBytes.Length > 1024,
            dataset.ReportKind + ": actual PDF bytes generated");

        Check(System.Text.Encoding.ASCII
            .GetString(pdfBytes, 0, 5) == "%PDF-",
            dataset.ReportKind + ": valid PDF signature");

        Check(System.Text.Encoding.ASCII
            .GetString(pdfBytes).Contains("%%EOF"),
            dataset.ReportKind + ": PDF trailer present");

        string suffix =
            dataset.Rows.Count == 0 ? "-empty" : "";

        string filename = Path.Combine(
            pdfOutput,
            dataset.ReportKind + suffix + ".pdf");

        File.WriteAllBytes(filename, pdfBytes);

        Check(File.ReadAllBytes(filename)
            .SequenceEqual(pdfBytes),
            dataset.ReportKind + ": persisted PDF bytes verified");

        string hash = Convert.ToHexString(
            System.Security.Cryptography.SHA256
                .HashData(pdfBytes)).ToLowerInvariant();

        Console.WriteLine("PDF ARTIFACT: " + filename);
        Console.WriteLine("PDF SHA256: " + hash);
        Console.WriteLine(
            "SOURCE DATASET SHA256: " + dataset.DatasetSha256);
    }

    Console.WriteLine("INVENTORY PDF ARTIFACTS GENERATED");
}
else
{
    Console.WriteLine(
        "Inventory PDF artifact proof NOT_RUN: GM_PDF_OUTPUT absent.");
}


// GM-02: Inventory preview and export consistency.

var previewClock = DateTimeOffset.UtcNow;

var previewStore =
    new Salryn.Api.Local.InventoryReportPreviewStore(
        clock: () => previewClock,
        capacity: 2);

previewStore.Remember(
    "qa-session-a", reportRequest, snapshot);

var cachedPreview = previewStore.Find(
    "qa-session-a", snapshot.DatasetSha256, reportRequest);

Check(cachedPreview is not null,
    "Exact preview recovered");

Check(cachedPreview?.DatasetSha256 == snapshot.DatasetSha256,
    "Preview dataset identity preserved");

Check(previewStore.Find(
    "qa-session-b",
    snapshot.DatasetSha256,
    reportRequest) is null,
    "Preview isolated between sessions");

Check(previewStore.Find(
    "qa-session-a",
    snapshot.DatasetSha256,
    reportRequest with { ActorUserId = Guid.NewGuid() }) is null,
    "Changed operator scope rejected");

Check(previewStore.Find(
    "qa-session-a",
    snapshot.DatasetSha256,
    reportRequest with {
        RangeStart = reportRequest.RangeStart.AddHours(-1)
    }) is null,
    "Changed date scope rejected");

Check(previewStore.Find(
    "qa-session-a",
    snapshot.DatasetSha256,
    reorderRequest) is null,
    "Changed report kind rejected");

Check(previewStore.Find(
    "qa-session-a",
    new string('0', 64),
    reportRequest) is null,
    "Unknown preview hash rejected");

Check(
    Salryn.Infrastructure.Reports.InventoryReportCsvExporter
        .Export(cachedPreview!)
        .SequenceEqual(
            Salryn.Infrastructure.Reports.InventoryReportCsvExporter
                .Export(snapshot)),
    "Cached preview exports identical CSV bytes");

previewClock = previewClock.AddMinutes(10);

Check(previewStore.Find(
    "qa-session-a",
    snapshot.DatasetSha256,
    reportRequest) is null,
    "Expired preview rejected");

previewStore.Remember(
    "qa-session-a", reportRequest, snapshot);

previewClock = previewClock.AddSeconds(1);

previewStore.Remember(
    "qa-session-a", movementRequest, movementDataset);

previewClock = previewClock.AddSeconds(1);

previewStore.Remember(
    "qa-session-a", reorderRequest, reorderDataset);

Check(previewStore.Find(
    "qa-session-a",
    snapshot.DatasetSha256,
    reportRequest) is null,
    "Oldest preview evicted at capacity");

Check(previewStore.Find(
    "qa-session-a",
    movementDataset.DatasetSha256,
    movementRequest) is not null,
    "Recent movement preview retained");

Check(previewStore.Find(
    "qa-session-a",
    reorderDataset.DatasetSha256,
    reorderRequest) is not null,
    "Recent reorder preview retained");

Console.WriteLine("INVENTORY PREVIEW CONSISTENCY VERIFIED");


// GM-02: Inventory report filter qualification.

var filteredRequest = reportRequest with
{
    ProductSearch = "qa-report-warehouse",
    InventoryLocation = "WAREHOUSE",
    ReconciliationStatus = "RECONCILED"
};

var filteredResult =
    await reportService.BuildDatasetAsync(filteredRequest);

Check(filteredResult.IsSuccess,
    "Combined inventory filters accepted");

var filteredDataset = filteredResult.Value;

Check(filteredDataset.Rows.Count == 1,
    "Combined filters return exactly one product");

var filteredRow = filteredDataset.Rows.Single().Values;

Check(filteredRow["productId"] ==
    reportWarehouse.Id.ToString("D"),
    "Product search returns matching persisted product");

Check(filteredRow["shopQuantity"] == "0" &&
      filteredRow["warehouseQuantity"] == "50" &&
      filteredRow["sellableTotalQuantity"] == "50",
    "Filtering preserves actual inventory quantities");

Check(filteredDataset.SourceHashes.Any(
    hash => hash.SourceKind == "inventory-filtered-rows"),
    "Filtered dataset retains filter integrity evidence");

var shopFiltered = await reportService.BuildDatasetAsync(
    reportRequest with { InventoryLocation = "SHOP" });

Check(shopFiltered.IsSuccess &&
      shopFiltered.Value.Rows.Count > 0,
    "Shop inventory filter succeeds");

Check(shopFiltered.Value.Rows.All(r =>
    decimal.TryParse(
        r.Values["shopQuantity"],
        System.Globalization.CultureInfo.InvariantCulture,
        out decimal quantity) && quantity > 0),
    "Shop filter includes positive known stock only");

Check(!shopFiltered.Value.Rows.Any(r =>
    r.Values["productId"] == reportWarehouse.Id.ToString("D")),
    "Warehouse-only stock excluded from shop filter");

var reconciliationFiltered =
    await reportService.BuildDatasetAsync(
        reportRequest with
        {
            ReconciliationStatus = "RECONCILIATION_REQUIRED"
        });

Check(reconciliationFiltered.IsSuccess &&
      reconciliationFiltered.Value.Rows.Count > 0,
    "Unreconciled inventory filter succeeds");

Check(reconciliationFiltered.Value.Rows.All(r =>
    r.Values["reconciliationStatus"] ==
        "RECONCILIATION_REQUIRED"),
    "Reconciliation filter excludes unrelated statuses");

Check(reconciliationFiltered.Value.Rows.Any(r =>
    r.Values["productId"] == saleProduct.Id.ToString("D") &&
    r.Values["shopQuantity"] == ""),
    "Unreconciled inventory remains unknown, not zero");

var legacyFiltered =
    await reportService.BuildDatasetAsync(
        reportRequest with
        {
            ReconciliationStatus = "LEGACY_SHOP_POLICY"
        });

Check(legacyFiltered.IsSuccess &&
      legacyFiltered.Value.Rows.Any(r =>
        r.Values["productId"] == reportLegacy.Id.ToString("D")),
    "Legacy inventory allocation can be filtered");

var warehouseMovements =
    await reportService.BuildDatasetAsync(
        movementRequest with
        {
            InventoryLocation = "WAREHOUSE"
        });

Check(warehouseMovements.IsSuccess,
    "Warehouse movement filter succeeds");

Check(warehouseMovements.Value.Rows.Any(r =>
    r.Values["eventId"] == transferId.ToString("D") &&
    r.Values["consolidatedQuantityChange"] == "0"),
    "Warehouse movement filter retains balanced transfers");

Check(warehouseMovements.Value.Rows.All(r =>
    new[]
    {
        "locationCode",
        "sourceLocationCode",
        "destinationLocationCode"
    }.Any(key => r.Values[key] == "WAREHOUSE")),
    "Movement location filter excludes unrelated events");

var filteredReorder =
    await reportService.BuildDatasetAsync(
        reorderRequest with
        {
            ProductSearch = "QA-REPORT-WAREHOUSE",
            InventoryLocation = "WAREHOUSE"
        });

Check(filteredReorder.IsSuccess &&
      filteredReorder.Value.Rows.Count == 1,
    "Combined reorder filters succeed");

Check(filteredReorder.Value.Rows.Single()
    .Values["shortfallToReorderLevel"] == "10",
    "Location filter preserves consolidated reorder shortfall");

var emptyFiltered =
    await reportService.BuildDatasetAsync(
        reportRequest with
        {
            ProductSearch = "QA-NONEXISTENT-FILTER-999"
        });

Check(emptyFiltered.IsSuccess &&
      emptyFiltered.Value.Rows.Count == 0,
    "No matching products yields valid empty dataset");

var filteredCsv = ParseInventoryCsv(
    Salryn.Infrastructure.Reports.InventoryReportCsvExporter
        .Export(filteredDataset));

Check(filteredCsv.Count == 1 &&
      filteredCsv[0]["productId"] ==
        reportWarehouse.Id.ToString("D"),
    "Filtered CSV contains matching product only");

Check(filteredCsv[0]["datasetSha256"] ==
      filteredDataset.DatasetSha256,
    "Filtered CSV preserves dataset identity");

Check(filteredCsv[0]["filterDescription"]
    .Contains("Location: WAREHOUSE"),
    "CSV includes applied filter metadata");

var repeatedFiltered =
    await reportService.BuildDatasetAsync(filteredRequest);

Check(repeatedFiltered.IsSuccess &&
      repeatedFiltered.Value.DatasetSha256 ==
          filteredDataset.DatasetSha256,
    "Unchanged filtered report produces deterministic hash");

previewStore.Remember(
    "qa-filter-session", filteredRequest, filteredDataset);

Check(previewStore.Find(
    "qa-filter-session",
    filteredDataset.DatasetSha256,
    filteredRequest) is not null,
    "Filtered preview is recoverable");

Check(previewStore.Find(
    "qa-filter-session",
    filteredDataset.DatasetSha256,
    filteredRequest with { InventoryLocation = "SHOP" }) is null,
    "Changed location cannot reuse previous preview");

Check(previewStore.Find(
    "qa-filter-session",
    filteredDataset.DatasetSha256,
    filteredRequest with { ProductSearch = "Different product" }) is null,
    "Changed search cannot reuse previous preview");

foreach (var invalidRequest in new[]
{
    reportRequest with { InventoryLocation = "INVALID" },
    reportRequest with { ReconciliationStatus = "INVALID" },
    reportRequest with { ProductSearch = new string('x', 101) },
    movementRequest with { ReconciliationStatus = "RECONCILED" }
})
{
    var invalid =
        await reportService.BuildDatasetAsync(invalidRequest);

    Check(invalid.IsFailure &&
          invalid.ErrorDetail.Code ==
              "Reports.InvalidInventoryFilter",
        "Unsupported inventory filter rejected");
}

Check(FastBucket(reportWarehouse.Id, warehouse) == 50000 &&
      FastBucket(reportWarehouse.Id, shop) == 0,
    "Report filters do not mutate inventory");


// GM-02: Filtered PDF artifact qualification.

if (!string.IsNullOrWhiteSpace(pdfOutput))
{
    byte[] filteredPdf =
        Salryn.Infrastructure.Reports.NativePdf
            .NativePdfDocumentBuilder.BuildPdfBytes(filteredDataset);

    Check(filteredPdf.Length > 1024,
        "Filtered PDF contains rendered content");

    Check(System.Text.Encoding.ASCII
        .GetString(filteredPdf, 0, 5) == "%PDF-",
        "Filtered PDF signature verified");

    Check(System.Text.Encoding.ASCII
        .GetString(filteredPdf).Contains("%%EOF"),
        "Filtered PDF trailer verified");

    string filteredPdfPath = Path.Combine(
        pdfOutput,
        "inventory-filtered.pdf");

    File.WriteAllBytes(filteredPdfPath, filteredPdf);

    Console.WriteLine("FILTERED PDF ARTIFACT: " + filteredPdfPath);
    Console.WriteLine(
        "FILTERED PDF DATASET SHA256: " +
        filteredDataset.DatasetSha256);

    Console.WriteLine("FILTERED PDF BYTES VERIFIED");
}

Console.WriteLine("INVENTORY REPORT FILTERS VERIFIED");

Console.WriteLine($"ALL {checks} INVENTORY LOCATION CHECKS PASSED");
Console.WriteLine("Disposable database: " + root);


// Test-only font resolver. Not installed into production.

sealed class InventoryQaFontResolver :
    PdfSharp.Fonts.IFontResolver
{
    public PdfSharp.Fonts.FontResolverInfo ResolveTypeface(
        string familyName, bool isBold, bool isItalic)
    {
        string face = isBold && isItalic
            ? "BOLDITALIC"
            : isBold
                ? "BOLD"
                : isItalic
                    ? "ITALIC"
                    : "REGULAR";

        return new PdfSharp.Fonts.FontResolverInfo(face);
    }

    public byte[] GetFont(string faceName)
    {
        string path = Environment.GetEnvironmentVariable(
            "GM_PDF_" + faceName)
            ?? throw new InvalidOperationException(
                "Missing QA font: " + faceName);

        return File.ReadAllBytes(path);
    }
}
