# Actualizar y desinstalar

Esta guía es para quien cambia de versión o retira el servidor.

## Actualizar

1. Avise a quien esté trabajando y cierre el servidor.
2. Haga una copia de seguridad.
3. Sustituya los binarios por los de la nueva versión.
4. Arranque el servidor. Las migraciones que falten se aplican solas.
5. Abra el cliente de la misma versión. Cliente y servidor deben ir juntos.

Si el arranque falla, no siga a ciegas: restaure la copia y conserve el mensaje de error.

## Desinstalar

1. Exporte lo que la empresa deba conservar: documentos, listados y copias.
2. Cierre el servidor y PostgreSQL.
3. Borre la carpeta del programa solo cuando esas copias estén a salvo.

La carpeta `Data` guarda claves, copias y datos locales del servidor. Borrarla sin copia deja la instalación irrecuperable.

El cambio de versión en un equipo ya instalado está en la [guía de despliegue](10-despliegue-migracion.md).
