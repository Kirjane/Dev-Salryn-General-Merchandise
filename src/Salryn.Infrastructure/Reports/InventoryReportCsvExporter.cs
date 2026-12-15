using System.Globalization;
using System.Text;
using Salryn.Core.Services.Reports;

namespace Salryn.Infrastructure.Reports;

public static class InventoryReportCsvExporter
{
    private static readonly string[] InventoryColumns =
    {
        "productId", "sku", "barcode", "productName",
        "uom", "active", "shopQuantity",
        "warehouseQuantity", "otherSellableQuantity",
        "nonSellableQuantity", "recordedTotalQuantity",
        "sellableTotalQuantity", "reorderLevel",
        "reconciliationStatus"
    };

    private static readonly string[] MovementColumns =
    {
        "eventId", "productId", "sku", "barcode",
        "productName", "uom", "movementType",
        "quantity", "consolidatedQuantityChange",
        "locationId", "locationCode",
        "sourceLocationId", "sourceLocationCode",
        "destinationLocationId", "destinationLocationCode",
        "historicalUnitCostCents", "referenceType",
        "referenceId", "reason", "actorUserId",
        "actorDisplayName", "createdAtUtc",
        "locationStatus"
    };

    private static readonly string[] ScopeColumns =
    {
        "recordKind", "reportKind", "rowType",
        "generatedAtUtc", "rangeStartUtc",
        "rangeEndUtc", "datasetSha256", "filterDescription"
    };

    private static readonly HashSet<string> NumericColumns =
        new(StringComparer.Ordinal)
        {
            "shopQuantity", "warehouseQuantity",
            "otherSellableQuantity", "nonSellableQuantity",
            "recordedTotalQuantity", "sellableTotalQuantity",
            "reorderLevel", "quantity",
            "consolidatedQuantityChange",
            "historicalUnitCostCents",
            "shortfallToReorderLevel"
        };

    public static bool Supports(string kind) =>
        kind is ProductionReportKinds.InventoryOnHand
            or ProductionReportKinds.StockMovement
            or ProductionReportKinds.LowStockReorder;

    public static byte[] Export(
        ProductionReportDatasetEnvelope dataset)
    {
        ArgumentNullException.ThrowIfNull(dataset);

        if (!Supports(dataset.ReportKind) ||
            !dataset.SafetyFlags.DatasetAvailable)
        {
            throw new ArgumentException(
                "Available inventory dataset required.",
                nameof(dataset));
        }

        string[] columns = dataset.ReportKind switch
        {
            ProductionReportKinds.StockMovement =>
                MovementColumns,

            ProductionReportKinds.LowStockReorder =>
                InventoryColumns.Concat(new[]
                {
                    "lowStockStatus",
                    "shortfallToReorderLevel",
                    "shopStockStatus"
                }).ToArray(),

            _ => InventoryColumns
        };

        var csv = new StringBuilder("\uFEFF");

        void AppendLine(IEnumerable<string> values)
        {
            csv.Append(string.Join(",", values));
            csv.Append("\r\n");
        }

        AppendLine(ScopeColumns.Concat(columns).Select(
            value => Quote(value, false)));

        string[] Scope(string recordKind, string rowType) =>
            new[]
            {
                recordKind,
                dataset.ReportKind,
                rowType,
                dataset.GeneratedAt.ToUniversalTime().ToString("O"),
                dataset.Scope.RangeStart.ToUniversalTime().ToString("O"),
                dataset.Scope.RangeEnd.ToUniversalTime().ToString("O"),
                dataset.DatasetSha256,
                dataset.SourceHashes.FirstOrDefault(
                    hash => hash.SourceKind == "inventory-filtered-rows")
                    ?.Description ?? ""
            };

        foreach (var row in dataset.Rows)
        {
            AppendLine(
                Scope("DATA", row.RowType)
                    .Select(value => Quote(value, false))
                    .Concat(columns.Select(column =>
                        Quote(
                            row.Values.TryGetValue(column, out var value)
                                ? value : "",
                            NumericColumns.Contains(column)))));
        }

        // Preserve report scope even for an empty result.
        if (dataset.Rows.Count == 0)
        {
            AppendLine(
                Scope("EMPTY", "")
                    .Select(value => Quote(value, false))
                    .Concat(columns.Select(_ => Quote("", false))));
        }

        return Encoding.UTF8.GetBytes(csv.ToString());
    }

    private static string Quote(string value, bool numeric)
    {
        value ??= string.Empty;

        if (numeric &&
            decimal.TryParse(
                value,
                NumberStyles.AllowLeadingSign |
                NumberStyles.AllowDecimalPoint,
                CultureInfo.InvariantCulture,
                out decimal parsed))
        {
            value = parsed.ToString(
                CultureInfo.InvariantCulture);
        }
        else
        {
            string trimmed = value.TrimStart();

            if (value.Length > 0 &&
                (char.IsControl(value[0]) ||
                 (trimmed.Length > 0 &&
                  "=+-@".Contains(trimmed[0]))))
            {
                value = "'" + value;
            }
        }

        return "\"" + value.Replace("\"", "\"\"") + "\"";
    }
}
