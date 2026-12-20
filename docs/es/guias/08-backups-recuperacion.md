# Copias de seguridad

Esta guía es para quien guarda y restaura la base de Logi Compass.

La copia sale cifrada. Para hacerla y para restaurarla hacen falta las herramientas de PostgreSQL, `pg_dump` y `pg_restore`.

## Hacer una copia

Desde la carpeta del servidor, o desde el código:

```text
dotnet run --project src/AAALogistics.Host -- backup
```

Se puede pedir comprimida. El listado de copias se consulta con `backup --list`. El servidor guarda también la huella de cada copia.

La clave de cifrado de las copias debe guardarse fuera del servidor, en un sitio distinto de la propia copia.

## Restaurar

La restauración sustituye los datos actuales. Por eso pide una confirmación escrita:

```text
dotnet run --project src/AAALogistics.Host -- restore --file copia.enc --confirm YES
```

Hay que escribir `YES` exactamente así.

## Probar la copia

1. Haga una copia y anote su huella.
2. Contabilice un movimiento de prueba.
3. Restaure la copia.
4. Compruebe que el movimiento de prueba ya no está y que la auditoría se puede verificar.

Este programa no recupera la base a un minuto concreto. Recupera la copia que se hizo.

La recuperación de un servidor entero está en la [guía de recuperación](24-recuperacion-desastres.md). La auditoría está en la [guía de auditoría](23-auditoria.md).
