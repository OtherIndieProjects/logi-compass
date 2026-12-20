# Correo

Esta guía es para quien configura el envío de correo del servidor.

El correo se usa, por ejemplo, cuando hay un registro en el portal. El registro también puede aprobarse a mano, sin correo.

## Modos

En la configuración del servidor, sección `Email`:

- `Disabled`: no se envía nada.
- `File`: el mensaje se escribe en disco, en la carpeta indicada. Sirve para probar sin un servidor de correo.
- `Smtp`: el mensaje sale por el servidor de correo de la empresa.

## Si usa SMTP

Hacen falta el servidor y la dirección de envío. Si faltan, el servidor no arranca en ese modo. También hay que indicar puerto, usuario, contraseña y si se usa STARTTLS, según el proveedor.

La contraseña del correo no se guarda en el repositorio.

## Cómo probar

Provoque un flujo que genere correo, como un registro, y mire la bandeja o la carpeta de ficheros.

| Qué ocurre | Qué hacer |
| --- | --- |
| El servidor no arranca en modo SMTP | Complete servidor y dirección de envío, o vuelva a `File` o `Disabled`. |
| No aparece el fichero | Compruebe que el modo es `File` y que la carpeta es la correcta. |
| El servidor de correo rechaza el envío | Revise usuario, contraseña, puerto y STARTTLS. |
