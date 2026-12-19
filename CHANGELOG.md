# Changelog

## [1.6.0] — 2026-12-16

### Almacén y cadena

- Ficha de manejo: frío, alérgenos de la UE, peso variable, serie y hoja ADR/CLP con clase de almacenamiento LGK.
- El hueco tiene zona: temperatura, sin alérgeno, clase y cantidad máxima. Una colocación incompatible se rechaza.
- Una lectura fuera de banda abre una excursión. El stock de ese hueco pasa a calidad y se libera, se daña o se bloquea.
- Dispositivos del almacén y de la campa: cola de trabajo e impresión de etiqueta en el puesto que registró la impresora.
- El stock se puede pedir por almacén. El aviso de cambio llega por el hub de operaciones.

### Studio y puestos

- Chat, copias y manejo quedan en el menú de Studio, y solo se ven con el permiso correspondiente.
- Productos elige el tipo la primera vez y lo cambia desde el lateral. La ficha, el frío y la zona del hueco están en esas páginas.
- Operarios ya no pide el puerto de la báscula ni la impresora. La etiqueta sale en el puesto del almacén o de la campa.
- Vehículos enseña el inventario de campa en el mismo panel que el stock: código y cantidad.

## [Unreleased]

### Empaquetado Windows

- El ZIP incluye PostgreSQL embebido. `Iniciar Servidor.bat` arranca Postgres, espera a que acepte conexiones y después abre el servidor. No hace falta Docker para el paquete compilado.
- Requisito del PC: `dotnet tool install -g empg`.
- Scripts: `tools/ensure-embedded-postgres.ps1`, `tools/pack-release-zip.ps1`.
- Plantilla VPS: `appsettings.Production.json.example` dentro del ZIP.

### Marca

- Producto y ejecutables: **LogiCompass** (`LogiCompass.Client.exe`, `LogiCompass.Server.exe`, `LogiCompass.Portal.exe`). Iconos LC / GAP / GAV / GAO / AIO.

### Cliente y móvil

- Studio (PC): campo **Servidor** en el login, persistido en `%LocalAppData%\LogiCompass\connection.json`.
- Nuevo proyecto `AAALogistics.Mobile` (Android): login, resumen de almacenes y aprobaciones. Build: `tools/build-mobile.ps1`.

## [1.4.0] — 2026-12-08

### Alcance de planta

- Quien no es administrador necesita una planta asignada para crear un almacén. El almacén queda ligado a esa planta.
- Entregas, recepciones y preparación de pedidos se limitan a los almacenes de la planta. Sin planta ni sociedad, esas listas salen vacías.

### Stock y oficina

- Completar una orden de fabricación descuenta componentes y da de alta el terminado en el mismo apunte, una sola vez.
- La apertura de stock exige el permiso de apertura. Un ajuste normal no la sustituye.
- Un recuento no admite el mismo material dos veces.
- El contraste de tres vías no cuadra si la factura no tiene líneas.
- Contabilizar una factura de proveedor crea un único asiento.

### Portal

- Fuera de localhost la sesión del portal va en cookie HttpOnly. El token no se escribe en la página.

### Guías

- Manual de novatos v1.12 y guía de API alineados con esta release (`docs/es/`, PDF en `docs/`).

## [1.3.2] — 2026-12-02

### Empaquetado Windows

- El paquete compilado se llama **LogiCompass** (carpeta y asset `LogiCompass-Windows-x64.zip`), alineado con el producto.
- Scripts: `tools/pack-release-zip.ps1`, `tools/publish-logi-compass.ps1` (el antiguo `publish-logistic-solution.ps1` redirige).

## [1.3.1] — 2026-12-01

### Chat / contrato

- OpenAPI: `POST /api/v1/internal/chat/channels/{channelId}/read` documentado (alineado con REST y api-guia).

## [1.3.0] — 2026-11-30

### Chat multi-app (mediador)

- Canales Postgres: global, departamentos (`dept:productos` / `dept:vehiculos`) y DM 1:1.
- REST `/api/v1/internal/chat/*` + hub SignalR `/hubs/chat` (evento `chatMessage`).
- Permisos `Chat.Read` / `Chat.Post` en rangos operativos.
- Superficie 5088 permite `/hubs/*`; JWT `access_token` en query para WebSockets (VPS/remoto).

## [1.2.4] — 2026-11-29

### API genérica para programas personalizados

- Contratos públicos: `MaterialBarcodeResponse`; rutas barcodes + `GET /labels.png` documentadas.
- `GET /warehouses?siteKind=Almacen|Campa|Generic` para filtrar sitios de producto vs campa.
- OpenAPI / `api-guia` / `crear-app-logi-compass` alineados con GS1, RF scan y apps GestionAlmacen*.
- Tests de dominio/integración GS1 y cobertura HTTP de barcodes/labels.

### Base GS1 (incluida desde 1.2.3)

- Tabla `material_barcodes`, `Gs1Identity`, resolución RF con AI 01/10/17/37/00, commodity/origin en materiales.

## [1.2.3] — 2026-11-29

### Base genérica

- Adaptación para programas específicos (GestionAlmacenProductos / Vehiculos).
- Material barcodes, GS1 identity, etiquetas PNG y `SiteKind` en almacenes.

## [1.2.2] — 2026-11-28

### Arranque de prueba

- Credenciales de laboratorio restauradas y documentadas (código + ZIP):
  - Postgres `aaa_app` / `aaa_dev_only_change_me`
  - Admin primer arranque `admin` / `AdminLocalDev2026!`
