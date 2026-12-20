using AAALogistics.Domain.Common;

namespace AAALogistics.Domain.Handling;

public sealed class MaterialHandling : Entity
{
    public static readonly string[] TempClasses = ["ambient", "chilled", "frozen", "controlled"];

    public static readonly string[] Allergens =
    [
        "gluten", "crustaceans", "eggs", "fish", "peanuts", "soy", "milk", "nuts",
        "celery", "mustard", "sesame", "sulphites", "lupin", "molluscs",
    ];

    private MaterialHandling()
    {
    }

    public MaterialHandling(Guid materialId)
    {
        if (materialId == Guid.Empty)
        {
            throw new ArgumentException("El material es obligatorio.");
        }

        Id = materialId;
        MaterialId = materialId;
    }

    public Guid MaterialId { get; private set; }

    public string? TempClass { get; private set; }

    public decimal? MinCelsius { get; private set; }

    public decimal? MaxCelsius { get; private set; }

    public int? MaxMinutesOut { get; private set; }

    public decimal? MinHumidity { get; private set; }

    public decimal? MaxHumidity { get; private set; }

    public string? AllergenList { get; private set; }

    public bool CatchWeight { get; private set; }

    public bool RequiresSerial { get; private set; }

    public string? UnNumber { get; private set; }

    public string? ShippingName { get; private set; }

    public string? TechnicalName { get; private set; }

    public string? AdrClass { get; private set; }

    public string? SubsidiaryHazard { get; private set; }

    public string? ClassificationCode { get; private set; }

    public string? Labels { get; private set; }

    public string? PackingGroup { get; private set; }

    public string? LimitedQuantity { get; private set; }

    public string? ExceptedQuantity { get; private set; }

    public int? TransportCategory { get; private set; }

    public string? TunnelCode { get; private set; }

    public string? KemlerNumber { get; private set; }

    public bool EnvironmentallyHazardous { get; private set; }

    public string? CasNumber { get; private set; }

    public string? EcNumber { get; private set; }

    public string? SignalWord { get; private set; }

    public string? HazardStatements { get; private set; }

    public string? PrecautionaryStatements { get; private set; }

    public string? Pictograms { get; private set; }

    public string? StorageClass { get; private set; }

    public string? WaterHazardClass { get; private set; }

    public decimal? FlashPointC { get; private set; }

    public string? PhysicalState { get; private set; }

    public string? SdsReference { get; private set; }

    public DateOnly? SdsRevision { get; private set; }

    public void SetCold(
        string? tempClass,
        decimal? minCelsius,
        decimal? maxCelsius,
        int? maxMinutesOut,
        decimal? minHumidity,
        decimal? maxHumidity)
    {
        TempClass = NormalizeTemp(tempClass);
        if (minCelsius is not null && maxCelsius is not null && minCelsius > maxCelsius)
        {
            throw new ArgumentException("El mínimo de temperatura supera al máximo.");
        }

        MinCelsius = minCelsius;
        MaxCelsius = maxCelsius;
        MaxMinutesOut = maxMinutesOut is < 0 ? throw new ArgumentException("Los minutos no pueden ser negativos.") : maxMinutesOut;
        MinHumidity = minHumidity;
        MaxHumidity = maxHumidity;
    }

    public void SetFood(string? allergens, bool catchWeight)
    {
        AllergenList = NormalizeAllergens(allergens);
        CatchWeight = catchWeight;
    }

    public void SetSerial(bool required) => RequiresSerial = required;

    public void SetChemical(ChemicalSheet sheet)
    {
        ArgumentNullException.ThrowIfNull(sheet);
        UnNumber = NormalizeUn(sheet.UnNumber);
        ShippingName = Trim(sheet.ShippingName, 200);
        TechnicalName = Trim(sheet.TechnicalName, 200);
        AdrClass = Trim(sheet.AdrClass, 20);
        SubsidiaryHazard = Trim(sheet.SubsidiaryHazard, 40);
        ClassificationCode = Trim(sheet.ClassificationCode, 20);
        Labels = Trim(sheet.Labels, 40);
        PackingGroup = NormalizePacking(sheet.PackingGroup);
        LimitedQuantity = Trim(sheet.LimitedQuantity, 20);
        ExceptedQuantity = Trim(sheet.ExceptedQuantity, 8);
        if (sheet.TransportCategory is < 0 or > 4)
        {
            throw new ArgumentException("La categoría de transporte es 0 a 4.");
        }

        TransportCategory = sheet.TransportCategory;
        TunnelCode = Trim(sheet.TunnelCode, 12);
        KemlerNumber = Trim(sheet.KemlerNumber, 8);
        EnvironmentallyHazardous = sheet.EnvironmentallyHazardous;
        CasNumber = Trim(sheet.CasNumber, 20);
        EcNumber = Trim(sheet.EcNumber, 20);
        SignalWord = sheet.SignalWord is null or "" or "danger" or "warning"
            ? (string.IsNullOrWhiteSpace(sheet.SignalWord) ? null : sheet.SignalWord.Trim().ToLowerInvariant())
            : throw new ArgumentException("La palabra de advertencia es danger o warning.");
        HazardStatements = Trim(sheet.HazardStatements, 200);
        PrecautionaryStatements = Trim(sheet.PrecautionaryStatements, 200);
        Pictograms = Trim(sheet.Pictograms, 80);
        StorageClass = StorageCompatibility.Normalize(sheet.StorageClass);
        WaterHazardClass = Trim(sheet.WaterHazardClass, 8);
        FlashPointC = sheet.FlashPointC;
        PhysicalState = Trim(sheet.PhysicalState, 20);
        SdsReference = Trim(sheet.SdsReference, 80);
        SdsRevision = sheet.SdsRevision;
    }

