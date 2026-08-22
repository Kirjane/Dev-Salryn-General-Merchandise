using System.Globalization;
using MigraDoc.DocumentObjectModel;
using MigraDoc.DocumentObjectModel.Tables;
using MigraDoc.Rendering;
using PdfSharp.Fonts;

namespace Salryn.Infrastructure.Reports.Cafe;

public sealed record CashierSessionReportPdfData(
    Guid SessionId,
    Guid CashierUserId,
    string CashierDisplayName,
    DateTimeOffset OpenedAtUtc,
    DateTimeOffset ClosedAtUtc,
    long OpeningCashCents,
    long GrossSalesCents,
    long DiscountTotalCents,
    long NetSalesCents,
    long CashSalesCents,
    long NonCashSalesCents,
    int TransactionCount,
    long ExpectedClosingCashCents,
    long? DeclaredClosingCashCents,
    long? VarianceCents,
    string CloseStatus,
    string? CloseNotes,
    int SnapshotVersion,
    string SnapshotHash,
    DateTimeOffset CreatedAtUtc);

/// <summary>
/// Native, server-owned PDF renderer for the immutable cashier-session close snapshot.
/// It renders only finalized snapshot data; it never queries live sales and therefore
/// cannot drift after a cashier session is closed.
/// </summary>
public sealed class CashierSessionReportPdfRenderer
{
    static CashierSessionReportPdfRenderer()
    {
        if (OperatingSystem.IsWindows())
        {
            GlobalFontSettings.UseWindowsFontsUnderWindows = true;
        }
    }

    public byte[] Render(CashierSessionReportPdfData report)
    {
        ArgumentNullException.ThrowIfNull(report);

        if (report.SessionId == Guid.Empty)
        {
            throw new ArgumentException("Cashier session ID is required.", nameof(report));
        }

        if (string.IsNullOrWhiteSpace(report.SnapshotHash))
        {
            throw new ArgumentException("Immutable snapshot hash is required.", nameof(report));
        }

        Document document = BuildDocument(report);
        PdfDocumentRenderer renderer = new()
        {
            Document = document
        };

        renderer.RenderDocument();
        renderer.PdfDocument.Info.Title = "Salryn Cashier Session Sales Report";
        renderer.PdfDocument.Info.Subject = "Immutable cashier session close report";
        renderer.PdfDocument.Info.Creator = "Salryn Cafe";
        renderer.PdfDocument.Info.CreationDate = report.CreatedAtUtc.UtcDateTime;
        renderer.PdfDocument.Info.ModificationDate = report.CreatedAtUtc.UtcDateTime;

        using MemoryStream stream = new();
        renderer.PdfDocument.Save(stream, closeStream: false);
        return stream.ToArray();
    }

