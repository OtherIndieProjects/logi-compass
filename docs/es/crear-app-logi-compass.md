# Crear otra aplicación contra Logi Compass

Esta guía es para quien quiere una pantalla propia —de almacén, de campa, de ventas o de muelle— y no quiere volver a inventar el stock, los pedidos ni las facturas. Esos datos siguen en el servidor de Logi Compass. La aplicación nueva solo los consulta y los mueve por la API.

Los programas que ya existen y siguen este mismo criterio son el almacén de productos, la campa de vehículos y el puesto de operarios. Cada uno es independiente. Se encuentran en el servidor.

La API de uso está en [`api-guia.md`](api-guia.md). Con el servidor en marcha, la consulta interactiva está en `http://127.0.0.1:5088/scalar`.

Use siempre el puerto interno, `5088`, y las rutas `/api/v1/internal` y `/hubs`. El puerto `5089` es el del portal de clientes y no ofrece códigos de barras, stock, preparación ni chat.

Si el servidor está en otra máquina, los clientes usan la dirección de esa red privada. La guía está en [`despliegue-vps.md`](despliegue-vps.md).

## Qué puede hacer la aplicación

Logi Compass ya guarda maestros, stock, compras, ventas, preparación, entregas y facturas. La aplicación propia es la cara de un trabajo concreto:

- Lectura de códigos en planta
- Un portal para un cliente grande
- Una tableta de muelle
- Una pantalla de báscula o de etiquetas

Studio puede seguir usándose en oficina al mismo tiempo.

## Qué hace falta

1. El servidor en marcha.
2. Una cuenta interna con el rango del trabajo. Quien cree almacenes o prepare pedidos necesita una planta asignada. El administrador no.
3. La dirección interna, por defecto `http://127.0.0.1:5088`.
4. Un sitio seguro donde guardar el token de renovación.

## Orden mínimo

1. Entrar con `POST /api/v1/internal/auth/login`.
2. Guardar el token de acceso y el de renovación.
3. Pedir `GET /api/v1/internal/me` para saber qué puede hacer la cuenta.
4. Listar almacenes. Productos usa el tipo Almacén. Vehículos usa el tipo Campa.
5. Leer materiales, stock y ubicaciones.
6. Si la pantalla lee códigos, resolverlos en el servidor antes de ubicar.
7. Si hay chat, usar los canales del servidor. Los canales de departamento ya existentes son productos, vehículos y ventas, además del general.
8. Renovar el token antes de que caduque.

El catálogo local de un puesto es de ese programa y de ese aparato. El fichero del almacén de productos no se importa en la campa, ni al revés.

En pantalla, muestre números y códigos de documento. No pida a la persona que escriba identificadores internos.

## Pantallas y rutas

| Pantalla | Rutas |
| --- | --- |
| Entrada | `/auth/login`, `/auth/refresh`, `/me` |
| Almacenes | `/warehouses`, filtrando por tipo |
| Artículos | `/materials`, `/units` |
| Códigos | lectura, alta y baja de códigos, e imagen de etiqueta |
| Existencias | `/stock` |
| Huecos | ubicaciones del almacén, colocación, traspaso y ajuste |
| Preparación | pedidos de venta y confirmación de recogida |
| Entrega | contabilizar, listar e imprimir |
| Recepción | pedidos de compra y recepción |
| Conteo | `/stock/counts` |
| Factura | perfil fiscal y facturas |

Las rutas completas están en la guía de la API.

## Productos

1. Listar almacenes de tipo Almacén.
2. Crear o listar la rejilla de huecos.
3. Leer el código.
4. Si el material no existe, darlo de alta y asociar el código.
5. Ubicar, con una clave distinta para cada movimiento.
6. Consultar el historial.

## Vehículos

El mismo orden, con almacenes de tipo Campa. El vehículo se identifica por modelo y BIN, no por un EAN de producto.

## Una pantalla de ventas

Si la aplicación es comercial:

1. Entrar y leer los permisos de la cuenta.
2. Listar clientes, materiales y almacenes.
3. Crear el presupuesto, enviarlo y aceptarlo.
4. Crear y confirmar el pedido.
5. Consultar stock para saber si hay existencias. Consultar no es lo mismo que ajustar.

## Datos de la empresa

Las facturas y los PDF usan el perfil fiscal: razón social, CIF, dirección y sello. La aplicación puede limitarse a descargar el PDF ya emitido, o puede ofrecer la pantalla que guarda ese perfil.

La marca visible del programa es otra cosa. Cambiar el logo no cambia los datos fiscales.

## Reglas

1. Un solo servidor por instalación. El stock no se lleva en una base aparte.
2. Si la cuenta no tiene permiso, el botón no aparece.
3. Cada movimiento de stock lleva su propia clave, para no repetirlo si la red corta.
4. Los listados se enseñan por número de documento.
5. Los errores del servidor traen un código `AAA-…`, útil para soporte.
6. Pruebe la llamada en Scalar antes de montar la pantalla.
7. Las contraseñas no se guardan en el repositorio.

## Una primera versión razonable

Conviene empezar por entrada, stock, materiales, preparación, entrega y recepción. Cuentas, Studio y la configuración fiscal avanzada pueden quedarse en el cliente oficial. La factura dentro de la aplicación propia y el portal pueden venir después.

## Comprobación

- El servidor responde en `/health/live`.
- Scalar abre.
- El inicio de sesión devuelve token.
- La consulta de stock funciona con ese token.
- En datos de prueba se puede preparar un pedido y contabilizar la entrega.
- El PDF del albarán se descarga.
