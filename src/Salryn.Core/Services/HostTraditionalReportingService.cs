using System.Globalization;
using System.Text;
using Salryn.Core.Common;
using Salryn.Core.Official;
using Salryn.Core.Services.InvoiceOutput;

namespace Salryn.Core.Services;

public sealed record TraditionalESalesDraftRow(
    string OfficialDocumentNumber,
    DateTimeOffset TransactionDateTime,
    string DocumentKind,
    string TaxpayerMode,
    long TotalCents,
    long VatableSalesCents,
    long VatAmountCents,
    long VatExemptSalesCents,
    long ZeroRatedSalesCents,
    long SsptSalesCents,
    long NonVatExemptSalesCents);

public sealed record TraditionalESalesDraftExport(
    string SchemaCode,
    string SchemaNote,
    DateTimeOffset RangeStart,
    DateTimeOffset RangeEnd,
    IReadOnlyList<TraditionalESalesDraftRow> Rows,
    string CsvUtf8,
    string ContentSha256,
    bool BirAuthoritativeSchemaConfirmed,
    string Summary);

public sealed record TraditionalGrandTotalSnapshot(
    long OfficialDocumentCount,
    long AccumulatedGrandTotalCents,
    bool ResetCounterImplemented,
    string Summary);

public sealed record TraditionalEjPlainTextExport(
    DateTimeOffset RangeStart,
    DateTimeOffset RangeEnd,
    int EntryCount,
    string PlainTextUtf8,
    string ContentSha256,
    string Summary);

public sealed record TraditionalReportingStatus(
    bool ProductionActivationEnabled,
    bool LiveOfficialPostingAllowed,
    bool XReadingEnginePresent,
    bool ZReadingEnginePresent,
    bool EjExportImplemented,
    bool TraditionalESalesDraftImplemented,
    bool BirESalesSchemaConfirmed,
    bool GrandTotalResetImplemented,
    string Summary,
    IReadOnlyList<string> Notes);

public interface ITraditionalESalesDraftSource
{
    Task<Result<IReadOnlyList<TraditionalESalesDraftRow>>> ReadOfficialSalesAsync(
        DateTimeOffset rangeStart,
        DateTimeOffset rangeEnd,
        CancellationToken cancellationToken = default);
}

public interface IHostTraditionalReportingService
{
    Result<TraditionalReportingStatus> GetStatus();

    Task<Result<TraditionalESalesDraftExport>> ExportTraditionalESalesDraftAsync(
        DateTimeOffset rangeStart,
        DateTimeOffset rangeEnd,
        CancellationToken cancellationToken = default);

    Task<Result<TraditionalGrandTotalSnapshot>> GetGrandTotalSnapshotAsync(
        CancellationToken cancellationToken = default);

    Task<Result<TraditionalEjPlainTextExport>> ExportEjPlainTextAsync(
        DateTimeOffset rangeStart,
        DateTimeOffset rangeEnd,
        CancellationToken cancellationToken = default);
}

/// <summary>
/// Host traditional CRM/POS reporting facade. Engineering draft exports only.
/// Does not submit eSales to BIR and does not invent the official transmission schema.
/// </summary>
public sealed class HostTraditionalReportingService : IHostTraditionalReportingService
{
    public const string ESalesDraftSchemaCode = "SALRYN_TRAD_ESALES_DRAFT_V1";

    public const string ESalesSchemaBoundaryNote =
        "Internal traditional monthly sales draft for engineering/demo. BIR authoritative eSales transmission schema is not confirmed as productized; do not treat this file as a submitted BIR eSales package.";

    private readonly ITraditionalESalesDraftSource? _source;

    public HostTraditionalReportingService(ITraditionalESalesDraftSource? source = null)
    {
        _source = source;
    }

