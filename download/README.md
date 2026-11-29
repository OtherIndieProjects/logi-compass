# Descarga Windows (compilado)

El paquete listo para ejecutar **no** vive en el historial del repositorio (es grande).
Se publica en la **Release** de GitHub correspondiente.

- Última release: https://github.com/OtherIndieProjects/logi-compass/releases/latest  
- Asset típico: `LogisticSolution-Windows-x64.zip`

## Instalación rápida (modo prueba)

1. Descargue el ZIP de la release.
2. Clic derecho → Extraer todo…
3. Coloque la carpeta donde quiera (p. ej. Escritorio `LogisticSolution`).
4. Tenga PostgreSQL en `127.0.0.1:5432` con base `aaalogistics` y rol `aaa_app` / `aaa_dev_only_change_me`  
   (desde el código: `cp deploy/.env.example deploy/.env` + Docker Compose, ver `deploy/README.md`).
5. Ejecute `Iniciar Servidor.bat` y luego `Iniciar Cliente.bat`.
6. Guías PDF en `docs\` dentro del ZIP.

### Login de laboratorio

| Campo | Valor |
| --- | --- |
| Usuario | `admin` |
| Contraseña | `AdminLocalDev2026!` |

El primer arranque del servidor crea ese admin solo. Cámbielo después desde el cliente («Cambiar contraseña»).
