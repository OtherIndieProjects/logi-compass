# Matriz de cobertura GS1 para release

Estado de referencia para bloquear subida a GitHub hasta cerrar todos los puntos.

## Simbologías y parsing

| Alcance | Parseo | Persistencia | Resolución `/rf/scan` | Etiqueta `/labels.png` | Estado |
|---|---|---|---|---|---|
| GTIN-8 | `Gs1Identity.Parse()` + check digit | `material_barcodes` | Sí (por `normalized_value`) | `ean8` | OK |
| GTIN-12 (UPC-A) | `Gs1Identity.Parse()` + check digit | `material_barcodes` | Sí | `upca` | OK |
| GTIN-13 (EAN-13) | `Gs1Identity.Parse()` + check digit | `material_barcodes` | Sí | `ean13` | OK |
| GTIN-14 (ITF-14 / DUN) | `TryGtin14()` | `material_barcodes` | Sí | `itf14` | OK |
| SSCC-18 | `IsSscc()` + check digit | `handling_units` | Sí (kind `SSCC`) | `code128`/`qr` (payload) | OK |
| GS1-128 (AIs) | Element string con paréntesis/FNC1 | Parcial por payload de scan | Sí | `code128` (render) | OK |
| GS1 QR / Digital Link | URL parser | payload scan | Sí | `qr` | OK |
| GS1 DataMatrix | parser por texto escaneado | payload scan | Sí | `datamatrix` | OK |
| Etiqueta global material | payload desde maestros | N/A | N/A | `/materials/{id}/label.png` + `.json` (passport/tradeItem/casePack/logisticsUnit, portrait/landscape, fit→422) | OK |

## AIs críticos obligatorios

| AI | Significado | Soporte |
|---|---|---|
| `00` | SSCC | OK |
| `01` | GTIN del artículo | OK |
| `02` | GTIN contenido | OK |
| `10` | Lote | OK |
| `11` | Producción | OK |
| `15` | Consumo preferente | OK |
| `17` | Caducidad | OK |
| `21` | Serie | OK |
| `30` | Cantidad variable | OK |
| `37` | Cantidad de unidades logísticas | OK |
| `240` | Id adicional artículo | OK |
| `422` | País de origen | OK |
| `91-99` | Internos empresa | OK |

## Reglas funcionales de negocio

| Regla | Implementación | Estado |
|---|---|---|
| Un código único no puede pertenecer a 2 artículos | índice único `material_barcodes.normalized_value` | OK |
| SSCC no se ubica como artículo | `ResolveRfScanAsync()` devuelve `kind=SSCC` | OK |
| Cantidad AI `30/37` se proyecta a unidades base | `BaseUnits = scannedQuantity * packQuantity` | OK |
| Material conserva partida y origen | `materials.commodity_code`, `materials.country_of_origin` | OK |
| App de productos separada de campa | `SiteKind=Almacen` en mapper | OK |

## Criterio de salida

- No hay celdas en estado distinto de `OK`.
- Todos los tests GS1 pasan en dominio e integración.
- Build Release de servidor y clientes en verde.
