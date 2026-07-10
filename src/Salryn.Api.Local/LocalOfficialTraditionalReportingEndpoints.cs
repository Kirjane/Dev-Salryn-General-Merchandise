using Salryn.Api.Local.Auth;
using Salryn.Core.Common;
using Salryn.Core.Services;
using Salryn.Infrastructure.Data;
using Salryn.Infrastructure.Data.Services;

namespace Salryn.Api.Local;

/// <summary>
/// Host-local traditional reporting: eSales draft, EJ plain-text, grand total read.
/// BIR eSales transmission schema remains unconfirmed. Engineering only.
/// </summary>
public static class LocalOfficialTraditionalReportingEndpoints
{
    public static void MapLocalOfficialTraditionalReportingEndpoints(
        this WebApplication app,
        SqliteConnectionFactory connectionFactory)
    {
        app.MapGet("/api/official/traditional-reporting/status", (
            HttpContext httpContext,
            LocalApiSessionService sessions) =>
        {
            if (LocalApiLocalAccessGuard.RequireLoopbackOperatorRequest(httpContext) is IResult localOnly)
            {
                return localOnly;
            }

            if (ApiAuthExtensions.RequireAuthenticatedSession(httpContext, sessions) is IResult unauthorized)
            {
                return unauthorized;
            }

            IHostTraditionalReportingService service = Compose(connectionFactory);
            return Results.Json(service.GetStatus().Value);
        });

        app.MapGet("/api/official/traditional-reporting/grand-total", async (
            HttpContext httpContext,
            LocalApiSessionService sessions,
            CancellationToken cancellationToken) =>
        {
            if (LocalApiLocalAccessGuard.RequireLoopbackOperatorRequest(httpContext) is IResult localOnly)
            {
                return localOnly;
            }

            if (ApiAuthExtensions.RequireAuthenticatedSession(httpContext, sessions) is IResult unauthorized)
            {
                return unauthorized;
            }

            IHostTraditionalReportingService service = Compose(connectionFactory);
            Result<TraditionalGrandTotalSnapshot> result =
                await service.GetGrandTotalSnapshotAsync(cancellationToken).ConfigureAwait(false);
            if (result.IsFailure)
            {
                return Results.Json(
                    new { code = result.ErrorDetail.Code, message = result.ErrorDetail.Message },
                    statusCode: StatusCodes.Status400BadRequest);
            }

            return Results.Json(result.Value);
        });

        app.MapPost("/api/official/traditional-reporting/esales-draft", async (
            ESalesDraftApiRequest body,
            HttpContext httpContext,
            LocalApiSessionService sessions,
            CancellationToken cancellationToken) =>
        {
            if (LocalApiLocalAccessGuard.RequireLoopbackOperatorRequest(httpContext) is IResult localOnly)
            {
                return localOnly;
            }

            if (ApiAuthExtensions.RequireAuthenticatedSession(httpContext, sessions) is IResult unauthorized)
            {
                return unauthorized;
            }

            if (!DateTimeOffset.TryParse(body.RangeStart, out DateTimeOffset start) ||
                !DateTimeOffset.TryParse(body.RangeEnd, out DateTimeOffset end))
            {
                return Results.Json(
                    new { code = "TraditionalReporting.InvalidRange", message = "RangeStart/RangeEnd required (ISO-8601)." },
                    statusCode: StatusCodes.Status400BadRequest);
            }

            IHostTraditionalReportingService service = Compose(connectionFactory);
            Result<TraditionalESalesDraftExport> result =
                await service.ExportTraditionalESalesDraftAsync(start, end, cancellationToken).ConfigureAwait(false);
            if (result.IsFailure)
            {
                return Results.Json(
                    new { code = result.ErrorDetail.Code, message = result.ErrorDetail.Message },
                    statusCode: StatusCodes.Status400BadRequest);
            }

            TraditionalESalesDraftExport export = result.Value;
            return Results.Json(new
            {
                schemaCode = export.SchemaCode,
                schemaNote = export.SchemaNote,
                rangeStart = export.RangeStart,
                rangeEnd = export.RangeEnd,
                rowCount = export.Rows.Count,
                contentSha256 = export.ContentSha256,
                birAuthoritativeSchemaConfirmed = export.BirAuthoritativeSchemaConfirmed,
                summary = export.Summary,
                csvUtf8 = export.CsvUtf8
            });
        });

        app.MapPost("/api/official/traditional-reporting/ej-plaintext", async (
            ESalesDraftApiRequest body,
            HttpContext httpContext,
            LocalApiSessionService sessions,
            CancellationToken cancellationToken) =>
        {
            if (LocalApiLocalAccessGuard.RequireLoopbackOperatorRequest(httpContext) is IResult localOnly)
            {
                return localOnly;
            }

            if (ApiAuthExtensions.RequireAuthenticatedSession(httpContext, sessions) is IResult unauthorized)
            {
                return unauthorized;
            }

            if (!DateTimeOffset.TryParse(body.RangeStart, out DateTimeOffset start) ||
                !DateTimeOffset.TryParse(body.RangeEnd, out DateTimeOffset end))
            {
                return Results.Json(
                    new { code = "TraditionalReporting.InvalidRange", message = "RangeStart/RangeEnd required (ISO-8601)." },
                    statusCode: StatusCodes.Status400BadRequest);
            }

            IHostTraditionalReportingService service = Compose(connectionFactory);
            Result<TraditionalEjPlainTextExport> result =
                await service.ExportEjPlainTextAsync(start, end, cancellationToken).ConfigureAwait(false);
            if (result.IsFailure)
            {
                return Results.Json(
                    new { code = result.ErrorDetail.Code, message = result.ErrorDetail.Message },
                    statusCode: StatusCodes.Status400BadRequest);
            }

            TraditionalEjPlainTextExport export = result.Value;
            return Results.Json(new
            {
                rangeStart = export.RangeStart,
                rangeEnd = export.RangeEnd,
                entryCount = export.EntryCount,
                contentSha256 = export.ContentSha256,
                summary = export.Summary,
                plainTextUtf8 = export.PlainTextUtf8
            });
        });
    }

    private static IHostTraditionalReportingService Compose(SqliteConnectionFactory connectionFactory) =>
        new HostTraditionalReportingService(new SqliteTraditionalESalesDraftSource(connectionFactory));

    public sealed record ESalesDraftApiRequest(string? RangeStart, string? RangeEnd);
}
