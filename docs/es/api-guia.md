# Guía de la API — Logi Compass (Servidor)

**Producto:** AAA Logistics Studio / Logi Compass  
**Versión API:** `v1` · superficie interna `/api/v1/internal`  
**Fecha:** 2026-12-08 (Europe/Madrid) · Release **1.4.0**  
**OpenAPI:** `http://127.0.0.1:5088/openapi/v1.json` (documento curado del núcleo; fuente `src/AAALogistics.Host/openapi/v1.json`)  
**UI interactiva (Scalar):** `http://127.0.0.1:5088/scalar`  
**Contratos C#:** `src/AAALogistics.Contracts/ApiRoutes.cs` (catálogo completo de rutas)  
**Marca (UI/PDF):** `GET/PUT /api/v1/internal/branding` (+ `/branding/logo`) — distinto de `issuer-fiscal`

Esta guía documenta la **API completa del Servidor** para clientes oficiales (Avalonia) y apps propias (**GestionAlmacenProductos**, **GestionAlmacenVehiculos**, futuros GestionAlmacen*).  
Ver también: [`crear-app-logi-compass.md`](./crear-app-logi-compass.md).

---

## 1. Arquitectura

| Pieza | Rol |
|-------|-----|
| **Servidor** (`AAALogistics.Server`) | Minimal API + JWT + PostgreSQL. Dos listeners. |
| Puerto **interno** (defecto `5088`) | `/api/v1/internal/**`, `/health/**`, `/openapi/**`, `/scalar/**`, hub SignalR |
| Puerto **portal** (defecto `5089`) | Solo `/api/v1/portal/**` + health (B2B clientes). **Sin** `/hubs/*`, OpenAPI ni Scalar. |
| Cliente Avalonia | App de oficina/RF oficial |
| App personalizada | Cualquier HTTP client contra el **mismo Servidor** |

Base URL típica en este PC:

```text
http://127.0.0.1:5088
```

---

## 2. Autenticación

### Login

`POST /api/v1/internal/auth/login`

```json
{
  "userName": "admin",
  "password": "••••••••"
}
```

Respuesta (simplificada): `accessToken`, `refreshToken`, permisos/roles.  
Usar en cabecera:

```http
Authorization: Bearer <accessToken>
```

### Refresh / logout

- `POST /api/v1/internal/auth/refresh`
- `POST /api/v1/internal/auth/logout`

### Autenticación (sin TOTP)

El producto usa **usuario + contraseña + rangos/permisos**. No hay autenticador TOTP ni step-up de aplicación.  
Los antiguos endpoints `/auth/2fa/*` y `/auth/step-up` responden con códigos `AAA-AUTH-2FA-REMOVED` / `AAA-AUTH-STEPUP-REMOVED`.

### Errores

Problemas en `application/problem+json` con extensión `code` (`AAA-…`) y `traceId`.

| HTTP | Significado |
|------|-------------|
| 401 | Sin token / inválido |
| 403 | Sin permiso |
| 404 | Recurso inexistente |
| 409 | Conflicto (p. ej. número duplicado) |
| 429 | Rate limit auth |

---

## 3. Permisos (RBAC)

Los endpoints usan políticas `AppPermissions.*` (p. ej. `Stock.Read`, `SalesOrder.Create`, `GoodsReceipt.Post`, `Invoice.Issue`).  
Tras login, consultar `GET /api/v1/internal/me` para la lista efectiva.  
Rangos de usuario (Admin/Ventas/Almacén/…) se administran en Cuentas; una app debe ocultar acciones sin permiso.

### 3.1 Ámbito de planta

Un usuario que no es administrador solo opera los almacenes de su planta (o de su sociedad, si no tiene planta concreta). Sin planta ni sociedad, `GET /deliveries` y `GET /goods-receipts` responden lista vacía. Unirse a la preparación, marcarla preparada, ver el picking o confirmarlo sobre un pedido de otra planta responde `AAA-SCOPE-0001`.

`POST /warehouses` sin planta asignada responde `AAA-SCOPE-0001`, salvo el administrador.

La apertura de stock (tipo `Opening`) exige el permiso de importación de apertura. Un ajuste normal no la sustituye (`AAA-ADJUSTMENT-0004`).

Un recuento con el mismo material repetido responde `AAA-COUNT-0008`.

