# Ajustes del servidor

Esta guía es para quien revisa la configuración del servidor.

El fichero principal es `appsettings.json`, junto al servidor. Encima se aplica el fichero del entorno, por ejemplo el de desarrollo o el de producción. Las contraseñas de una instalación real van en variables de entorno o en un fichero que no se publica.

## Qué se suele revisar

| Sección | Para qué sirve |
| --- | --- |
| Conexión | Base de datos. El usuario debe ser el rol de aplicación. |
| Puertos | API interna y portal. Por defecto, `5088` y `5089`, solo en este PC. |
| Primer arranque | Usuario y contraseña del administrador inicial. |
| Correo | Apagado, fichero o SMTP. |
| Copias | Carpeta, herramienta de PostgreSQL y clave. |
| Auditoría | Plazo de conservación y carpeta de puntos de control. |
| SAP | Apagado mientras no haga falta. |
| Registro | Nivel de avisos de la consola. En uso normal, la consola muestra el arranque y los errores. |

## Después de un cambio

Reinicie el servidor. Un cambio de puertos o de base no se aplica solo con el fichero guardado.

Anote lo que haya cambiado respecto a los valores de partida. Así, en la siguiente máquina, se puede repetir la instalación.

Las claves se explican en la [guía de claves](25-rotacion-claves.md).
