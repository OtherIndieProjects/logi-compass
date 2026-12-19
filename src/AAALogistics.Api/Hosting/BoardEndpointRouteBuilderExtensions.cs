using AAALogistics.Application.Logistics;
using AAALogistics.Domain.Security;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace AAALogistics.Api.Hosting;

internal static class BoardEndpointRouteBuilderExtensions
{
    public static RouteGroupBuilder MapBoardEndpoints(this RouteGroupBuilder endpoints)
    {
        endpoints.MapGet(
                "/devices",
                (
                    Guid? warehouseId,
                    string? ownerApp,
                    IOperationsBoard board,
                    CancellationToken cancellationToken) =>
                    Execute(() => board.ListDevicesAsync(warehouseId, ownerApp, cancellationToken)))
            .RequireAnyPermission(AppPermissions.StockRead, AppPermissions.WarehouseManage);

        endpoints.MapPost(
                "/devices",
                (
                    RegisterDeviceBody body,
                    IOperationsBoard board,
                    CancellationToken cancellationToken) =>
                    Execute(
                        () => board.RegisterDeviceAsync(
                            body.Code,
                            body.Kind,
                            body.WarehouseId,
                            body.OwnerApp,
                            body.SortOrder,
                            body.Endpoint,
                            body.AssignedUserId,
                            cancellationToken),
                        StatusCodes.Status201Created))
            .RequireAuthorization(AppPermissions.WarehouseManage);

        endpoints.MapPost(
                "/devices/{deviceId:guid}/seen",
                (
                    Guid deviceId,
                    IOperationsBoard board,
                    CancellationToken cancellationToken) =>
                    Execute(async () =>
                    {
                        await board.TouchDeviceAsync(deviceId, cancellationToken);
                        return Results.NoContent();
                    }))
            .RequireAnyPermission(AppPermissions.StockRead, AppPermissions.WarehouseManage);

        endpoints.MapGet(
                "/devices/{deviceId:guid}/work",
                (
                    Guid deviceId,
                    IOperationsBoard board,
                    CancellationToken cancellationToken) =>
                    Execute(() => board.ListWorkAsync(deviceId, cancellationToken)))
            .RequireAnyPermission(AppPermissions.StockRead, AppPermissions.SalesOrderPrepare);

        endpoints.MapPost(
                "/devices/{deviceId:guid}/work",
                (
                    Guid deviceId,
                    EnqueueWorkBody body,
                    IOperationsBoard board,
                    CancellationToken cancellationToken) =>
                    Execute(
                        () => board.EnqueueWorkAsync(
                            deviceId,
                            body.TaskKind,
                            body.Title,
                            body.Position,
                            body.SourceId,
                            cancellationToken),
                        StatusCodes.Status201Created))
            .RequireAnyPermission(
                AppPermissions.SalesOrderPrepare,
                AppPermissions.GoodsReceiptPost,
                AppPermissions.StockCount);

        endpoints.MapPost(
                "/devices/{deviceId:guid}/work/{itemId:guid}/advance",
                (
                    Guid deviceId,
                    Guid itemId,
                    IOperationsBoard board,
                    CancellationToken cancellationToken) =>
                    Execute(() => board.AdvanceWorkAsync(deviceId, itemId, cancellationToken)))
            .RequireAnyPermission(AppPermissions.StockRead, AppPermissions.SalesOrderPrepare);

        endpoints.MapPost(
                "/devices/{deviceId:guid}/print-jobs",
                (
                    Guid deviceId,
                    PrintJobBody body,
                    IOperationsBoard board,
                    CancellationToken cancellationToken) =>
                    Execute(
                        () => board.QueuePrintAsync(deviceId, body.Payload, cancellationToken),
                        StatusCodes.Status201Created))
            .RequireAnyPermission(AppPermissions.DeliveryNoteManage, AppPermissions.StockRead);

        endpoints.MapGet(
                "/devices/print-jobs",
                (
                    string ownerApp,
                    IOperationsBoard board,
                    CancellationToken cancellationToken) =>
                    Execute(() => board.PendingPrintsAsync(ownerApp, cancellationToken)))
            .RequireAnyPermission(AppPermissions.DeliveryNoteManage, AppPermissions.WarehouseManage);

        endpoints.MapPost(
                "/devices/print-jobs/{jobId:guid}/done",
                (
                    Guid jobId,
                    IOperationsBoard board,
                    CancellationToken cancellationToken) =>
                    Execute(async () =>
                    {
                        await board.CompletePrintAsync(jobId, cancellationToken);
                        return Results.NoContent();
                    }))
            .RequireAnyPermission(AppPermissions.DeliveryNoteManage, AppPermissions.WarehouseManage);

        endpoints.MapGet(
                "/board/records",
                (
                    string? kind,
                    Guid? warehouseId,
                    IOperationsBoard board,
                    CancellationToken cancellationToken) =>
                    Execute(() => board.ListRecordsAsync(kind, warehouseId, cancellationToken)))
            .RequireAuthorization(AppPermissions.StockRead);

        endpoints.MapPost(
                "/board/records",
                (
                    BoardRecordBody body,
                    IOperationsBoard board,
                    CancellationToken cancellationToken) =>
                    Execute(
                        () => board.AddRecordAsync(
                            body.Kind,
                            body.WarehouseId,
                            body.Payload.GetRawText(),
                            cancellationToken),
                        StatusCodes.Status201Created))
            .RequireAnyPermission(
                AppPermissions.WarehouseManage,
                AppPermissions.GoodsReceiptPost,
                AppPermissions.StockAdjust,
                AppPermissions.StockCount,
                AppPermissions.CmrManage,
                AppPermissions.InvoiceIssue,
                AppPermissions.DeliveryPost);

        endpoints.MapPost(
                "/board/records/{recordId:guid}/status",
                (
                    Guid recordId,
                    BoardStatusBody body,
                    IOperationsBoard board,
                    CancellationToken cancellationToken) =>
                    Execute(() => board.SetRecordStatusAsync(recordId, body.Status, cancellationToken)))
            .RequireAnyPermission(AppPermissions.StockAdjust, AppPermissions.WarehouseManage);

        endpoints.MapGet(
                "/backups",
                async (IBackupService backups, CancellationToken cancellationToken) =>
                    Results.Ok(await backups.ListAsync(cancellationToken)))
            .RequireAuthorization(AppPermissions.BackupManage);

        endpoints.MapPost(
                "/backups",
                async (IBackupService backups, CancellationToken cancellationToken) =>
                    Results.Ok(await backups.CreateAsync(true, cancellationToken)))
            .RequireAuthorization(AppPermissions.BackupManage);

        return endpoints;
    }

    private static async Task<IResult> Execute<T>(Func<Task<T>> action, int status = StatusCodes.Status200OK)
    {
        try
        {
            var value = await action();
            if (value is IResult result)
            {
                return result;
            }

            return Results.Json(value, statusCode: status);
        }
        catch (ArgumentException exception)
        {
            return Results.Problem(exception.Message, statusCode: StatusCodes.Status400BadRequest);
        }
        catch (InvalidOperationException exception)
        {
            return Results.Problem(exception.Message, statusCode: StatusCodes.Status404NotFound);
        }
    }
}

internal sealed record RegisterDeviceBody(
    string Code,
    string Kind,
    Guid WarehouseId,
    string OwnerApp,
    int SortOrder,
    string? Endpoint,
    Guid? AssignedUserId);

internal sealed record EnqueueWorkBody(string TaskKind, string Title, int Position, Guid? SourceId);

internal sealed record PrintJobBody(string Payload);

internal sealed record BoardRecordBody(string Kind, Guid? WarehouseId, System.Text.Json.JsonElement Payload);

internal sealed record BoardStatusBody(string Status);
