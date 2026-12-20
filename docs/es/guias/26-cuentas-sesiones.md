# Cuentas y sesiones

Esta guía es para quien entra en Logi Compass y para quien administra las cuentas.

## Entrar

Studio y los puestos de nave usan la API interna, puerto `5088`. El portal usa su propio acceso, sobre el puerto `5089`.

Se entra con usuario y contraseña. No hace falta un autenticador aparte.

Después de varios intentos fallidos, la cuenta se bloquea durante unos minutos. Pasado ese tiempo, se puede volver a intentar.

## Mientras se trabaja

La sesión se renueva sola mientras el programa sigue abierto. Si esa renovación se reutiliza de forma indebida, el servidor cierra la familia de sesiones y hay que volver a entrar.

Cerrar sesión invalida la sesión actual. Suspender una cuenta impide seguir trabajando, aunque el programa siguiera abierto.

Las operaciones delicadas piden el permiso correspondiente. La pantalla pide confirmación cuando la acción no se puede deshacer con un clic.

## Si no entra

| Qué ocurre | Qué hacer |
| --- | --- |
| Usuario o contraseña incorrectos | Revise la cuenta o pida el desbloqueo a administración. |
| Entra, pero no ve el menú | Faltan rangos. Después de asignarlos, hay que volver a entrar. |
| La sesión caduca | Vuelva a entrar. |

Los rangos están en la [guía de permisos](14-roles-permisos.md).
