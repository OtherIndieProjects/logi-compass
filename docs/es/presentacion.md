# Presentación de Logi Compass

Logi Compass es la oficina logística. El servidor guarda maestros, stock, documentos y auditoría. Studio es el cliente de escritorio. El portal y la aplicación Android consultan el mismo servidor.

Los puestos de productos, vehículos y operarios trabajan contra este servidor. Cada uno es un programa aparte.

Las capturas son del modo prueba, con el usuario `admin`. La base puede estar vacía: la pantalla enseña el módulo aunque todavía no haya documentos.

![Inicio de Studio](../presentacion/03-Inicio.png)

## Cómo se entra

Studio pide la dirección del servidor, el usuario y la contraseña. En la prueba local: `http://127.0.0.1:5088`, usuario `admin` y la contraseña de laboratorio que indica el README.

El menú solo muestra lo que el rango de la cuenta permite. Si falta un módulo, se revisa en **Cuentas**.

![Acceso a Studio](../presentacion/01-inicio.png)

## Oficina

| Módulo | Qué se hace ahí |
| --- | --- |
| Inicio | Lo pendiente del día: preparación, oficina, stock bajo mínimo, registros y bajas. |
| Maestros | Materiales, unidades, proveedores, clientes y almacenes. |
| Ubicaciones | Zonas, pasillos y huecos de cada almacén. |
| Pedidos de compra | El pedido al proveedor y la recepción de la mercancía. La recepción sube el stock. |
| Pedidos de venta | El pedido del cliente, la entrega y el paso a factura. |
| Presupuestos | Una oferta que puede convertirse en pedido. |
| Facturas | Emisión de la factura y de la rectificativa. |
| Inventario | Existencias, aperturas, ajustes, traspasos y conteos. |
| Preparación | La cola de pedidos que hay que recoger. |
| Almacén RF | Lectura de códigos en planta. |
| Oficina y CMR | Cierre del pedido, albarán y carta de porte. |
| Manejo | Ficha del producto, zona del hueco, sondas y excursiones de temperatura. La oficina ve todos los almacenes; el puesto de productos ve los suyos. |
| Chat | Canales de departamento y conversación general. |
| Copias | Copias de seguridad del servidor. |
| Auditoría | Quién cambió qué, y la comprobación de la cadena. |
| Informes | Pedidos, documentos y existencias. |
| Cuentas | Usuarios, rangos y permisos. |
| Registro | Solicitudes que llegan desde el portal. |
| Integraciones SAP | Enlace con SAP. Viene apagado. |
| Apariencia | Nombre, logo y color de la instalación. |

![Maestros](../presentacion/04-Maestros.png)

![Ubicaciones](../presentacion/05-Ubicaciones.png)

![Pedidos de venta](../presentacion/07-Pedidos de venta.png)

![Inventario](../presentacion/10-Inventario.png)

![Manejo](../presentacion/14-Manejo.png)

![Chat](../presentacion/15-Chat.png)

![Copias](../presentacion/16-Copias.png)

![Auditoría](../presentacion/17-Auditoría.png)

## Módulos de Studio

Estos módulos aparecen cuando el rango de la cuenta los incluye. En la captura de `admin` están visibles.

| Módulo | Qué se hace ahí |
| --- | --- |
| Precios, IVA y devoluciones | Tarifas, impuestos, crédito y devoluciones de cliente. |
| Compras avanzadas | Contratos, peticiones de oferta y contraste de pedido, recepción y factura. |
| Finanzas | Plan de cuentas, centros de coste y asientos. |
| Producción | Listas de materiales, órdenes y consumo de componentes. |
| Calidad | Planes de control y certificados. |
| Sociedad y planta | Empresa, planta y el alcance de cada almacén. |
| Aprobaciones | Lo que espera la decisión de otra persona. |
| Intercambio de datos | Entrada y salida de ficheros. |
| Cuadros de mando | Consultas de stock, plazos y servicio. |
| Personal | Datos básicos del empleado y su cuenta. No incluye nómina. |
| Extensiones | Puntos para ampliar el servidor. |
| Laboratorio | Pantallas de prueba, fuera del trabajo diario. |

![Finanzas](../presentacion/studio/05-Finanzas.png)

![Producción](../presentacion/studio/06-Producción.png)

![Aprobaciones](../presentacion/studio/09-Aprobaciones.png)

## Puestos que trabajan contra este servidor

- [Almacén de productos](https://github.com/OtherIndieProjects/gestion-almacen-productos): nave, códigos, ficha y frío.
- [Campa de vehículos](https://github.com/OtherIndieProjects/gestion-almacen-vehiculos): puestos, BIN y etiquetas.
- [Puesto de operarios](https://github.com/OtherIndieProjects/gestion-almacen-operarios): recepción, preparación y expedición.
- [All-In-One](https://github.com/OtherIndieProjects/gestion-all-in-one): servidor y puestos en un solo PC.

El manual de uso está en [`Guia-Logi-Compass.md`](Guia-Logi-Compass.md).
