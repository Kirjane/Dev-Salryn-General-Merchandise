namespace Salryn.Api.Local.Contracts;

public sealed record HostOperatorShiftOpenRequest(long OpeningCashCents);

/// <summary>
/// Cashier declaration submitted before any expected cash, gross sales, or variance is revealed.
/// </summary>
public sealed record HostOperatorShiftCloseRequest(
    long ClosingCashCents,
    string? Notes = null);

public sealed record HostOperatorShiftResponse(
    string ShiftState,
    string? ShiftId,
    string? OpenedAtUtc,
    long? OpeningCashCents,
    string Message);

public sealed record HostOperatorShiftReportResponse(
    string ShiftId,
    string CashierUserId,
    string CashierDisplayName,
    string OpenedAtUtc,
    string ClosedAtUtc,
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
    string CreatedAtUtc);