Completar una orden de fabricación descuenta los componentes y da de alta el terminado en el mismo apunte, una sola vez.

El contraste de tres vías rechaza una factura sin líneas (`AAA-STU-0213`). Contabilizar dos veces la misma factura de proveedor responde `AAA-STU-0313`.

---

## 4. Mapa de dominios (API completa)

### 4.1 Auth e identidad

| Método | Ruta | Notas |
|--------|------|-------|
| POST | `/auth/login` | JWT |
| POST | `/auth/refresh` | |
| POST | `/auth/logout` | |
| POST | `/auth/change-password` | |
| GET | `/me` | Usuario + permisos |
| GET/POST | `/users` | Alta trabajadores (Admin) |

Prefijo real: `/api/v1/internal`.

### 4.2 Maestros

| Recurso | Rutas clave |
|---------|-------------|
| UdM | `GET/POST /units`, ensure-defaults |
| Materiales | `GET/POST/PUT /materials`, lots, deletion-requests; campos opcionales `commodityCode`, `countryOfOrigin` |
| Códigos de barras GS1 | `GET/POST /materials/{id}/barcodes`, `DELETE /materials/{id}/barcodes/{barcodeId}` → `MaterialBarcodeResponse` |
| Etiquetas PNG (simbología) | `GET /labels.png?format=ean13\|itf14\|code128\|qr\|datamatrix&value=…` (+ opc. `width`, `height`, `dpi`) |
| Etiqueta global material | `GET /materials/{id}/label.png` y `…/label.json` (estilos GS1 + orientación + fit-to-media) |
| Almacenes | `GET/POST/PUT/DELETE /warehouses`, `GET /warehouses/{id}` — query `?siteKind=Almacen\|Campa\|Nave\|Generic`, `?activeOnly=true` (solo activos; defecto `false`) |
| Ciclo de vida maestros | `GET /masters/lifecycle/warehouses/{id}` y `…/locations/{id}` — `exists`, `lifecycleStatus`, `lifecycleLabel` (auditoría) |
| Proveedores / clientes | `/suppliers`, `/customers` |
| Ubicaciones | `GET/POST/PUT/DELETE /warehouses/{warehouseId}/locations[/{locationId}]` |
| Rangos numeración docs | `GET/PUT /document-number-ranges` |

### 4.2.1 GS1 / RF para apps de almacén

| Método | Ruta | Notas |
|--------|------|-------|
| POST | `/rf/scan` | Body `{ "code": "…" }` → `RfScanResponseDto` (kind, gtin, gtin14, lot, expiry, baseUnits, sscc, commodityCode…) |
| GET | `/materials/{id}/barcodes` | Lista EAN/DUN/etc. del material |
| POST | `/materials/{id}/barcodes` | Body `{ "code", "packQuantity" }` |
| DELETE | `/materials/{id}/barcodes/{barcodeId}` | Baja de código |
| GET | `/labels.png` | PNG de simbología; formatos: `ean8`, `ean13`, `upca`, `itf14`, `code128`, `qr`, `datamatrix`. Opcional: `width`, `height`, `dpi` (px / escala) |
| GET | `/materials/{id}/label.png` | **Etiqueta global** compuesta (texto + códigos). Query: `style`=`passport`\|`tradeItem`\|`casePack`\|`logisticsUnit`, `orientation`=`portrait`\|`landscape`, `widthMm`, `heightMm`, `dpi`, opc. `lotId`, `sscc`, `shipFrom`, `shipTo`. Tipografía adaptativa: si no cabe → **422** con `recommendedWidthMm`/`recommendedHeightMm`. Cabeceras: `X-Label-Style`, `X-Label-Orientation`, `X-Label-Content-Hash`, `X-Label-Font-Mm`. |
| GET | `/materials/{id}/label.json` | Mismo contrato de datos (campos + símbolos) sin rasterizar; útil para auditoría o clientes que compongan localmente. |
| GET | `/warehouses?siteKind=Almacen` | Filtra campas vs almacenes de producto |

**Estilos globales (GS1 Logistic Label Guideline):**

- `passport` — ficha de almacén: todos los campos rellenados (nombre, código, UoM, EAN, DUN/pack, HS, origen, lote…).
- `tradeItem` — unidad de venta (requiere GTIN 8/12/13).
- `casePack` — caja/outer (requiere GTIN-14 / ITF-14).
- `logisticsUnit` — unidad logística: bloques GS1; SSCC (AI 00) siempre el código inferior; landscape = texto izq. / códigos der.