    public Result<TraditionalReportingStatus> GetStatus()
    {
        return Result<TraditionalReportingStatus>.Success(new TraditionalReportingStatus(
            ProductionActivationEnabled: ProductionOfficialPostingActivation.IsEnabled,
            LiveOfficialPostingAllowed: false,
            XReadingEnginePresent: true,
            ZReadingEnginePresent: true,
            EjExportImplemented: _source is not null,
            TraditionalESalesDraftImplemented: _source is not null,
            BirESalesSchemaConfirmed: false,
            GrandTotalResetImplemented: false,
            Summary: "Traditional reporting facade: internal eSales draft + EJ plain-text + grand-total read. BIR eSales schema not confirmed. Activation OFF.",
            Notes: new[]
            {
                ESalesSchemaBoundaryNote,
                "Grand-total reset is intentionally not implemented without source-backed design.",
                "X/Z engines exist; production legal Z output is not claimed as accredited.",
                OfficialSafetyConstants.LivePostingBlocked,
                ProductionOfficialPostingActivation.NotAComplianceClaimNote
            }));
    }

    public async Task<Result<TraditionalESalesDraftExport>> ExportTraditionalESalesDraftAsync(
        DateTimeOffset rangeStart,
        DateTimeOffset rangeEnd,
        CancellationToken cancellationToken = default)
    {
        if (rangeEnd <= rangeStart)
        {
            return Result<TraditionalESalesDraftExport>.Fail(Error.Validation(
                "TraditionalReporting.InvalidRange",
                "Range end must be after range start."));
        }

        if (_source is null)
        {
            return Result<TraditionalESalesDraftExport>.Fail(Error.Forbidden(
                "TraditionalReporting.SourceNotComposed",
                "Traditional eSales draft source is not composed."));
        }

        Result<IReadOnlyList<TraditionalESalesDraftRow>> rows =
            await _source.ReadOfficialSalesAsync(rangeStart, rangeEnd, cancellationToken).ConfigureAwait(false);
        if (rows.IsFailure)
        {
            return Result<TraditionalESalesDraftExport>.Fail(rows.ErrorDetail);
        }

        string csv = BuildCsv(rows.Value);
        string hash = OfficialInvoiceSnapshotParser.ComputeSha256Hex(csv);

        return Result<TraditionalESalesDraftExport>.Success(new TraditionalESalesDraftExport(
            SchemaCode: ESalesDraftSchemaCode,
            SchemaNote: ESalesSchemaBoundaryNote,
            RangeStart: rangeStart,
            RangeEnd: rangeEnd,
            Rows: rows.Value,
            CsvUtf8: csv,
            ContentSha256: hash,
            BirAuthoritativeSchemaConfirmed: false,
            Summary: "Internal traditional eSales draft export generated. Not a BIR submission."));
    }

    public async Task<Result<TraditionalGrandTotalSnapshot>> GetGrandTotalSnapshotAsync(
        CancellationToken cancellationToken = default)
    {
        if (_source is null)
        {
            return Result<TraditionalGrandTotalSnapshot>.Fail(Error.Forbidden(
                "TraditionalReporting.SourceNotComposed",
                "Traditional reporting source is not composed."));
        }

        Result<IReadOnlyList<TraditionalESalesDraftRow>> rows = await _source.ReadOfficialSalesAsync(
            new DateTimeOffset(2000, 1, 1, 0, 0, 0, TimeSpan.Zero),
            DateTimeOffset.UtcNow.AddDays(1),
            cancellationToken).ConfigureAwait(false);

        if (rows.IsFailure)
        {
            return Result<TraditionalGrandTotalSnapshot>.Fail(rows.ErrorDetail);
        }

        long total = 0;
        foreach (TraditionalESalesDraftRow row in rows.Value)
        {
            total = checked(total + row.TotalCents);
        }

        return Result<TraditionalGrandTotalSnapshot>.Success(new TraditionalGrandTotalSnapshot(
            OfficialDocumentCount: rows.Value.Count,
            AccumulatedGrandTotalCents: total,
            ResetCounterImplemented: false,
            Summary: "Accumulated grand total from official EJ-backed draft rows. Reset counter not implemented."));
    }