    public bool HasAllergen => !string.IsNullOrWhiteSpace(AllergenList);

    public static string? NormalizeTemp(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        var text = value.Trim().ToLowerInvariant();
        if (!TempClasses.Contains(text))
        {
            throw new ArgumentException("La clase de temperatura es ambient, chilled, frozen o controlled.");
        }

        return text;
    }

    public static string? NormalizeAllergens(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        var parts = value.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(part => part.ToLowerInvariant())
            .Distinct()
            .ToArray();
        if (parts.Any(part => !Allergens.Contains(part)))
        {
            throw new ArgumentException("Hay un alérgeno que no está en la lista de la UE.");
        }

        return string.Join(',', parts);
    }

    private static string? NormalizeUn(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        var digits = value.Trim();
        if (digits.Length != 4 || digits.Any(ch => !char.IsDigit(ch)))
        {
            throw new ArgumentException("El número ONU tiene 4 dígitos.");
        }

        return digits;
    }

    private static string? NormalizePacking(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        var text = value.Trim().ToUpperInvariant();
        if (text is not ("I" or "II" or "III"))
        {
            throw new ArgumentException("El grupo de embalaje es I, II o III.");
        }

        return text;
    }

    private static string? Trim(string? value, int max)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        var text = value.Trim();
        if (text.Length > max)
        {
            throw new ArgumentException("Un texto de la ficha es demasiado largo.");
        }

        return text;
    }
}

public sealed record ChemicalSheet(
    string? UnNumber,
    string? ShippingName,
    string? TechnicalName,
    string? AdrClass,
    string? SubsidiaryHazard,
    string? ClassificationCode,
    string? Labels,
    string? PackingGroup,
    string? LimitedQuantity,
    string? ExceptedQuantity,
    int? TransportCategory,
    string? TunnelCode,
    string? KemlerNumber,
    bool EnvironmentallyHazardous,
    string? CasNumber,
    string? EcNumber,
    string? SignalWord,
    string? HazardStatements,
    string? PrecautionaryStatements,
    string? Pictograms,
    string? StorageClass,
    string? WaterHazardClass,
    decimal? FlashPointC,
    string? PhysicalState,
    string? SdsReference,
    DateOnly? SdsRevision);

public sealed class LocationHandling : Entity
{
    private LocationHandling()
    {
    }

    public LocationHandling(Guid locationId)
    {
        if (locationId == Guid.Empty)
        {
            throw new ArgumentException("La ubicación es obligatoria.");
        }

        Id = locationId;
        LocationId = locationId;
    }

    public Guid LocationId { get; private set; }

    public string? TempClass { get; private set; }

    public decimal? SetpointC { get; private set; }

    public decimal? ToleranceC { get; private set; }

    public int? MaxDwellMinutes { get; private set; }

    public bool AllergenFree { get; private set; }

    public string? StorageClass { get; private set; }

    public decimal? MaxQuantity { get; private set; }

    public string? AllowedConditions { get; private set; }

    public void Set(
        string? tempClass,
        decimal? setpointC,
        decimal? toleranceC,
        int? maxDwellMinutes,
        bool allergenFree,
        string? storageClass,
        decimal? maxQuantity,
        string? allowedConditions)
    {
        TempClass = MaterialHandling.NormalizeTemp(tempClass);
        SetpointC = setpointC;
        ToleranceC = toleranceC is < 0 ? throw new ArgumentException("La tolerancia no puede ser negativa.") : toleranceC;
        MaxDwellMinutes = maxDwellMinutes is < 0 ? throw new ArgumentException("Los minutos de muelle no pueden ser negativos.") : maxDwellMinutes;
        AllergenFree = allergenFree;
        StorageClass = StorageCompatibility.Normalize(storageClass);
        MaxQuantity = maxQuantity is < 0 ? throw new ArgumentException("La cantidad máxima no puede ser negativa.") : maxQuantity;
        AllowedConditions = string.IsNullOrWhiteSpace(allowedConditions)
            ? null
            : string.Join(',', allowedConditions.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));
    }

    public bool AllowsCondition(int number) =>
        AllowedConditions?.Split(',').Contains(number.ToString()) == true;

    public bool OutOfBand(decimal celsius)
    {
        if (SetpointC is not decimal set || ToleranceC is not decimal tol)
        {
            return false;
        }

        return celsius < set - tol || celsius > set + tol;
    }
}

