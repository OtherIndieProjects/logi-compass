using AAALogistics.Domain.Common;
using AAALogistics.Domain.Identification;

namespace AAALogistics.Domain.Catalog;

public enum BarcodeScheme
{
    Gtin8,
    Gtin12,
    Gtin13,
    Gtin14,
    Internal,
    Other,
}

public sealed class MaterialBarcode : Entity
{
    private MaterialBarcode()
    {
    }

    public MaterialBarcode(
        Guid materialId,
        BarcodeScheme scheme,
        string value,
        string normalizedValue,
        int packQuantity)
    {
        if (materialId == Guid.Empty)
        {
            throw new ArgumentException("El material es obligatorio.", nameof(materialId));
        }

        if (packQuantity < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(packQuantity), "Las unidades del código deben ser al menos 1.");
        }

        MaterialId = materialId;
        Scheme = scheme;
        Value = UnitOfMeasure.Required(value, nameof(value), 80);
        NormalizedValue = UnitOfMeasure.Required(normalizedValue, nameof(normalizedValue), 80);
        PackQuantity = packQuantity;
    }

    public Guid MaterialId { get; private set; }

    public BarcodeScheme Scheme { get; private set; }

    public string Value { get; private set; } = string.Empty;

    public string NormalizedValue { get; private set; } = string.Empty;

    public int PackQuantity { get; private set; }

    public static MaterialBarcode FromCode(Guid materialId, string raw, int packQuantity)
    {
        var parsed = Gs1Identity.Parse(raw);
        if (parsed.Sscc is not null && parsed.Gtin14 is null)
        {
            throw new ArgumentException("Un SSCC identifica un bulto, no un artículo.", nameof(raw));
        }

        if (parsed.Gtin14 is not null && parsed.Gtin is not null)
        {
            var scheme = parsed.Gtin.Length switch
            {
                8 => BarcodeScheme.Gtin8,
                12 => BarcodeScheme.Gtin12,
                13 => BarcodeScheme.Gtin13,
                _ => BarcodeScheme.Gtin14,
            };
            return new MaterialBarcode(materialId, scheme, parsed.Gtin, parsed.Gtin14, packQuantity);
        }

        if (parsed.Kind == Gs1SymbolKind.Plain)
        {
            var value = raw.Trim();
            return new MaterialBarcode(materialId, BarcodeScheme.Internal, value, value.ToUpperInvariant(), packQuantity);
        }

        throw new ArgumentException("El código no es un GTIN ni un identificador de texto.", nameof(raw));
    }
}
