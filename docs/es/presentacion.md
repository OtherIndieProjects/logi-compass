# Presentación de LogiCompass

LogiCompass es la oficina logística. El servidor guarda maestros, stock, documentos y auditoría. Studio es el cliente de escritorio. El portal y la app Android consultan el mismo servidor.

Las capturas son del modo prueba, con el usuario `admin`. La base de laboratorio puede estar vacía: las pantallas enseñan el módulo aunque todavía no haya documentos.

![Inicio de Studio](../presentacion/03-Inicio.png)

## Cómo se entra

Studio pide la URL del servidor, el usuario y la contraseña. En prueba: `http://127.0.0.1:5088`, `admin` / `AdminLocalDev2026!`.

![Acceso a Studio](../presentacion/01-inicio.png)

## Oficina

| Módulo | Qué hace |
| --- | --- |
| Inicio | Bandeja: preparación, oficina, stock, registros y bajas pendientes. |
| Maestros | Materiales, proveedores y clientes. |
| Ubicaciones | Almacenes, huecos y estructura. |
| Pedidos de compra | Pedido y recepción. |
| Pedidos de venta | Pedido, documento de entrega y factura. |
| Presupuestos | Oferta que puede pasar a pedido. |
| Facturas | Emisión fiscal. |
| Inventario | Stock y movimientos. |
| Preparación | Cola de picking. |
| Almacén RF | Lectura de códigos en almacén. |
| Oficina / CMR | Cierre y transporte. |
| Manejo | Ficha completa, zona del hueco, sondas en silencio y excursiones. La oficina no filtra por el puesto. |
| Chat | Canales de departamento y chat global. |
| Copias | Copias del servidor. |
| Auditoría | Quién cambió qué, y la cadena de auditoría. |
| Informes | Pedidos y documentos. |
| Cuentas | Usuarios y rangos. |
| Registro | Solicitudes del portal. |
| Integraciones SAP | Enlace optativo. Viene apagado. |
| Apariencia / Marca | Nombre, logo y color. |

![Maestros](../presentacion/04-Maestros.png)

![Ubicaciones](../presentacion/05-Ubicaciones.png)

![Pedidos de venta](../presentacion/07-Pedidos de venta.png)

![Inventario](../presentacion/10-Inventario.png)

![Manejo](../presentacion/14-Manejo.png)

![Chat](../presentacion/15-Chat.png)

![Copias](../presentacion/16-Copias.png)

![Auditoría](../presentacion/17-Auditoría.png)

## Studio

Estos módulos aparecen cuando el rango de la cuenta los tiene. En la captura de `admin` están visibles.

| Módulo | Qué hace |
| --- | --- |
| Precios / IVA / RMA | Tarifas, impuestos y devoluciones. |
| Compras MM | Compras avanzadas. |
| Finanzas | Plan de cuentas, centros de coste y asientos. |
| Producción | Órdenes y consumo de componentes. |
| Calidad | Controles de calidad. |
| Sociedad / planta | Alcance de la empresa y de la planta. |
| Aprobaciones | Circuito de aprobación. |
| Intercambio de datos | Entrada y salida de ficheros. |
| BI / paneles | Cuadros de mando. |
| RRHH lite | Datos básicos de personal. |
| Extensibilidad | Puntos de ampliación. |
| Lab | Pantallas de apéndice, fuera del flujo diario. |

![Finanzas](../presentacion/studio/05-Finanzas.png)

![Producción](../presentacion/studio/06-Producción.png)

![Aprobaciones](../presentacion/studio/09-Aprobaciones.png)

## Puestos que trabajan contra este servidor

- [Almacén de productos](https://github.com/OtherIndieProjects/gestion-almacen-productos)
- [Campa de vehículos](https://github.com/OtherIndieProjects/gestion-almacen-vehiculos)
- [Puesto de operarios](https://github.com/OtherIndieProjects/gestion-almacen-operarios)
- [All-In-One](https://github.com/OtherIndieProjects/gestion-all-in-one), el paquete de un solo PC
