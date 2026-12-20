# Claves del servidor

Esta guía es para quien custodia las claves de una instalación.

El servidor usa claves propias para firmar las sesiones, cifrar las copias y proteger datos personales. En el primer arranque, si no existen, las crea. En una instalación real no se reutilizan las de una prueba.

## Dónde están

En la carpeta `Data/keys/` del servidor. Esa carpeta no se publica y no se copia al repositorio.

Guarde una copia fuera del servidor. Quien tenga la clave de las copias puede leer una copia robada. Quien tenga la clave de firma puede fabricar sesiones.

## Cambiar la clave de sesiones

Cambiar la clave de firma cierra las sesiones abiertas. Hágalo en una ventana de mantenimiento, avise a los usuarios y vuelva a arrancar el servidor. Después, todo el mundo tiene que entrar de nuevo.

El cambio no es automático. Hay que hacerlo a mano cuando la clave se haya expuesto o cuando la empresa lo tenga decidido.

## Otras claves

La contraseña de la base y la del correo se cambian en la configuración o en el proveedor, y después se reinicia el servidor. La clave de las copias no se cambia a la ligera: las copias antiguas se cifran con la clave con la que se hicieron. Guarde la clave vieja mientras conserve esas copias.

La [guía de seguridad](09-seguridad.md) resume el resto de reglas.