public sealed class SensorWatch : Entity
{
    private SensorWatch()
    {
    }

    public SensorWatch(Guid deviceId, Guid locationId, int silentAfterMinutes, DateTimeOffset createdUtc)
    {
        DeviceId = deviceId;
        LocationId = locationId;
        SilentAfterMinutes = silentAfterMinutes < 1 ? 30 : silentAfterMinutes;
        CreatedUtc = createdUtc;
    }

    public Guid DeviceId { get; private set; }

    public Guid LocationId { get; private set; }

    public int SilentAfterMinutes { get; private set; }

    public DateTimeOffset? CalibratedUtc { get; private set; }

    public DateTimeOffset? LastReadingUtc { get; private set; }

    public DateTimeOffset CreatedUtc { get; private set; }

    public void Calibrate(DateTimeOffset utc) => CalibratedUtc = utc;

    public void Touch(DateTimeOffset utc) => LastReadingUtc = utc;

    public bool IsSilent(DateTimeOffset utc) =>
        LastReadingUtc is null || utc - LastReadingUtc > TimeSpan.FromMinutes(SilentAfterMinutes);
}

public sealed class ColdReading : Entity
{
    private ColdReading()
    {
    }

    public ColdReading(Guid sensorId, decimal celsius, decimal? humidity, DateTimeOffset observedUtc)
    {
        SensorId = sensorId;
        Celsius = celsius;
        Humidity = humidity;
        ObservedUtc = observedUtc;
    }

    public Guid SensorId { get; private set; }

    public decimal Celsius { get; private set; }

    public decimal? Humidity { get; private set; }

    public DateTimeOffset ObservedUtc { get; private set; }
}

public sealed class ColdExcursion : Entity
{
    private ColdExcursion()
    {
    }

    public ColdExcursion(Guid sensorId, Guid locationId, decimal celsius, DateTimeOffset startedUtc)
    {
        SensorId = sensorId;
        LocationId = locationId;
        StartedUtc = startedUtc;
        MinCelsius = celsius;
        MaxCelsius = celsius;
        Status = "open";
    }

    public Guid SensorId { get; private set; }

    public Guid LocationId { get; private set; }

    public DateTimeOffset StartedUtc { get; private set; }

    public DateTimeOffset? EndedUtc { get; private set; }

    public decimal MinCelsius { get; private set; }

    public decimal MaxCelsius { get; private set; }

    public string Status { get; private set; } = "open";

    public string? Disposition { get; private set; }

    public void Observe(decimal celsius)
    {
        if (celsius < MinCelsius)
        {
            MinCelsius = celsius;
        }

        if (celsius > MaxCelsius)
        {
            MaxCelsius = celsius;
        }
    }

    public void Close(string disposition, DateTimeOffset utc)
    {
        if (disposition is not ("release" or "damage" or "block"))
        {
            throw new ArgumentException("El cierre es release, damage o block.");
        }

        Disposition = disposition;
        Status = "closed";
        EndedUtc = utc;
    }

    public int Minutes(DateTimeOffset utc) =>
        (int)((EndedUtc ?? utc) - StartedUtc).TotalMinutes;
}

public sealed class ItemSerial : Entity
{
    private ItemSerial()
    {
    }

    public ItemSerial(Guid materialId, Guid? lotId, string code, DateTimeOffset createdUtc)
    {
        MaterialId = materialId;
        LotId = lotId;
        Code = string.IsNullOrWhiteSpace(code) ? throw new ArgumentException("La serie es obligatoria.") : code.Trim();
        Status = "stored";
        CreatedUtc = createdUtc;
    }

    public Guid MaterialId { get; private set; }

    public Guid? LotId { get; private set; }

    public string Code { get; private set; } = string.Empty;

    public string Status { get; private set; } = "stored";

    public DateTimeOffset CreatedUtc { get; private set; }

    public void SetStatus(string status)
    {
        if (status is not ("stored" or "dispensed" or "recalled" or "pending-emvo"))
        {
            throw new ArgumentException("El estado de serie no es válido.");
        }

        Status = status;
    }
}
