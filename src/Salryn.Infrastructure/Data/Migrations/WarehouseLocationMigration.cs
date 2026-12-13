using Microsoft.Data.Sqlite;

namespace Salryn.Infrastructure.Data.Migrations;

public sealed class WarehouseLocationMigration : IDatabaseMigration
{
    public int Version => 34;

    public string Name => "GM-R1 separate warehouse location";

    public void Up(
        SqliteConnection connection,
        SqliteTransaction transaction)
    {
        using var column = connection.CreateCommand();
        column.Transaction = transaction;
        column.CommandText = """
            SELECT COUNT(*)
            FROM pragma_table_info('stock_movements')
            WHERE name = 'location_id';
            """;
        if (Convert.ToInt64(column.ExecuteScalar()) == 0)
        {
            column.CommandText = "ALTER TABLE stock_movements ADD COLUMN location_id TEXT NULL REFERENCES inventory_locations(id) ON DELETE RESTRICT;";
            column.ExecuteNonQuery();
        }

        using var transfer = connection.CreateCommand();
        transfer.Transaction = transaction;
        transfer.CommandText = """
            CREATE TABLE IF NOT EXISTS stock_transfers (
                id TEXT PRIMARY KEY,
                product_id TEXT NOT NULL,
                source_location_id TEXT NOT NULL,
                destination_location_id TEXT NOT NULL,
                quantity_x1000 INTEGER NOT NULL
                    CHECK(quantity_x1000 > 0),
                source_before_x1000 INTEGER NOT NULL,
                source_after_x1000 INTEGER NOT NULL
                    CHECK(source_after_x1000 >= 0),
                destination_before_x1000 INTEGER NOT NULL,
                destination_after_x1000 INTEGER NOT NULL,
                actor_user_id TEXT NOT NULL,
                reason TEXT NOT NULL,
                created_at TEXT NOT NULL,
                CHECK(source_location_id <> destination_location_id),
                CHECK(source_before_x1000 - quantity_x1000
                    = source_after_x1000),
                CHECK(destination_before_x1000 + quantity_x1000
                    = destination_after_x1000),
                FOREIGN KEY(product_id) REFERENCES products(id)
                    ON DELETE RESTRICT,
                FOREIGN KEY(source_location_id)
                    REFERENCES inventory_locations(id) ON DELETE RESTRICT,
                FOREIGN KEY(destination_location_id)
                    REFERENCES inventory_locations(id) ON DELETE RESTRICT,
                FOREIGN KEY(actor_user_id) REFERENCES users(id)
                    ON DELETE RESTRICT
            );

            CREATE INDEX IF NOT EXISTS idx_stock_transfers_product
            ON stock_transfers(product_id, created_at);
            """;

        transfer.ExecuteNonQuery();

        using var check = connection.CreateCommand();
        check.Transaction = transaction;
        check.CommandText = """
            SELECT location_type
            FROM inventory_locations
            WHERE code = 'WAREHOUSE' COLLATE NOCASE;
            """;

        var existing = check.ExecuteScalar();

        if (existing is not null)
        {
            if (!string.Equals(
                    Convert.ToString(existing),
                    "SellableStorage",
                    StringComparison.Ordinal))
            {
                throw new InvalidOperationException(
                    "Incompatible existing warehouse location.");
            }

            return;
        }

        using var insert = connection.CreateCommand();
        insert.Transaction = transaction;
        insert.CommandText = """
            INSERT INTO inventory_locations
                (id, code, name, location_type,
                 is_active, created_at)
            VALUES
                ($id, 'WAREHOUSE', 'Warehouse',
                 'SellableStorage', 1, $now);
            """;

        insert.Parameters.AddWithValue(
            "$id", "00000000-0000-0000-0000-000000000505");

        insert.Parameters.AddWithValue(
            "$now", DateTimeOffset.UtcNow.ToString("O"));

        insert.ExecuteNonQuery();
    }
}