    private static Document BuildDocument(CashierSessionReportPdfData report)
    {
        Document document = new();
        document.Info.Title = "Salryn Cashier Session Sales Report";
        document.Info.Subject = "Immutable cashier session close report";
        document.Info.Author = "Salryn Cafe";

        Style normal = document.Styles[StyleNames.Normal]!;
        normal.Font.Name = "Arial";
        normal.Font.Size = 9;

        Section section = document.AddSection();
        section.PageSetup.TopMargin = Unit.FromCentimeter(1.4);
        section.PageSetup.BottomMargin = Unit.FromCentimeter(1.4);
        section.PageSetup.LeftMargin = Unit.FromCentimeter(1.5);
        section.PageSetup.RightMargin = Unit.FromCentimeter(1.5);

        Paragraph brand = section.AddParagraph("SALRYN CAFE");
        brand.Format.Font.Size = 10;
        brand.Format.Font.Bold = true;
        brand.Format.Font.Color = Colors.DimGray;

        Paragraph title = section.AddParagraph("Cashier Session Sales Report");
        title.Format.Font.Size = 18;
        title.Format.Font.Bold = true;
        title.Format.SpaceAfter = Unit.FromCentimeter(0.1);

        Paragraph subtitle = section.AddParagraph("Finalized immutable close report");
        subtitle.Format.Font.Size = 9;
        subtitle.Format.Font.Color = Colors.DimGray;
        subtitle.Format.SpaceAfter = Unit.FromCentimeter(0.45);

        AddSectionHeading(section, "Session");
        AddKeyValueTable(section, new[]
        {
            Pair("Session ID", report.SessionId.ToString("D")),
            Pair("Cashier", report.CashierDisplayName),
            Pair("Cashier User ID", report.CashierUserId.ToString("D")),
            Pair("Opened", FormatDate(report.OpenedAtUtc)),
            Pair("Closed", FormatDate(report.ClosedAtUtc)),
            Pair("Close status", report.CloseStatus),
            Pair("Transactions", report.TransactionCount.ToString(CultureInfo.InvariantCulture))
        });

        AddSectionHeading(section, "Sales Summary");
        AddMoneyTable(section, new[]
        {
            Pair("Gross sales", FormatMoney(report.GrossSalesCents)),
            Pair("Discounts", FormatMoney(report.DiscountTotalCents)),
            Pair("Net sales", FormatMoney(report.NetSalesCents)),
            Pair("Cash sales", FormatMoney(report.CashSalesCents)),
            Pair("Non-cash sales", FormatMoney(report.NonCashSalesCents))
        });

        AddSectionHeading(section, "Cash Reconciliation");
        AddMoneyTable(section, new[]
        {
            Pair("Opening cash", FormatMoney(report.OpeningCashCents)),
            Pair("Expected closing cash", FormatMoney(report.ExpectedClosingCashCents)),
            Pair("Declared closing cash", report.DeclaredClosingCashCents.HasValue
                ? FormatMoney(report.DeclaredClosingCashCents.Value)
                : "Not declared"),
            Pair("Variance", FormatVariance(report.VarianceCents))
        });

        if (!string.IsNullOrWhiteSpace(report.CloseNotes))
        {
            AddSectionHeading(section, "Closing Notes");
            Paragraph notes = section.AddParagraph(report.CloseNotes.Trim());
            notes.Format.SpaceAfter = Unit.FromCentimeter(0.25);
        }

        AddSectionHeading(section, "Integrity");
        AddKeyValueTable(section, new[]
        {
            Pair("Snapshot version", report.SnapshotVersion.ToString(CultureInfo.InvariantCulture)),
            Pair("Snapshot SHA-256", report.SnapshotHash),
            Pair("Finalized", FormatDate(report.CreatedAtUtc))
        });

        Paragraph immutable = section.AddParagraph(
            "This report is generated from the finalized cashier-session snapshot. " +
            "The snapshot is not editable or deletable. Corrections must be recorded as separate audited actions.");
        immutable.Format.Font.Size = 8;
        immutable.Format.Font.Color = Colors.DimGray;
        immutable.Format.SpaceBefore = Unit.FromCentimeter(0.4);

        Paragraph footer = section.Footers.Primary.AddParagraph();
        footer.AddText("Salryn Cafe · Cashier Session " + report.SessionId.ToString("D"));
        footer.Format.Font.Size = 7;
        footer.Format.Font.Color = Colors.Gray;
        footer.Format.Alignment = ParagraphAlignment.Center;

        return document;
    }

    private static void AddSectionHeading(Section section, string text)
    {
        Paragraph heading = section.AddParagraph(text);
        heading.Format.Font.Size = 11;
        heading.Format.Font.Bold = true;
        heading.Format.SpaceBefore = Unit.FromCentimeter(0.3);
        heading.Format.SpaceAfter = Unit.FromCentimeter(0.1);
    }

    private static void AddKeyValueTable(
        Section section,
        IEnumerable<KeyValuePair<string, string>> rows)
    {
        Table table = section.AddTable();
        table.Borders.Width = 0.25;
        table.Borders.Color = Colors.LightGray;
        table.AddColumn(Unit.FromCentimeter(5.0));
        table.AddColumn(Unit.FromCentimeter(11.5));

        foreach (KeyValuePair<string, string> item in rows)
        {
            Row row = table.AddRow();
            row.Cells[0].AddParagraph(item.Key);
            row.Cells[0].Format.Font.Bold = true;
            row.Cells[1].AddParagraph(item.Value ?? string.Empty);
        }
    }

    private static void AddMoneyTable(
        Section section,
        IEnumerable<KeyValuePair<string, string>> rows)
    {
        Table table = section.AddTable();
        table.Borders.Width = 0.25;
        table.Borders.Color = Colors.LightGray;
        table.AddColumn(Unit.FromCentimeter(8.0));
        table.AddColumn(Unit.FromCentimeter(8.5));

        foreach (KeyValuePair<string, string> item in rows)
        {
            Row row = table.AddRow();
            row.Cells[0].AddParagraph(item.Key);
            row.Cells[0].Format.Font.Bold = true;
            Paragraph amount = row.Cells[1].AddParagraph(item.Value ?? string.Empty);
            amount.Format.Alignment = ParagraphAlignment.Right;
            amount.Format.Font.Bold = true;
        }
    }

    private static KeyValuePair<string, string> Pair(string key, string value) => new(key, value ?? string.Empty);

    private static string FormatMoney(long cents)
    {
        decimal amount = cents / 100m;
        return "PHP " + amount.ToString("N2", CultureInfo.InvariantCulture);
    }

    private static string FormatVariance(long? cents)
    {
        if (!cents.HasValue || cents.Value == 0)
        {
            return "Balanced · PHP 0.00";
        }

        return cents.Value > 0
            ? "Excess · " + FormatMoney(cents.Value)
            : "Shortage · " + FormatMoney(Math.Abs(cents.Value));
    }

    private static string FormatDate(DateTimeOffset value) =>
        value.ToUniversalTime().ToString("yyyy-MM-dd HH:mm:ss 'UTC'", CultureInfo.InvariantCulture);
}
