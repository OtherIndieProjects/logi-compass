using AAALogistics.Domain.Billing;
using AAALogistics.Infrastructure.Documents;

string Arg(string name, string fallback)
{
    var prefix = $"--{name}=";
    var hit = args.FirstOrDefault(a => a.StartsWith(prefix, StringComparison.OrdinalIgnoreCase));
    return hit is null ? fallback : hit[prefix.Length..];
}

var outDir = Arg(
    "out",
    Path.Combine(Path.GetTempPath(), "logi-compass-media-samples"));
Directory.CreateDirectory(outDir);

var issuer = new IssuerFiscalProfile(
    "Logi Compass Demo S.L.",
    "B12345678",
    "Calle Almacén 12",
    "Madrid",
    "28001",
    "ES");
issuer.ApplyCompanyDetails(
    "Logi Compass Demo S.L.",
    "B12345678",
    "Calle Almacén 12",
    "Madrid",
    "28001",
    "ES",
    "+34 910 000 000",
    "facturas@demo.local",
    null,
    "José Manuel",
    "Administrador",
    "ES9121000418450200051332",
    "Banco Demo",
    "Transferencia",
    30,
    IssuerFiscalProfile.DefaultLegalFooter,
    0m);

var factura = CommercialPdf.Create(
    issuer,
    "FACTURA",
    "A-00000001",
    [
        "Tipo: Ordinary",
        "Fecha expedición: 2026-11-22",
        "Vencimiento: 2026-12-22",
        "Pedido venta: SO-00000042",
    ],
    "Facturar a",
    ["Cliente Demo S.A.  CIF/NIF A87654321", "Av. Destino 5, 08001 Barcelona"],
    [
        new CommercialLineRow("MAT-001 — Palet EUR", "10", "12.50", "21", "125.00"),
        new CommercialLineRow("MAT-002 — Film stretch", "5", "8.00", "21", "40.00"),
    ],
    [
        "Base imponible 165.00 EUR",
        "IVA 21%  34.65 EUR",
        "TOTAL 199.65 EUR",
    ],
    [
        IssuerFiscalProfile.DefaultLegalFooter,
        "SIF muestra · Verifactu LocalChain",
        "[Espacio para sello / firma del emisor]",
    ],
    qrPayload: "VERIFACTU:SAMPLE-HASH",
    brandDisplayName: "Logi Compass",
    signatureBoxLabels: ["Firma", "Sello"],
    signatureImageBoxIndex: 1);

var facturaPath = Path.Combine(outDir, "factura-firma-sello-muestra.pdf");
await File.WriteAllBytesAsync(facturaPath, CommercialPdf.Render(factura));

var albaran = AlbaranEsPdf.FromParts(
    issuer,
    "DN-00000017",
    new DateOnly(2026, 11, 22),
    [
        "Cliente Demo S.A.",
        "CIF/NIF A87654321",
        "Av. Destino 5, 08001 Barcelona",
    ],
    [
        "Transportes Rápidos SL",
        "Matrícula 1234-BCD",
        "Observación ruta: muelle 3",
    ],
    [
        "Pedido venta: SO-00000042",
        "Bultos: 3",
        "Líneas: 2",
        "Incoterms: DAP",
    ],
    [
        new AlbaranEsLine("MAT-001 — Palet EUR", "10", "UD", "MAD-01"),
        new AlbaranEsLine("MAT-002 — Film stretch", "5", "UD", "MAD-01"),
    ],
    [
        "Albarán de transporte/logística (ES). No es factura ni CMR.",
        "CMR vinculado: CMR-00000003",
    ],
    brandDisplayName: "Logi Compass",
    footerNote: "Cajas de firma vacías para estampar a mano o con sello.");

var albaranPath = Path.Combine(outDir, "albaran-es-muestra.pdf");
await File.WriteAllBytesAsync(albaranPath, AlbaranEsPdf.Render(albaran));

Console.WriteLine(facturaPath);
Console.WriteLine(albaranPath);
