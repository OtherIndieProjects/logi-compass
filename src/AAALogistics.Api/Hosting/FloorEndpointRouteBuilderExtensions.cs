using System.Security.Claims;
using AAALogistics.Application.Authentication;
using AAALogistics.Application.Logistics;
using AAALogistics.Domain.Security;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace AAALogistics.Api.Hosting;

internal static class FloorEndpointRouteBuilderExtensions
{
    public static RouteGroupBuilder MapFloorEndpoints(this RouteGroupBuilder endpoints)
    {
        endpoints.MapPost(
                "/floor/presence",
                async (
                    FloorPresenceRequest request,
                    ClaimsPrincipal principal,
                    IFloorService service,
                    CancellationToken cancellationToken) =>
                {
                    if (!TryUser(principal, out var userId))
                    {
                        return Unauthorized();
                    }

                    try
                    {
                        await service.HeartbeatAsync(
                            userId,
                            request.Department,
                            request.ClientApp ?? "operarios",
                            request.PlantId,
                            cancellationToken);
                        return Results.NoContent();
                    }
                    catch (LogisticsException exception)
                    {
                        return Map(exception);
                    }
                })
            .RequireAuthorization(AppPermissions.ChatPost);

        endpoints.MapGet(
                "/floor/presence",
                async (
                    ClaimsPrincipal principal,
                    IFloorService service,
                    CancellationToken cancellationToken) =>
                {
                    if (!TryUser(principal, out var userId))
                    {
                        return Unauthorized();
                    }

                    var rows = await service.ListPresenceAsync(userId, cancellationToken);
                    return Results.Ok(rows);
                })
            .RequireAuthorization(AppPermissions.ChatRead);

        endpoints.MapPost(
                "/floor/production-confirmations",
                async (
                    ConfirmProductionRequest request,
                    IFloorService service,
                    CancellationToken cancellationToken) =>
                {
                    try
                    {
                        var id = await service.ConfirmProductionAsync(
                            new ConfirmProductionCommand(
                                request.IdempotencyKey,
                                request.ProductionOrderId,
                                request.GoodQuantity,
                                request.ScrapQuantity,
                                request.LotCode,
                                request.Expiry,
                                request.ProductionDate,
                                request.BestBefore,
                                request.OutputLocationId,
                                request.ComponentLocationId,
                                request.ComponentLotCode,
                                request.SetupMinutes,
                                request.RunMinutes),
                            cancellationToken);
                        return Results.Json(new { id }, statusCode: StatusCodes.Status201Created);
                    }
                    catch (LogisticsException exception)
                    {
                        return Map(exception);
                    }
                })
            .RequireAuthorization(AppPermissions.ProductionComplete);

        endpoints.MapPost(
                "/floor/inspection-results",
                async (
                    InspectionResultRequest request,
                    IFloorService service,
                    CancellationToken cancellationToken) =>
                {
                    var id = await service.RecordInspectionAsync(
                        new RecordInspectionCommand(
                            request.CharacteristicId,
                            request.LotId,
                            request.Passed,
                            request.Note),
                        cancellationToken);
                    return Results.Json(new { id }, statusCode: StatusCodes.Status201Created);
                })
            .RequireAuthorization(AppPermissions.StockAdjust);

        endpoints.MapPost(
                "/floor/arrivals",
                async (
                    ArrivalRequest request,
                    IFloorService service,
                    CancellationToken cancellationToken) =>
                {
                    var id = await service.AnnounceArrivalAsync(
                        new AnnounceArrivalCommand(
                            request.WarehouseId,
                            request.CarrierId,
                            request.PurchaseOrderId,
                            request.ExpectedDate,
                            request.Note),
                        cancellationToken);
                    return Results.Json(new { id }, statusCode: StatusCodes.Status201Created);
                })
            .RequireAuthorization(AppPermissions.GoodsReceiptPost);

        endpoints.MapPost(
                "/floor/arrivals/{arrivalId:guid}/arrive",
                async (
                    Guid arrivalId,
                    IFloorService service,
                    CancellationToken cancellationToken) =>
                {
                    try
                    {
                        await service.MarkArrivalAsync(arrivalId, cancellationToken);
                        return Results.NoContent();
                    }
                    catch (LogisticsException exception)
                    {
                        return Map(exception);
                    }
                })
            .RequireAuthorization(AppPermissions.GoodsReceiptPost);

        endpoints.MapPost(
                "/floor/attributes",
                async (
                    FloorAttributeRequest request,
                    IFloorService service,
                    CancellationToken cancellationToken) =>
                {
                    await service.SetAttributeAsync(
                        new SetFloorAttributeCommand(
                            request.DocumentType,
                            request.DocumentId,
                            request.Code,
                            request.Value),
                        cancellationToken);
                    return Results.NoContent();
                })
            .RequireAnyPermission(
                AppPermissions.GoodsReceiptPost,
                AppPermissions.StockAdjust,
                AppPermissions.ProductionComplete);

        endpoints.MapPut(
                "/warehouses/{warehouseId:guid}/department",
                async (
                    Guid warehouseId,
                    WarehouseDepartmentRequest request,
                    IFloorService service,
                    CancellationToken cancellationToken) =>
                {
                    try
                    {
                        await service.SetWarehouseDepartmentAsync(
                            warehouseId,
                            request.Department,
                            cancellationToken);
                        return Results.NoContent();
                    }
                    catch (LogisticsException exception)
                    {
                        return Map(exception);
                    }
                })
            .RequireAuthorization(AppPermissions.WarehouseDepartment);

        return endpoints;
    }

    private static bool TryUser(ClaimsPrincipal principal, out Guid userId)
    {
        var subject = principal.FindFirstValue(JwtClaimNames.Subject);
        return Guid.TryParse(subject, out userId);
    }

    private static IResult Unauthorized() =>
        ApiProblems.Problem(
            StatusCodes.Status401Unauthorized,
            "Usuario no autenticado.",
            "AAA-AUTH-0001");

    private static IResult Map(LogisticsException exception)
    {
        var status = exception.Kind switch
        {
            LogisticsErrorKind.NotFound => StatusCodes.Status404NotFound,
            LogisticsErrorKind.Conflict => StatusCodes.Status409Conflict,
            LogisticsErrorKind.Forbidden => StatusCodes.Status403Forbidden,
            _ => StatusCodes.Status400BadRequest,
        };
        return ApiProblems.Problem(status, exception.Message, exception.Code);
    }
}

internal sealed record FloorPresenceRequest(string Department, string? ClientApp, Guid? PlantId);

internal sealed record ConfirmProductionRequest(
    string IdempotencyKey,
    Guid ProductionOrderId,
    decimal GoodQuantity,
    decimal ScrapQuantity,
    string? LotCode,
    DateOnly? Expiry,
    DateOnly? ProductionDate,
    DateOnly? BestBefore,
    Guid? OutputLocationId,
    Guid? ComponentLocationId,
    string? ComponentLotCode,
    decimal? SetupMinutes,
    decimal? RunMinutes);

internal sealed record InspectionResultRequest(
    Guid CharacteristicId,
    Guid? LotId,
    bool Passed,
    string? Note);

internal sealed record ArrivalRequest(
    Guid WarehouseId,
    Guid? CarrierId,
    Guid? PurchaseOrderId,
    DateOnly ExpectedDate,
    string? Note);

internal sealed record FloorAttributeRequest(
    string DocumentType,
    Guid DocumentId,
    string Code,
    string Value);

internal sealed record WarehouseDepartmentRequest(string? Department);
