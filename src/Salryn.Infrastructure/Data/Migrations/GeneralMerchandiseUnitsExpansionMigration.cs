using Microsoft.Data.Sqlite;
using Salryn.Infrastructure.Data.Seeding;

namespace Salryn.Infrastructure.Data.Migrations;

/// <summary>
/// Issue #9 (ANTIGRAVITY-SALRYN-GM-RC2-UOM-R1): non-destructive additive expansion
/// of the General Merchandise unit-of-measure catalog from 8 to 34 standard units.
/// Uses INSERT OR IGNORE so all existing unit IDs, names, flags, and product FKs
/// remain completely untouched on upgraded RC1 databases.
/// </summary>
public sealed class GeneralMerchandiseUnitsExpansionMigration : IDatabaseMigration
{
    public int Version => 33;

    public string Name => "General Merchandise 34-unit catalog expansion";

    public void Up(SqliteConnection connection, SqliteTransaction transaction)
    {
        foreach (SeedUnit unit in DefaultSeedData.Units)
        {
            using SqliteCommand command = connection.CreateCommand();
            command.Transaction = transaction;
            command.CommandText = """
                INSERT OR IGNORE INTO units (id, name, abbreviation, allows_decimal_quantity, is_active)
                VALUES ($id, $name, $abbreviation, $allowsDecimalQuantity, 1);
                """;
            command.Parameters.AddWithValue("$id", unit.Id);
            command.Parameters.AddWithValue("$name", unit.Name);
            command.Parameters.AddWithValue("$abbreviation", unit.Abbreviation);
            command.Parameters.AddWithValue("$allowsDecimalQuantity", unit.AllowsDecimalQuantity ? 1 : 0);
            command.ExecuteNonQuery();
        }
    }
}
