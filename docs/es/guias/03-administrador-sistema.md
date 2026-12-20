# Administrador del sistema

Esta guía es para quien mantiene el servidor en marcha: salud, copias, claves y red.

## Cada día

1. Compruebe que `http://127.0.0.1:5088/health/ready` responde.
2. Deje PostgreSQL en la red privada. El puerto de la base no debe salir a Internet.
3. Haga una copia cifrada con la frecuencia que haya decidido la empresa.
4. Guarde fuera del servidor una copia de las claves de `Data/keys/`.

## Después de un incidente

Compruebe la cadena de auditoría:

```text
dotnet run --project src/AAALogistics.Host -- verify-audit
```

Si la cadena no cuadra, no siga trabajando como si nada: revise la copia y el procedimiento de [recuperación](24-recuperacion-desastres.md).

## Si falta la copia

Si el servidor no encuentra `pg_dump`, instale las herramientas de cliente de PostgreSQL o indique la ruta en la configuración de copias.

El detalle de las copias está en la [guía de copias](08-backups-recuperacion.md). El correo y el dominio están en las guías [16](16-smtp.md) y [17](17-dominio-https.md).
