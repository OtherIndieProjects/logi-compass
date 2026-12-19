using AAALogistics.Application.Logistics;
using AAALogistics.Domain.Handling;
using AAALogistics.Domain.Security;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace AAALogistics.Api.Hosting;

internal static class SectorEndpointRouteBuilderExtensions
{
    public static RouteGroupBuilder MapSectorEndpoints(this RouteGroupBuilder endpoints)
    {
        endpoints.MapGet("/materials/{materialId:guid}/handling", async (Guid materialId, ISectorDesk desk, CancellationToken cancellationToken) =>
            Results.Ok(await desk.GetMaterialAsync(materialId, cancellationToken)))
            .RequireAuthorization(AppPermissions.StockRead);

        endpoints.MapPut("/materials/{materialId:guid}/handling", async (Guid materialId, HandlingBody body, ISectorDesk desk, CancellationToken cancellationToken) =>
        {
            var profile = await desk.GetMaterialAsync(materialId, cancellationToken) ?? new MaterialHandling(materialId);
            profile.SetCold(body.TempClass, body.MinCelsius, body.MaxCelsius, body.MaxMinutesOut, body.MinHumidity, body.MaxHumidity);
            profile.SetFood(body.Allergens, body.CatchWeight);
            profile.SetSerial(body.RequiresSerial);
            profile.SetChemical(new ChemicalSheet(
                body.UnNumber, body.ShippingName, body.TechnicalName, body.AdrClass, body.SubsidiaryHazard,
                body.ClassificationCode, body.Labels, body.PackingGroup, body.LimitedQuantity, body.ExceptedQuantity,
                body.TransportCategory, body.TunnelCode, body.KemlerNumber, body.EnvironmentallyHazardous,
                body.CasNumber, body.EcNumber, body.SignalWord, body.HazardStatements, body.PrecautionaryStatements,
                body.Pictograms, body.StorageClass, body.WaterHazardClass, body.FlashPointC, body.PhysicalState,
                body.SdsReference, body.SdsRevision));
            return Results.Ok(await desk.SaveMaterialAsync(profile, cancellationToken));
        }).RequireAuthorization(AppPermissions.MaterialManage);

        endpoints.MapGet("/locations/{locationId:guid}/handling", async (Guid locationId, ISectorDesk desk, CancellationToken cancellationToken) =>
            Results.Ok(await desk.GetLocationAsync(locationId, cancellationToken)))
            .RequireAuthorization(AppPermissions.StockRead);

        endpoints.MapPut("/locations/{locationId:guid}/handling", async (Guid locationId, LocationBody body, ISectorDesk desk, CancellationToken cancellationToken) =>
        {
            var profile = await desk.GetLocationAsync(locationId, cancellationToken) ?? new LocationHandling(locationId);
            profile.Set(body.TempClass, body.SetpointC, body.ToleranceC, body.MaxDwellMinutes, body.AllergenFree, body.StorageClass, body.MaxQuantity, body.AllowedConditions);
            return Results.Ok(await desk.SaveLocationAsync(profile, cancellationToken));
        }).RequireAuthorization(AppPermissions.LocationManage);

        endpoints.MapPut("/customers/{customerId:guid}/shelf-life", async (Guid customerId, ShelfBody body, ISectorDesk desk, CancellationToken cancellationToken) =>
        {
            await desk.SetShelfLifeAsync(customerId, body.Days, cancellationToken);
            return Results.NoContent();
        }).RequireAuthorization(AppPermissions.CustomerManage);

        endpoints.MapPost("/cold-chain/sensors", async (SensorBody body, ISectorDesk desk, CancellationToken cancellationToken) =>
            Results.Ok(await desk.BindSensorAsync(body.DeviceId, body.LocationId, body.SilentAfterMinutes, body.CalibratedUtc, cancellationToken)))
            .RequireAuthorization(AppPermissions.WarehouseManage);

        endpoints.MapGet("/cold-chain/sensors/silent", async (ISectorDesk desk, CancellationToken cancellationToken) =>
            Results.Ok(await desk.SilentSensorsAsync(cancellationToken)))
            .RequireAuthorization(AppPermissions.StockRead);

        endpoints.MapPost("/cold-chain/readings", async (ReadingBody body, ISectorDesk desk, CancellationToken cancellationToken) =>
            Results.Ok(await desk.AddReadingAsync(body.SensorId, body.Celsius, body.Humidity, body.ObservedUtc, cancellationToken)))
            .RequireAnyPermission(AppPermissions.StockRead, AppPermissions.WarehouseManage);

        endpoints.MapGet("/cold-chain/excursions", async (bool? openOnly, ISectorDesk desk, CancellationToken cancellationToken) =>
            Results.Ok(await desk.ListExcursionsAsync(openOnly == true, cancellationToken)))
            .RequireAuthorization(AppPermissions.StockRead);

        endpoints.MapGet("/cold-chain/excursions/{excursionId:guid}/affected", async (Guid excursionId, ISectorDesk desk, CancellationToken cancellationToken) =>
            Results.Ok(await desk.AffectedAsync(excursionId, cancellationToken)))
            .RequireAuthorization(AppPermissions.StockRead);

        endpoints.MapPost("/cold-chain/excursions/{excursionId:guid}/disposition", async (Guid excursionId, DispositionBody body, ISectorDesk desk, CancellationToken cancellationToken) =>
            Results.Ok(await desk.CloseExcursionAsync(excursionId, body.Disposition, cancellationToken)))
            .RequireAuthorization(AppPermissions.StockAdjust);

        endpoints.MapPost("/serials", async (SerialBody body, ISectorDesk desk, CancellationToken cancellationToken) =>
            Results.Ok(await desk.SetSerialAsync(body.MaterialId, body.LotId, body.Code, body.Status, cancellationToken)))
            .RequireAnyPermission(AppPermissions.StockRead, AppPermissions.StockAdjust);

        endpoints.MapGet("/deliveries/{deliveryId:guid}/adr", async (Guid deliveryId, ISectorDesk desk, CancellationToken cancellationToken) =>
            Results.Ok(await desk.DeliveryAdrAsync(deliveryId, cancellationToken)))
            .RequireAuthorization(AppPermissions.DeliveryNoteManage);

        return endpoints;
    }
}

