namespace AAALogistics.Application.Logistics;

public enum GlobalLabelStyle
{
    Passport,
    TradeItem,
    CasePack,
    LogisticsUnit,
}

public enum GlobalLabelOrientation
{
    Portrait,
    Landscape,
}

public sealed record GlobalLabelRequest(
    Guid MaterialId,
    GlobalLabelStyle Style,
    double WidthMm,
    double HeightMm,
    GlobalLabelOrientation Orientation = GlobalLabelOrientation.Portrait,
    int Dpi = 203,
    Guid? LotId = null,
    string? Sscc = null,
    string? ShipFrom = null,
    string? ShipTo = null);

public sealed record GlobalLabelField(string Title, string Value);

public sealed record GlobalLabelSymbol(
    string Format,
    string Value,
    string Hri,
    bool IsSscc = false);

public sealed record GlobalLabelPayload(
    Guid MaterialId,
    string Style,
    string Orientation,
    string Title,
    string? Subtitle,
    IReadOnlyList<GlobalLabelField> Fields,
    IReadOnlyList<GlobalLabelSymbol> Symbols,
    string ContentHash);

public sealed record GlobalLabelRenderResult(
    byte[] Png,
    GlobalLabelPayload Payload,
    double WidthMm,
    double HeightMm,
    double AppliedFontMm);

public sealed class GlobalLabelFitException : Exception
{
    public GlobalLabelFitException(
        string message,
        double recommendedWidthMm,
        double recommendedHeightMm)
        : base(message)
    {
        RecommendedWidthMm = recommendedWidthMm;
        RecommendedHeightMm = recommendedHeightMm;
    }

    public double RecommendedWidthMm { get; }

    public double RecommendedHeightMm { get; }
}

public interface IGlobalLabelComposer
{
    Task<GlobalLabelPayload> BuildPayloadAsync(
        GlobalLabelRequest request,
        CancellationToken cancellationToken = default);

    Task<GlobalLabelRenderResult> RenderAsync(
        GlobalLabelRequest request,
        CancellationToken cancellationToken = default);
}

public static class GlobalLabelParsing
{
    public static bool TryParseStyle(string? value, out GlobalLabelStyle style)
    {
        style = GlobalLabelStyle.Passport;
        if (string.IsNullOrWhiteSpace(value))
            return true;
        switch (value.Trim().ToLowerInvariant())
        {
            case "passport":
                style = GlobalLabelStyle.Passport;
                return true;
            case "tradeitem":
            case "trade_item":
            case "trade-item":
                style = GlobalLabelStyle.TradeItem;
                return true;
            case "casepack":
            case "case":
            case "case_pack":
            case "case-pack":
                style = GlobalLabelStyle.CasePack;
                return true;
            case "logisticsunit":
            case "logistics":
            case "logistics_unit":
            case "logistics-unit":
                style = GlobalLabelStyle.LogisticsUnit;
                return true;
            default:
                return false;
        }
    }

    public static bool TryParseOrientation(string? value, out GlobalLabelOrientation orientation)
    {
        orientation = GlobalLabelOrientation.Portrait;
        if (string.IsNullOrWhiteSpace(value))
            return true;
        switch (value.Trim().ToLowerInvariant())
        {
            case "portrait":
            case "vertical":
            case "v":
                orientation = GlobalLabelOrientation.Portrait;
                return true;
            case "landscape":
            case "horizontal":
            case "h":
                orientation = GlobalLabelOrientation.Landscape;
                return true;
            default:
                return false;
        }
    }
}
