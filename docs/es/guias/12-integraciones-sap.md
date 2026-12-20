# Integración con SAP

Esta guía es para quien enlaza Logi Compass con un SAP que ya existe.

El enlace viene apagado. Logi Compass puede trabajar solo. Cuando se enciende, puede traer materiales del catálogo de SAP y enviar entregas. La conexión es por OData. No incluye RFC ni IDoc.

## Configuración

En `appsettings.json` del servidor:

```json
"Sap": {
  "Enabled": false,
  "BaseUrl": "https://sap.ejemplo:443",
  "UserName": "",
  "Password": "",
  "BearerToken": "",
  "TimeoutSeconds": 30,
  "MaterialsPath": "/sap/opu/odata/sap/API_PRODUCT_SRV/A_Product",
  "DeliveryPushPath": "/sap/opu/odata/sap/API_OUTBOUND_DELIVERY_SRV/A_OutbDeliveryHeader",
  "DefaultUnitCode": "UN"
}
```

También se puede configurar con variables de entorno: `AAA_SAP_ENABLED`, `AAA_SAP_BASE_URL`, `AAA_SAP_USERNAME`, `AAA_SAP_PASSWORD` y `AAA_SAP_BEARER_TOKEN`.

Si `Enabled` está en `true`, hace falta `BaseUrl`. Sin esa dirección, el enlace no arranca. Las credenciales no se guardan en el repositorio.

Después de cambiar la configuración, reinicie el servidor.

## Uso

En Studio, **Sistema → Integraciones SAP** muestra el estado.

Desde la API interna, con una cuenta que pueda gestionar materiales y contabilizar entregas:

1. Listar materiales de SAP.
2. Sincronizarlos al catálogo de Logi Compass. Se crean o se actualizan por su código externo.
3. Enviar una entrega. El envío queda en una cola y se reintenta si SAP no responde.
4. Consultar esa cola y el último error.

El stock de Logi Compass no se mueve por este enlace. El stock se mueve con los documentos de siempre.

## Si falla

| Qué ocurre | Qué hacer |
| --- | --- |
| El servidor no acepta la configuración | Complete la dirección de SAP. |
| SAP responde 401 o 403 | Revise usuario, contraseña o token. |
| La entrega queda pendiente o fallida | Lea el último error de la cola. El reintento es automático cuando SAP vuelve. |
| No encuentra la ruta | Las rutas de la API empiezan por `/api/v1/internal/integrations/sap/`. |

Este enlace no sustituye el intercambio de ficheros ni el envío fiscal a la AEAT.
