# SAP y Logi Compass

Esta nota sirve a quien conoce el flujo de SAP y quiere encontrar el mismo paso en Logi Compass.

## Salida de un pedido

| En SAP | Qué ocurre | En Logi Compass |
| --- | --- | --- |
| Pedido de venta | El cliente pide | **Ventas → Pedidos de venta**. Crear y confirmar. |
| Entrega de salida | Nace el documento de entrega | No hay un menú aparte. Nace al **contabilizar la entrega**. |
| Recogida | Se prepara la mercancía | **Almacén → Preparación**. |
| Lectura en planta | Se confirma con pistola | **Almacén → Almacén RF**. |
| Salida de mercancía | Baja el stock | La misma contabilización de la entrega. |
| Factura | Documento fiscal | **Ventas → Facturas**. |
| Stock | Consulta y corrección | **Almacén → Inventario**. |

## Preparación y lectura en planta

| | Preparación | Almacén RF |
| --- | --- | --- |
| Quién la usa | Oficina o responsable de almacén | Quien trabaja con pistola |
| Qué hace | Abre la cola, confirma líneas y marca el pedido como preparado | Lee bultos, coloca en hueco, confirma recogida y cuenta |
| ¿Baja stock? | No | No |

El stock baja al contabilizar la entrega.

## Quién ve Preparación

El menú está en **Almacén**, también para una cuenta de ventas que tenga permiso de preparación. Ventas sigue confirmando el pedido y contabilizando la entrega.

## Recorrido

1. En Ventas, cree y confirme el pedido.
2. En Almacén, preparación, entre en el pedido, confirme la recogida y márquelo como preparado.
3. Si la recogida se confirma en planta, use Almacén RF.
4. En Ventas, contabilice la entrega.
5. Emita la factura o el CMR si hace falta.

## Para no mezclar

Inventario es el stock. No es la cola de preparación.

Contabilizar la entrega crea el albarán y baja el stock en el mismo paso.

El CMR documenta el transporte. No baja stock.
