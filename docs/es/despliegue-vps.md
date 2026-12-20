# Despliegue en VPS o red separada

Use este esquema cuando el servidor **no** vive en el mismo PC que los clientes.

## Modelo recomendado

1. **PostgreSQL** en el VPS o en una base gestionada **privada**. No publique el puerto `5432` a Internet.
2. **Logi Compass Host** con las APIs internas en `5088` y portal en `5089`.
3. **Clientes** (Studio PC, app Android Logi, almacenes) apuntan a la URL o IP del API interno.
4. La API `5088` debe estar en **VPN o red privada**. Para uso en Internet, ponga un **proxy HTTPS** delante y no exponga Postgres.

## Servidor

1. Copie `appsettings.Production.json.example` a `appsettings.Production.json` junto al ejecutable.
2. Rellene:
   - `ConnectionStrings:Default` (host, usuario, contraseña de Postgres).
   - `Listeners:InternalUrl` y `PortalUrl` con `http://0.0.0.0:5088` y `:5089` si los clientes llegan por la NIC del VPS.
3. Ejecute con `ASPNETCORE_ENVIRONMENT=Production`.
4. **No** use las claves de laboratorio (`admin` / `AdminLocalDev2026!`, `aaa_dev_only_change_me`).
5. Cree el administrador con `create-admin` si `FirstBoot` está vacío.
6. Guarde y respalde `Data/keys/` (JWT, PII, backups).

## SAP

Edite la sección `Sap` en `appsettings.Production.json` (`Enabled`, `BaseUrl`, credenciales o `BearerToken`).

## Clientes

| Cliente | Dónde configurar el servidor |
| --- | --- |
| Logi Studio (PC) | Campo **Servidor** en el login (se guarda en `%LocalAppData%\LogiCompass\connection.json`) o variable `AAA_API_BASE_URL` |
| Logi Compass (Android) | Pantalla de login |
| Productos / Vehículos | PC y Android: host o URL HTTPS |
| Operarios | PC (`puesto.json`) y Android (Preferencias) |

## All-In-One (un solo PC)

El paquete `Gestion-All-In.One` incluye PostgreSQL embebido y arranca **Postgres → servidor** con `Iniciar Servidor.bat`.  
En `puesto-servidor.json` puede cambiar `AspNetCoreEnvironment` (`Development` solo para laboratorio).

## Firewall

- Abra solo lo necesario (idealmente **443** hacia el proxy del portal).
- Mantenga `5432` cerrado desde Internet.
- Si los móviles usan HTTP en LAN, el manifiesto Android permite cleartext en laboratorio; en producción use HTTPS.

## Rotación de secretos de laboratorio

Si este entorno ha salido de un PC de demo o del paquete All-In-One, **asuma que estas credenciales son públicas** y cámbielas antes de datos reales:

| Secreto | Dónde | Acción |
| --- | --- | --- |
| `admin` / `AdminLocalDev2026!` | Primer arranque `FirstBoot` (Development) | Crear otro administrador, desactivar o cambiar contraseña del de lab |
| JWT / PII | `Data/keys/` | En producción, volumen persistente nuevo; no reutilice claves del ZIP de demo |
| Postgres embebido | `postgres/data` (All-In-One) | Sustituir por instancia gestionada o usuario/contraseña nuevos |
| SAP / tokens | `appsettings.Production.json` | Solo en servidor; nunca en clientes móviles |

No publique capturas ni ZIP con `appsettings.Development.json` relleno si contiene tokens reales.