internal sealed record HandlingBody(
    string? TempClass, decimal? MinCelsius, decimal? MaxCelsius, int? MaxMinutesOut, decimal? MinHumidity, decimal? MaxHumidity,
    string? Allergens, bool CatchWeight, bool RequiresSerial,
    string? UnNumber, string? ShippingName, string? TechnicalName, string? AdrClass, string? SubsidiaryHazard,
    string? ClassificationCode, string? Labels, string? PackingGroup, string? LimitedQuantity, string? ExceptedQuantity,
    int? TransportCategory, string? TunnelCode, string? KemlerNumber, bool EnvironmentallyHazardous,
    string? CasNumber, string? EcNumber, string? SignalWord, string? HazardStatements, string? PrecautionaryStatements,
    string? Pictograms, string? StorageClass, string? WaterHazardClass, decimal? FlashPointC, string? PhysicalState,
    string? SdsReference, DateOnly? SdsRevision);

internal sealed record LocationBody(
    string? TempClass, decimal? SetpointC, decimal? ToleranceC, int? MaxDwellMinutes, bool AllergenFree,
    string? StorageClass, decimal? MaxQuantity, string? AllowedConditions);

internal sealed record ShelfBody(int? Days);

internal sealed record SensorBody(Guid DeviceId, Guid LocationId, int SilentAfterMinutes, DateTimeOffset? CalibratedUtc);

internal sealed record ReadingBody(Guid SensorId, decimal Celsius, decimal? Humidity, DateTimeOffset? ObservedUtc);

internal sealed record DispositionBody(string Disposition);

internal sealed record SerialBody(Guid MaterialId, Guid? LotId, string Code, string Status);
