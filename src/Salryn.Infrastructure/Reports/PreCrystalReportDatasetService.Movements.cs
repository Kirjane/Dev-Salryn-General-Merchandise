using System.Globalization;
using System.Text.Json;
using Microsoft.Data.Sqlite;
using Salryn.Core.Common;
using Salryn.Core.Models;
using Salryn.Core.Services.Reports;

namespace Salryn.Infrastructure.Reports;

public sealed partial class PreCrystalReportDatasetService
{
    private Result<ProductionReportDatasetEnvelope> BuildStockMovement(
        ProductionReportDatasetRequest request,
        ProductionReportCatalogItem catalogItem,
        CancellationToken cancellationToken)
    {
        if (_inventoryConnectionFactory is null)
        {
            return Result<ProductionReportDatasetEnvelope>.Fail(
                Error.Failure(
                    "Reports.InventorySourceUnavailable",
                    "Inventory report source is unavailable."));
        }

        if (request.BirMachineProfileId.HasValue ||
            !string.IsNullOrWhiteSpace(request.TerminalId) ||
            request.RegistrationScopeCode != "LOCAL_SINGLE_STORE")
        {
            return Result<ProductionReportDatasetEnvelope>.Fail(
                Error.Validation(
                    "Reports.InvalidInventoryScope",
                    "Stock movements require local store scope."));
        }

        try
        {
            using var connection =
                _inventoryConnectionFactory.CreateConnection();

            connection.Open();

            connection.CreateFunction<string, long>(
                "gm_report_ticks",
                value => DateTimeOffset.Parse(
                    value,
                    CultureInfo.InvariantCulture,
                    DateTimeStyles.AssumeUniversal)
                    .UtcDateTime.Ticks,
                isDeterministic: true);

            using var cmd = connection.CreateCommand();

            cmd.CommandText = """
                WITH events AS (
                    SELECT
                        'MOVEMENT' AS event_kind,
                        sm.id AS event_id,
                        sm.product_id,
                        CAST(sm.movement_type AS TEXT)
                            AS movement_type,
                        sm.qty_change_x1000 AS quantity,
                        sm.qty_change_x1000 AS net_change,
                        sm.location_id AS location_id,
                        NULL AS source_location_id,
                        NULL AS destination_location_id,
                        sm.cost_price_cents AS cost_cents,
                        sm.reference_type,
                        sm.reference_id,
                        sm.reason,
                        sm.user_id AS actor_id,
                        sm.created_at
                    FROM stock_movements sm

                    UNION ALL

                    SELECT
                        'TRANSFER',
                        t.id,
                        t.product_id,
                        'TRANSFER',
                        t.quantity_x1000,
                        0,
                        NULL,
                        t.source_location_id,
                        t.destination_location_id,
                        NULL,
                        'STOCK_TRANSFER',
                        t.id,
                        t.reason,
                        t.actor_user_id,
                        t.created_at
                    FROM stock_transfers t
                )
                SELECT
                    e.event_kind,
                    e.event_id,
                    e.product_id,
                    COALESCE(p.sku, ''),
                    COALESCE(p.barcode, ''),
                    p.name,
                    u.name,
                    e.movement_type,
                    e.quantity,
                    e.net_change,
                    COALESCE(e.location_id, ''),
                    COALESCE(l.code, ''),
                    COALESCE(e.source_location_id, ''),
                    COALESCE(src.code, ''),
                    COALESCE(e.destination_location_id, ''),
                    COALESCE(dst.code, ''),
                    e.cost_cents,
                    COALESCE(e.reference_type, ''),
                    COALESCE(e.reference_id, ''),
                    COALESCE(e.reason, ''),
                    e.actor_id,
                    COALESCE(actor.display_name, ''),
                    e.created_at
                FROM events e
                JOIN products p ON p.id = e.product_id
                JOIN units u ON u.id = p.unit_id
                LEFT JOIN inventory_locations l
                    ON l.id = e.location_id
                LEFT JOIN inventory_locations src
                    ON src.id = e.source_location_id
                LEFT JOIN inventory_locations dst
                    ON dst.id = e.destination_location_id
                LEFT JOIN users actor
                    ON actor.id = e.actor_id
                WHERE gm_report_ticks(e.created_at) >= $from
                  AND gm_report_ticks(e.created_at) < $to
                ORDER BY gm_report_ticks(e.created_at),
                         e.event_kind,
                         e.event_id
                LIMIT $limit;
                """;

            cmd.Parameters.AddWithValue(
                "$from", request.RangeStart.UtcDateTime.Ticks);

            cmd.Parameters.AddWithValue(
                "$to", request.RangeEnd.UtcDateTime.Ticks);

            cmd.Parameters.AddWithValue(
                "$limit", ProductionReportDatasetLimits.MaxRows + 1);

            var rows = new List<ProductionReportRow>();

            int transfers = 0;
            int unknownLocations = 0;

            static string Qty(long value) =>
                (value / 1000m).ToString(
                    "0.###", CultureInfo.InvariantCulture);

            using var reader = cmd.ExecuteReader();

            while (reader.Read())
            {
                cancellationToken.ThrowIfCancellationRequested();

                if (rows.Count >= ProductionReportDatasetLimits.MaxRows)
                {
                    return Result<ProductionReportDatasetEnvelope>.Fail(
                        Error.Validation(
                            "Reports.RowLimitExceeded",
                            "Stock movement report exceeds the row cap."));
                }

                bool transfer = reader.GetString(0) == "TRANSFER";

                string locationId = reader.GetString(10);

                string movementType = reader.GetString(7);

                if (!transfer &&
                    int.TryParse(movementType, out int rawType) &&
                    Enum.IsDefined(typeof(StockMovementType), rawType))
                {
                    movementType =
                        ((StockMovementType)rawType).ToString();
                }

                if (transfer)
                    transfers++;
                else if (string.IsNullOrWhiteSpace(locationId))
                    unknownLocations++;

                rows.Add(new ProductionReportRow(
                    transfer ? "stock-transfer" : "stock-movement",
                    rows.Count + 1,
                    Ordered(new Dictionary<string, string>
                    {
                        ["eventId"] = reader.GetString(1),
                        ["productId"] = reader.GetString(2),
                        ["sku"] = reader.GetString(3),
                        ["barcode"] = reader.GetString(4),
                        ["productName"] = reader.GetString(5),
                        ["uom"] = reader.GetString(6),
                        ["movementType"] = movementType,
                        ["quantity"] = Qty(reader.GetInt64(8)),
                        ["consolidatedQuantityChange"] =
                            Qty(reader.GetInt64(9)),
                        ["locationId"] = locationId,
                        ["locationCode"] = reader.GetString(11),
                        ["sourceLocationId"] = reader.GetString(12),
                        ["sourceLocationCode"] = reader.GetString(13),
                        ["destinationLocationId"] = reader.GetString(14),
                        ["destinationLocationCode"] = reader.GetString(15),
                        ["historicalUnitCostCents"] = reader.IsDBNull(16)
                            ? ""
                            : reader.GetInt64(16).ToString(
                                CultureInfo.InvariantCulture),
                        ["referenceType"] = reader.GetString(17),
                        ["referenceId"] = reader.GetString(18),
                        ["reason"] = reader.GetString(19),
                        ["actorUserId"] = reader.GetString(20),
                        ["actorDisplayName"] = reader.GetString(21),
                        ["createdAtUtc"] = DateTimeOffset.Parse(
                            reader.GetString(22),
                            CultureInfo.InvariantCulture,
                            DateTimeStyles.AssumeUniversal)
                            .ToUniversalTime().ToString("O"),
                        ["locationStatus"] = transfer
                            ? "TRANSFER_LINEAGE"
                            : string.IsNullOrWhiteSpace(locationId)
                                ? "NOT_RECORDED"
                                : "RECORDED"
                    })));
            }

            const string boundary =
                "Persisted stock movements and internal transfers. "
                + "Range start inclusive; range end exclusive. "
                + "Transfers have zero consolidated quantity change. "
                + "Unknown historical locations are not inferred. "
                + "Product and location labels use current catalog metadata.";

            var envelope = new ProductionReportDatasetEnvelope(
                SchemaCode,
                1,
                catalogItem.Kind,
                catalogItem.Title,
                _clock(),
                Scope(request) with
                {
                    DocumentKind = "INVENTORY_MOVEMENTS"
                },
                Array.Empty<ProductionReportControlTotal>(),
                rows,
                new[]
                {
                    new ProductionReportSourceHash(
                        "stock-movement-rows",
                        Sha256(JsonSerializer.Serialize(rows, StableJson)),
                        "Normalized movement and transfer records")
                },
                new ProductionReportSafetyFlags(
                    true, false, false, false,
                    false, false, false, false,
                    boundary),
                string.Empty,
                string.Empty,
                $"{rows.Count} events; {transfers} transfers; "
                + $"{unknownLocations} movements without recorded location. "
                + boundary);

            return Result<ProductionReportDatasetEnvelope>.Success(
                Seal(envelope));
        }
        catch (Exception ex) when (
            ex is SqliteException or InvalidOperationException
                or FormatException or OverflowException)
        {
            return Result<ProductionReportDatasetEnvelope>.Fail(
                Error.Failure(
                    "Reports.StockMovementFailed",
                    "Stock movement report could not be generated."));
        }
    }
}
