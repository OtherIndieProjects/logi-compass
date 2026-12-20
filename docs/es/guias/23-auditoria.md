# Auditoría

Esta guía es para quien consulta quién cambió qué en Logi Compass.

El registro no se edita. Cada apunte se añade al anterior. Administración, gerencia, finanzas y calidad pueden consultarlo si tienen el permiso. Comprobar la cadena y crear un punto de control es cosa de administración.

## Consultar

1. En Studio, abra **Auditoría**.
2. Elija el área: accesos, maestros, compras, ventas, preparación, inventario, facturas, cuentas o Studio.
3. Filtre por fechas, usuario, tabla o acción, y busque.
4. Seleccione una fila. Debajo se ve el antes y el después.
5. Si hace falta, exporte el resultado a CSV o JSON con los mismos filtros.

## Comprobar la cadena

En Studio, administración puede pulsar **Verificar cadena**. En el servidor:

```text
dotnet run --project src/AAALogistics.Host -- verify-audit
```

Si la cadena no cuadra, hay que investigar antes de seguir. Puede haber habido una restauración o una manipulación.

## Punto de control

Antes de retirar apuntes antiguos hace falta un punto de control. Se crea desde Studio o desde el servidor. Los manifiestos quedan en `Data/audit-checkpoints`. El trabajo periódico de conservación crea esos puntos y no borra nada si falta el punto de control.

## Datos personales

Si se ha atendido una supresión, algunos contenidos aparecen como cifrados y sin clave. La cadena sigue siendo válida. El detalle está en la [guía de protección de datos](18-proteccion-datos.md).

## Si no cuadra

| Qué ocurre | Qué hacer |
| --- | --- |
| No aparece el menú | La cuenta no tiene permiso de auditoría. |
| La cadena no es válida | Pare y revise copias y accesos al servidor. |
| La conservación no retira nada | Cree primero el punto de control. |
