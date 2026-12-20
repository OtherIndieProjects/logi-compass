# Preguntas y errores

Cuando el servidor rechaza una operación, devuelve un código estable. El código tiene la forma `AAA-MODULO-NNNN`. Sirve para saber qué ha pasado sin mirar la base de datos.

## Qué hacer

1. Anote el código y el mensaje.
2. Busque el código en esta guía o en la pantalla que lo mostró.
3. Si hay que avisar a otra persona, envíe el código y la hora. No envíe contraseñas ni claves.

## Códigos habituales

| Código | Qué significa | Qué hacer |
| --- | --- | --- |
| `AAA-AUTH-0001` | Usuario o contraseña incorrectos | Revise la cuenta. |
| `AAA-AUTH-FORBIDDEN` | La cuenta no tiene permiso | Asigne el rango en **Cuentas** y vuelva a entrar. |
| `AAA-AUTH-2FA-REMOVED` | Se ha llamado a un acceso con autenticador que ya no existe | Entre con usuario y contraseña. |
| `AAA-DB-ROLE-UNSAFE` | El servidor está usando un rol de base con demasiados privilegios | Use el rol de aplicación. |
| `AAA-BACKUP-0001` | No se encuentra la herramienta de copia de PostgreSQL | Instale el cliente de PostgreSQL o indique la ruta. |
| `AAA-BACKUP-0002` | La restauración no recibió la confirmación | Escriba `YES`. |
| `AAA-PORTAL-0008` | El registro del portal fue rechazado | Hable con quien administra las cuentas. |

## Preguntas frecuentes

**El menú no muestra un módulo.** Esa cuenta no tiene el rango. Después de cambiar rangos hay que volver a entrar.

**El servidor no arranca y el puerto 5432 está ocupado.** Hay otro PostgreSQL en ese puerto.

**La consola del servidor solo dice que está en marcha.** Es lo normal. Los avisos y los errores sí aparecen cuando ocurren.

**Un Excel no cambia el stock.** El stock solo cambia con un movimiento contabilizado.

Si el problema sigue, mire la [guía de seguridad](09-seguridad.md) o hable con quien mantiene el servidor.
