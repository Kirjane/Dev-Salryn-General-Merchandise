using Microsoft.Data.Sqlite;
using Salryn.Infrastructure.Data.Seeding;

namespace Salryn.Infrastructure.Data.Migrations;

/// <summary>
/// Issue #9 (ANTIGRAVITY-SALRYN-GM-RC2-UOM-R1/R2): non-destructive additive expansion
/// of the General Merchandise unit-of-measure catalog from 8 to 34 standard units.
/// Preserves compatible existing unit IDs and FKs without overwriting rows, and refuses
/// incompatible ID, name, case, abbreviation, active-state, or decimal-flag collisions
/// before MigrationRunner records version 33.
/// </summary>
public sealed class GeneralMerchandiseUnitsExpansionMigration : IDatabaseMigration
{
    public int Version => 33;

    public string Name => "General Merchandise 34-unit catalog expansion";

    private sealed record ExistingUnitRow(
        string Id,
        string Name,
        string? Abbreviation,
        bool AllowsDecimalQuantity,
        bool IsActive);

    public void Up(SqliteConnection connection, SqliteTransaction transaction)
    {
        List<ExistingUnitRow> existingRows = ReadAllUnits(connection, transaction);

        foreach (SeedUnit canonical in DefaultSeedData.Units)
        {
            ExistingUnitRow? byId = existingRows.FirstOrDefault(
                row => string.Equals(row.Id, canonical.Id, StringComparison.OrdinalIgnoreCase));

            ExistingUnitRow? byName = existingRows.FirstOrDefault(
                row => string.Equals(row.Name.Trim(), canonical.Name, StringComparison.OrdinalIgnoreCase));

            // 1. Check canonical ID collision: if canonical ID is occupied, it must match canonical semantics.
            if (byId is not null)
            {
                if (!string.Equals(byId.Name.Trim(), canonical.Name, StringComparison.OrdinalIgnoreCase))
                {
                    throw new InvalidOperationException(
                        $"Migration 33 refused: canonical unit ID '{canonical.Id}' for '{canonical.Name}' is occupied by incompatible unit '{byId.Name}'.");
                }

                ValidateCompatibleUnitRow(byId, canonical);
            }

            // 2. Check canonical name collision (exact or case-insensitive).
            if (byName is not null)
            {
                ValidateCompatibleUnitRow(byName, canonical);

                // If another row with a different ID has the exact same case-insensitive name,
                // preserve the existing compatible ID and FKs without overwriting or inserting a duplicate.
                if (byId is not null && !string.Equals(byId.Id, byName.Id, StringComparison.OrdinalIgnoreCase))
                {
                    throw new InvalidOperationException(
                        $"Migration 33 refused: duplicate unit name collision for '{canonical.Name}' across IDs '{byId.Id}' and '{byName.Id}'.");
                }
            }

            // 3. Check abbreviation collision against any OTHER unit (different name).
            ExistingUnitRow? abbrevCollision = existingRows.FirstOrDefault(row =>
                !string.IsNullOrWhiteSpace(row.Abbreviation) &&
                string.Equals(row.Abbreviation.Trim(), canonical.Abbreviation, StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(row.Name.Trim(), canonical.Name, StringComparison.OrdinalIgnoreCase));

            if (abbrevCollision is not null)
            {
                throw new InvalidOperationException(
                    $"Migration 33 refused: canonical abbreviation '{canonical.Abbreviation}' for '{canonical.Name}' collides with existing unit '{abbrevCollision.Name}' (ID '{abbrevCollision.Id}').");
            }

            // 4. Insert canonical unit only when no compatible existing row already covers it.
            if (byId is null && byName is null)
            {
                using SqliteCommand insert = connection.CreateCommand();
                insert.Transaction = transaction;
                insert.CommandText = """
                    INSERT INTO units (id, name, abbreviation, allows_decimal_quantity, is_active)
                    VALUES ($id, $name, $abbreviation, $allowsDecimalQuantity, 1);
                    """;
                insert.Parameters.AddWithValue("$id", canonical.Id);
                insert.Parameters.AddWithValue("$name", canonical.Name);
                insert.Parameters.AddWithValue("$abbreviation", canonical.Abbreviation);
                insert.Parameters.AddWithValue("$allowsDecimalQuantity", canonical.AllowsDecimalQuantity ? 1 : 0);
                insert.ExecuteNonQuery();

                existingRows.Add(new ExistingUnitRow(
                    canonical.Id,
                    canonical.Name,
                    canonical.Abbreviation,
                    canonical.AllowsDecimalQuantity,
                    true));
            }
        }

        // 5. Postcondition verification inside the same transaction before version 33 is recorded.
        List<ExistingUnitRow> finalRows = ReadAllUnits(connection, transaction);
        foreach (SeedUnit canonical in DefaultSeedData.Units)
        {
            List<ExistingUnitRow> matches = finalRows
                .Where(row => string.Equals(row.Name.Trim(), canonical.Name, StringComparison.OrdinalIgnoreCase))
                .ToList();

            if (matches.Count != 1)
            {
                throw new InvalidOperationException(
                    $"Migration 33 postcondition failed: expected exactly 1 unit row for '{canonical.Name}', found {matches.Count}.");
            }

            ValidateCompatibleUnitRow(matches[0], canonical);
        }
    }

    private static void ValidateCompatibleUnitRow(ExistingUnitRow existing, SeedUnit canonical)
    {
        if (!existing.IsActive)
        {
            throw new InvalidOperationException(
                $"Migration 33 refused: existing unit '{existing.Name}' (ID '{existing.Id}') is inactive and incompatible with canonical active unit '{canonical.Name}'.");
        }

        if (existing.AllowsDecimalQuantity != canonical.AllowsDecimalQuantity)
        {
            throw new InvalidOperationException(
                $"Migration 33 refused: existing unit '{existing.Name}' (ID '{existing.Id}') has allows_decimal_quantity={existing.AllowsDecimalQuantity}, conflicting with canonical '{canonical.Name}' ({canonical.AllowsDecimalQuantity}).");
        }

        // If the existing compatible row has a non-empty abbreviation that collides with a DIFFERENT canonical unit's abbreviation, refuse.
        if (!string.IsNullOrWhiteSpace(existing.Abbreviation))
        {
            string trimmed = existing.Abbreviation.Trim();
            SeedUnit? otherAbbrevOwner = DefaultSeedData.Units.FirstOrDefault(u =>
                !string.Equals(u.Name, canonical.Name, StringComparison.OrdinalIgnoreCase) &&
                string.Equals(u.Abbreviation, trimmed, StringComparison.OrdinalIgnoreCase));

            if (otherAbbrevOwner is not null)
            {
                throw new InvalidOperationException(
                    $"Migration 33 refused: existing unit '{existing.Name}' (ID '{existing.Id}') uses abbreviation '{trimmed}' which collides with canonical unit '{otherAbbrevOwner.Name}'.");
            }
        }
    }

    private static List<ExistingUnitRow> ReadAllUnits(SqliteConnection connection, SqliteTransaction transaction)
    {
        List<ExistingUnitRow> rows = new();
        using SqliteCommand cmd = connection.CreateCommand();
        cmd.Transaction = transaction;
        cmd.CommandText = "SELECT id, name, abbreviation, allows_decimal_quantity, is_active FROM units;";

        using SqliteDataReader reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            rows.Add(new ExistingUnitRow(
                reader.GetString(0),
                reader.GetString(1),
                reader.IsDBNull(2) ? null : reader.GetString(2),
                reader.GetInt32(3) != 0,
                reader.GetInt32(4) != 0));
        }

        return rows;
    }
}
