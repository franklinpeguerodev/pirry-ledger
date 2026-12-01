# Bitácora del retiro del resumen de ventas de demostración

## Solicitud del 1 de diciembre de 2026

Franklin pidió localizar el resumen incorporado durante las prácticas, revisar
sus dependencias y documentar su retiro. La Práctica 2 lo usaba para demostrar
que una aprobación aplicaba el permiso (RF-GP-05). La ruta devolvía cifras fijas.

## Cambios

Se retiraron `GET /api/permissions/sales-summary`, su operación en la tabla de
autorización y `ViewSalesSummary` del catálogo. Los flujos vigentes de cambio de
contraseña y anulación de factura sirven como ejemplos de RF-GP-05 en el README.

Las solicitudes anteriores, las concesiones y los eventos de auditoría se
conservan. Una solicitud pendiente de ese permiso se puede rechazar con motivo.
Su aprobación se rechaza antes de aplicar la transición o guardar una concesión.
Las colecciones HTTP de la práctica se conservan como evidencia histórica.

## Dependencia de despliegue

El agente encontró en `pirry-ledger-standard` que **Mis solicitudes** todavía
permite pedir acceso y abrir el resumen. Se debe publicar primero la versión
móvil que retire esos dos botones. El flujo real de anulación también usa esa
pantalla para mostrar el estado de sus solicitudes, por lo que la pantalla se
debe conservar al retirar los botones de demostración.

## Evidencia

Las tres pruebas añadidas fallaron con el código anterior porque el catálogo
aceptaba el permiso, la ruta seguía registrada y se podía aprobar una solicitud
previa. Con el cambio, `dotnet test pirry-ledger.slnx --configuration Release`
pasó 868 pruebas, sin fallos ni omisiones. El Host compiló en Release sin
errores. NuGet informó `NU1900` al intentar consultar las alertas de seguridad.
Docker Compose no pudo iniciarse porque `docker` no está disponible en esta
máquina. La validación HTTP con Compose y la revisión de Franklin quedan
pendientes.
