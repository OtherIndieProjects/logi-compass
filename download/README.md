# Descarga para Windows

El paquete listo para usar no va dentro del repositorio, porque es grande. Se publica en la release de GitHub.

- Última release: https://github.com/OtherIndieProjects/logi-compass/releases/latest
- Archivo: `LogiCompass-Windows-x64.zip`

## Instalación de prueba

1. Descargue el ZIP de la release.
2. Extraiga la carpeta donde quiera trabajar.
3. Instale una vez la herramienta que arranca PostgreSQL:

```text
dotnet tool install -g empg
```

4. Abra `Iniciar Servidor.bat`. Primero arranca PostgreSQL dentro de `postgres\`, espera a que acepte conexiones y después abre Logi Compass. No hace falta Docker.
5. Abra `Iniciar Cliente.bat`.
6. Las guías en PDF están en `docs\` dentro del ZIP.

En la consola del servidor, un arranque correcto deja ver que Logi Compass está en marcha, la dirección de la API interna y la del portal.

### Android

En la misma release puede estar `com.logicompass-Signed.apk`. En el inicio de sesión indique la dirección del servidor, por ejemplo `http://IP:5088`. Si el móvil no está en el mismo PC, el servidor tiene que escuchar en la red, no solo en `127.0.0.1`. Eso se configura como explica [`docs/es/despliegue-vps.md`](../docs/es/despliegue-vps.md).

Si el puerto `5432` lo está usando otro PostgreSQL, ciérrelo y vuelva a abrir el servidor.

### Cuenta de prueba

| Campo | Valor |
| --- | --- |
| Usuario | `admin` |
| Contraseña | `AdminLocalDev2026!` |

El primer arranque crea ese administrador. Cámbielo después desde el cliente, en cambiar contraseña.

### SAP

Viene apagado. Edite `Servidor\appsettings.json`, sección `Sap`, reinicie el servidor y use **Sistema → Integraciones SAP** en el cliente.
