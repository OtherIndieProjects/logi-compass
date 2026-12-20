# Rangos y permisos

Esta guía es para quien crea cuentas en Logi Compass.

Cada cuenta interna tiene uno o varios rangos: administración, gerencia, compras, ventas, almacén, finanzas o calidad. El rango **Cliente** es solo del portal y no se mezcla con un rango interno.

Al crear la cuenta hay que marcar al menos un rango. Los permisos de la sesión son la suma de esos rangos. Los permisos sueltos, fuera del rango, solo los cambia administración.

La matriz completa está en [`docs/rbac-sap-ranges.md`](../../rbac-sap-ranges.md).

## Cómo se asignan

1. Abra **Cuentas**.
2. Indique el usuario, marque al menos un rango y cree la cuenta.
3. Si hace falta, seleccione la cuenta y añada otro rango, por ejemplo ventas y almacén.
4. El rango Cliente no se puede marcar junto a un rango interno.
5. Solo administración cambia permisos sueltos, y solo si hace falta una excepción.
6. La persona cierra sesión y vuelve a entrar. El menú muestra solo lo autorizado.

## Qué ve cada rango

Administración y gerencia ven el sistema amplio. Compras no trabaja las ubicaciones. Almacén no modifica pedidos de compra ni de venta. El cliente del portal solo ve lo suyo.

Sin el permiso, el menú no aparece.

## Documentos

Imprimir albarán, CMR o factura depende del permiso de cada documento. El sello de la empresa se configura en el perfil fiscal.

## Si no cuadra

| Qué ocurre | Qué hacer |
| --- | --- |
| Sigue viendo el menú antiguo | Cerrar sesión y volver a entrar. |
| No deja crear la cuenta | Marcar al menos un rango. |
| No deja guardar Cliente con otro rango | Dejar solo Cliente, o solo rangos internos. |
| No aparece Cuentas | Entrar con administración o gerencia. |

Las sesiones están en la [guía de cuentas](26-cuentas-sesiones.md). El portal está en la [guía del cliente externo](06-cliente-externo.md).
