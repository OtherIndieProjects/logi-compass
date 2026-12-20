# Guía de Logi Compass

Manual para quien empieza y todavía no conoce ni la logística ni el programa.

Logi Compass cubre el trabajo de oficina: stock, compras, ventas, preparación, entregas y facturas. Studio es el cliente de escritorio. El servidor guarda los datos. Los puestos de productos, vehículos y operarios son programas aparte y trabajan contra el mismo servidor.

## Antes de empezar

En el paquete de Windows:

1. Abra **Iniciar Servidor.bat** y espere a que la consola diga que Logi Compass está en marcha.
2. Abra **Iniciar Cliente.bat**.
3. Entre con su usuario y contraseña. En una prueba local, la cuenta inicial está en el README.

En **Inicio** solo verá los menús de su rango. Si falta uno, administración lo revisa en **Sistema → Cuentas**.

Si compila desde el código, el servidor se arranca con `dotnet run --project src/AAALogistics.Host` y el cliente con `dotnet run --project src/AAALogistics.Client`.

## Primera vez, sin datos

1. Cree las cuentas de trabajo en **Cuentas**.
2. En **Maestros**, deje las unidades, los materiales, los proveedores, los clientes y los almacenes.
3. En **Ubicaciones**, cree los huecos.
4. Dé de alta el stock con una apertura en **Inventario**, o con la primera recepción de una compra.
5. Para una venta: cree y confirme el pedido, prepare la mercancía en **Almacén → Preparación**, contabilice la entrega en **Ventas** y, si corresponde, emita la factura.

## Palabras que salen en pantalla

| Palabra | Qué significa aquí |
| --- | --- |
| Material | El artículo, con su unidad: unidades, kilos, litros. |
| Almacén | El sitio lógico. El hueco es el sitio físico dentro de ese almacén. |
| Pedido de compra | Lo que se pide al proveedor. La recepción sube el stock. |
| Pedido de venta | Lo que pide el cliente. |
| Preparación | Recoger la mercancía antes de darla por entregada. |
| Almacén RF | La lectura de códigos en planta. |
| Entrega | Al contabilizarla se crea el albarán y baja el stock. |
| Factura | El documento fiscal. |
| CMR | La carta de porte. No baja stock. |
| Lote | Una partida, a menudo con caducidad. Sale antes lo que caduca antes. |
| EAN-13 | El código de la unidad que se vende suelta. |
| DUN-14 | El código de la caja. |
| SSCC | El código del bulto de expedición. No es el artículo del catálogo. |
| Rango | El paquete de permisos de una cuenta. |
| (i) | La ayuda de esa pantalla. |

## Si viene de SAP

| En SAP | En Logi Compass |
| --- | --- |
| Pedido de venta | **Ventas → Pedidos de venta** |
| Entrega de salida | Nace al **contabilizar la entrega** |
| Recogida de almacén | **Almacén → Preparación** |
| Confirmación con pistola | **Almacén → Almacén RF** |
| Salida de mercancía | La misma contabilización de la entrega |
| Factura | **Ventas → Facturas** |
| Stock | **Almacén → Inventario** |

La preparación y la lectura en planta no bajan el stock. Lo baja la entrega.

## Códigos de barras

Logi Compass guarda los códigos de cada material. Un material puede tener varios.

En **Maestros → Materiales → Códigos** se asocia el EAN, el DUN u otro código. Cada código es único. El EAN de la unidad suelta cuenta como 1. El DUN de una caja de 12 cuenta como 12.

**Almacén RF** acepta EAN, DUN, códigos con lote y caducidad, y el SSCC del bulto. El SSCC no se da de alta como código de material.

Un almacén de tipo **Almacén** es para productos. Un almacén de tipo **Campa** es para vehículos. El programa de productos solo lista los primeros. El de vehículos solo lista las campas.

## Barra superior

**Actualizar** vuelve a cargar el módulo. **Salir** cierra la sesión. La ayuda **(i)** está en cada menú.

## Menús de oficina

### Inicio

Bandeja del día: preparación, cierre de oficina, stock bajo mínimo, registros del portal y ventas recientes.

### Maestros

El orden cómodo es unidades, materiales, proveedores y clientes, y almacenes. Si parte de cero, puede crear las unidades habituales. Un material necesita código, nombre y unidad.

Al crear un almacén, el tipo **Almacén** es para productos y **Campa** es para vehículos. Quien no es administrador necesita una planta asignada. Sin planta, el alta se rechaza.

Dar de baja un material puede pedir la aprobación de otra persona.

### Ubicaciones

La jerarquía llega hasta el hueco. **Colocar en hueco** mueve stock desde la raíz del almacén hasta ese hueco.