Apps tipo **GestionAlmacenProductos** usan `SiteKind=Almacen` + scan/barcodes; **GestionAlmacenVehiculos** suele usar `SiteKind=Campa` (sin barcodes).

**Desactivar vs eliminar almacén**

- **Desactivar:** `PUT /warehouses/{id}` con `{ "isActive": false }` — el maestro sigue visible; `lifecycleStatus=Deactivated`; no admite nuevas ubicaciones ni operaciones que exijan almacén activo.
- **Eliminar:** `DELETE /warehouses/{id}` — tombstone (`Deleted`, oculto del listado); exige stock cero, sin reservas ni referencias bloqueantes; permiso `Warehouse.Manage`. El step-up TOTP está retirado. Para comprobar un Id tras borrado, use `GET /masters/lifecycle/warehouses/{id}`.

### 4.3 Compras (MM)

| Flujo | Rutas |
|-------|-------|
| Pedido compra | `GET/POST /purchase-orders`, cancel-open, close, `{id}/pdf` |
| Recepción (GR) | `POST /goods-receipts/post`, `GET /goods-receipts`, `{id}/pdf` |

### 4.4 Ventas y presupuestos (SD)

| Flujo | Rutas |
|-------|-------|
| Presupuestos | `GET/POST /quotes`, send/accept/reject, `{id}/pdf` |
| Pedidos venta | `GET/POST /sales-orders`, confirm/cancel/close/reject, `{id}/pdf` |
| Preparación | `/sales-orders/{id}/prep…` (join/leave/picks/mark-prepared) |
| Entrega (DN/PGI) | `POST /deliveries/post`, `GET /deliveries`, `{id}/pdf`, packing-list |
| HU / SSCC | `/handling-units` |
| Devoluciones | `/sales-returns/post` |

### 4.5 Inventario / RF (IM+WM)

| Flujo | Rutas |
|-------|-------|
| Stock | `GET /stock`, below-minimum, reconcile |
| Movimientos | `GET /stock/movements`, reverse |
| Transfer / putaway / ajuste | `…/transfers/post`, putaway, adjustments |
| Conteos | `/stock/counts` + post |
| RF scan | `POST /rf/scan` (ver §4.2.1) |
| SignalR | hub `/hubs/operations` |

**Apertura y recuento, solo raíz.** El ajuste `Opening` se rechaza si ya existe un movimiento de ese material en el almacén, o si hay saldo `Available` con cantidad mayor que cero en cualquier ubicación. `POST /stock/counts` y su contabilización se rechazan si el material tiene cantidad fuera de la ubicación raíz (`Kind = Root`, o código `DEFAULT`) o con lote. El recuento solo cuadra la raíz sin lote.

### 4.6 Facturación (FI) e identidad empresa

| Flujo | Rutas |
|-------|-------|
| Emisor (mi empresa) | `GET/PUT /issuer-fiscal` (+ sellos PNG) |
| Facturas | `GET/POST /invoices`, `{id}/pdf`, rectify |
| Series | por código en emisión |

### 4.7 Oficina / transporte

| Flujo | Rutas |
|-------|-------|
| Transportistas | `/carriers` |
| CMR | `POST/GET /cmr`, `{id}/pdf` |

### 4.8 Informes y auditoría

| Flujo | Rutas |
|-------|-------|
| Pedidos por estado / OTIF / stock PDF | `/reports/…` |
| Auditoría | `/audit/entries`, export, verify, checkpoints, retention |

### 4.9 Chat multi-app (mediador Logi)

Historial en Postgres; tiempo real por SignalR. Las apps (Productos, Vehículos, …) solo hablan con el Servidor (VPS o lab); no hay P2P.

| Método | Ruta | Notas |
|--------|------|-------|
| GET | `/chat/channels` | Global + dept + DMs del usuario (`Chat.Read`) |
| POST | `/chat/direct` | Body `{ "otherUserId" }` → canal DM |
| GET | `/chat/channels/{id}/messages` | `?beforeUtc=&take=` historial |
| POST | `/chat/channels/{id}/messages` | Body `{ "body", "clientApp?" }` (`Chat.Post`) |
| POST | `/chat/channels/{id}/read` | Marca leído |
| Hub | `/hubs/chat` | `SubscribeChannel` / `UnsubscribeChannel`; evento `chatMessage` |

