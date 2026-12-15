using Salryn.Api.Local.Auth;
using Salryn.Api.Local.Contracts;
using Salryn.Api.Local.Services;
using Salryn.Core.Common;
using Salryn.Composition.Local;

namespace Salryn.Api.Local;

internal static class LocalFastAddProductEndpoints
{
    public static WebApplication MapLocalFastAddProductEndpoints(this WebApplication app)
    {
        app.MapGet("/api/products/fast-add/locations", (
            HttpContext httpContext,
            LocalApiSessionService sessions,
            SalrynLocalComposition composition) =>
        {
            if (RequireFastAddPermissions(
                    httpContext, sessions) is IResult unauthorized)
                return unauthorized;

            bool allowOtherLocations =
                LocalApiPermissionGuards.RequirePermission(
                    httpContext, sessions,
                    LocalApiPermissions.InventoryAdjust) is null &&
                LocalApiPermissionGuards.RequirePermission(
                    httpContext, sessions,
                    LocalApiPermissions.InventoryView) is null;

            using var connection =
                composition.ConnectionFactory.CreateConnection();

            connection.Open();

            using var command = connection.CreateCommand();

            command.CommandText = """
                SELECT id, code, name, location_type
                FROM inventory_locations
                WHERE is_active = 1
                  AND location_type = 'SellableStorage'
                  AND ($allowOther = 1 OR code = 'MAIN-STORE')
                ORDER BY code;
                """;

            command.Parameters.AddWithValue(
                "$allowOther", allowOtherLocations ? 1 : 0);

            var locations = new List<InventoryLocationResponse>();

            using var reader = command.ExecuteReader();

            while (reader.Read())
            {
                locations.Add(new InventoryLocationResponse(
                    Guid.Parse(reader.GetString(0)),
                    reader.GetString(1),
                    reader.GetString(2),
                    reader.GetString(3)));
            }

            return Results.Ok(locations);
        });

        app.MapPost("/api/products/fast-add", async (
            FastAddProductRequest request,
            HttpContext httpContext,
            LocalApiSessionService sessions,
            FastAddProductApiService service,
            CancellationToken cancellationToken) =>
        {
            if (RequireFastAddPermissions(httpContext, sessions) is IResult unauthorized)
            {
                return unauthorized;
            }

            string? sessionId = httpContext.Request.Cookies[LocalApiSessionService.SessionCookieName];
            LocalApiSession? session = sessions.GetRequiredSession(sessionId);
            if (session is null)
            {
                return Results.Json(
                    new { code = "Auth.AuthenticationRequired", error = "Authentication is required." },
                    statusCode: StatusCodes.Status401Unauthorized);
            }

            Result<FastAddProductResponse> result = await service
                .FastAddAsync(request, session, cancellationToken)
                .ConfigureAwait(false);

            return result.IsSuccess
                ? Results.Ok(result.Value)
                : ToFastAddErrorResult(result.ErrorDetail);
        });

        return app.MapLocalInventoryManagementEndpoints();
    }

    private static IResult? RequireFastAddPermissions(
        HttpContext httpContext,
        LocalApiSessionService sessions)
    {
        return LocalApiPermissionGuards.RequirePermission(
                   httpContext,
                   sessions,
                   LocalApiPermissions.SalesCreate) ??
               LocalApiPermissionGuards.RequirePermission(
                   httpContext,
                   sessions,
                   LocalApiPermissions.ProductsView) ??
               LocalApiPermissionGuards.RequirePermission(
                   httpContext,
                   sessions,
                   LocalApiPermissions.ProductsFastAdd);
    }

    private static IResult ToFastAddErrorResult(Error error)
    {
        int statusCode = error.Type switch
        {
            ErrorType.Validation => StatusCodes.Status400BadRequest,
            ErrorType.NotFound => StatusCodes.Status404NotFound,
            ErrorType.Conflict => StatusCodes.Status409Conflict,
            ErrorType.Unauthorized => StatusCodes.Status401Unauthorized,
            ErrorType.Forbidden => StatusCodes.Status403Forbidden,
            _ => StatusCodes.Status500InternalServerError
        };

        return Results.Json(
            new { code = error.Code, error = error.Message },
            statusCode: statusCode);
    }
}
