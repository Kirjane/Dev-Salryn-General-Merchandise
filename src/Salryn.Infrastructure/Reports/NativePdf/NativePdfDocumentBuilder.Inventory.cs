using System.Globalization;
using MigraDoc.DocumentObjectModel;
using MigraDoc.DocumentObjectModel.Tables;
using Salryn.Core.Services.Reports;

namespace Salryn.Infrastructure.Reports.NativePdf;

public static partial class NativePdfDocumentBuilder
{
    private static Document BuildInventoryDocument(
        ProductionReportDatasetEnvelope dataset,
        CancellationToken cancellationToken)
    {
        var document = new Document();

        document.Info.Author = "Salryn";
        document.Info.Title = dataset.ReportTitle;

        var normal = document.Styles[StyleNames.Normal]!;
        normal.Font.Name = "Arial";
        normal.Font.Size = 9;

        var section = document.AddSection();

        section.PageSetup.PageFormat = PageFormat.A4;
        section.PageSetup.Orientation = Orientation.Landscape;
        section.PageSetup.TopMargin = Unit.FromCentimeter(1.5);
        section.PageSetup.BottomMargin = Unit.FromCentimeter(1.5);
        section.PageSetup.LeftMargin = Unit.FromCentimeter(1.2);
        section.PageSetup.RightMargin = Unit.FromCentimeter(1.2);

        var footer = section.Footers.Primary.AddParagraph();
        footer.Format.Alignment = ParagraphAlignment.Right;
        footer.Format.Font.Size = 8;
        footer.AddText("Salryn | Page ");
        footer.AddPageField();
        footer.AddText(" of ");
        footer.AddNumPagesField();

        var brand = section.AddParagraph("SALRYN");
        brand.Format.Font.Bold = true;
        brand.Format.Font.Size = 10;

        var title = section.AddParagraph(dataset.ReportTitle);
        title.Format.Font.Size = 19;
        title.Format.Font.Bold = true;
        title.Format.SpaceAfter = Unit.FromCentimeter(0.15);

        bool movement =
            dataset.ReportKind == ProductionReportKinds.StockMovement;

        bool reorder =
            dataset.ReportKind == ProductionReportKinds.LowStockReorder;

        string LocalTime(DateTimeOffset date) =>
            date.ToOffset(TimeSpan.FromHours(8))
                .ToString(
                    "yyyy-MM-dd HH:mm:ss.fffffff",
                    CultureInfo.InvariantCulture)
            + " PHT";

        section.AddParagraph(
            movement
                ? $"Period: {LocalTime(dataset.Scope.RangeStart)}"
                    + $" to {LocalTime(dataset.Scope.RangeEnd)}"
                : $"As of: {LocalTime(dataset.GeneratedAt)}");

        section.AddParagraph(
            $"Records: {dataset.Rows.Count} | "
            + "Operational inventory report");

        var note = section.AddParagraph(
            dataset.SafetyFlags.BoundaryNote);

        note.Format.Font.Size = 8;
        note.Format.SpaceAfter = Unit.FromCentimeter(0.3);

        if (dataset.Rows.Count == 0)
        {
            var empty = section.AddParagraph(
                movement
                    ? "No stock movements found for the selected period."
                    : "No products match this report.");

            empty.Format.Font.Bold = true;
            empty.Format.SpaceAfter = Unit.FromCentimeter(0.4);
        }
        else if (movement)
        {
            AddInventoryMovementTable(
                section, dataset.Rows, cancellationToken);
        }
        else
        {
            AddInventoryBalanceTable(
                section, dataset.Rows, reorder, cancellationToken);
        }

        var legend = section.AddParagraph(
            "Unknown = quantity unavailable; not zero. "
            + "Legacy allocation follows the existing shop policy.");

        legend.Format.Font.Size = 8;
        legend.Format.SpaceBefore = Unit.FromCentimeter(0.25);

        var audit = section.AddParagraph("Report integrity");
        audit.Format.Font.Bold = true;
        audit.Format.SpaceBefore = Unit.FromCentimeter(0.3);

        void IntegrityLine(string label, string value)
        {
            var line = section.AddParagraph(label + ": " + value);
            line.Format.Font.Size = 8;
        }

        IntegrityLine("Generated UTC", FormatDate(dataset.GeneratedAt));
        IntegrityLine("Report kind", dataset.ReportKind);
        IntegrityLine("Scope", dataset.Scope.RegistrationScopeCode);
        IntegrityLine("Content SHA-256", dataset.ContentSha256);
        IntegrityLine("Dataset SHA-256", dataset.DatasetSha256);

        foreach (var hash in dataset.SourceHashes)
        {
            IntegrityLine(hash.SourceKind, hash.HashSha256);
        }

        IntegrityLine(
            "Actor",
            dataset.Scope.ActorUserId?.ToString("D") ?? "Not recorded");

        return document;
    }

    private static Table CreateInventoryTable(
        Section section,
        string[] headers,
        double[] widths)
    {
        var table = section.AddTable();

        table.Borders.Width = 0.25;
        table.Borders.Color = Colors.Gray;
        table.Format.Font.Size = 8;

        foreach (double width in widths)
            table.AddColumn(Unit.FromCentimeter(width));

        var header = table.AddRow();
        header.HeadingFormat = true;
        header.Shading.Color = Colors.LightGray;

        for (int i = 0; i < headers.Length; i++)
        {
            header.Cells[i].AddParagraph(headers[i]);
            header.Cells[i].Format.Font.Bold = true;
        }

        return table;
    }

    private static string InventoryValue(
        ProductionReportRow row,
        string key)
    {
        return row.Values.TryGetValue(key, out var value)
            ? value ?? ""
            : "";
    }

