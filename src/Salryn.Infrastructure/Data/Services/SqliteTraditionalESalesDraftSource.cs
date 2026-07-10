using System.Globalization;
using System.Text.Json;
using Microsoft.Data.Sqlite;
using Salryn.Core.Common;
using Salryn.Core.Services;

namespace Salryn.Infrastructure.Data.Services;

/// <summary>
/// Reads official EJ rows into traditional eSales draft rows. Immutable snapshot only.
/// </summary>
public sealed class SqliteTraditionalESalesDraftSource : ITraditionalESalesDraftSource
{
    private readonly SqliteConnectionFactory _connectionFactory;

    public SqliteTraditionalESalesDraftSource(SqliteConnectionFactory connectionFactory)
    {
        _connectionFactory = connectionFactory ?? throw new ArgumentNullException(nameof(connectionFactory));
    }

    public Task<Result<IReadOnlyList<TraditionalESalesDraftRow>>> ReadOfficialSalesAsync(
        DateTimeOffset rangeStart,
        DateTimeOffset rangeEnd,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        try
        {
            using SqliteConnection connection = _connectionFactory.CreateConnection();
            connection.Open();
            using SqliteCommand command = connection.CreateCommand();
            command.CommandText = """
                SELECT e.official_document_number, e.created_at, e.document_kind, e.snapshot_payload_json
                FROM bir_electronic_journal_entries e
                WHERE e.created_at >= $start
                  AND e.created_at < $end
                ORDER BY e.created_at ASC, e.official_document_number ASC;
                """;
            command.Parameters.AddWithValue("$start", rangeStart.ToString("O", CultureInfo.InvariantCulture));
            command.Parameters.AddWithValue("$end", rangeEnd.ToString("O", CultureInfo.InvariantCulture));

            using SqliteDataReader reader = command.ExecuteReader();
            List<TraditionalESalesDraftRow> rows = new();
            while (reader.Read())
            {
                cancellationToken.ThrowIfCancellationRequested();
                string docNo = reader.IsDBNull(0) ? string.Empty : reader.GetString(0);
                DateTimeOffset created = DateTimeOffset.Parse(
                    reader.GetString(1),
                    CultureInfo.InvariantCulture,
                    DateTimeStyles.RoundtripKind);
                string kind = reader.IsDBNull(2) ? string.Empty : reader.GetString(2);
                string? payload = reader.IsDBNull(3) ? null : reader.GetString(3);
                rows.Add(MapRow(docNo, created, kind, payload));
            }

            return Task.FromResult(Result<IReadOnlyList<TraditionalESalesDraftRow>>.Success(rows));
        }
        catch (Exception ex) when (ex is SqliteException or FormatException or JsonException)
        {
            return Task.FromResult(Result<IReadOnlyList<TraditionalESalesDraftRow>>.Fail(Error.Unexpected(
                "TraditionalESales.ReadFailed",
                "Failed to read official sales for traditional eSales draft: " + ex.Message)));
        }
    }

    private static TraditionalESalesDraftRow MapRow(
        string docNo,
        DateTimeOffset created,
        string kind,
        string? payloadJson)
    {
        long total = 0;
        long vatable = 0;
        long vat = 0;
        long exempt = 0;
        long zero = 0;
        long sspt = 0;
        long nvExempt = 0;
        string mode = "Unknown";

        if (!string.IsNullOrWhiteSpace(payloadJson))
        {
            try
            {
                using JsonDocument doc = JsonDocument.Parse(payloadJson);
                JsonElement root = doc.RootElement;
                if (root.TryGetProperty("amounts", out JsonElement amounts) &&
                    amounts.TryGetProperty("totalCents", out JsonElement totalEl) &&
                    totalEl.ValueKind == JsonValueKind.Number)
                {
                    total = totalEl.GetInt64();
                }

                if (root.TryGetProperty("taxBuckets", out JsonElement bucketsObj) &&
                    bucketsObj.ValueKind == JsonValueKind.Object)
                {
                    mode = bucketsObj.TryGetProperty("taxpayerMode", out JsonElement modeEl)
                        ? modeEl.GetString() ?? "Unknown"
                        : "Unknown";
                    if (bucketsObj.TryGetProperty("buckets", out JsonElement buckets) &&
                        buckets.ValueKind == JsonValueKind.Array)
                    {
                        foreach (JsonElement b in buckets.EnumerateArray())
                        {
                            string kindName = b.TryGetProperty("kind", out JsonElement k) ? k.GetString() ?? "" : "";
                            long sales = b.TryGetProperty("salesAmountCents", out JsonElement s) && s.ValueKind == JsonValueKind.Number
                                ? s.GetInt64()
                                : 0;
                            long taxAmt = b.TryGetProperty("taxAmountCents", out JsonElement t) && t.ValueKind == JsonValueKind.Number
                                ? t.GetInt64()
                                : 0;
                            switch (kindName)
                            {
                                case "VatableSales":
                                    vatable = sales;
                                    break;
                                case "VatAmount":
                                    vat = taxAmt;
                                    break;
                                case "VatExemptSales":
                                    exempt = sales;
                                    break;
                                case "ZeroRatedSales":
                                    zero = sales;
                                    break;
                                case "SsptSales":
                                case "NonVatSales":
                                    sspt = sales;
                                    break;
                                case "NonVatExemptSales":
                                    nvExempt = sales;
                                    break;
                            }
                        }
                    }
                }
            }
            catch (JsonException)
            {
                // Leave zeros; still emit document row for examiner visibility.
            }
        }

        return new TraditionalESalesDraftRow(
            docNo,
            created,
            kind,
            mode,
            total,
            vatable,
            vat,
            exempt,
            zero,
            sspt,
            nvExempt);
    }
}
