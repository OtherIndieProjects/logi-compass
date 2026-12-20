# Logi Compass

Logi Compass es la oficina logística. El servidor guarda maestros, stock, documentos y auditoría. Studio es el cliente de escritorio donde se trabaja el día a día: compras, almacén, ventas, facturación y los módulos de oficina. El portal y la aplicación Android consultan el mismo servidor.

Los puestos de nave —productos, vehículos y operarios— son programas aparte. Cada uno habla solo con este servidor.

| Pieza | Para qué sirve |
| --- | --- |
| Servidor | API y base de datos. Puerto interno `5088`, portal `5089`. |
| Studio | Cliente de escritorio en Windows. |
| Portal | Consulta para clientes externos. Es opcional. |
| Móvil | Aplicación Android de oficina y consulta. |

Licencia MIT. Repositorio: [OtherIndieProjects/logi-compass](https://github.com/OtherIndieProjects/logi-compass).

![Inicio de Studio](docs/presentacion/03-Inicio.png)

La presentación con capturas de cada módulo está en [`docs/es/presentacion.md`](docs/es/presentacion.md).

## Descargar para Windows

El paquete listo para usar incluye cliente, servidor, portal y las guías en PDF:

- [Última release](https://github.com/OtherIndieProjects/logi-compass/releases/latest): `LogiCompass-Windows-x64.zip`
- Instrucciones: [`download/README.md`](download/README.md)

Después de extraer la carpeta, abra `Iniciar Servidor.bat` y luego `Iniciar Cliente.bat`.

El ZIP lleva PostgreSQL dentro. No hace falta Docker. `Iniciar Servidor.bat` arranca la base, espera a que acepte conexiones en `127.0.0.1:5432` y abre el servidor. La primera vez hay que instalar la herramienta `empg`:

```text
dotnet tool install -g empg
```

### Cuentas de prueba

Sirven para arrancar en modo prueba. En una instalación real, cámbielas.

| Uso | Usuario | Contraseña |
| --- | --- | --- |
| PostgreSQL | `aaa_app` | `aaa_dev_only_change_me` |
| Administrador del primer arranque | `admin` | `AdminLocalDev2026!` |

La conexión con SAP viene apagada. Para activarla, edite la sección `Sap` de `Servidor\appsettings.json`, reinicie el servidor y abra **Sistema → Integraciones SAP** en Studio.

## Compilar desde el código

Hace falta el SDK de .NET 10 y PostgreSQL. En Windows se puede usar la misma base embebida del ZIP. Docker queda para laboratorio o para quien ya trabaje con contenedores.

```bash
dotnet restore AAALogistics.slnx
dotnet build AAALogistics.slnx
dotnet test AAALogistics.slnx

dotnet run --project src/AAALogistics.Host
dotnet run --project src/AAALogistics.Client
```

Si prefiere Docker:

```bash
cp deploy/.env.example deploy/.env
docker compose -f deploy/docker-compose.yml --env-file deploy/.env up -d postgres
```

La aplicación Android se genera con el workload `maui-android` y `tools/build-mobile.ps1`. El APK queda en `dist/android/com.logicompass-Signed.apk`.

En el entorno de desarrollo, el primer arranque crea el administrador de prueba. Para otra cuenta:

```text
dotnet run --project src/AAALogistics.Host -- create-admin --user … --password …
```

La API se puede consultar en `http://127.0.0.1:5088/scalar`.

## Documentación

| Documento | Contenido |
| --- | --- |
| [`docs/es/presentacion.md`](docs/es/presentacion.md) | Recorrido de Studio con capturas |
| [`docs/Guia-Logi-Compass.pdf`](docs/Guia-Logi-Compass.pdf) | Manual para quien empieza |
| [`docs/es/guias/`](docs/es/guias/) | Guías por tema |
| [`docs/es/api-guia.md`](docs/es/api-guia.md) | API para integrar otra aplicación |
| [`docs/es/arquitectura.md`](docs/es/arquitectura.md) | Cómo está montado el servidor |
| [`deploy/README.md`](deploy/README.md) | Base de datos, restauración y servicio |
| [`docs/es/despliegue-vps.md`](docs/es/despliegue-vps.md) | Servidor y clientes en otra máquina |
| [`CHANGELOG.md`](CHANGELOG.md) | Historial de versiones |

Los puestos que trabajan contra este servidor:

- [Almacén de productos](https://github.com/OtherIndieProjects/gestion-almacen-productos)
- [Campa de vehículos](https://github.com/OtherIndieProjects/gestion-almacen-vehiculos)
- [Puesto de operarios](https://github.com/OtherIndieProjects/gestion-almacen-operarios)
- [All-In-One](https://github.com/OtherIndieProjects/gestion-all-in-one), el paquete de un solo PC

## Contribuir y seguridad

- [`CONTRIBUTING.md`](CONTRIBUTING.md)
- [`SECURITY.md`](SECURITY.md): las vulnerabilidades se comunican por el aviso privado de GitHub
- [`CODE_OF_CONDUCT.md`](CODE_OF_CONDUCT.md)

## Licencia

MIT. Vea [LICENSE](LICENSE) y [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).
