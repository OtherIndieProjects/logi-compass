using System.Text.Json;
using AAALogistics.Domain.Identification;

namespace AAALogistics.Domain.Board;

public static class BoardRules
{
    public static readonly string[] Kinds =
    [
        "location-slot",
        "asn",
        "receipt-variance",
        "floor-exception",
        "count-plan",
        "pick-method",
        "pack-check",
        "staging-load",
        "stock-status-change",
        "count-session",
        "trace",
        "recall",
        "sscc-issue",
        "desadv",
        "recadv",
        "orders-edi",
        "invoic-edi",
        "catch-weight",
        "date-pair",
        "temperature-class",
        "kit",
        "vas",
        "task-recovery",
        "pod",
        "delivery-note",
        "cross-dock",
        "slotting",
        "cubing",
        "grai",
        "location-label",
        "offline-scan",
        "removal-policy",
        "serial-unit",
        "replenishment",
        "fiscal-event",
        "deca",
        "ecmr",
        "dock-appointment",
        "warehouse-charge",
        "carrier-label",
        "intrastat",
    ];

    public static string Validate(string kind, string payloadJson, Func<string, bool> ssccAlreadyIssued)
    {
        if (!Kinds.Contains(kind, StringComparer.Ordinal))
        {
            throw new ArgumentException($"Tipo de registro desconocido: {kind}.");
        }

        using var doc = JsonDocument.Parse(string.IsNullOrWhiteSpace(payloadJson) ? "{}" : payloadJson);
        var root = doc.RootElement;
        if (root.ValueKind != JsonValueKind.Object)
        {
            throw new ArgumentException("El cuerpo tiene que ser un objeto.");
        }

        switch (kind)
        {
            case "location-slot":
                Require(root, "locationId");
                Require(root, "role");
                var role = root.GetProperty("role").GetString();
                if (role is not (
                    "dock" or "staging" or "reserve" or "pick" or "quality"
                    or "returns" or "scrap" or "quarantine" or "transit"))
                {
                    throw new ArgumentException("Rol de hueco no reconocido.");
                }

                break;
            case "asn":
                Require(root, "number");
                break;
            case "receipt-variance":
                Require(root, "variance");
                var variance = root.GetProperty("variance").GetString();
                if (variance is not ("over" or "short" or "damage" or "wrong-item" or "wrong-lot"))
                {
                    throw new ArgumentException("La diferencia es over, short, damage, wrong-item o wrong-lot.");
                }

                Require(root, "reason");
                break;
            case "floor-exception":
                Require(root, "code");
                var code = root.GetProperty("code").GetString();
                if (code is not ("missing" or "inaccessible" or "partial"))
                {
                    throw new ArgumentException("La excepción es missing, inaccessible o partial.");
                }

                Require(root, "followUp");
                break;
            case "count-plan":
                Require(root, "abcClass");
                break;
            case "pick-method":
                Require(root, "method");
                var method = root.GetProperty("method").GetString();
                if (method is not (
                    "discrete" or "batch" or "cluster" or "zone" or "pick-and-pass" or "bulk"))
                {
                    throw new ArgumentException("Método de preparación no reconocido.");
                }

                break;
            case "sscc-issue":
                var sscc = Require(root, "sscc");
                if (sscc.Length != 18 || !Gs1Identity.IsSscc(sscc))
                {
                    throw new ArgumentException("El SSCC tiene 18 dígitos GS1.");
                }

                if (ssccAlreadyIssued(sscc))
                {
                    throw new ArgumentException("Ese SSCC se usó hace menos de un año.");
                }

                break;
            case "catch-weight":
                Require(root, "kilograms");
                break;
            case "date-pair":
                Require(root, "bestBefore");
                Require(root, "expiry");
                break;
            case "temperature-class":
                Require(root, "tempClass");
                break;
            case "kit":
                var mode = Require(root, "mode");
                if (mode is not ("stock" or "order"))
                {
                    throw new ArgumentException("El kit es stock u order.");
                }

                break;
            case "vas":
                var vas = Require(root, "task");
                if (vas is not ("label" or "repack" or "ticket"))
                {
                    throw new ArgumentException("El valor añadido es label, repack o ticket.");
                }

                break;
            case "removal-policy":
                var policy = Require(root, "policy");
                if (policy is not ("FEFO" or "FIFO" or "LIFO" or "nearest"))
                {
                    throw new ArgumentException("La política es FEFO, FIFO, LIFO o nearest.");
                }

                break;
            case "carrier-label":
                var carrier = Require(root, "carrier");
                if (carrier is not ("seur" or "mrw" or "correos" or "gls" or "dhl"))
                {
                    throw new ArgumentException("La agencia es seur, mrw, correos, gls o dhl.");
                }

                break;
            case "dock-appointment":
                Require(root, "slotStart");
                Require(root, "door");
                break;
            case "warehouse-charge":
                Require(root, "chargeType");
                Require(root, "quantity");
                break;
            case "fiscal-event":
                Require(root, "eventType");
                Require(root, "invoiceId");
                break;
            case "deca":
            case "ecmr":
                Require(root, "reference");
                break;
            case "pod":
                Require(root, "deliveryId");
                break;
            case "recall":
                Require(root, "lotCode");
                break;
            case "offline-scan":
                Require(root, "scannedAtUtc");
                Require(root, "code");
                break;
            case "serial-unit":
                Require(root, "serial");
                break;
        }

        return root.GetRawText();
    }

    private static string Require(JsonElement root, string name)
    {
        if (!root.TryGetProperty(name, out var value)
            || value.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined)
        {
            throw new ArgumentException($"Falta {name}.");
        }

        var text = value.ValueKind == JsonValueKind.String
            ? value.GetString() ?? string.Empty
            : value.GetRawText();
        if (string.IsNullOrWhiteSpace(text))
        {
            throw new ArgumentException($"Falta {name}.");
        }

        return text.Trim();
    }
}
