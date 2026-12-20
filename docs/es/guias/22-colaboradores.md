# Colaborar en el código

Esta guía es para quien quiere cambiar el código de Logi Compass.

## Antes

Hace falta el SDK de .NET 10. Lea [`CONTRIBUTING.md`](../../../CONTRIBUTING.md).

Las cuentas del repositorio son de prueba. No use datos reales de clientes.

## Cómo comprobar un cambio

```text
dotnet restore AAALogistics.slnx
dotnet build AAALogistics.slnx
dotnet test AAALogistics.slnx
```

Los textos de pantalla y la documentación de uso van en español. Los nombres del código van en inglés.

Si el cambio toca un flujo de oficina o la API, actualice la guía correspondiente. Si cambia una dependencia, actualice [`THIRD-PARTY-NOTICES.md`](../../../THIRD-PARTY-NOTICES.md).

Una vulnerabilidad no se cuenta en un issue público. Se comunica como indica [`SECURITY.md`](../../../SECURITY.md).

Las plataformas soportadas están en la [guía de plataformas](29-plataformas.md).
