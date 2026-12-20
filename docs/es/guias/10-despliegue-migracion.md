# Despliegue y migración

Esta guía es para quien publica el servidor y lo deja en marcha en un equipo controlado.

## Antes

- Tenga una copia reciente.
- Tenga los binarios publicados o la carpeta del paquete.
- Deje la cadena de la base y las claves fuera del repositorio.

## Pasos

1. Publique el servidor o use el ZIP de la release.
2. Configure la conexión con el rol de aplicación.
3. Arranque una sola instancia. El servidor deja un bloqueo en `Data` para impedir un segundo arranque.
4. Al arrancar, aplica solo las migraciones que falten.
5. Compruebe `http://127.0.0.1:5088/health/ready`.
6. Entre con la cuenta de administración.

En Linux, el servicio de ejemplo se instala como explica [`deploy/README.md`](../../../deploy/README.md). Ese ejemplo escucha la API interna. El portal se añade en la configuración.

## Si no queda en marcha

| Qué ocurre | Qué hacer |
| --- | --- |
| Ya hay un servidor abierto | Cierre el proceso anterior. |
| La base rechaza el rol | Use el rol de aplicación. |
| La migración falla | No borre la base. Restaure la copia y revise el error del arranque. |

HTTPS público: [guía de dominio](17-dominio-https.md). Instalación inicial: [guía del servidor](01-instalacion-servidor.md).
