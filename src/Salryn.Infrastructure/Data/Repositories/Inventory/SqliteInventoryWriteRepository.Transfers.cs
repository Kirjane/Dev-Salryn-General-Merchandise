using Microsoft.Data.Sqlite;
using Salryn.Core.Common;
using Salryn.Core.ValueObjects;

namespace Salryn.Infrastructure.Data.Repositories.Inventory;

public sealed partial class SqliteInventoryWriteRepository
{
    public Task<Result> TransferStockAsync(
        Guid requestId,
        Guid productId,
        Guid sourceLocationId,
        Guid destinationLocationId,
        Quantity quantity,
        Guid actorUserId,
        string reason,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        return Task.FromResult(Execute());

        Result Execute()
        {
            string normalizedReason = (reason ?? "").Trim();
            long amount = quantity.ValueX1000;

            if (requestId == Guid.Empty ||
                productId == Guid.Empty ||
                actorUserId == Guid.Empty ||
                sourceLocationId == Guid.Empty ||
                destinationLocationId == Guid.Empty ||
                sourceLocationId == destinationLocationId ||
                amount <= 0 ||
                normalizedReason.Length == 0)
                return Result.Fail(Error.Validation(
                    "Inventory.InvalidTransfer",
                    "Valid product, locations, quantity and reason are required."));

            try
            {
                using var connection = CreateOpenConnection();
                using var transaction = connection.BeginTransaction();

                SqliteCommand Command(
                    string sql,
                    params (string Name, object Value)[] parameters)
                {
                    var cmd = connection.CreateCommand();
                    cmd.Transaction = transaction;
                    cmd.CommandText = sql;

                    foreach (var parameter in parameters)
                        cmd.Parameters.AddWithValue(
                            parameter.Name, parameter.Value);

                    return cmd;
                }

                long Scalar(
                    string sql,
                    params (string Name, object Value)[] parameters)
                {
                    using var cmd = Command(sql, parameters);
                    return Convert.ToInt64(cmd.ExecuteScalar());
                }

                string product = productId.ToString("D");
                string source = sourceLocationId.ToString("D");
                string destination = destinationLocationId.ToString("D");
                string actor = actorUserId.ToString("D");
                string request = requestId.ToString("D");
                string now = DateTimeOffset.UtcNow.ToString("O");

                // A successful request may be replayed without
                // applying the inventory movement twice.
                using (var replay = Command("""
                    SELECT product_id, source_location_id,
                           destination_location_id, quantity_x1000,
                           actor_user_id, reason
                    FROM stock_transfers WHERE id = $id;
                    """, ("$id", request)))
                using (var reader = replay.ExecuteReader())
                {
                    if (reader.Read())
                    {
                        bool same =
                            reader.GetString(0) == product &&
                            reader.GetString(1) == source &&
                            reader.GetString(2) == destination &&
                            reader.GetInt64(3) == amount &&
                            reader.GetString(4) == actor &&
                            reader.GetString(5) == normalizedReason;

                        return same
                            ? Result.Success()
                            : Result.Fail(Error.Conflict(
                                "Inventory.TransferRequestConflict",
                                "Request ID already belongs to a different transfer."));
                    }
                }

                var state = GetProductStockState(
                    connection, transaction, productId);

                if (state is null || !state.IsActive || !state.TrackStock)
                    return Result.Fail(Error.Validation(
                        "Inventory.InvalidTransferProduct",
                        "An active stock-tracked product is required."));

                if (!state.UnitAllowsDecimalQuantity &&
                    amount % 1000 != 0)
                    return Result.Fail(Error.Validation(
                        "Inventory.FractionalQuantityNotAllowed",
                        "The product requires whole-number quantities."));

                long validLocations = Scalar("""
                    SELECT COUNT(*) FROM inventory_locations
                    WHERE id IN ($source, $destination)
                      AND is_active = 1
                      AND location_type = 'SellableStorage';
                    """,
                    ("$source", source),
                    ("$destination", destination));

                if (validLocations != 2)
                    return Result.Fail(Error.Validation(
                        "Inventory.InvalidTransferLocation",
                        "Both locations must be active sellable storage."));

                long AvailableTotal() => Scalar("""
                    SELECT COALESCE(SUM(quantity_x1000), 0)
                    FROM product_stock_buckets
                    WHERE product_id = $product
                      AND bucket_status = 'Available';
                    """, ("$product", product));

                if (AvailableTotal() != state.StockOnHandX1000 ||
                    Scalar("""
                        SELECT COUNT(*) FROM product_stock_buckets
                        WHERE product_id = $product
                          AND quantity_x1000 < 0;
                        """, ("$product", product)) != 0)
                    return Result.Fail(Error.Conflict(
                        "Inventory.StockLocationMismatch",
                        "Reconcile existing stock before transferring."));

                long Bucket(string location) => Scalar("""
                    SELECT COALESCE(SUM(quantity_x1000), 0)
                    FROM product_stock_buckets
                    WHERE product_id = $product
                      AND location_id = $location
                      AND bucket_status = 'Available';
                    """,
                    ("$product", product),
                    ("$location", location));

                long sourceBefore = Bucket(source);
                long destinationBefore = Bucket(destination);

                if (sourceBefore < amount)
                    return Result.Fail(Error.Conflict(
                        "Inventory.InsufficientSourceStock",
                        "The source location has insufficient available stock."));

                long sourceAfter = checked(sourceBefore - amount);
                long destinationAfter = checked(destinationBefore + amount);

                using (var debit = Command("""
                    UPDATE product_stock_buckets
                    SET quantity_x1000 = $after, updated_at = $now
                    WHERE product_id = $product
                      AND location_id = $location
                      AND bucket_status = 'Available'
                      AND quantity_x1000 = $before;
                    """,
                    ("$after", sourceAfter),
                    ("$before", sourceBefore),
                    ("$now", now),
                    ("$product", product),
                    ("$location", source)))
                {
                    if (debit.ExecuteNonQuery() != 1)
                        throw new InvalidOperationException(
                            "Source stock changed unexpectedly.");
                }

                using (var credit = Command("""
                    INSERT INTO product_stock_buckets
                        (id, product_id, location_id, bucket_status,
                         quantity_x1000, updated_at)
                    VALUES
                        ($id, $product, $location, 'Available',
                         $after, $now)
                    ON CONFLICT(product_id, location_id, bucket_status)
                    DO UPDATE SET quantity_x1000 = excluded.quantity_x1000,
                                  updated_at = excluded.updated_at;
                    """,
                    ("$id", Guid.NewGuid().ToString("D")),
                    ("$product", product),
                    ("$location", destination),
                    ("$after", destinationAfter),
                    ("$now", now)))
                {
                    credit.ExecuteNonQuery();
                }

                if (AvailableTotal() != state.StockOnHandX1000 ||
                    Bucket(source) != sourceAfter ||
                    Bucket(destination) != destinationAfter)
                    return Result.Fail(Error.Conflict(
                        "Inventory.TransferConservationFailed",
                        "Transfer balances do not reconcile."));

                using (var audit = Command("""
                    INSERT INTO stock_transfers (
                        id, product_id, source_location_id,
                        destination_location_id, quantity_x1000,
                        source_before_x1000, source_after_x1000,
                        destination_before_x1000, destination_after_x1000,
                        actor_user_id, reason, created_at)
                    VALUES (
                        $id, $product, $source, $destination, $quantity,
                        $sourceBefore, $sourceAfter,
                        $destinationBefore, $destinationAfter,
                        $actor, $reason, $now);
                    """,
                    ("$id", request),
                    ("$product", product),
                    ("$source", source),
                    ("$destination", destination),
                    ("$quantity", amount),
                    ("$sourceBefore", sourceBefore),
                    ("$sourceAfter", sourceAfter),
                    ("$destinationBefore", destinationBefore),
                    ("$destinationAfter", destinationAfter),
                    ("$actor", actor),
                    ("$reason", normalizedReason),
                    ("$now", now)))
                {
                    audit.ExecuteNonQuery();
                }

                cancellationToken.ThrowIfCancellationRequested();

                transaction.Commit();
                return Result.Success();
            }
            catch (Exception ex) when (
                ex is SqliteException or
                InvalidOperationException or OverflowException)
            {
                return Unexpected("Inventory.TransferFailed", ex);
            }
        }
    }
}
