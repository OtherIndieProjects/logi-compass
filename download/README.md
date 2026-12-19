# Descarga Windows (compilado)

El paquete listo para ejecutar **no** vive en el historial del repositorio (es grande).
Se publica en la **Release** de GitHub correspondiente.

- Última release: https://github.com/OtherIndieProjects/logi-compass/releases/latest  
- Asset típico: `LogiCompass-Windows-x64.zip`

## Instalación rápida (modo prueba)

1. Descargue el ZIP de la release.
2. Clic derecho → Extraer todo…
3. Coloque la carpeta donde quiera (p. ej. Escritorio `LogiCompass`).
4. Instale una vez el arranque embebido de Postgres:  
   `dotnet tool install -g empg`
5. Ejecute `Iniciar Servidor.bat`  
   Primero arranca PostgreSQL dentro de `postgres\`, espera a que acepte conexiones y después abre Logi Compass. **No hace falta Docker.**
6. Ejecute `Iniciar Cliente.bat`.
7. Guías PDF en `docs\` dentro del ZIP.

### Android (oficina / consulta)

En la misma release puede haber `com.logicompass-Signed.apk` (o generelo con `tools/build-mobile.ps1`).  
Indique en el login la URL del API interno (`http://IP:5088` o HTTPS detrás de proxy). El servidor debe escuchar en la NIC, no solo en `127.0.0.1` (véase `appsettings.Production.json.example`).

Si el puerto `5432` está ocupado por otro PostgreSQL, ciérrelo y vuelva a abrir el servidor.

### Login de laboratorio

| Campo | Valor |
| --- | --- |
| Usuario | `admin` |
| Contraseña | `AdminLocalDev2026!` |

El primer arranque del servidor crea ese admin solo. Cámbielo después desde el cliente («Cambiar contraseña»).

### SAP

Desactivado por defecto. Edite `Servidor\appsettings.json` (sección `Sap`: `Enabled`, `BaseUrl`, usuario o token), reinicie el servidor y use **Sistema → Integraciones SAP** en el cliente.
