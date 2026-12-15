using System.Globalization;
using System.Text.Json;
using Microsoft.Data.Sqlite;
using Salryn.Core.Common;
using Salryn.Core.Services.Reports;

namespace Salryn.Infrastructure.Reports;

public sealed partial class PreCrystalReportDatasetService
{
    private Result<ProductionReportDatasetEnvelope> BuildInventoryOnHand(
        ProductionReportDatasetRequest request,
        ProductionReportCatalogItem catalogItem,
        CancellationToken cancellationToken)
    {
        if (_inventoryConnectionFactory is null)
        {
            return Result<ProductionReportDatasetEnvelope>.Fail(
                Error.Failure(
                    "Reports.InventorySourceUnavailable",
                    "Inventory dataset source is unavailable."));
        }

        if (request.BirMachineProfileId.HasValue ||
            !string.IsNullOrWhiteSpace(request.TerminalId) ||
            request.RegistrationScopeCode != "LOCAL_SINGLE_STORE")
        {
            return Result<ProductionReportDatasetEnvelope>.Fail(
                Error.Validation(
                    "Reports.InvalidInventoryScope",
                    "Inventory snapshots require local store scope."));
        }

        try
        {
            using var connection =
                _inventoryConnectionFactory.CreateConnection();

            connection.Open();

            using var cmd = connection.CreateCommand();

            cmd.CommandText = """
                WITH balances AS (
                    SELECT
                        b.product_id,
                        COUNT(*) AS bucket_count,
                        SUM(CASE
                            WHEN b.bucket_status = 'Available'
                            THEN b.quantity_x1000 ELSE 0 END
                        ) AS available_qty,
                        SUM(CASE
                            WHEN b.bucket_status = 'Available'
                             AND l.code = 'MAIN-STORE'
                            THEN b.quantity_x1000 ELSE 0 END
                        ) AS shop_qty,
                        SUM(CASE
                            WHEN b.bucket_status = 'Available'
                             AND l.code = 'WAREHOUSE'
                            THEN b.quantity_x1000 ELSE 0 END
                        ) AS warehouse_qty,
                        SUM(CASE
                            WHEN b.bucket_status <> 'Available'
                            THEN b.quantity_x1000 ELSE 0 END
                        ) AS nonsellable_qty,
                        SUM(CASE
                            WHEN b.quantity_x1000 < 0
                              OR l.id IS NULL
                              OR (
                                b.bucket_status = 'Available'
                                AND (
                                    l.is_active <> 1
                                    OR l.location_type <> 'SellableStorage'
                                )
                              )
                            THEN 1 ELSE 0 END
                        ) AS invalid_count
                    FROM product_stock_buckets b
                    LEFT JOIN inventory_locations l
                      ON l.id = b.location_id
                    GROUP BY b.product_id
                ),
                locations AS (
                    SELECT
                        SUM(CASE WHEN code = 'MAIN-STORE'
                            AND is_active = 1
                            AND location_type = 'SellableStorage'
                            THEN 1 ELSE 0 END) AS shop_count,
                        SUM(CASE WHEN code = 'WAREHOUSE'
                            AND is_active = 1
                            AND location_type = 'SellableStorage'
                            THEN 1 ELSE 0 END) AS warehouse_count
                    FROM inventory_locations
                )
                SELECT
                    p.id,
                    COALESCE(p.sku, ''),
                    COALESCE(p.barcode, ''),
                    p.name,
                    u.name,
                    p.stock_on_hand_x1000,
                    p.reorder_level_x1000,
                    p.is_active,
                    COALESCE(b.bucket_count, 0),
                    COALESCE(b.available_qty, 0),
                    COALESCE(b.shop_qty, 0),
                    COALESCE(b.warehouse_qty, 0),
                    COALESCE(b.nonsellable_qty, 0),
                    COALESCE(b.invalid_count, 0),
                    COALESCE(l.shop_count, 0),
                    COALESCE(l.warehouse_count, 0)
                FROM products p
                JOIN units u ON u.id = p.unit_id
                LEFT JOIN balances b ON b.product_id = p.id
                CROSS JOIN locations l
                WHERE p.track_stock = 1
                ORDER BY p.name COLLATE NOCASE, p.id
                LIMIT $limit;
                """;

            cmd.Parameters.AddWithValue(
                "$limit",
                ProductionReportDatasetLimits.MaxRows + 1);

            var rows = new List<ProductionReportRow>();
            int unreconciled = 0;
            DateTimeOffset asOf = _clock().ToUniversalTime();

            using var reader = cmd.ExecuteReader();

            while (reader.Read())
            {
                cancellationToken.ThrowIfCancellationRequested();

                if (rows.Count >= ProductionReportDatasetLimits.MaxRows)
                {
                    return Result<ProductionReportDatasetEnvelope>.Fail(
                        Error.Validation(
                            "Reports.RowLimitExceeded",
                            "Inventory snapshot exceeds the report row cap."));
                }

                long total = reader.GetInt64(5);
                long bucketCount = reader.GetInt64(8);
                long available = reader.GetInt64(9);
                long shop = reader.GetInt64(10);
                long warehouse = reader.GetInt64(11);
                long nonsellable = reader.GetInt64(12);

                bool legacy = bucketCount == 0;

                bool valid =
                    total >= 0 &&
                    reader.GetInt64(13) == 0 &&
                    reader.GetInt64(14) == 1 &&
                    reader.GetInt64(15) == 1 &&
                    (legacy || available == total);

                if (legacy)
                {
                    shop = total;
                    warehouse = 0;
                    available = total;
                }

                if (!valid)
                    unreconciled++;

                static string Qty(long value) =>
                    (value / 1000m).ToString(
                        "0.###", CultureInfo.InvariantCulture);

                rows.Add(new ProductionReportRow(
                    "inventory-on-hand",
                    rows.Count + 1,
                    Ordered(new Dictionary<string, string>
                    {
                        ["productId"] = reader.GetString(0),
                        ["sku"] = reader.GetString(1),
                        ["barcode"] = reader.GetString(2),
                        ["productName"] = reader.GetString(3),
                        ["uom"] = reader.GetString(4),
                        ["recordedTotalQuantity"] = Qty(total),
                        ["reorderLevel"] = Qty(reader.GetInt64(6)),
                        ["active"] = reader.GetInt64(7) == 1
                            ? "true" : "false",
                        ["shopQuantity"] = valid ? Qty(shop) : "",
                        ["warehouseQuantity"] = valid
                            ? Qty(warehouse) : "",
                        ["otherSellableQuantity"] = valid
                            ? Qty(available - shop - warehouse) : "",
                        ["nonSellableQuantity"] = valid
                            ? Qty(nonsellable) : "",
                        ["sellableTotalQuantity"] = valid
                            ? Qty(available) : "",
                        ["reconciliationStatus"] = !valid
                            ? "RECONCILIATION_REQUIRED"
                            : legacy
                                ? "LEGACY_SHOP_POLICY"
                                : "RECONCILED"
                    })));
            }

            const string boundary =
                "Current operational inventory snapshot; "
                + "not a historical reconstruction or fiscal report. "
                + "Unreconciled location quantities are unavailable. "
                + "Valuation is not included.";

            var envelope = new ProductionReportDatasetEnvelope(
                SchemaCode,
                1,
                catalogItem.Kind,
                catalogItem.Title,
                asOf,
                Scope(request) with
                {
                    RangeStart = asOf,
                    RangeEnd = asOf,
                    DocumentKind = "INVENTORY_SNAPSHOT"
                },
                Array.Empty<ProductionReportControlTotal>(),
                rows,
                new[]
                {
                    new ProductionReportSourceHash(
                        "inventory-snapshot-rows",
                        Sha256(JsonSerializer.Serialize(rows, StableJson)),
                        "Normalized persisted inventory snapshot rows")
                },
                new ProductionReportSafetyFlags(
                    true, false, false, false,
                    false, false, false, false,
                    boundary),
                string.Empty,
                string.Empty,
                $"Current snapshot at {asOf:O}. "
                + $"{rows.Count} tracked products; "
                + $"{unreconciled} require reconciliation. "
                + boundary);

            return Result<ProductionReportDatasetEnvelope>.Success(
                Seal(envelope));
        }
        catch (Exception ex) when (
            ex is SqliteException or InvalidOperationException
                or OverflowException)
        {
            return Result<ProductionReportDatasetEnvelope>.Fail(
                Error.Failure(
                    "Reports.InventorySnapshotFailed",
                    "Inventory snapshot could not be generated."));
        }
    }
}
