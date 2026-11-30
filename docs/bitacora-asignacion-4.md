# Bitácora de Asignación 4

## 29 de noviembre de 2026 — Historial de auditoría

Franklin pidió identificar las decisiones abiertas de la última pieza del Core. El agente presentó
cuatro alternativas de diseño y recomendó una por decisión. Franklin aprobó las cuatro y pidió
reunir la implementación en un PR. Las decisiones quedaron en la
[ADR 038](adr/038-transactional-audit-history.md).

El agente implementó los productores de permisos, documentos y acceso, el historial en PostgreSQL,
la consulta administrativa y las pruebas. Durante el primer build el compilador devolvió
`CS1061` en `UploadDocument.cs`: el agente escribió `document.FileName`, pero la entidad
expone `Name`. El agente corrigió la proyección y volvió a compilar. La primera ejecución de
la suite también detectó que el catálogo ya declaraba `ViewAudit` y el conjunto de rutas reales
del fixture anterior todavía omitía `MapAudit`. Se registró la ruta y su caso de uso en el
fixture, manteniendo la comprobación de cobertura del catálogo.

El agente validó la API con PostgreSQL 18.6 aislado, un receptor de objetos S3 simulado y las
migraciones del Host. Obtuvo diez registros, comprobó los filtros de actor, entidad y día, y recibió
400 con un filtro inválido, 403 con sesión Estándar y 405 al intentar borrar el historial.
Forzó un fallo de inserción de auditoría al desactivar un usuario y comprobó que la cuenta siguió
activa y el historial se mantuvo intacto. Tras reiniciar el Host, recuperó los mismos registros.
En Windows, `docker compose up --build` quedó pendiente porque `docker` no estaba disponible.

Franklin confirmó las decisiones en esta conversación. La revisión de Franklin de la ejecución
de aceptación y del PR queda por registrar cuando la realice. El agente ejecutó
`dotnet test pirry-ledger.slnx --configuration Release` y obtuvo 860 pruebas aprobadas.
Para comprobar que la prueba del último día detecta el defecto, el agente retiró temporalmente
`AddDays(1)`. La prueba falló al comparar las 04:00 UTC del 29 con las 04:00 UTC del 30.
Al restaurar el cálculo, la misma prueba pasó.

## Paralelo con el historial de Git

Ejemplo del historial de la aplicación usado en la verificación. Un Administrador desactivó
la cuenta de prueba. El commit `483a073` integra el PR de configuración de vencimiento
de transferencias. La tabla compara cada campo por su función.

| Campo de auditoría | Campo del commit | Comparación |
| --- | --- | --- |
| `actorId` | Autor | Identifica al usuario autenticado que ejecutó la acción. Git registra autor y también puede distinguir al integrador. |
| `action` | Mensaje | `UserDeactivated` identifica un tipo de operación. El mensaje del commit explica en texto la intención del cambio. |
| `occurredAtUtc` | Fecha | El evento conserva el instante UTC de la mutación. Git puede guardar fechas distintas de autoría e integración. |
| `id` | Identificador del commit | El UUID identifica la entrada. El hash de Git identifica un objeto calculado a partir de su contenido y metadatos. |
| `entity` y `entityId` | Archivos y rutas afectados | `User` y su UUID identifican la cuenta. El commit identifica archivos dentro del árbol del repositorio. |
| `before` y `after` | Diff | El historial conserva `Active: true` y `Active: false`. Git permite calcular diferencias entre árboles y mostrar líneas agregadas o eliminadas. |

El registro de auditoría distingue actor y cuenta afectada. El commit guarda referencias a sus
padres y un árbol de archivos. La consulta de auditoría puede combinar filtros por actor, entidad
y fecha.
