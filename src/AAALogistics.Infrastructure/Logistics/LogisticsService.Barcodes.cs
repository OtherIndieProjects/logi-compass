using AAALogistics.Application.Logistics;
using AAALogistics.Domain.Catalog;
using Microsoft.EntityFrameworkCore;

namespace AAALogistics.Infrastructure.Logistics;

public sealed partial class LogisticsService
{
    public async Task<IReadOnlyCollection<MaterialBarcodeView>> ListMaterialBarcodesAsync(
        Guid materialId,
        CancellationToken cancellationToken = default)
    {
        return await ReadWithRlsAsync(
            async ct =>
            {
                if (!await _dbContext.Materials.AnyAsync(value => value.Id == materialId, ct))
                {
                    throw NotFound("AAA-CATALOG-0004", "El material indicado no existe.");
                }

                IReadOnlyCollection<MaterialBarcodeView> rows = await _dbContext.MaterialBarcodes
                    .AsNoTracking()
                    .Where(value => value.MaterialId == materialId)
                    .OrderBy(value => value.NormalizedValue)
                    .Select(value => new MaterialBarcodeView(
                        value.Id,
                        value.MaterialId,
                        value.Scheme.ToString(),
                        value.Value,
                        value.NormalizedValue,
                        value.PackQuantity))
                    .ToListAsync(ct);
                return rows;
            },
            cancellationToken);
    }

    public async Task<MaterialBarcodeView> AddMaterialBarcodeAsync(
        AddMaterialBarcodeCommand command,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);
        await using var transaction = await _dbContext.Database.BeginTransactionAsync(cancellationToken);
        await _rlsSession.ApplyAsync(cancellationToken);
        if (!await _dbContext.Materials.AnyAsync(value => value.Id == command.MaterialId, cancellationToken))
        {
            throw NotFound("AAA-CATALOG-0004", "El material indicado no existe.");
        }

        MaterialBarcode barcode;
        try
        {
            barcode = MaterialBarcode.FromCode(command.MaterialId, command.Code, command.PackQuantity);
        }
        catch (ArgumentException exception)
        {
            throw Validation("AAA-CATALOG-0011", exception.Message);
        }

        if (await _dbContext.MaterialBarcodes.AnyAsync(
                value => value.NormalizedValue == barcode.NormalizedValue,
                cancellationToken))
        {
            throw Conflict("AAA-CATALOG-0010", "Ese código de barras ya está asignado a un artículo.");
        }

        _dbContext.MaterialBarcodes.Add(barcode);
        await _dbContext.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return new MaterialBarcodeView(
            barcode.Id,
            barcode.MaterialId,
            barcode.Scheme.ToString(),
            barcode.Value,
            barcode.NormalizedValue,
            barcode.PackQuantity);
    }

    public async Task DeleteMaterialBarcodeAsync(
        Guid materialId,
        Guid barcodeId,
        CancellationToken cancellationToken = default)
    {
        await using var transaction = await _dbContext.Database.BeginTransactionAsync(cancellationToken);
        await _rlsSession.ApplyAsync(cancellationToken);
        var barcode = await _dbContext.MaterialBarcodes.SingleOrDefaultAsync(
            value => value.Id == barcodeId && value.MaterialId == materialId,
            cancellationToken)
            ?? throw NotFound("AAA-CATALOG-0012", "El código de barras indicado no existe.");
        _dbContext.MaterialBarcodes.Remove(barcode);
        await _dbContext.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }
}
