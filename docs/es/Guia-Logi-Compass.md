# Guía AAA Logistics Studio — Manual para novatos (v1.12)

**Fecha:** 2026-12-08 (Europe/Madrid)  
**Producto:** AAA Logistics Studio (Logi Compass = brújula logística; cliente Avalonia + servidor Host)  
**Público:** quien **no** sabe logística ni el programa.  
**Fuente:** `docs/es/Guia-Logi-Compass.md` · **PDF:** `docs/Guia-Logi-Compass.pdf`  
**SAP vs menús:** `docs/es/sap-vs-logi-compass.md`  
**App almacén productos:** GestionAlmacenProductos (mapa/ubicar EAN-DUN; guía propia en ese repo)

UI amigable: verbo+objeto, **(i)** en acciones críticas, desplegables código+nombre, sin TOTP.  
**Menú ALMACÉN** incluye Inventario, **Preparación** (picking oficina), Almacén RF (escaneo GS1), Oficina/CMR y Lab.

---

## Índice

1. [Antes de empezar](#a-antes-de-empezar)
2. [Glosario](#b-glosario)
3. [Flujo SAP vs Logi (corto)](#b2-flujo-sap-vs-logi-corto)
4. [Códigos GS1 (EAN, DUN, SSCC)](#b3-códigos-gs1-ean-dun-sscc)
5. [Barra superior](#c0-barra-superior)
6. [Menús uno a uno](#c-menús-uno-a-uno)
7. [Flujos de punta a punta](#d-flujos-de-punta-a-punta)
8. [Anexo](#e-anexo)

---

# A. Antes de empezar

## A.1 Qué es

**AAA Logistics Studio** es el producto. **Logi Compass** es el día a día: stock, compras, ventas, picking, entregas, facturas y Studio (precios, MM, FI, PP, QM…).

| Pieza | Arranque (instalación publicada) |
| --- | --- |
| **Servidor** | `Iniciar Servidor.bat` |
| **Cliente** | `Iniciar Cliente.bat` |

Carpeta típica en este PC: Escritorio → **LogiCompass**. Credenciales en **LEEME.txt** (no se copian aquí).

## A.2 Arranque

1. Arranque **Servidor**, espere.  
2. Arranque **Cliente**.  
3. Login con usuario/contraseña (como SAP ERP: sin autenticador).  
4. En **Inicio** verá solo los menús de su **rango**. Si falta uno → SISTEMA → **Cuentas**.

Desde código: `dotnet run --project src/AAALogistics.Host` y cliente `AAALogistics.Client`.

## A.3 Primera vez (cero datos)

1. **Cuentas** (trabajadores)  
2. **Maestros** → Unidades (o Seed) → Materiales → Proveedores/Clientes → Almacenes  
3. **Ubicaciones** (hasta huecos)  
4. **Inventario** apertura *o* primera **Compra → recepción**  
5. **Ventas** (crear/confirmar) → **ALMACÉN → Preparación** → **Ventas → Contabilizar entrega** → Facturas / Oficina

---

# B. Glosario

| Término | En corto |
| --- | --- |
| **Material / UoM** | Artículo + unidad (UN, KG…). |
| **Almacén / hueco** | Sitio lógico vs sitio físico. |
| **PO / recepción (GR)** | Compra; la recepción **sube** stock. |
| **Pedido de venta** | Demanda del cliente (VENTAS). |
| **Preparación / picking** | Recoger mercancía **antes** de la salida fiscal (**ALMACÉN**). |
| **Almacén RF** | Escaneo en planta (EAN/DUN/GS1/SSCC); confirma pick/putaway/conteo. |
| **Entrega (DN) / PGI** | Contabilizar entrega: crea albarán y **baja** stock. |
| **Factura / CMR** | Fiscal vs documento de transporte (CMR no baja stock). |
| **Lote / FEFO** | Partida con caducidad; sale primero lo que caduca antes. |
| **EAN-13** | GTIN-13: código de la **unidad de consumo**. |
| **DUN-14 / ITF-14** | GTIN-14: código de la **caja**; ITF-14 = simbología (no existe «EAN-14» oficial). |
| **SSCC** | Código de **bulto de expedición** (no es el artículo de catálogo). |
| **Rango / (i)** | Paquete de permisos / ayuda contextual. |

---

# B2. Flujo SAP vs Logi (corto)

Cadena mental SAP → menú nuestro:

| SAP | Logi Compass |
| --- | --- |
| Sales order | **VENTAS → Pedidos de venta** (crear/confirmar) |
| Outbound delivery | Nace al **Contabilizar entrega** (no hay menú DN aparte) |
| Warehouse pick | **ALMACÉN → Preparación** |
| RF confirm | **ALMACÉN → Almacén RF** |
| PGI | Misma **Contabilizar entrega** (baja stock) |
| Billing | **VENTAS → Facturas** |
| IM / stock | **ALMACÉN → Inventario** |

**Preparación** = cola/sesión de oficina. **Almacén RF** = pistola en planta. Ninguno baja stock; eso lo hace la entrega en Ventas.  
Detalle: `docs/es/sap-vs-logi-compass.md`.

---

# B3. Códigos GS1 (EAN, DUN, SSCC)

Logi es el **registro** de identificación. Un material puede tener varios códigos.

| Concepto | Para qué sirve |
| --- | --- |
| **Maestros → Materiales → Códigos…** | Asociar EAN-13, DUN-14, GTIN-8/12 u otros al artículo. Cada código es único en el sistema. |
| **Unidades del código** | Factor pack: EAN suelto = 1; DUN de caja de 12 = 12. Al escanear, puede proyectar a unidades base. |
| **Almacén RF → Escanear** | Acepta EAN, DUN, GS1-128 (lote/caducidad/cantidad), QR Digital Link / DataMatrix con el mismo texto, y SSCC. |
| **SSCC** | Identifica el bulto; no se usa como código de material en «Códigos…». |
| **Tipo almacén Almacen** | Para productos EAN/DUN. La app **GestionAlmacenProductos** solo lista estos sitios (no Campas). |
| **Partida arancelaria / país origen** | Datos de aduanas en el material; no sustituyen al código de barras. |
| **`GET /labels.png`** | PNG de simbología (ean13, itf14, code128, qr…). Opcional: `width`, `height`, `dpi` para adaptar a pegatina/A4. La app Productos compone e imprime. |

Pulse **(i)** junto a Códigos…, al campo de código/unidades, al tipo de almacén y al escaneo RF.

App de mapa/plaza/etiquetas: **GestionAlmacenProductos** (ubicar/sacar/imprimir contra este servidor). Vehículos → otro programa (Campa).

---

# C0. Barra superior

**Actualizar** refresca el módulo. **Salir** cierra sesión. La ayuda **(i)** está en cada menú, no en la barra.

---

# C. Menús uno a uno

## STUDIO

| Menú | Para qué (1 línea) | Cómo empezar |
| --- | --- | --- |
| **Precios / IVA / RMA** | IVA, condiciones, crédito, devoluciones | Listar/Nuevo; RMA elige cliente+material |
| **Compras MM** | Contratos, RFQ, 3-way, valoración | Desplegables de proveedor/material/PO |
| **Finanzas** | CoA ES, centros, asientos | Sembrar CoA ES → Contabilizar (debe=haber). La factura de proveedor genera un solo asiento. El contraste pedido–recepción–factura no cuadra si la factura no tiene líneas. |
| **Producción** | BOM, rutas, OF, MRP | Nuevo BOM (padre ≠ componente) |
| **Calidad** | Planes, hold informativo, certificados | Hold **no** bloquea venta; use estado stock |
| **Sociedad / planta** | Multi-empresa y filtro | Vincular almacén ↔ planta; fijar contexto |
| **Aprobaciones** | Reglas + cola 4 ojos | Aprobar/rechazar ≠ mismo usuario |
| **Intercambio** | Conectores/bandejas/mapeos | No sustituye Integraciones SAP |
| **BI** | Stock valorado, aging, OTIF | Solo lectura |
| **RRHH lite** | Empleado ↔ UserId | Sin nómina |
| **Extensibilidad** | Eventos, plugins, transportes | Probar plugin con JSON |

Sin permiso, el ítem **no aparece**. STUDIO vacío → no hay módulos habilitados para su rango.

---

## C.1 Inicio

Bandeja del día: **Preparación (almacén)**, cierre oficina/bajas, stock bajo mínimo, registro, ventas recientes.  
Accesos rápidos: Ventas/Facturas (comercial) e **Inventario / Preparación** (almacén).  
**(i)** explica menús ocultos por rango.

---

## C.2 Maestros

Orden: **Unidades → Materiales → Proveedores/Clientes → Almacenes**.  
Seed UN/KG/L/PCS si parte de cero. Material: Código + Nombre + Unidad.  
Seleccione un material → **Códigos…** para EAN/DUN/GTIN (véase [B3](#b3-códigos-gs1-ean-dun-sscc)).  
Al crear almacén, tipo **Almacen** = productos; **Campa** = vehículos/exterior.  
Quien no es administrador necesita una planta asignada en **Sociedad / planta**. El almacén nuevo queda ligado a esa planta. Sin planta, el alta se rechaza.  
**Eliminar / Dar de baja** puede pedir 4 ojos en Oficina. IVA/stock **no** se configuran aquí.

---

## C.3 Ubicaciones

Jerarquía zona → … → **hueco**. **Colocar en hueco** mueve stock de la raíz al nodo. Necesita almacén maestro.

---

## C.4 Pedidos de compra (COMPRAS)

Crear PO → cuando llegue la mercancía **Contabilizar recepción** (sube stock). Opcional: colocar en hueco. Anular abierto no borra recepciones hechas.

---

## C.5 Pedidos de venta (VENTAS)

**Flujo:** Crear → **Confirmar** → picking en **ALMACÉN → Preparación** → volver → **Contabilizar entrega** (DN/PGI, baja stock) → elija la entrega por **número** en el desplegable → PDF / Imprimir albarán, lista empaque o SSCC.  
Incoterms y aduanas opcionales. Aquí **no** se recoge mercancía.  
Las listas de entregas y de recepciones muestran solo los almacenes de su planta. El administrador ve todas.

---

## C.5b Presupuestos (VENTAS)

Oferta al cliente (**no** es factura). Crear → Marcar enviado → **Aceptar → pedido** (crea SO con los precios del presupuesto). PDF e Imprimir usan la plantilla comercial. Caduca al pasar la validez.

---

## C.6 Preparación (ALMACÉN)

**Qué es.** Picking de oficina: cola de pedidos Confirmado / En preparación.  
**No** está bajo VENTAS.

1. ALMACÉN → **Preparación** → Actualizar.  
2. Modo **Compartida** o **Exclusiva**.  
3. Pedido → **Entrar** → **Confirmar recogida** (FEFO si aplica) → **Marcar preparado**.  
4. Entrega fiscal después en **Ventas → Contabilizar entrega**.

Escaneo en planta: **Almacén RF** (abra antes la sesión aquí si confirma picking).  
Permiso: `SalesOrder.Prepare` (rangos Ventas y Almacén lo tienen; menú bajo ALMACÉN).  
Un usuario de planta solo entra en pedidos de sus almacenes. Un pedido de otra planta no aparece y no se puede preparar.

---

## C.7 Inventario (ALMACÉN)

Stock, apertura, traspasos, ajustes (+/−), conteos, mínimo, estados.  
**No** es la cola de picking (eso es Preparación).  
La apertura (primera entrada de un artículo en un almacén) pide el permiso de apertura, además del ajuste. Un ajuste posterior no abre existencias. En un conteo no repita el mismo material. Al terminar una orden de fabricación, el consumo de componentes y el alta del terminado se contabilizan una sola vez.

---

## C.7b Almacén RF (ALMACÉN)

Puesto compacto: escaneo GS1 (EAN/DUN/GS1-128/QR), SSCC, putaway, confirmar pick, conteo. Misma sesión oficina, rango Almacén.  
El **(i)** del campo de escaneo resume qué acepta el lector.  
**No sustituye Preparación.** Lab queda como apéndice experimental.

---

## C.8 Facturas (VENTAS)

Configure emisor → Emitir / rectificativa / PDF. No sustituye el albarán de entrega.

---

## C.9 Oficina / CMR (ALMACÉN)

Cierre oficina, transportistas, **Emitir CMR**, PDF albarán (elegir entrega por número), bajas 4 ojos.  
CMR ≠ Contabilizar entrega.

---

## C.10–C.15 Sistema y Lab

| Menú | Notas |
| --- | --- |
| **Registro** | Aprobar/rechazar altas; luego rangos en Cuentas |
| **Informes** | Pedidos por estado, OTIF, Excel stock |
| **Auditoría** | Pestañas: Accesos, Maestros, Compras, **Ventas**, **Preparación**, Inventario, Facturas, Cuentas, Studio. Solo lectura; verificar cadena = Admin |
| **Cuentas** | Usuarios, rangos, permisos excepcionales |
| **Integraciones SAP** | Outbox / push DN (config servidor) |
| **Lab** | Experimental (olas…). RF diario → Almacén RF |

---

# D. Flujos de punta a punta

## Flujo 1 — Arranque en seco

Cuentas → Seed unidades → 1 material, proveedor, cliente, almacén → hueco → apertura stock.

## Flujo 2 — Compra

PO → **Contabilizar recepción** → (opcional) colocar en hueco. Stock sube.

## Flujo 3 — Venta (SAP-lógico)

1. **Ventas** → Crear → Confirmar.  
2. **ALMACÉN → Preparación** → Entrar → Confirmar recogida → Marcar preparado.  
3. (Opcional) **Almacén RF** si confirma en planta.  
4. **Ventas → Contabilizar entrega** → PDF.  
5. Factura / CMR si aplica.

## Flujo 4 — Corregir stock

Inventario → ajuste o crear/contabilizar conteo.

## Flujo 5 — Baja de material

Maestros → Eliminar/Dar de baja → segunda persona en Oficina aprueba.

## Flujo 6 — Hueco y putaway

Ubicaciones → crear hueco → Colocar en hueco (o RF putaway).

## Flujo 7 — Alta GS1 y plaza de productos

1. Maestros → Material (o déjelo crear desde la app de productos).  
2. **Códigos…** → EAN-13 (=1) y/o DUN-14 (=unidades de caja).  
3. Almacén tipo **Almacen** + ubicaciones (o crear rejilla desde GestionAlmacenProductos).  
4. Almacén RF o app Productos → escanear → ubicar en plaza.

---

# E. Anexo

## E.1 Checklist

- [ ] Servidor + Cliente  
- [ ] Unidades y ≥1 material  
- [ ] Proveedor/cliente/almacén si compra/vende  
- [ ] Stock (apertura o recepción)  
- [ ] Emisor fiscal antes de facturar  

## E.2 Menú ↔ datos previos

| Menú | Necesita |
| --- | --- |
| Maestros / Unidades | Nada |
| Materiales | Unidades |
| Compras | Proveedor + material + almacén |
| Ventas | Cliente + material + stock |
| **Preparación (ALMACÉN)** | Pedido confirmado |
| Almacén RF | Sesión Prep si picking; hueco si putaway |
| Inventario apertura | Material + almacén |
| Facturas | Cliente + emisor |
| Oficina CMR | Entrega / transportista |

## E.3 Fuera de alcance de esta guía

Configurar PostgreSQL HA, certificados HTTPS de producción, ABAP/customizing SAP remoto, nómina.  
Mapa día a día de plazas EAN/DUN → guía de **GestionAlmacenProductos**.

## E.4 Ayuda (i)

Textos en `OfficeHelpTexts`. Cada menú de oficina y Studio tiene **(i)**; también Códigos…, pack quantity, RF scan, tipo Almacen, partida/origen.

---

*Fin de la guía v1.12 — alcance por planta; apertura distinta del ajuste; orden de fabricación en un solo apunte.*
