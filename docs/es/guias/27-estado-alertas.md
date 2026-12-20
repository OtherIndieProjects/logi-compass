# Estado del servidor

Esta guía es para quien vigila que Logi Compass siga en marcha.

## Qué mirar

- `http://127.0.0.1:5088/health/live` dice si el proceso responde.
- `http://127.0.0.1:5088/health/ready` dice si además puede hablar con la base.
- El portal tiene las mismas comprobaciones en el puerto `5089`.

En la consola, un arranque normal indica que Logi Compass está en marcha y las dos direcciones. Si algo falla, el aviso sale ahí.

## Copias y disco

Revise que las copias se están haciendo y que la carpeta `Data/backups` tiene espacio. Una copia que falla y nadie mira deja la instalación sin red.

Si el disco se llena, el servidor puede dejar de guardar documentos o copias. Conviene avisar antes de llegar a ese punto.

El trabajo diario de mantenimiento está en la [guía del administrador del sistema](03-administrador-sistema.md).
