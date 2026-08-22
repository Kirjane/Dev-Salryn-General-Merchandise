using Salryn.Api.Local.Contracts;
using Salryn.Core.Common;
using Salryn.Core.ReadModels;
using Salryn.Core.Services;
using Salryn.Core.ValueObjects;

namespace Salryn.Api.Local.Services;

public sealed record HostOperatorShiftOperationResult(
    bool Ok,
    string Code,
    string Message,
    HostOperatorShiftResponse? Shift,
    HostOperatorShiftReportResponse? Report = null);

public sealed class HostOperatorShiftApiService
{
    private readonly ICashierSessionService _cashierSessionService;

    public HostOperatorShiftApiService(ICashierSessionService cashierSessionService)
    {
        _cashierSessionService = cashierSessionService
            ?? throw new ArgumentNullException(nameof(cashierSessionService));
    }

    public async Task<HostOperatorShiftOperationResult> OpenShiftAsync(
        Guid userId,
        long openingCashCents,
        CancellationToken cancellationToken = default)
    {
        if (userId == Guid.Empty)
        {
            return new HostOperatorShiftOperationResult(
                false,
                "HostOperator.Shift.InvalidUser",
                "Operator user id is required.",
                null);
        }

        if (openingCashCents < 0)
        {
            return new HostOperatorShiftOperationResult(
                false,
                "HostOperator.Shift.InvalidCash",
                "Opening cash cannot be negative.",
                null);
        }

        Result<CashierSessionReadModel?> openResult = await _cashierSessionService
            .FindOpenSessionByUserIdAsync(userId, cancellationToken)
            .ConfigureAwait(false);

        if (openResult.IsSuccess && openResult.Value is not null)
        {
            return new HostOperatorShiftOperationResult(
                true,
                "HostOperator.Shift.AlreadyOpen",
                "A cashier shift is already open.",
                BuildOpenShiftResponse(openResult.Value));
        }

        Result<CashierSessionReadModel> opened = await _cashierSessionService
            .OpenAsync(
                new OpenCashierSessionRequest(
                    userId,
                    Money.FromCents(openingCashCents),
                    "Host Console shift"),
                cancellationToken)
            .ConfigureAwait(false);

        if (opened.IsFailure)
        {
            return new HostOperatorShiftOperationResult(
                false,
                opened.ErrorDetail.Code,
                opened.ErrorDetail.Message,
                null);
        }

        return new HostOperatorShiftOperationResult(
            true,
            "HostOperator.Shift.Opened",
            "Cashier shift opened.",
            BuildOpenShiftResponse(opened.Value));
    }

    public async Task<HostOperatorShiftOperationResult> ReadShiftAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        if (userId == Guid.Empty)
        {
            return new HostOperatorShiftOperationResult(
                false,
                "HostOperator.Shift.InvalidUser",
                "Operator user id is required.",
                null);
        }

        Result<CashierSessionReadModel?> openResult = await _cashierSessionService
            .FindOpenSessionByUserIdAsync(userId, cancellationToken)
            .ConfigureAwait(false);

        if (openResult.IsFailure)
        {
            return new HostOperatorShiftOperationResult(
                false,
                openResult.ErrorDetail.Code,
                openResult.ErrorDetail.Message,
                null);
        }

        if (openResult.Value is null)
        {
            return new HostOperatorShiftOperationResult(
                true,
                "HostOperator.Shift.None",
                "No open cashier shift.",
                new HostOperatorShiftResponse(
                    "None",
                    null,
                    null,
                    null,
                    "No open cashier shift for this operator."));
        }

