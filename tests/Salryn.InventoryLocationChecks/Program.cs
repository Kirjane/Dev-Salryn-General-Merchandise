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

Console.WriteLine($"ALL {checks} INVENTORY LOCATION CHECKS PASSED");
Console.WriteLine("Disposable database: " + root);
