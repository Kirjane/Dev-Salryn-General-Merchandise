using System.Globalization;
using System.Text.Json;
using Salryn.Core.Common;
using Salryn.Core.Services.Reports;

namespace Salryn.Infrastructure.Reports;

public sealed partial class PreCrystalReportDatasetService
{
    private Result<ProductionReportDatasetEnvelope>
        BuildLowStockReorder(
            ProductionReportDatasetRequest request,
            ProductionReportCatalogItem catalogItem,
            CancellationToken cancellationToken)
    {
        // Reuse the same reconciled inventory snapshot.
        // Do not maintain a second independent stock calculation.

        var source = BuildInventoryOnHand(
            request, catalogItem, cancellationToken);

        if (source.IsFailure)
        {
            return Result<ProductionReportDatasetEnvelope>
                .Fail(source.ErrorDetail);
        }

        var snapshot = source.Value;
        var rows = new List<ProductionReportRow>();

        int lowStockCount = 0;
        int reconciliationCount = 0;

        static decimal ParseQuantity(string value) =>
            decimal.Parse(
                value,
                CultureInfo.InvariantCulture);

        foreach (var row in snapshot.Rows)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var values = row.Values;

            if (values["active"] != "true")
                continue;

            decimal threshold =
                ParseQuantity(values["reorderLevel"]);

            // Preserve existing reorder-level policy.
            if (threshold <= 0)
                continue;

            bool unknown =
                values["reconciliationStatus"] ==
                    "RECONCILIATION_REQUIRED";

            string status;
            string shortfall;
            string shopStatus;

            if (unknown)
            {
                status = "RECONCILIATION_REQUIRED";
                shortfall = "";
                shopStatus = "UNKNOWN";
                reconciliationCount++;
            }
            else
            {
                decimal total = ParseQuantity(
                    values["sellableTotalQuantity"]);

                if (total > threshold)
                    continue;

                status = total == 0
                    ? "OUT_OF_STOCK"
                    : total == threshold
                        ? "AT_REORDER_LEVEL"
                        : "LOW_STOCK";

                shortfall = (threshold - total)
                    .ToString(
                        "0.###",
                        CultureInfo.InvariantCulture);

                shopStatus =
                    ParseQuantity(values["shopQuantity"]) == 0
                        ? "OUT_OF_STOCK"
                        : "AVAILABLE";

                lowStockCount++;
            }

            var output = values.ToDictionary(
                pair => pair.Key,
                pair => pair.Value,
                StringComparer.Ordinal);

            output["lowStockStatus"] = status;
            output["shortfallToReorderLevel"] = shortfall;
            output["shopStockStatus"] = shopStatus;

            rows.Add(new ProductionReportRow(
                "low-stock-reorder",
                rows.Count + 1,
                Ordered(output)));
        }

        const string boundary =
            "Current inventory snapshot for active, "
            + "stock-tracked products with configured reorder levels. "
            + "Reorder thresholds apply to consolidated sellable stock. "
            + "Unreconciled products require review. "
            + "Shortfall is not a recommended purchase order quantity. "
            + "No independent location reorder thresholds are assumed. "
            + "Valuation is not included.";

        var hashes = snapshot.SourceHashes.Concat(
            new[]
            {
                new ProductionReportSourceHash(
                    "low-stock-reorder-rows",
                    Sha256(JsonSerializer.Serialize(
                        rows, StableJson)),
                    "Filtered reconciled inventory snapshot rows")
            }).ToArray();

        var envelope = snapshot with
        {
            Scope = snapshot.Scope with
            {
                DocumentKind = "INVENTORY_REORDER_SNAPSHOT"
            },
            Rows = rows,
            SourceHashes = hashes,
            SafetyFlags = snapshot.SafetyFlags with
            {
                BoundaryNote = boundary
            },
            ContentSha256 = string.Empty,
            DatasetSha256 = string.Empty,
            Summary =
                $"{lowStockCount} products at or below reorder level; "
                + $"{reconciliationCount} require reconciliation. "
                + boundary
        };

        return Result<ProductionReportDatasetEnvelope>
            .Success(Seal(envelope));
    }
}
