# Recuperación

Esta guía es para quien tiene que levantar Logi Compass después de perder el servidor.

## Qué hace falta tener guardado

- Una copia cifrada de la base
- La clave de esa copia
- Las claves del servidor: firma de sesiones, copias y datos personales
- La versión del programa que hizo la copia

Sin las claves, la copia de la base no basta para volver a leer sesiones ni datos cifrados.

## Pasos

1. Prepare un servidor y PostgreSQL de la misma familia.
2. Instale la misma versión de Logi Compass.
3. Restaure la copia con la confirmación `YES`.
4. Vuelva a colocar las claves en la carpeta del servidor.
5. Arranque y compruebe la salud.
6. Verifique la cadena de auditoría.
7. Contraste el stock con un listado conocido.

Haga este ensayo de vez en cuando, no solo el día del incidente.

Las copias están en la [guía de copias](08-backups-recuperacion.md).