- `deploy/.env.example` alineado con Development.
- Paquete Windows de Release arranca en Development de prueba (LEEME con las mismas credenciales).

## [1.2.1] — 2026-11-28

### Oficina y documentos

- PDF de albarán ES (Firma/Sello en factura comercial).
- Combos y flujos de oficina alineados con el árbol actual del Cliente.

### Estabilidad

- Auditoría: sin crash ante wipe vacío / crypto shred.
- Catálogo: borrar almacén/raíz y base sin maestros por defecto.

### Navegación y permisos

- Eliminado **Mapa Studio** del menú STUDIO.
- **Apariencia / Marca** al final de SISTEMA, solo Admin/Gerente.

### Repositorio público

- Cara GitHub sin documentación interna de estudio (ADR, spikes, threat-model de lab).

## [1.2.0] — 2026-11-22

### Oficina y facturación

- Multi-línea en presupuestos, pedidos de venta/compra y facturas; quitar línea del borrador.
- Factura desde pedido o albarán (DN→FI); líneas de factura en API y grid.
- PDF de recepción (GR), recibir/entregar abiertas, QR Verifactu en factura.
- Combos por número/etiqueta (sin pegar GUID) en oficina e inventario.
- Gate emisor (razón social + CIF) antes de emitir.
- Numeración documental en Cuentas; aging y stock valorado en Informes.

### API y documentación

- OpenAPI estático + Scalar en `http://127.0.0.1:5088/scalar`.
- Guías: `docs/es/api-guia.md`, `docs/es/crear-app-logi-compass.md`, `docs/Guia-API-Logi-Compass.pdf`.

### Marca del producto

- Panel **SISTEMA → Apariencia / Marca**: nombre, logo PNG/JPG y color de acento.
- API `GET/PUT /api/v1/internal/branding` (separado del perfil fiscal en Facturas).
- Cabecera del Cliente y PDFs comerciales usan la marca configurada.

### Repositorio y paquete

- Release GitHub con asset `LogisticSolution-Windows-x64.zip`.
- README con enlace de descarga y documentación de producto.

## [1.1.0-studio] — 2026-11-18

### Studio — base

- Marca de producto **AAA Logistics Studio** (Logi Compass = brújula logística dentro del studio) en `branding/brand.json`, Cliente (login/shell) y README.
- Menú **STUDIO** + **Mapa Studio** con `StudioModuleRegistry` (P0–P11) y ayuda (i) global sembrada para todos los módulos.
- Guía novato: sección **C.0 Mapa Studio**; identidad Studio en cabecera.
- Sin lógica SAP nueva en P0.

### Studio 1 — Precios / IVA / crédito / RMA

- Dominio + API `/studio` + UI con (i)/empty: tax codes, price conditions, credit summary, RMA.
- Guía C.0.1.

### Studio 2 — Compras MM avanzado

- Contratos marco, RFQ, 3-way match, valoración estándar/media, stub factura proveedor.
- Guía C.0.2.

### Studio 3 — Finanzas FI/CO lite (España)

- Plan de cuentas (seed ES), centros de coste, asientos, conciliación básica.
- Guía C.0.3.

### Studio 4 — Producción PP lite

- BOM, rutas, orden de fabricación, disparo MRP (Lab absorbido donde encaja).
- Guía C.0.4.

### Studio 5 — Calidad QM

- Planes de inspección, quality hold/release/reject, certificados.
- Guía C.0.5.

### Studio 6 — Multi sociedad / planta

- Plantas, enlace almacén, contexto de usuario (selector).
- Guía C.0.6.

### Studio 7 — Workflow aprobaciones

- Reglas, cola de peticiones, aprobar/rechazar (Oficina ampliada).
- Guía C.0.7.

### Studio 8 — Integration hub

- Conectores versionados, inbox, outbox existente expuesto.
- Guía C.0.8.

### Studio 9 — Reporting / BI

- Stock valorado, aging, OTIF passthrough.
- Guía C.0.9.

### Studio 10 — RRHH lite

- Fichas empleado ↔ user/cuentas; sin nómina completa.
- Guía C.0.10.

### Studio 11 — Extensibilidad

- Domain event log, plugins, transportes de configuración.
- Guía C.0.11.
- Migración EF `StudioModulesP1P11`.

## [1.0.0] — 2026-11-18

### Añadido

- Publicación del código limpio en repositorio GitHub privado `OtherIndieProjects/logi-compass`.
- README profesional en español (producto, audiencia, arquitectura, arranque Servidor+Cliente, mapa de menús, fuera de alcance, enlace a la guía PDF).
- Guía novato unificada v1.1 (100% menús): `docs/es/Guia-Logi-Compass.md` y PDF `docs/Guia-Logi-Compass.pdf`.

### Cubierto en la guía novato

- Antes de empezar, glosario al inicio, todos los menús de oficina con plantilla qué/para qué/datos/origen/pasos/después/errores/(i).
- Seis flujos punta a punta y anexo checklist / fuera de alcance.

### Fuera de alcance (explícito)

- Sin BOM.
- Sin IVA / descuentos en Maestros (IVA al emitir factura).
- Sin planta SAP / CAD de almacén inventada.

### Notas

- La guía PDF del proyecto queda en `docs/Guia-Logi-Compass.pdf` (sin rutas absolutas de usuario).
- No se incluyen secretos personales ni `bin/`/`obj/` en el repositorio.
