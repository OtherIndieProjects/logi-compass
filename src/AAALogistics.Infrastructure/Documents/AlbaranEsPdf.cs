using System.Globalization;
using AAALogistics.Domain.Billing;

namespace AAALogistics.Infrastructure.Documents;

/// <summary>
/// Albarán de transporte/logística estilo España (papel propio cuando no hay talonario).
/// Campos prácticos: nº, fecha, remitente, destinatario, transportista/matrícula,
/// bultos/peso, líneas, observaciones, cajas firma remitente / transportista / destinatario.
/// </summary>
public sealed class AlbaranEsModel
{
    public string DocumentNumber { get; init; } = string.Empty;

    public string DocumentDate { get; init; } = string.Empty;

    public string? BrandDisplayName { get; init; }

    public IReadOnlyList<string> RemitenteLines { get; init; } = [];

    public IReadOnlyList<string> DestinatarioLines { get; init; } = [];

    public IReadOnlyList<string> TransportLines { get; init; } = [];

    public IReadOnlyList<string> MetaLines { get; init; } = [];

    public IReadOnlyList<AlbaranEsLine> Lines { get; init; } = [];

    public IReadOnlyList<string> ObservationLines { get; init; } = [];

    public string? FooterNote { get; init; }
}

public sealed record AlbaranEsLine(
    string Concept,
    string Quantity,
    string Unit,
    string Warehouse);

public static class AlbaranEsPdf
{
    private const double PageLeft = 40;
    private const double PageRight = 572;
    private const double PageWidth = PageRight - PageLeft;

    private static readonly double[] LineCols = [280, 70, 60, 122];

    public static AlbaranEsModel FromParts(
        IssuerFiscalProfile? issuer,
        string number,
        DateOnly documentDate,
        IEnumerable<string> destinatario,
        IEnumerable<string> transport,
        IEnumerable<string> meta,
        IEnumerable<AlbaranEsLine> lines,
        IEnumerable<string> observations,
        string? brandDisplayName = null,
        string? footerNote = null) =>
        new()
        {
            DocumentNumber = number,
            DocumentDate = documentDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            BrandDisplayName = string.IsNullOrWhiteSpace(brandDisplayName)
                ? null
                : brandDisplayName.Trim(),
            RemitenteLines = CommercialPdf.IssuerHeaderLines(issuer),
            DestinatarioLines = destinatario.ToArray(),
            TransportLines = transport.ToArray(),
            MetaLines = meta.ToArray(),
            Lines = lines.ToArray(),
            ObservationLines = observations.ToArray(),
            FooterNote = footerNote,
        };

