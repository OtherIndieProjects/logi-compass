# Instalación del cliente

Esta guía es para quien abre Studio, el cliente de escritorio de Logi Compass.

Studio habla solo con el puerto interno del servidor, el `5088`. El puerto `5089` es del portal y no sirve para este cliente.

## En el paquete de Windows

1. Arranque el servidor y espere a que esté en marcha.
2. Abra `Iniciar Cliente.bat`.
3. En el inicio de sesión, deje la dirección del servidor. En el mismo PC es `http://127.0.0.1:5088`.
4. Escriba usuario y contraseña.

La dirección se guarda para la siguiente vez.

## Desde el código

```text
dotnet run --project src/AAALogistics.Client
```

## Qué debe ver

Después de entrar, el menú muestra solo los módulos del rango de esa cuenta. Si el menú sale vacío, administración tiene que revisar los rangos en **Cuentas**. La persona tiene que cerrar sesión y volver a entrar para ver el cambio.

## Si no entra

| Qué ocurre | Qué hacer |
| --- | --- |
| Usuario o contraseña incorrectos | Revise la cuenta. Tras varios intentos fallidos, la cuenta se bloquea un rato. |
| No encuentra el servidor | Compruebe que el servidor está en marcha y que la dirección termina en 5088. |
| La sesión ha caducado | Vuelva a entrar. |

El trabajo diario está en la [guía del trabajador](05-trabajador.md). Las cuentas y las sesiones están en la [guía de cuentas](26-cuentas-sesiones.md).
