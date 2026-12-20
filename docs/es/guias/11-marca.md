# Marca

Esta guía es para quien cambia el nombre, el logo y los colores de una instalación.

La marca del programa es independiente de los datos fiscales del emisor. El nombre que se ve en pantalla puede ser el de la empresa. La factura sigue usando el perfil fiscal.

## Dónde se cambia

En Studio, **Apariencia** o **Marca** permite cambiar nombre, logo y color sin recompilar.

Los valores de partida del proyecto están en la carpeta `branding/`:

- `brand.json`, con nombre, logo y colores
- los logos y el icono

## Si edita los ficheros

1. Copie `brand.json` y cambie los valores. No ponga ahí contraseñas.
2. Sustituya los logos. Un PNG cuadrado de 512 píxeles sirve para el icono.
3. Use colores `#RRGGBB`.
4. Compruebe que el texto se lee sobre el fondo, en claro y en oscuro.

Los puestos de productos y de vehículos tienen su propia carpeta `branding/` junto al ejecutable. Cambiar la marca de Logi Compass no cambia sola la de esos puestos.

El detalle de los ficheros está en [`branding/README.md`](../../../branding/README.md).