### Pedidos de compra

Cree el pedido. Cuando llegue la mercancía, contabilice la recepción: el stock sube. Anular un pedido abierto no borra las recepciones ya hechas.

### Pedidos de venta

Cree el pedido y confírmelo. La recogida se hace en **Almacén → Preparación**. Después, en Ventas, contabilice la entrega, elija la entrega por su número e imprima el albarán si hace falta.

Las listas de entregas y recepciones muestran los almacenes de su planta. El administrador ve todas.

### Presupuestos

Una oferta al cliente. Cuando se acepta, puede pasar a pedido con los mismos precios. No es una factura.

### Preparación

Cola de pedidos confirmados o en preparación. Entre en el pedido, confirme la recogida y márquelo como preparado. La entrega se contabiliza después en Ventas.

Un usuario de planta solo ve pedidos de sus almacenes.

### Inventario

Existencias, apertura, traspasos, ajustes, conteos y mínimos. La apertura es la primera entrada de un artículo en un almacén y pide su propio permiso. Un ajuste posterior no la sustituye. En un conteo no repita el mismo material.

Al terminar una orden de fabricación, el consumo de componentes y el alta del terminado se apuntan una sola vez.

### Almacén RF

Puesto de lectura: códigos, bultos, colocación en hueco, confirmación de recogida y conteo. No sustituye la pantalla de preparación.

### Facturas

Configure el emisor, emita la factura o la rectificativa, y saque el PDF. La factura no sustituye al albarán.

### Oficina y CMR

Cierre de oficina, transportistas, carta de porte y bajas que necesitan una segunda persona. El CMR no contabiliza la entrega.

### Manejo

Ficha del producto: frío, alérgenos, peso, serie y datos de mercancía peligrosa. El hueco puede tener zona: temperatura, alérgeno, clase y cantidad máxima. Una lectura fuera de la banda abre una excursión y el stock de ese hueco pasa a calidad.

### Chat, copias y auditoría

El chat tiene canales de departamento. Las copias se hacen desde el servidor. La auditoría muestra quién cambió qué. Comprobar la cadena es cosa de administración.

### Sistema

**Registro** aprueba o rechaza altas del portal. **Informes** saca pedidos, servicio y Excel de stock. **Cuentas** asigna usuarios y rangos. **Integraciones SAP** consulta el enlace, que viene apagado. **Apariencia** cambia nombre, logo y color.

## Módulos de Studio

| Menú | Para qué sirve |
| --- | --- |
| Precios, IVA y devoluciones | Impuestos, condiciones, crédito y devoluciones. |
| Compras avanzadas | Contratos, peticiones de oferta y contraste de pedido, recepción y factura. |
| Finanzas | Plan de cuentas, centros de coste y asientos. La factura de proveedor genera un solo asiento. |
| Producción | Listas de materiales, órdenes y necesidades. |
| Calidad | Planes y certificados. Retener en calidad no sustituye el estado del stock. |
| Sociedad y planta | Empresa, planta y el almacén ligado a esa planta. |
| Aprobaciones | Una persona pide y otra decide. |
| Intercambio | Entrada y salida de ficheros. No sustituye el enlace con SAP. |
| Cuadros de mando | Consultas de solo lectura. |
| Personal | Empleado y su cuenta. Sin nómina. |
| Extensiones | Avisos y ampliaciones del servidor. |

Sin permiso, el menú no aparece.

## Recorridos

**Arranque.** Cuentas, unidades, un material, un proveedor, un cliente, un almacén, un hueco y una apertura de stock.

**Compra.** Pedido, recepción y, si hace falta, colocación en hueco.

**Venta.** Pedido, confirmación, preparación, entrega y factura o CMR si corresponde.

**Corregir stock.** Inventario, ajuste o conteo.

**Baja de material.** Maestros, baja, y aprobación de otra persona en Oficina.

**Código y hueco.** Material, códigos, almacén de productos, lectura y colocación. El mapa diario de la nave se lleva en el programa de productos.

## Qué necesita cada menú

| Menú | Antes hace falta |
| --- | --- |
| Materiales | Unidades |
| Compras | Proveedor, material y almacén |
| Ventas | Cliente, material y stock |
| Preparación | Pedido confirmado |
| Facturas | Cliente y datos del emisor |
| CMR | Entrega y transportista |

## Fuera de esta guía

Alta disponibilidad de PostgreSQL, certificados de un servidor público y la configuración remota de SAP. El mapa de plazas de producto está en la guía del almacén de productos. La campa está en la guía de vehículos. El trabajo de nave está en la guía de operarios.