        // Blind-close control: expected cash, sales totals, and variance are intentionally
        // absent from every open-shift response. They only exist on the finalized report.
        return new HostOperatorShiftOperationResult(
            true,
            "HostOperator.Shift.Open",
            "Open cashier shift.",
            BuildOpenShiftResponse(openResult.Value));
    }

    public async Task<HostOperatorShiftOperationResult> CloseShiftAsync(
        Guid userId,
        long closingCashCents,
        string? notes,
        CancellationToken cancellationToken = default)
    {
        if (userId == Guid.Empty)
        {
            return new HostOperatorShiftOperationResult(
                false,
                "HostOperator.Shift.InvalidUser",
                "Operator user id is required.",
                null);
        }

        if (closingCashCents < 0)
        {
            return new HostOperatorShiftOperationResult(
                false,
                "HostOperator.Shift.InvalidCash",
                "Closing cash cannot be negative.",
                null);
        }

        Result<CashierSessionReadModel?> openResult = await _cashierSessionService
            .FindOpenSessionByUserIdAsync(userId, cancellationToken)
            .ConfigureAwait(false);

        if (openResult.IsFailure)
        {
            return new HostOperatorShiftOperationResult(
                false,
                openResult.ErrorDetail.Code,
                openResult.ErrorDetail.Message,
                null);
        }

        if (openResult.Value is null)
        {
            return new HostOperatorShiftOperationResult(
                false,
                "HostOperator.Shift.NoneToClose",
                "No open cashier shift to close.",
                null);
        }

        CashierSessionReadModel open = openResult.Value;

        // The cashier-provided declaration is the source of CountedCash.
        // We never substitute ExpectedCash here; doing so would defeat reconciliation.
        Result<CashierSessionReadModel> closed = await _cashierSessionService
            .CloseAsync(
                new CloseCashierSessionRequest(
                    open.Id,
                    userId,
                    Money.FromCents(closingCashCents),
                    string.IsNullOrWhiteSpace(notes) ? "Host Console shift close" : notes.Trim()),
                cancellationToken)
            .ConfigureAwait(false);

        if (closed.IsFailure)
        {
            return new HostOperatorShiftOperationResult(
                false,
                closed.ErrorDetail.Code,
                closed.ErrorDetail.Message,
                null);
        }

        Result<CashierSessionReportReadModel?> reportResult = await _cashierSessionService
            .FindReportBySessionIdAsync(open.Id, cancellationToken)
            .ConfigureAwait(false);

        if (reportResult.IsFailure)
        {
            return new HostOperatorShiftOperationResult(
                false,
                reportResult.ErrorDetail.Code,
                reportResult.ErrorDetail.Message,
                null);
        }

        if (reportResult.Value is null)
        {
            return new HostOperatorShiftOperationResult(
                false,
                "HostOperator.Shift.ReportMissing",
                "Cashier shift closed but the finalized session report could not be read.",
                null);
        }

        HostOperatorShiftReportResponse report = BuildReportResponse(reportResult.Value);

        return new HostOperatorShiftOperationResult(
            true,
            "HostOperator.Shift.Closed",
            "Cashier shift closed and session report finalized.",
            new HostOperatorShiftResponse(
                "Closed",
                open.Id.ToString(),
                open.OpenedAt.ToString("O"),
                open.OpeningCash.Cents,
                "Cashier shift closed."),
            report);
    }

    public async Task<HostOperatorShiftOperationResult> ReadReportAsync(
        Guid userId,
        Guid sessionId,
        CancellationToken cancellationToken = default)
    {
        if (userId == Guid.Empty || sessionId == Guid.Empty)
        {
            return new HostOperatorShiftOperationResult(
                false,
                "HostOperator.Shift.InvalidReportRequest",
                "Operator user id and cashier session id are required.",
                null);
        }

        Result<CashierSessionReportReadModel?> reportResult = await _cashierSessionService
            .FindReportBySessionIdAsync(sessionId, cancellationToken)
            .ConfigureAwait(false);

        if (reportResult.IsFailure)
        {
            return new HostOperatorShiftOperationResult(
                false,
                reportResult.ErrorDetail.Code,
                reportResult.ErrorDetail.Message,
                null);
        }

        if (reportResult.Value is null)
        {
            return new HostOperatorShiftOperationResult(
                false,
                "HostOperator.Shift.ReportNotFound",
                "Finalized cashier session report was not found.",
                null);
        }

        if (reportResult.Value.CashierUserId != userId)
        {
            return new HostOperatorShiftOperationResult(
                false,
                "HostOperator.Shift.ReportForbidden",
                "This cashier session report belongs to another operator.",
                null);
        }

        return new HostOperatorShiftOperationResult(
            true,
            "HostOperator.Shift.Report",
            "Finalized cashier session report.",
            null,
            BuildReportResponse(reportResult.Value));
    }

    private static HostOperatorShiftResponse BuildOpenShiftResponse(CashierSessionReadModel session) =>
        new(
            "Open",
            session.Id.ToString(),
            session.OpenedAt.ToString("O"),
            session.OpeningCash.Cents,
            "Open cashier shift. Closing declaration is required before reconciliation totals are revealed.");

    private static HostOperatorShiftReportResponse BuildReportResponse(CashierSessionReportReadModel report) =>
        new(
            report.SessionId.ToString("D"),
            report.CashierUserId.ToString("D"),
            report.CashierDisplayName,
            report.OpenedAtUtc.ToString("O"),
            report.ClosedAtUtc.ToString("O"),
            report.OpeningCash.Cents,
            report.GrossSales.Cents,
            report.DiscountTotal.Cents,
            report.NetSales.Cents,
            report.CashSales.Cents,
            report.NonCashSales.Cents,
            report.TransactionCount,
            report.ExpectedClosingCash.Cents,
            report.DeclaredClosingCash?.Cents,
            report.Variance?.Cents,
            report.CloseStatus.ToString(),
            report.CloseNotes,
            report.SnapshotVersion,
            report.SnapshotHash,
            report.CreatedAtUtc.ToString("O"));
}
