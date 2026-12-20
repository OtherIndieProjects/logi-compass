# Seguridad

Esta guía es para quien mantiene el servidor y quiere dejar claras las reglas de acceso.

## Red

La API interna, puerto `5088`, está pensada para la red de la empresa o para el propio PC. No se publica abierta a Internet.

El portal usa el puerto `5089`. Ese puerto solo atiende las rutas del portal. Una petición de oficina no entra por ahí.

PostgreSQL se queda en la red interna. El servidor entra en la base con el rol de aplicación, no con el superusuario.

## Acceso

Se entra con usuario y contraseña. Lo que cada persona puede hacer depende de sus rangos y permisos.

Tras varios intentos fallidos, la cuenta se bloquea durante un tiempo. Una cuenta suspendida deja de poder trabajar aunque todavía tenga una sesión abierta.

## Antes de abrir el portal fuera

Si el portal va a estar en Internet, ponga HTTPS delante y revise el acceso con calma. La [guía de dominio](17-dominio-https.md) explica el esquema. Los datos personales están en la [guía de protección de datos](18-proteccion-datos.md).
