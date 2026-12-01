using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using AAALogistics.Application.Logistics;
using AAALogistics.Domain.Identification;
using SkiaSharp;

namespace AAALogistics.Infrastructure.Documents;

public sealed class GlobalLabelComposer(
    ILogisticsService logistics,
    ILogisticsLabelRenderer symbols) : IGlobalLabelComposer
{
    private static readonly (double W, double H)[] MediaLadder =
    [
        (50, 30),
        (58, 40),
        (70, 40),
        (100, 70),
        (100, 150),
        (101.6, 152.4),
        (105, 148),
        (148, 210),
    ];

    public async Task<GlobalLabelPayload> BuildPayloadAsync(
        GlobalLabelRequest request,
        CancellationToken cancellationToken = default)
    {
        var material = await ResolveMaterialAsync(request.MaterialId, cancellationToken);
        var units = await logistics.ListUnitsAsync(cancellationToken);
        var unit = units.FirstOrDefault(u => u.Id == material.UnitId);
        var barcodes = await logistics.ListMaterialBarcodesAsync(request.MaterialId, cancellationToken);
        LotView? lot = null;
        if (request.LotId is Guid lotId)
        {
            var lots = await logistics.ListLotsAsync(request.MaterialId, cancellationToken);
            lot = lots.FirstOrDefault(l => l.Id == lotId)
                ?? throw new ArgumentException("El lote indicado no pertenece al material.");
        }

        return BuildPayload(request, material, unit, barcodes, lot);
    }

    public async Task<GlobalLabelRenderResult> RenderAsync(
        GlobalLabelRequest request,
        CancellationToken cancellationToken = default)
    {
        ValidateMedia(request);
        var payload = await BuildPayloadAsync(request, cancellationToken);
        var dpi = request.Dpi is > 72 and <= 1200 ? request.Dpi : 203;
        var pxW = Math.Clamp((int)Math.Round(request.WidthMm / 25.4 * dpi), 80, 4000);
        var pxH = Math.Clamp((int)Math.Round(request.HeightMm / 25.4 * dpi), 80, 4000);
        var minFontMm = MinFontMm(request.Style);
        var maxFontMm = Math.Min(request.HeightMm * 0.12, request.WidthMm * 0.08);
        if (maxFontMm < minFontMm)
            maxFontMm = minFontMm;

        for (var fontMm = maxFontMm; fontMm >= minFontMm - 0.0001; fontMm -= Math.Max(0.15, maxFontMm * 0.04))
        {
            if (TryRender(payload, request, pxW, pxH, dpi, fontMm, out var png))
            {
                return new GlobalLabelRenderResult(
                    png,
                    payload,
                    request.WidthMm,
                    request.HeightMm,
                    Math.Round(fontMm, 2));
            }
        }

        var (recW, recH) = NextMedia(request.WidthMm, request.HeightMm);
        throw new GlobalLabelFitException(
            "La etiqueta no cabe en el tamaño indicado sin perder información. Use un medio mayor.",
            recW,
            recH);
    }

    private async Task<MaterialView> ResolveMaterialAsync(Guid materialId, CancellationToken cancellationToken)
    {
        var materials = await logistics.ListMaterialsAsync(cancellationToken);
        return materials.FirstOrDefault(m => m.Id == materialId)
            ?? throw new LogisticsException(
                LogisticsErrorKind.NotFound,
                "AAA-CATALOG-0004",
                "Material no encontrado.");
    }

    private static GlobalLabelPayload BuildPayload(
        GlobalLabelRequest request,
        MaterialView material,
        UnitOfMeasureView? unit,
        IReadOnlyCollection<MaterialBarcodeView> barcodes,
        LotView? lot)
    {
        var style = request.Style;
        var title = string.IsNullOrWhiteSpace(material.DisplayName) ? material.Code : material.DisplayName.Trim();
        var fields = new List<GlobalLabelField>();
        var symbols = new List<GlobalLabelSymbol>();

        void AddField(string titleText, string? value)
        {
            if (!string.IsNullOrWhiteSpace(value))
                fields.Add(new GlobalLabelField(titleText, value.Trim()));
        }

        var gtinUnit = barcodes
            .Where(b => b.Scheme is "Gtin8" or "Gtin12" or "Gtin13")
            .OrderBy(b => SchemeRank(b.Scheme))
            .FirstOrDefault();
        var gtinCase = barcodes
            .Where(b => b.Scheme == "Gtin14")
            .OrderByDescending(b => b.PackQuantity)
            .FirstOrDefault();
        var internalCode = barcodes.FirstOrDefault(b => b.Scheme == "Internal");

        switch (style)
        {
            case GlobalLabelStyle.Passport:
                AddField("MATERIAL", material.Code);
                AddField("NOMBRE", material.DisplayName);
                if (!string.IsNullOrWhiteSpace(material.Description)
                    && !string.Equals(material.Description, material.DisplayName, StringComparison.OrdinalIgnoreCase))
                    AddField("DESC", material.Description);
                AddField("UOM", unit is null ? null : $"{unit.Code} ({unit.Name})");
                if (gtinUnit is not null)
                    AddField(DataTitle(gtinUnit.Scheme), gtinUnit.NormalizedValue);
                if (gtinCase is not null)
                {
                    AddField("GTIN-14", gtinCase.NormalizedValue);
                    if (gtinCase.PackQuantity > 0)
                        AddField("PACK", gtinCase.PackQuantity.ToString(CultureInfo.InvariantCulture));
                }

                if (internalCode is not null)
                    AddField("INT", internalCode.Value);
                AddField("HS", material.CommodityCode);
                AddField("ORIGEN", material.CountryOfOrigin);
                if (material.RequiresLot)
                    AddField("LOTE REQ", "SI");
                if (lot is not null)
                {
                    AddField("BATCH/LOT", lot.Code);
                    if (lot.ExpiryDate is DateOnly exp)
                        AddField("BEST BY", exp.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
                }

                AddSymbolsForPassport(symbols, gtinUnit, gtinCase, material);
                break;

            case GlobalLabelStyle.TradeItem:
                AddField("CONTENT", title);
                AddField("SKU", material.Code);
                AddField("UOM", unit?.Code);
                if (gtinUnit is null)
                    throw new ArgumentException("El estilo tradeItem requiere un GTIN de unidad (EAN/UPC) en el material.");
                AddField(DataTitle(gtinUnit.Scheme), gtinUnit.NormalizedValue);
                symbols.Add(ToSymbol(gtinUnit));
                break;

            case GlobalLabelStyle.CasePack:
                AddField("CONTENT", title);
                AddField("SKU", material.Code);
                if (gtinCase is null)
                    throw new ArgumentException("El estilo casePack requiere un GTIN-14 / ITF-14 (DUN) en el material.");
                AddField("GTIN-14", gtinCase.NormalizedValue);
                if (gtinCase.PackQuantity > 0)
                    AddField("COUNT", gtinCase.PackQuantity.ToString(CultureInfo.InvariantCulture));
                if (gtinUnit is not null)
                    AddField("GTIN CONTENIDO", gtinUnit.NormalizedValue);
                symbols.Add(ToSymbol(gtinCase));
                if (gtinUnit is not null)
                    symbols.Add(new GlobalLabelSymbol("datamatrix", gtinUnit.NormalizedValue, gtinUnit.NormalizedValue));
                break;

            case GlobalLabelStyle.LogisticsUnit:
                AddField("CONTENT", title);
                AddField("SKU", material.Code);
                if (gtinUnit is not null)
                    AddField("GTIN", gtinUnit.NormalizedValue);
                if (gtinCase is not null)
                {
                    AddField("GTIN-14", gtinCase.NormalizedValue);
                    if (gtinCase.PackQuantity > 0)
                        AddField("COUNT", gtinCase.PackQuantity.ToString(CultureInfo.InvariantCulture));
                }

                if (lot is not null)
                {
                    AddField("BATCH/LOT", lot.Code);
                    if (lot.ExpiryDate is DateOnly exp)
                        AddField("BEST BY", exp.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
                }

                AddField("UOM", unit?.Code);
                var sscc = ResolveSscc(request.Sscc);
                AddField("SSCC", sscc);
                if (gtinUnit is not null)
                    symbols.Add(ToSymbol(gtinUnit));
                else if (gtinCase is not null)
                    symbols.Add(ToSymbol(gtinCase));
                symbols.Add(new GlobalLabelSymbol(
                    "code128",
                    "00" + sscc,
                    "(00)" + sscc,
                    IsSscc: true));
                break;

            default:
                throw new ArgumentException("Estilo de etiqueta global no soportado.");
        }

        if (style == GlobalLabelStyle.LogisticsUnit)
        {
            // SSCC must be last / lowest per GS1.
            symbols = symbols.OrderBy(s => s.IsSscc ? 1 : 0).ToList();
        }

        var subtitle = style switch
        {
            GlobalLabelStyle.Passport => "MATERIAL PASSPORT",
            GlobalLabelStyle.TradeItem => "TRADE ITEM",
            GlobalLabelStyle.CasePack => "CASE / OUTER",
            GlobalLabelStyle.LogisticsUnit => "GS1 LOGISTICS LABEL",
            _ => null,
        };

        var hash = Convert.ToHexString(
            SHA256.HashData(Encoding.UTF8.GetBytes(
                $"{material.Id}|{style}|{title}|{string.Join(';', fields.Select(f => f.Title + "=" + f.Value))}|{string.Join(';', symbols.Select(s => s.Format + ":" + s.Value))}")));

        return new GlobalLabelPayload(
            material.Id,
            ToStyleToken(style),
            request.Orientation == GlobalLabelOrientation.Landscape ? "landscape" : "portrait",
            title,
            subtitle,
            fields,
            symbols,
            hash[..16].ToLowerInvariant());
    }

    private static void AddSymbolsForPassport(
        List<GlobalLabelSymbol> symbols,
        MaterialBarcodeView? gtinUnit,
        MaterialBarcodeView? gtinCase,
        MaterialView material)
    {
        if (gtinUnit is not null)
            symbols.Add(ToSymbol(gtinUnit));
        if (gtinCase is not null)
            symbols.Add(ToSymbol(gtinCase));
        if (symbols.Count == 0)
            symbols.Add(new GlobalLabelSymbol("code128", material.Code, material.Code));

        var linkPayload = gtinUnit?.NormalizedValue
            ?? gtinCase?.NormalizedValue
            ?? material.Code;
        symbols.Add(new GlobalLabelSymbol("datamatrix", linkPayload, linkPayload));
    }

    private bool TryRender(
        GlobalLabelPayload payload,
        GlobalLabelRequest request,
        int pxW,
        int pxH,
        int dpi,
        double fontMm,
        out byte[] png)
    {
        png = [];
        using var surface = SKSurface.Create(new SKImageInfo(pxW, pxH, SKColorType.Bgra8888, SKAlphaType.Premul));
        if (surface is null)
            return false;

        var canvas = surface.Canvas;
        canvas.Clear(SKColors.White);
        var pad = Math.Max(2f, (float)(pxW * 0.03));
        var fontPx = (float)(fontMm / 25.4 * dpi);
        var titlePx = fontPx * 1.25f;
        var smallPx = Math.Max(fontPx * 0.75f, (float)(MinFontMm(request.Style) / 25.4 * dpi * 0.85));

        using var titleFace = SKTypeface.FromFamilyName("Segoe UI", SKFontStyle.Bold) ?? SKTypeface.Default;
        using var bodyFace = SKTypeface.FromFamilyName("Segoe UI", SKFontStyle.Normal) ?? SKTypeface.Default;
        using var titleFont = new SKFont(titleFace, titlePx);
        using var fieldFont = new SKFont(bodyFace, fontPx);
        using var smallFont = new SKFont(bodyFace, smallPx);
        using var textPaint = new SKPaint { Color = SKColors.Black, IsAntialias = true };
        using var linePaint = new SKPaint
        {
            Color = new SKColor(40, 40, 40),
            StrokeWidth = Math.Max(1f, pxW / 400f),
            IsAntialias = true,
            Style = SKPaintStyle.Stroke,
        };

        float textRight;
        float textBottom;
        float symbolLeft;
        float symbolTop;
        float symbolRight;
        float symbolBottom;

        if (request.Orientation == GlobalLabelOrientation.Landscape)
        {
            textRight = pxW * 0.55f - pad;
            textBottom = pxH - pad;
            symbolLeft = pxW * 0.55f + pad * 0.5f;
            symbolTop = pad;
            symbolRight = pxW - pad;
            symbolBottom = pxH - pad;
        }
        else
        {
            textRight = pxW - pad;
            textBottom = pxH * 0.52f;
            symbolLeft = pad;
            symbolTop = textBottom + pad * 0.5f;
            symbolRight = pxW - pad;
            symbolBottom = pxH - pad;
        }

        var y = pad;
        var x = pad;
        var maxTextWidth = textRight - pad;

        void DrawLine(string text, SKFont font, bool boldBand = false)
        {
            var lines = Wrap(text, font, maxTextWidth);
            foreach (var line in lines)
            {
                var metrics = font.Metrics;
                var lineH = metrics.Descent - metrics.Ascent + 1;
                if (y + lineH > textBottom + 0.5f)
                    throw new OverflowException();
                canvas.DrawText(line, x, y - metrics.Ascent, SKTextAlign.Left, font, textPaint);
                y += lineH;
            }

            if (boldBand)
                y += fontPx * 0.15f;
        }

        try
        {
            if (!string.IsNullOrWhiteSpace(payload.Subtitle))
                DrawLine(payload.Subtitle!, smallFont);
            DrawLine(payload.Title, titleFont, boldBand: true);

            if (request.Style == GlobalLabelStyle.LogisticsUnit)
            {
                if (!string.IsNullOrWhiteSpace(request.ShipFrom))
                    DrawLine("FROM: " + request.ShipFrom.Trim(), fieldFont);
                if (!string.IsNullOrWhiteSpace(request.ShipTo))
                    DrawLine("TO: " + request.ShipTo.Trim(), fieldFont);
                canvas.DrawLine(pad, y + 2, textRight, y + 2, linePaint);
                y += fontPx * 0.35f;
            }

            foreach (var field in payload.Fields)
                DrawLine($"{field.Title}: {field.Value}", fieldFont);

            if (!DrawSymbols(
                    canvas,
                    payload.Symbols,
                    symbols,
                    dpi,
                    symbolLeft,
                    symbolTop,
                    symbolRight,
                    symbolBottom,
                    smallFont,
                    textPaint))
                return false;
        }
        catch (OverflowException)
        {
            return false;
        }

        using var image = surface.Snapshot();
        using var data = image.Encode(SKEncodedImageFormat.Png, 100);
        if (data is null)
            return false;
        png = data.ToArray();
        return true;
    }

    private bool DrawSymbols(
        SKCanvas canvas,
        IReadOnlyList<GlobalLabelSymbol> list,
        ILogisticsLabelRenderer renderer,
        int dpi,
        float left,
        float top,
        float right,
        float bottom,
        SKFont hriFont,
        SKPaint textPaint)
    {
        var areaW = right - left;
        var areaH = bottom - top;
        if (areaW < 20 || areaH < 20)
            return false;

        var linear = list.Where(s => s.Format is not ("qr" or "datamatrix")).ToList();
        var matrix = list.Where(s => s.Format is "qr" or "datamatrix").ToList();
        var y = top;
        var gap = Math.Max(2f, areaH * 0.02f);

        foreach (var symbol in linear)
        {
            var slotH = matrix.Count > 0
                ? Math.Max(24f, (areaH - gap * (linear.Count + 1)) / Math.Max(1, linear.Count + 0.6f))
                : Math.Max(24f, (areaH - gap * linear.Count) / Math.Max(1, linear.Count));
            var slotW = areaW;
            var pxW = Math.Clamp((int)slotW, 40, 2400);
            var pxH = Math.Clamp((int)(slotH * 0.72f), 24, 1200);
            byte[] pngBytes;
            try
            {
                pngBytes = renderer.Render(symbol.Format, symbol.Value, pxW, pxH, dpi);
            }
            catch (ArgumentException)
            {
                return false;
            }

            using var bmp = SKBitmap.Decode(pngBytes);
            if (bmp is null)
                return false;

            var scale = Math.Min(slotW / bmp.Width, (slotH * 0.72f) / bmp.Height);
            var dw = bmp.Width * scale;
            var dh = bmp.Height * scale;
            var dx = left + (slotW - dw) / 2f;
            if (y + dh + hriFont.Size * 1.4f > bottom + 0.5f)
                return false;
            canvas.DrawBitmap(bmp, SKRect.Create(dx, y, dw, dh));
            y += dh + 1;
            var hri = symbol.Hri;
            var hriWidth = hriFont.MeasureText(hri);
            if (hriWidth > areaW)
            {
                using var tinyFont = new SKFont(hriFont.Typeface, Math.Max(6f, hriFont.Size * (areaW / hriWidth)));
                hriWidth = tinyFont.MeasureText(hri);
                canvas.DrawText(
                    hri,
                    left + (areaW - hriWidth) / 2f,
                    y - tinyFont.Metrics.Ascent,
                    SKTextAlign.Left,
                    tinyFont,
                    textPaint);
                y += tinyFont.Size + gap;
            }
            else
            {
                canvas.DrawText(
                    hri,
                    left + (areaW - hriWidth) / 2f,
                    y - hriFont.Metrics.Ascent,
                    SKTextAlign.Left,
                    hriFont,
                    textPaint);
                y += hriFont.Size + gap;
            }
        }

        if (matrix.Count == 0)
            return y <= bottom + 0.5f;

        var remaining = bottom - y;
        if (remaining < 24)
            return false;

        var cell = Math.Min(areaW / matrix.Count - gap, remaining);
        var mx = left;
        foreach (var symbol in matrix)
        {
            var side = Math.Clamp((int)cell, 40, 800);
            byte[] pngBytes;
            try
            {
                pngBytes = renderer.Render(symbol.Format, symbol.Value, side, side, dpi);
            }
            catch (ArgumentException)
            {
                return false;
            }

            using var bmp = SKBitmap.Decode(pngBytes);
            if (bmp is null)
                return false;
            var scale = Math.Min(cell / bmp.Width, remaining / bmp.Height);
            var dw = bmp.Width * scale;
            var dh = bmp.Height * scale;
            if (y + dh > bottom + 0.5f)
                return false;
            canvas.DrawBitmap(bmp, SKRect.Create(mx, y, dw, dh));
            mx += dw + gap;
        }

        return true;
    }

    private static List<string> Wrap(string text, SKFont font, float maxWidth)
    {
        if (font.MeasureText(text) <= maxWidth)
            return [text];

        var words = text.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var lines = new List<string>();
        var current = new StringBuilder();
        foreach (var word in words)
        {
            var candidate = current.Length == 0 ? word : current + " " + word;
            if (font.MeasureText(candidate) <= maxWidth)
            {
                current.Clear();
                current.Append(candidate);
                continue;
            }

            if (current.Length > 0)
            {
                lines.Add(current.ToString());
                current.Clear();
            }

            if (font.MeasureText(word) <= maxWidth)
            {
                current.Append(word);
            }
            else
            {
                var remaining = word;
                while (remaining.Length > 0)
                {
                    var take = 1;
                    while (take < remaining.Length
                           && font.MeasureText(remaining[..(take + 1)]) <= maxWidth)
                        take++;
                    lines.Add(remaining[..take]);
                    remaining = remaining[take..];
                }
            }
        }

        if (current.Length > 0)
            lines.Add(current.ToString());
        return lines.Count == 0 ? [text] : lines;
    }

    private static void ValidateMedia(GlobalLabelRequest request)
    {
        if (request.WidthMm is < 20 or > 320 || request.HeightMm is < 15 or > 450)
            throw new ArgumentException("El tamaño de etiqueta debe estar entre 20–320 mm de ancho y 15–450 mm de alto.");
    }

    private static double MinFontMm(GlobalLabelStyle style) =>
        style == GlobalLabelStyle.Passport ? 1.6 : 3.0;

    private static (double W, double H) NextMedia(double widthMm, double heightMm)
    {
        var area = widthMm * heightMm;
        foreach (var (w, h) in MediaLadder)
        {
            if (w * h > area * 1.05 && (w > widthMm + 0.5 || h > heightMm + 0.5))
                return (w, h);
        }

        return (Math.Max(widthMm * 1.25, 148), Math.Max(heightMm * 1.25, 210));
    }

    private static string ResolveSscc(string? sscc)
    {
        if (string.IsNullOrWhiteSpace(sscc))
            return Gs1Identity.NewSscc();

        var digits = new string(sscc.Where(char.IsDigit).ToArray());
        if (!Gs1Identity.IsSscc(digits))
            throw new ArgumentException("El SSCC debe tener 18 dígitos con dígito de control válido.");
        return digits;
    }

    private static GlobalLabelSymbol ToSymbol(MaterialBarcodeView barcode) =>
        new(FormatForScheme(barcode.Scheme), barcode.NormalizedValue, barcode.NormalizedValue);

    private static string FormatForScheme(string scheme) =>
        scheme switch
        {
            "Gtin8" => "ean8",
            "Gtin12" => "upca",
            "Gtin13" => "ean13",
            "Gtin14" => "itf14",
            _ => "code128",
        };

    private static string DataTitle(string scheme) =>
        scheme switch
        {
            "Gtin8" => "GTIN-8",
            "Gtin12" => "GTIN-12",
            "Gtin13" => "GTIN-13",
            "Gtin14" => "GTIN-14",
            _ => "CODE",
        };

    private static int SchemeRank(string scheme) =>
        scheme switch
        {
            "Gtin13" => 0,
            "Gtin12" => 1,
            "Gtin8" => 2,
            _ => 9,
        };

    private static string ToStyleToken(GlobalLabelStyle style) =>
        style switch
        {
            GlobalLabelStyle.Passport => "passport",
            GlobalLabelStyle.TradeItem => "tradeItem",
            GlobalLabelStyle.CasePack => "casePack",
            GlobalLabelStyle.LogisticsUnit => "logisticsUnit",
            _ => style.ToString(),
        };

}
