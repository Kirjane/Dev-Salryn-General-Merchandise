namespace Salryn.Api.Local.Contracts;

public sealed record InventoryLocationResponse(
    Guid Id,
    string Code,
    string Name,
    string LocationType);

public sealed record StockInRequest(
    Guid ProductId,
    decimal Quantity,
    string? Reason,
    string? Reference,
    Guid? LocationId = null);

public sealed record StockTransferRequest(
    Guid RequestId,
    Guid ProductId,
    Guid SourceLocationId,
    Guid DestinationLocationId,
    decimal Quantity,
    string Reason);

public sealed record StockAdjustmentRequest(
    Guid ProductId,
    string Direction,
    decimal Quantity,
    string? Reason,
    string? Reference);

public sealed record StockWriteResponse(
    string Code,
    string Message,
    ProductListItemResponse Product,
    string MovementType,
    decimal QuantityChange,
    string ReferenceType,
    string? Reference);
