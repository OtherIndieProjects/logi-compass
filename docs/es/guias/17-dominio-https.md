# Dominio y HTTPS

Esta guía es para quien quiere abrir el portal fuera del propio PC.

## Qué se publica

El portal puede quedar detrás de HTTPS, con un certificado y un proxy. La API interna, puerto `5088`, se queda en la red privada o en una VPN. PostgreSQL no se publica.

Los clientes de escritorio y los puestos de nave, si trabajan desde otra máquina, necesitan alcanzar la API interna por esa red privada. No hace falta abrir la base de datos.

## Pasos

1. Prepare el certificado del dominio.
2. Ponga el proxy delante del portal.
3. Configure el servidor para escuchar en la red que corresponda, como explica [`docs/es/despliegue-vps.md`](../despliegue-vps.md).
4. Cambie las cuentas de prueba y las claves.
5. Compruebe que desde fuera se abre el portal y que el puerto de la base no responde.

La instalación inicial está en la [guía del servidor](01-instalacion-servidor.md). Las reglas de red están en la [guía de seguridad](09-seguridad.md).
