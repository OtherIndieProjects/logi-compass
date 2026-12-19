# LogiCompass

Sistema de oficina logística de escritorio: compras, almacén, ventas, facturación ES, auditoría y módulos Studio.

| Pieza | Tecnología |
| --- | --- |
| Servidor | .NET 10 + PostgreSQL (API en `5088` / portal `5089`) |
| Cliente | Avalonia (Windows) |
| Móvil | .NET MAUI Android (oficina / consulta) |
| Portal | Blazor (opcional) |

Licencia MIT · Repositorio: [OtherIndieProjects/logi-compass](https://github.com/OtherIndieProjects/logi-compass)

![Inicio de Studio](docs/presentacion/03-Inicio.png)

Presentación con capturas de cada módulo: [`docs/es/presentacion.md`](docs/es/presentacion.md).

## Descargar (Windows)

Paquete listo para ejecutar (Cliente + Servidor + Portal + guías PDF):

- [Última release](https://github.com/OtherIndieProjects/logi-compass/releases/latest) → `LogiCompass-Windows-x64.zip` (1.6.0: manejo, frío, dispositivos y puestos)
- Instrucciones: [`download/README.md`](download/README.md)

Tras extraer: `Iniciar Servidor.bat` → `Iniciar Cliente.bat`.

El ZIP lleva **PostgreSQL embebido**. No hace falta Docker para usarlo.
`Iniciar Servidor.bat` arranca Postgres, espera a que acepte conexiones en `127.0.0.1:5432` y después abre el servidor. Hace falta el tool `empg` una vez: `dotnet tool install -g empg`.

### Credenciales de laboratorio (prueba)

Pensadas para que cualquiera arranque en modo prueba. **Cámbielas** en una instalación real.

| Uso | Usuario | Contraseña |
| --- | --- | --- |
| PostgreSQL (rol app) | `aaa_app` | `aaa_dev_only_change_me` |
| Admin (primer arranque) | `admin` | `AdminLocalDev2026!` |

SAP va desactivado por defecto. En el ZIP: edite `Servidor\appsettings.json` (sección `Sap`) y reinicie; en el cliente, **Sistema → Integraciones SAP**.

## Compilar desde el código

Requisitos: .NET 10 SDK y PostgreSQL (embebido con `empg`, o Docker si lo prefiere).

```bash
dotnet restore AAALogistics.slnx
dotnet build AAALogistics.slnx
dotnet test AAALogistics.slnx

# Opcion A — mismo patron que el ZIP (recomendado en Windows)
# dotnet tool install -g empg
# prepare una instancia local y use la cadena de appsettings.Development.json

# Opcion B — Docker (laboratorio / CI)
cp deploy/.env.example deploy/.env
docker compose -f deploy/docker-compose.yml --env-file deploy/.env up -d postgres

dotnet run --project src/AAALogistics.Host
dotnet run --project src/AAALogistics.Client
```

Android (oficina / consulta): workload `maui-android`, luego `tools/build-mobile.ps1` → `dist/android/com.logicompass-Signed.apk`.

En Development el Host crea solo el admin de laboratorio en el primer arranque.  
Para otra cuenta: `dotnet run --project src/AAALogistics.Host -- create-admin --user … --password …`

API interactiva: `http://127.0.0.1:5088/scalar`

## Documentación

| Documento | Contenido |
| --- | --- |
| [`docs/Guia-Logi-Compass.pdf`](docs/Guia-Logi-Compass.pdf) | Guía novato |
| [`docs/es/api-guia.md`](docs/es/api-guia.md) · [PDF API](docs/Guia-API-Logi-Compass.pdf) | Integrar apps propias |
| [`docs/es/PLAN.md`](docs/es/PLAN.md) · [`docs/es/arquitectura.md`](docs/es/arquitectura.md) | Plan y arquitectura |
| [`deploy/README.md`](deploy/README.md) | Postgres embebido / Docker opcional, restore, systemd |
| [`docs/es/despliegue-vps.md`](docs/es/despliegue-vps.md) | Servidor y clientes en VPS o red separada |
| [`docs/es/guias/`](docs/es/guias/) | Guías por tema |
| [`CHANGELOG.md`](CHANGELOG.md) | Historial de versiones |

## Contribuir y seguridad

- [`CONTRIBUTING.md`](CONTRIBUTING.md)
- [`SECURITY.md`](SECURITY.md) — vulnerabilidades solo por reporte privado de GitHub
- [`CODE_OF_CONDUCT.md`](CODE_OF_CONDUCT.md)

## Licencia

MIT. Ver [LICENSE](LICENSE) y [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).
