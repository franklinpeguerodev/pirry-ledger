# ADR 033 - Query-time report aggregation

- **Estado:** aceptada e implementada, pendiente de revisión del PR.
- **Fecha:** 2026-11-26
- **Requisitos:** RF-REP-01, RF-REP-03, RF-REP-04, RF-REP-05, RD-03.
- **Decide:** Franklin, alternativas 1A, 2A, 3A, 5A y 6A.
  La decisión 4A fue sustituida por sucursal obligatoria en PR 112.

## Enmienda autorizada por Franklin (2026-11-29)

Reports interpreta las fechas de solicitudes con la zona del negocio vigente
en el Host al momento de la consulta. Una nueva zona puede mover al día
contiguo un evento cercano a medianoche. Los reportes que agrupan por jornada
usan su fecha comercial guardada. Cada límite del período se convierte a UTC
antes de consultar a Permissions.

## Contexto

El Administrador consulta solicitudes creadas en un período según su estado
actual. Se requieren cuatro estados con cero, desglose por sucursal y total
general. La fecha calendario de solicitud se interpreta en la zona del negocio.

## Decisión

Permissions filtra y agrupa sus tablas en PostgreSQL mediante contrato público
de Core.Contracts. Reports valida acceso y filtros y compone la respuesta con
cantidades agregadas y datos de sucursales obtenidos por contrato.
Se exigen fechas inicial y final inclusivas. El límite SQL final es exclusivo
al inicio del día siguiente. Cada solicitud cuenta una vez en su estado actual.
Todas corresponde también al grupo de solicitudes administrativas y no se
distribuye entre sucursales físicas.

## Alternativas consideradas

Se eligió agregación al consultar. Una tabla de resúmenes aceleraría lecturas
repetidas pero requeriría mantener sincronización y reconstrucción.
Reconstruir el estado al terminar el período respondería otra pregunta y exigiría
historial temporal. Franklin eligió estado actual de las solicitudes del período.

## Consecuencias

Reports incorpora capas y pruebas propias. Permissions conserva propiedad de
sus tablas. La respuesta incluye cuatro cantidades y total por sucursal y global.
No se agregan tablas. El acceso exige Administrador y sesión válida.

Los nombres actuales se obtienen del directorio de sucursales. Omitir branchIds
o seleccionar el identificador global equivale a todas. Las solicitudes
administrativas tienen un grupo global propio y se cuentan una vez.

## Corrección aprobada de Asignación 3 — H-02

Franklin autorizó la corrección el 2026-11-28. Reports.Api exige `yyyy-MM-dd` en
las nueve rutas históricas de Core y negocio. El formato ajeno responde 400 antes
de abrir la lectura. Se conservan las reglas de rango y calendario RD.
Se agrega la regresión `PruebasDeFormatoDeFechaEnReportes`. La autorización conserva las decisiones
existentes de audiencia, agrupación, persistencia y límites entre módulos.

## Revisión de H-02 solicitada por Franklin — 2026-11-28

Franklin cerró el PR 121 sin integrarlo y pidió revertir el parseo manual de
fechas en los manejadores. Se conservan el contrato `yyyy-MM-dd` y las regresiones.
La sustitución autorizada mueve esa conversión al enlace tipado de parámetros
de Reports.Api. Este punto de reversión restaura temporalmente el comportamiento
anterior para demostrar el fallo; no modifica la decisión de agregación o calendario.

## Sustitución de H-02 mediante enlace tipado — 2026-11-28

Por instrucción de Franklin, `IsoDate` pertenece exclusivamente a Reports.Api.
Su `TryParse` exige `yyyy-MM-dd` con cultura invariante y devuelve false ante
una entrada inválida. ASP.NET realiza el enlace de from y to antes del manejador.
Este entrega sus valores DateOnly al caso de uso, sin analizar cadenas.

Los fallos de enlace usan la frontera común de errores del API y conservan 400
y JSON con mensaje seguro en español, tanto si el framework lanza una excepción
de petición inválida como si responde directamente con 400. No se añaden filtros,
middleware, paquetes ni reglas de negocio en presentación. El rango y el calendario
siguen bajo los casos de uso. Se conserva el contrato HTTP y la agregación SQL.
