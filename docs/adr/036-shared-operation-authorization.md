# ADR 036 - Shared operation authorization

- **Estado** Aceptada por Franklin el 2026-11-29.
- **Requisitos** RD-01, RD-06, RD-07, RD-08, RD-12, RF-CA-05 y RF-CA-06.
- **Decide** Franklin. **Redacta** el agente.

## Enmienda autorizada por Franklin (2026-11-29)

El Host exige `PIRRY_LEDGER_IMAGE_SYNC_MAX_REQUESTS` y
`PIRRY_LEDGER_IMAGE_SYNC_WINDOW_MINUTES` al arrancar. La plantilla indica
20 solicitudes por IP en diez minutos. Facturación adjunta el límite a la
ruta mediante `RequestRateLimitMetadata` de Core.Contracts. El middleware
sigue llevando una ventana fija por IP de conexión y ruta, y calcula
`Retry-After` en segundos con el reloj de la aplicación.

## Contexto

Las APIs de los módulos referencian AccessControl.Api para llamar a WithAccess.
Ese método declaraba la operación de una ruta e instalaba su filtro. El PR 127
probó pasar la función desde el Host para Notificaciones y se cerró antes de
integrarse. Franklin eligió una declaración compartida y un solo registro del
filtro para migrar las APIs por etapas.

## Decisión

OperationMetadata vive en Core.Contracts.Auth y contiene el Operation existente.
Cada API declara cuál ejecuta su ruta. AccessControl.Api conserva el filtro,
la lectura de credenciales y la tabla RoleRequirements. MapAuthorizedRoutes
crea un grupo sin prefijo y registra el filtro una sola vez. El Host registra
los módulos sobre ese grupo.

El middleware de comprobación permanece después del enrutado. Una ruta de
aplicación debe declarar su operación y pertenecer al grupo. OpenAPI declara
explícitamente su condición de infraestructura. Los endpoints sintéticos del
enrutador conservan sus respuestas. WithAccess funciona durante la migración
como adaptador de declaración. Notifications.Api adjunta el metadato directamente.

## Alternativas consideradas

- **Filtro de grupo y metadato compartido, elegida.** Mantiene la autorización
  en la etapa de filtros de endpoint, después del enlace de parámetros. El
  registro común aplica la misma tabla y las mismas reglas de sesión.
- **Delegado por módulo, explorado en el PR 127.** Conserva la etapa actual
  y permite compilar el módulo por separado. Cada registro que adopte esta
  solución necesita recibir una función de protección.
- **Autorización en middleware después de enrutar.** Centraliza el acceso,
  pero ejecutaría la decisión antes del enlace de parámetros y podría cambiar
  el orden de los rechazos HTTP.

## Consecuencias

La primera migración cubre las seis rutas de Notificaciones. El Host registra
la misma protección para los módulos que todavía declaran su operación mediante
WithAccess. Las pruebas verifican las operaciones, los rechazos HTTP, el alcance
de usuario y una sola consulta de sesión para la lectura de la bandeja.
Las rutas fuera del grupo y sin declaración tienen verificaciones de rechazo.

Cada migración posterior requiere un PR propio. Al aprobar este ADR, Permisos y
el módulo hoy llamado Files también dependían de tipos de AccessControl en
Application. Su desacoplamiento requería verificar los consumidores de esos
casos de uso y el contrato de identidad.

## Aplicación a Reportes

Las diez rutas GET de Reports.Api declaran su operación con OperationMetadata.
El proyecto consume Core.Contracts y Reports.Application. El grupo del Host
aplica el mismo control de acceso, y Reportes conserva sus reglas de
agregación, fechas y alcance de sucursal.

## Aplicación a Facturación

Las 33 rutas de Facturación declaran su operación con OperationMetadata.
La sincronización de imágenes declara el límite que ya aplica el middleware
de AccessControl con RequestRateLimitMetadata de Core.Contracts. El
desacoplamiento se verificó con 20 solicitudes por IP en diez minutos.