    public async Task<Result<TraditionalEjPlainTextExport>> ExportEjPlainTextAsync(
        DateTimeOffset rangeStart,
        DateTimeOffset rangeEnd,
        CancellationToken cancellationToken = default)
    {
        if (rangeEnd <= rangeStart)
        {
            return Result<TraditionalEjPlainTextExport>.Fail(Error.Validation(
                "TraditionalReporting.InvalidRange",
                "Range end must be after range start."));
        }

        if (_source is null)
        {
            return Result<TraditionalEjPlainTextExport>.Fail(Error.Forbidden(
                "TraditionalReporting.SourceNotComposed",
                "Traditional reporting source is not composed."));
        }

        Result<IReadOnlyList<TraditionalESalesDraftRow>> rows =
            await _source.ReadOfficialSalesAsync(rangeStart, rangeEnd, cancellationToken).ConfigureAwait(false);
        if (rows.IsFailure)
        {
            return Result<TraditionalEjPlainTextExport>.Fail(rows.ErrorDetail);
        }

        StringBuilder sb = new();
        sb.AppendLine("SALRYN_TRAD_EJ_PLAINTEXT_V1");
        sb.AppendLine("Engineering examiner-readable listing from immutable EJ snapshots.");
        sb.AppendLine("Not a BIR-accredited export package claim.");
        sb.Append("RangeStart=").Append(rangeStart.ToUniversalTime().ToString("O", CultureInfo.InvariantCulture)).AppendLine();
        sb.Append("RangeEnd=").Append(rangeEnd.ToUniversalTime().ToString("O", CultureInfo.InvariantCulture)).AppendLine();
        sb.Append("EntryCount=").Append(rows.Value.Count.ToString(CultureInfo.InvariantCulture)).AppendLine();
        sb.AppendLine("---");
        foreach (TraditionalESalesDraftRow row in rows.Value)
        {
            sb.Append(row.OfficialDocumentNumber).Append('\t');
            sb.Append(row.TransactionDateTime.ToUniversalTime().ToString("O", CultureInfo.InvariantCulture)).Append('\t');
            sb.Append(row.DocumentKind).Append('\t');
            sb.Append(row.TaxpayerMode).Append('\t');
            sb.Append(row.TotalCents.ToString(CultureInfo.InvariantCulture));
            sb.AppendLine();
        }

        string text = sb.ToString().Replace("\r\n", "\n", StringComparison.Ordinal);
        return Result<TraditionalEjPlainTextExport>.Success(new TraditionalEjPlainTextExport(
            rangeStart,
            rangeEnd,
            rows.Value.Count,
            text,
            OfficialInvoiceSnapshotParser.ComputeSha256Hex(text),
            "Plain-text EJ listing from official snapshots. Engineering only."));
    }

    private static string BuildCsv(IReadOnlyList<TraditionalESalesDraftRow> rows)
    {
        StringBuilder sb = new();
        sb.AppendLine("official_document_number,transaction_datetime_utc,document_kind,taxpayer_mode,total_cents,vatable_sales_cents,vat_amount_cents,vat_exempt_sales_cents,zero_rated_sales_cents,sspt_sales_cents,nonvat_exempt_sales_cents");
        foreach (TraditionalESalesDraftRow row in rows)
        {
            sb.Append(Escape(row.OfficialDocumentNumber)).Append(',');
            sb.Append(row.TransactionDateTime.ToUniversalTime().ToString("O", CultureInfo.InvariantCulture)).Append(',');
            sb.Append(Escape(row.DocumentKind)).Append(',');
            sb.Append(Escape(row.TaxpayerMode)).Append(',');
            sb.Append(row.TotalCents.ToString(CultureInfo.InvariantCulture)).Append(',');
            sb.Append(row.VatableSalesCents.ToString(CultureInfo.InvariantCulture)).Append(',');
            sb.Append(row.VatAmountCents.ToString(CultureInfo.InvariantCulture)).Append(',');
            sb.Append(row.VatExemptSalesCents.ToString(CultureInfo.InvariantCulture)).Append(',');
            sb.Append(row.ZeroRatedSalesCents.ToString(CultureInfo.InvariantCulture)).Append(',');
            sb.Append(row.SsptSalesCents.ToString(CultureInfo.InvariantCulture)).Append(',');
            sb.Append(row.NonVatExemptSalesCents.ToString(CultureInfo.InvariantCulture));
            sb.Append('\n');
        }

        return sb.ToString().Replace("\r\n", "\n", StringComparison.Ordinal);
    }

    private static string Escape(string value)
    {
        if (value.Contains('"') || value.Contains(',') || value.Contains('\n'))
        {
            return "\"" + value.Replace("\"", "\"\"", StringComparison.Ordinal) + "\"";
        }

        return value;
    }
}