    public static byte[] Render(AlbaranEsModel model, byte[]? pngBytes = null)
    {
        ArgumentNullException.ThrowIfNull(model);
        var g = new PdfCanvas();
        MinimalPdf.SealPlacement? sealPlacement = null;
        var y = 780.0;

        g.FillRect(PageLeft, y - 4, PageWidth, 6, gray: 0.22);
        y -= 16;
        if (!string.IsNullOrWhiteSpace(model.BrandDisplayName))
        {
            g.TextLeft(PageLeft, y, 8, bold: true, Truncate(model.BrandDisplayName!, 48));
            y -= 12;
        }

        // Title + number band.
        const double titleH = 48;
        var titleBottom = y - titleH;
        g.StrokeRect(PageLeft, titleBottom, PageWidth, titleH);
        g.FillRect(PageLeft, y - 18, PageWidth, 18, gray: 0.22);
        g.TextLeft(PageLeft + 8, y - 13, 12, bold: true, "ALBARÁN DE ENTREGA", white: true);
        g.TextLeft(PageLeft + 8, y - 34, 11, bold: true, Truncate($"Nº {model.DocumentNumber}", 40));
        g.TextRight(PageRight - 8, y - 34, 10, bold: false, $"Fecha {model.DocumentDate}");
        y = titleBottom - 12;

        // Remitente | Destinatario
        var rem = model.RemitenteLines.Take(5).ToArray();
        var dest = model.DestinatarioLines.Take(5).ToArray();
        const double gap = 10;
        var half = (PageWidth - gap) / 2;
        var remH = Math.Max(52, 18 + rem.Length * 11 + 8);
        var destH = Math.Max(52, 18 + dest.Length * 11 + 8);
        var partyH = Math.Max(remH, destH);
        var partyBottom = y - partyH;
        DrawLabeledBox(g, PageLeft, partyBottom, half, partyH, "Remitente", rem);
        DrawLabeledBox(g, PageLeft + half + gap, partyBottom, half, partyH, "Destinatario", dest);
        y = partyBottom - 10;

        // Transportista / meta
        var transport = model.TransportLines.Take(4).ToArray();
        var meta = model.MetaLines.Take(4).ToArray();
        var trH = Math.Max(44, 18 + Math.Max(1, transport.Length) * 11 + 8);
        var metaH = Math.Max(44, 18 + Math.Max(1, meta.Length) * 11 + 8);
        var midH = Math.Max(trH, metaH);
        var midBottom = y - midH;
        DrawLabeledBox(
            g,
            PageLeft,
            midBottom,
            half,
            midH,
            "Transportista / vehículo",
            transport.Length == 0 ? ["— (completar a mano si aplica)"] : transport);
        DrawLabeledBox(
            g,
            PageLeft + half + gap,
            midBottom,
            half,
            midH,
            "Datos de entrega",
            meta.Length == 0 ? ["—"] : meta);
        y = midBottom - 12;

        // Merchandise grid.
        string[] headers = ["Mercancía", "Cant.", "Ud.", "Almacén"];
        bool[] rightAlign = [false, true, false, false];
        const double headerRowH = 16;
        const double bodyRowH = 15;
        var rows = model.Lines.Take(22).ToArray();
        if (rows.Length == 0)
        {
            rows = [new AlbaranEsLine("(Sin líneas)", "—", "—", "—")];
        }

        var tableH = headerRowH + rows.Length * bodyRowH;
        var tableBottom = y - tableH;
        g.FillRect(PageLeft, y - headerRowH, PageWidth, headerRowH, gray: 0.85);
        DrawTableGrid(g, PageLeft, tableBottom, PageWidth, tableH, LineCols, bodyRowH, rows.Length);
        DrawRowCells(g, PageLeft, y - headerRowH, headerRowH, LineCols, headers, rightAlign, true, 8);
        var rowTop = y - headerRowH;
        foreach (var row in rows)
        {
            rowTop -= bodyRowH;
            DrawRowCells(
                g,
                PageLeft,
                rowTop,
                bodyRowH,
                LineCols,
                [
                    Truncate(row.Concept, 48),
                    Truncate(row.Quantity, 10),
                    Truncate(row.Unit, 8),
                    Truncate(row.Warehouse, 18),
                ],
                rightAlign,
                false,
                8);
        }

        y = tableBottom - 10;
        if (model.Lines.Count > rows.Length)
        {
            g.TextLeft(PageLeft, y, 8, bold: false, "… (más líneas omitidas en esta página)");
            y -= 12;
        }

        // Observaciones
        var obs = model.ObservationLines.Take(4).ToArray();
        var obsH = Math.Max(36, 18 + Math.Max(1, obs.Length) * 11 + 6);
        var obsBottom = y - obsH;
        DrawLabeledBox(
            g,
            PageLeft,
            obsBottom,
            PageWidth,
            obsH,
            "Observaciones",
            obs.Length == 0 ? ["—"] : obs);
        y = obsBottom - 10;

        if (!string.IsNullOrWhiteSpace(model.FooterNote))
        {
            g.TextLeft(PageLeft, y, 7, bold: false, Truncate(model.FooterNote!, 100));
            y -= 10;
        }

        // Three signature boxes (ES talonario style).
        string[] labels = ["Firma remitente", "Firma transportista", "Firma destinatario"];
        const double boxH = 78;
        const double gapBoxes = 8;
        var boxW = (PageWidth - gapBoxes * 2) / 3;
        var bandBottom = Math.Max(34, Math.Min(y - boxH, 118 - boxH));
        for (var i = 0; i < 3; i++)
        {
            var bx = PageLeft + i * (boxW + gapBoxes);
            g.StrokeRect(bx, bandBottom, boxW, boxH);
            g.FillRect(bx, bandBottom + boxH - 14, boxW, 14, gray: 0.92);
            g.StrokeRect(bx, bandBottom + boxH - 14, boxW, 14);
            g.TextLeft(bx + 4, bandBottom + boxH - 11, 7, bold: true, Truncate(labels[i], 26));
            if (pngBytes is not null && i == 0)
            {
                sealPlacement = new MinimalPdf.SealPlacement(
                    bx + 6,
                    bandBottom + 8,
                    boxW - 12,
                    boxH - 26);
            }
            else
            {
                g.TextLeft(
                    bx + 4,
                    bandBottom + boxH / 2 - 2,
                    7,
                    bold: false,
                    "Espacio para firmar / sellar",
                    grayText: true);
            }
        }

        g.FillRect(PageLeft, 22, PageWidth, 3, gray: 0.22);
        return MinimalPdf.FromContentStream(
            g.ToString(),
            pngBytes,
            includeBoldFont: true,
            sealPlacement: sealPlacement);
    }

    private static void DrawLabeledBox(
        PdfCanvas g,
        double x,
        double bottom,
        double w,
        double h,
        string title,
        IReadOnlyList<string> lines)
    {
        var top = bottom + h;
        g.StrokeRect(x, bottom, w, h);
        g.FillRect(x, top - 14, w, 14, gray: 0.90);
        g.StrokeRect(x, top - 14, w, 14);
        g.TextLeft(x + 6, top - 11, 9, bold: true, Truncate(title, 40));
        var ty = top - 26;
        foreach (var line in lines)
        {
            g.TextLeft(x + 6, ty, 8, bold: false, Truncate(line, 48));
            ty -= 11;
        }
    }

    private static void DrawTableGrid(
        PdfCanvas g,
        double left,
        double bottom,
        double width,
        double height,
        double[] cols,
        double bodyH,
        int bodyRows)
    {
        g.StrokeRect(left, bottom, width, height);
        var headerY = bottom + bodyRows * bodyH;
        g.HLine(left, left + width, headerY);
        for (var i = 1; i < bodyRows; i++)
        {
            g.HLine(left, left + width, bottom + i * bodyH);
        }

        var x = left;
        for (var c = 0; c < cols.Length - 1; c++)
        {
            x += cols[c];
            g.VLine(x, bottom, bottom + height);
        }
    }

    private static void DrawRowCells(
        PdfCanvas g,
        double left,
        double rowBottom,
        double rowH,
        double[] cols,
        string[] values,
        bool[] rightAlign,
        bool bold,
        double size)
    {
        var x = left;
        var textY = rowBottom + (rowH - size) / 2 + 1;
        for (var i = 0; i < cols.Length && i < values.Length; i++)
        {
            const double pad = 4;
            if (rightAlign[i])
            {
                g.TextRight(x + cols[i] - pad, textY, size, bold, values[i]);
            }
            else
            {
                g.TextLeft(x + pad, textY, size, bold, values[i]);
            }

            x += cols[i];
        }
    }

    private static string Truncate(string value, int max) =>
        value.Length <= max ? value : value[..Math.Max(0, max - 1)] + "…";
}
