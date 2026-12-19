using AAALogistics.Application.Abstractions;
using AAALogistics.Application.Logistics;
using AAALogistics.Domain.Catalog;
using AAALogistics.Domain.Warehouse;
using AAALogistics.Infrastructure.Configuration;
using AAALogistics.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace AAALogistics.Infrastructure.Logistics;

/// <summary>
/// Portal fulfillment warehouse and plant scope. Customers never receive an unrestricted null scope.
/// </summary>
internal static class WarehouseScope
{
    public static async Task<Guid?> ResolvePortalFulfillmentWarehouseIdAsync(
        ApplicationDbContext db,
        IRequestContext requestContext,
        PortalOptions portalOptions,
        CancellationToken cancellationToken)
    {
        var warehouse = await ResolvePortalFulfillmentWarehouseAsync(
            db,
            requestContext,
            portalOptions,
            cancellationToken);
        return warehouse?.Id;
    }

    public static async Task<Warehouse?> ResolvePortalFulfillmentWarehouseAsync(
        ApplicationDbContext db,
        IRequestContext requestContext,
        PortalOptions portalOptions,
        CancellationToken cancellationToken)
    {
        IQueryable<Warehouse> query = db.Warehouses.AsNoTracking()
            .Where(value => value.DeletedAtUtc == null && value.IsActive);

        if (!string.IsNullOrWhiteSpace(portalOptions.FulfillmentWarehouseCode))
        {
            var code = portalOptions.FulfillmentWarehouseCode.Trim().ToUpperInvariant();
            return await query.FirstOrDefaultAsync(
                value => value.Code == code,
                cancellationToken);
        }

        var companyId = requestContext.CompanyId;
        if (companyId is null
            && requestContext.CustomerId is not null
            && requestContext.UserId is Guid userId)
        {
            companyId = await db.UserOrgContexts.AsNoTracking()
                .Where(value => value.UserId == userId)
                .Select(value => value.CompanyId)
                .FirstOrDefaultAsync(cancellationToken);
        }

        if (companyId is not Guid scopedCompany)
        {
            return null;
        }

        if (!string.IsNullOrWhiteSpace(portalOptions.FulfillmentSiteKind)
            && Enum.TryParse<WarehouseSiteKind>(
                portalOptions.FulfillmentSiteKind.Trim(),
                ignoreCase: true,
                out var siteKind)
            && Enum.IsDefined(siteKind))
        {
            query = query.Where(value => value.SiteKind == siteKind);
        }

        var plantIds = db.Plants.AsNoTracking()
            .Where(value => value.CompanyId == scopedCompany)
            .Select(value => value.Id);
        var warehouseIds = db.PlantWarehouses.AsNoTracking()
            .Where(value => plantIds.Contains(value.PlantId))
            .Select(value => value.WarehouseId);
        query = query.Where(value => warehouseIds.Contains(value.Id));

        return await query
            .OrderBy(value => value.Code)
            .FirstOrDefaultAsync(cancellationToken);
    }
}
