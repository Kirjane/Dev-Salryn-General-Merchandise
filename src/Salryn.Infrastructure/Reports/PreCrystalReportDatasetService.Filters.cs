using System.Globalization;
using System.Text.Json;
using Salryn.Core.Common;
using Salryn.Core.Services.Reports;

namespace Salryn.Infrastructure.Reports;

public sealed partial class PreCrystalReportDatasetService
{
    private Result<ProductionReportDatasetEnvelope>
        BuildFilteredInventoryReport(
            ProductionReportDatasetRequest request,
            ProductionReportCatalogItem catalogItem,
            CancellationToken cancellationToken)
    {
        string search = request.ProductSearch?.Trim() ?? "";

        string location = request.InventoryLocation?
            .Trim().ToUpperInvariant() ?? "";

        string status = request.ReconciliationStatus?
            .Trim().ToUpperInvariant() ?? "";

        bool movement =
            catalogItem.Kind == ProductionReportKinds.StockMovement;

        if (search.Length > 100 ||
            search.Any(char.IsControl) ||
            location is not ("" or "SHOP" or "WAREHOUSE") ||
            status is not (
                "" or
                "RECONCILED" or
                "LEGACY_SHOP_POLICY" or
                "RECONCILIATION_REQUIRED") ||
            (movement && status != ""))
        {
            return Result<ProductionReportDatasetEnvelope>.Fail(
                Error.Validation(
                    "Reports.InvalidInventoryFilter",
                    "Invalid inventory report filter."));
        }

        var source = catalogItem.Kind switch
        {
            ProductionReportKinds.InventoryOnHand =>
                BuildInventoryOnHand(
                    request, catalogItem, cancellationToken),

            ProductionReportKinds.StockMovement =>
                BuildStockMovement(
                    request, catalogItem, cancellationToken),

            _ => BuildLowStockReorder(
                    request, catalogItem, cancellationToken)
        };

        if (source.IsFailure ||
            (search == "" && location == "" && status == ""))
        {
            return source;
        }

        string Value(ProductionReportRow row, string key) =>
            row.Values.TryGetValue(key, out var value)
                ? value
                : "";

        bool Matches(ProductionReportRow row)
        {
            if (search != "" &&
                !new[] { "productName", "sku", "barcode" }
                    .Any(key => Value(row, key).Contains(
                        search,
                        StringComparison.OrdinalIgnoreCase)))
            {
                return false;
            }

            if (status != "" &&
                Value(row, "reconciliationStatus") != status)
            {
                return false;
            }

            if (location == "")
                return true;

            if (movement)
            {
                string code = location == "SHOP"
                    ? "MAIN-STORE"
                    : "WAREHOUSE";

                return new[]
                {
                    "locationCode",
                    "sourceLocationCode",
                    "destinationLocationCode"
                }.Any(key =>
                    string.Equals(
                        Value(row, key),
                        code,
                        StringComparison.OrdinalIgnoreCase));
            }

            string quantityField = location == "SHOP"
                ? "shopQuantity"
                : "warehouseQuantity";

            return decimal.TryParse(
                Value(row, quantityField),
                NumberStyles.AllowLeadingSign |
                NumberStyles.AllowDecimalPoint,
                CultureInfo.InvariantCulture,
                out decimal quantity) && quantity > 0;
        }

        var original = source.Value;

        var rows = new List<ProductionReportRow>();

        foreach (var row in original.Rows)
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (Matches(row))
            {
                rows.Add(row with
                {
                    SortOrdinal = rows.Count + 1
                });
            }
        }

        string filterDescription =
            $"Product search: {(search == "" ? "All" : search)}; "
            + $"Location: {(location == "" ? "All" : location)}; "
            + $"Reconciliation: {(status == "" ? "All" : status)}.";

        if (!movement && location != "")
        {
            filterDescription +=
                " Location filter includes positive known stock only; "
                + "zero and unknown quantities are excluded. "
                + "Consolidated quantities and reorder thresholds "
                + "remain unchanged.";
        }

        string boundary =
            original.SafetyFlags.BoundaryNote
            + " " + filterDescription;

        var hashes = original.SourceHashes.Concat(
            new[]
            {
                new ProductionReportSourceHash(
                    "inventory-filtered-rows",
                    Sha256(JsonSerializer.Serialize(
                        new { search, location, status, rows },
                        StableJson)),
                    filterDescription)
            }).ToArray();

        var filtered = original with
        {
            Rows = rows,
            SourceHashes = hashes,
            SafetyFlags = original.SafetyFlags with
            {
                BoundaryNote = boundary
            },
            ContentSha256 = string.Empty,
            DatasetSha256 = string.Empty,
            Summary =
                $"{rows.Count} of {original.Rows.Count} records match. "
                + boundary
        };

        return Result<ProductionReportDatasetEnvelope>
            .Success(Seal(filtered));
    }
}