    private static string InventoryQuantity(
        ProductionReportRow row,
        string key)
    {
        string value = InventoryValue(row, key);

        return string.IsNullOrWhiteSpace(value)
            ? "Unknown"
            : value;
    }

    private static string InventoryProduct(
        ProductionReportRow row)
    {
        string name = InventoryValue(row, "productName");
        string sku = InventoryValue(row, "sku");
        string barcode = InventoryValue(row, "barcode");

        return name
            + (sku.Length > 0 ? "\nSKU: " + sku : "")
            + (barcode.Length > 0 ? "\nBarcode: " + barcode : "");
    }

    private static string InventoryStatus(
        ProductionReportRow row,
        string key)
    {
        return InventoryValue(row, key) switch
        {
            "RECONCILIATION_REQUIRED" => "Requires reconciliation",
            "LEGACY_SHOP_POLICY" => "Legacy shop allocation",
            "RECONCILED" => "Reconciled",
            "AT_REORDER_LEVEL" => "At reorder level",
            "LOW_STOCK" => "Low stock",
            "OUT_OF_STOCK" => "Out of stock",
            "AVAILABLE" => "Available",
            "UNKNOWN" => "Unknown",
            var value => value
        };
    }

    private static void AddInventoryBalanceTable(
        Section section,
        IReadOnlyList<ProductionReportRow> rows,
        bool reorder,
        CancellationToken cancellationToken)
    {
        string[] headers =
        {
            "Product", "UOM", "Shop", "Warehouse",
            "Other", "Non-sellable", "Recorded",
            "Sellable", "Reorder", "Status"
        };

        double[] widths =
        {
            5.0, 1.3, 1.6, 2.0,
            1.4, 2.0, 1.8,
            1.8, 1.8, 4.2
        };

        if (reorder)
        {
            headers = headers
                .Take(9)
                .Append("Shortfall")
                .Append("Status")
                .ToArray();

            widths = widths
                .Take(9)
                .Append(1.8)
                .Append(4.2)
                .ToArray();
        }

        var table = CreateInventoryTable(
            section, headers, widths);

        foreach (var source in rows)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var values = new List<string>
            {
                InventoryProduct(source),
                InventoryValue(source, "uom"),
                InventoryQuantity(source, "shopQuantity"),
                InventoryQuantity(source, "warehouseQuantity"),
                InventoryQuantity(source, "otherSellableQuantity"),
                InventoryQuantity(source, "nonSellableQuantity"),
                InventoryQuantity(source, "recordedTotalQuantity"),
                InventoryQuantity(source, "sellableTotalQuantity"),
                InventoryQuantity(source, "reorderLevel")
            };

            string status =
                InventoryStatus(source, "reconciliationStatus");

            if (reorder)
            {
                values.Add(InventoryQuantity(
                    source, "shortfallToReorderLevel"));

                status =
                    InventoryStatus(source, "lowStockStatus")
                    + "\nShop: "
                    + InventoryStatus(source, "shopStockStatus")
                    + "\n" + status;
            }

            if (InventoryValue(source, "active") == "false")
                status += "\nInactive product";

            values.Add(status);

            var row = table.AddRow();

            for (int i = 0; i < values.Count; i++)
            {
                row.Cells[i].AddParagraph(values[i]);

                if (i >= 2 && i < values.Count - 1)
                {
                    row.Cells[i].Format.Alignment =
                        ParagraphAlignment.Right;
                }
            }
        }
    }

    private static void AddInventoryMovementTable(
        Section section,
        IReadOnlyList<ProductionReportRow> rows,
        CancellationToken cancellationToken)
    {
        var table = CreateInventoryTable(
            section,
            new[]
            {
                "Date / time (PHT)", "Product", "Movement",
                "Location / route", "Quantity", "Net change",
                "UOM", "Operator / reason"
            },
            new[]
            {
                3.3, 5.0, 2.2,
                4.0, 1.8, 1.8,
                1.5, 6.2
            });

        foreach (var source in rows)
        {
            cancellationToken.ThrowIfCancellationRequested();

            string location =
                InventoryValue(source, "locationCode");

            if (source.RowType == "stock-transfer")
            {
                location =
                    InventoryValue(source, "sourceLocationCode")
                    + " to "
                    + InventoryValue(source, "destinationLocationCode");
            }

            if (string.IsNullOrWhiteSpace(location))
                location = "Not recorded";

            string timestamp =
                InventoryValue(source, "createdAtUtc");

            if (DateTimeOffset.TryParse(
                timestamp,
                CultureInfo.InvariantCulture,
                DateTimeStyles.None,
                out var date))
            {
                timestamp = date
                    .ToOffset(TimeSpan.FromHours(8))
                    .ToString(
                        "yyyy-MM-dd\nHH:mm:ss.fffffff",
                        CultureInfo.InvariantCulture);
            }

            string actorAndReason =
                InventoryValue(source, "actorDisplayName")
                + "\n"
                + InventoryValue(source, "reason");

            string cost =
                InventoryValue(source, "historicalUnitCostCents");

            if (!string.IsNullOrWhiteSpace(cost))
                actorAndReason += "\nUnit cost (cents): " + cost;

            var values = new[]
            {
                timestamp,
                InventoryProduct(source),
                InventoryValue(source, "movementType"),
                location,
                InventoryQuantity(source, "quantity"),
                InventoryQuantity(source, "consolidatedQuantityChange"),
                InventoryValue(source, "uom"),
                actorAndReason
            };

            var row = table.AddRow();

            for (int i = 0; i < values.Length; i++)
            {
                row.Cells[i].AddParagraph(values[i]);

                if (i is 4 or 5)
                {
                    row.Cells[i].Format.Alignment =
                        ParagraphAlignment.Right;
                }
            }
        }
    }
}
