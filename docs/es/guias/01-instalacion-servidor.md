# Instalación del servidor

Esta guía es para quien pone en marcha el servidor de Logi Compass.

El servidor atiende a Studio, al portal y a los puestos de nave. Escucha en dos puertos: `5088` para el trabajo interno y `5089` para el portal.

## Qué hace falta

- Windows o Linux de 64 bits
- .NET 10
- PostgreSQL 16 o 17

En el paquete de Windows no hace falta instalar PostgreSQL aparte. El ZIP lo trae, y `Iniciar Servidor.bat` lo arranca. La primera vez hay que instalar `empg`:

```text
dotnet tool install -g empg
```

## Arranque del paquete

1. Extraiga el ZIP.
2. Abra `Iniciar Servidor.bat`.
3. Espere a que la consola diga que Logi Compass está en marcha.
4. Abra el cliente e inicie sesión.

La base de prueba usa el usuario `aaa_app`. En una instalación real, cambie esa contraseña y la del administrador.

## Arranque desde el código

1. Tenga PostgreSQL en marcha, con la base y el rol de aplicación.
2. Indique la cadena de conexión. El servidor debe entrar como `aaa_app`, no como el superusuario de la base.
3. Arranque el servidor:

```text
dotnet run --project src/AAALogistics.Host
```

4. Compruebe `http://127.0.0.1:5088/health/ready`.
5. Si hace falta otra cuenta de administración:

```text
dotnet run --project src/AAALogistics.Host -- create-admin --user admin --password "una frase larga"
```

El acceso es usuario, contraseña y rangos.

## Si no arranca

| Qué ocurre | Qué hacer |
| --- | --- |
| El puerto 5432 está ocupado | Cierre el otro PostgreSQL y vuelva a abrir el servidor. |
| El servidor rechaza el rol de la base | Use el rol de aplicación, sin privilegios de superusuario. |
| El puerto 5088 ya está en uso | Ya hay un servidor abierto. Cierre el anterior. |

Para HTTPS y un dominio público, siga la [guía de dominio](17-dominio-https.md).