Canales de sistema sembrados: `global`, `dept:productos`, `dept:vehiculos`, `dept:ventas`. Los DM exigen membresía también en el hub (`SubscribeChannel`).  
`clientApp` en el body del mensaje distingue el origen (p. ej. `productos`, `vehiculos`, `ventas`).

JWT en hub: cabecera Bearer o query `access_token` (WebSockets). Puerto interno (5088) permite `/hubs/*`.

### 4.10 Portal B2B

Puerto **5089**, prefijo `/api/v1/portal`: login, catálogo, pedidos cliente, registro.  
No mezclar tokens internal/portal (audiencias JWT distintas).

### 4.11 Studio / Lab / integraciones

Prefijo `/api/v1/internal/studio/…` y rutas de appendix/industriales: precios, RMA, BOM, FI journal, aging, SAP OData mock, etc. Útiles para ampliaciones; el núcleo almacén/oficina no las requiere.

---

## 5. Flujos típicos (curl)

Sustituya `TOKEN` y GUIDs.

### 5.1 Login + stock

```bash
curl -s -X POST http://127.0.0.1:5088/api/v1/internal/auth/login \
  -H "Content-Type: application/json" \
  -d "{\"userName\":\"admin\",\"password\":\"SECRETO\"}"

curl -s http://127.0.0.1:5088/api/v1/internal/stock \
  -H "Authorization: Bearer TOKEN"
```

### 5.2 Pedido venta → prep → entrega

1. `POST /sales-orders` con `lines[]` (materialId, quantity)  
2. `POST /sales-orders/{id}/confirm`  
3. Prep: join + confirm picks + mark-prepared  
4. `POST /deliveries/post` (solo si estado Preparado / Parcial)  
5. `GET /deliveries/{id}/pdf`

### 5.3 Compra → recepción → PDF GR

1. `POST /purchase-orders`  
2. `POST /goods-receipts/post`  
3. `GET /goods-receipts?purchaseOrderId=…`  
4. `GET /goods-receipts/{id}/pdf`

### 5.4 Factura con datos de mi empresa

1. `PUT /issuer-fiscal` (razón social + CIF obligatorios)  
2. `POST /invoices` con líneas  
3. `GET /invoices/{id}/pdf` (incluye QR Verifactu LocalChain)

---

## 6. Idempotencia y posting

Operaciones críticas de stock, entrega, factura y confirmación de pedido exigen cabecera `Idempotency-Key`. La cabecera admite hasta 200 caracteres, pero el servidor guarda `{userId:N}:{clave}` (32 hexadecimales del usuario, dos puntos y la clave) en una columna de 200. El máximo efectivo de la clave enviada es **167** caracteres; por encima responde `AAA-IDEMPOTENCY-0001`.  
Los clientes satélite y la oficina Avalonia envían **una key por acción de negocio** (y una distinta por cada POST interno del flujo). La UI confirma mutaciones irreversibles y bloquea el botón mientras vuela la petición (anti doble clic / timeout). Si falta la clave, el cliente no inventa una nueva.

---

## 7. OpenAPI / Scalar

Con el Servidor en marcha (puerto interno):

1. Abrir **http://127.0.0.1:5088/scalar**  
2. JSON crudo: **http://127.0.0.1:5088/openapi/v1.json**  
3. Authorize → pegar Bearer token del login  
4. Probar endpoints

Documentación humana (esta guía) + OpenAPI generado desde Minimal API = fuente de verdad operativa.

---

## 8. Qué no es esta API

- No GraphQL / gRPC.  
- No sustituye el Cliente Avalonia: lo **complementa**.  
- Verifactu AEAT online no está; modo LocalChain + SIF/QR en PDF.  
- No publicar a GitHub.com sin orden explícita de Jose.

---

## 9. Referencias en el repo

| Archivo | Contenido |
|---------|-----------|
| `docs/es/api-guia.md` | Esta guía |
| `docs/es/crear-app-logi-compass.md` | Cómo montar una app tipo Kngloo |
| `docs/Guia-Logi-Compass.pdf` | Manual de usuario oficina |
| `src/AAALogistics.Contracts/ApiRoutes.cs` | Constantes de rutas |
| LogiCompass Servidor | Publish local This PC |
