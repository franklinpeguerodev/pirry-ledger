# Bitácora de Asignación 4

## 30 de noviembre de 2026 — Revisión y corrección de auditoría

Franklin pidió a Copilot implementar el historial de auditoría y después pidió
a Codex revisar el resultado. Copilot entregó el módulo, las migraciones, la
consulta administrativa y los productores de eventos en cuatro commits.
Franklin confirmó que el módulo quedaría en `Src/Core/PirryLedger.Core.Audit`.
Codex eliminó `Src/Core/Audit`, una carpeta local que contenía archivos generados
durante un traslado previo.

La revisión detectó que un cambio de sucursal podía generar `UserRoleChanged`
con el mismo rol antes y después. Codex añadió una prueba para una cuenta
Estándar que recibe una sucursal física. La prueba falló con
`Assert.Empty() Failure` porque el historial contenía un cambio
`Standard → Standard`. Después de corregir la emisión del evento, la misma
prueba confirmó que la sucursal quedó guardada y el historial vacío.

También se detectó un orden inverso de bloqueos entre completar la recuperación
y forzar un restablecimiento. La prueba unitaria de un código reemplazado falló
porque la operación aceptaba el código que ya había leído. Codex unificó el
orden de bloqueo y volvió a consultar el código bajo bloqueo. Las dos pruebas
de regresión pasaron después de las correcciones.

### Verificación del agente

- `dotnet test pirry-ledger.slnx --configuration Release` terminó con
  855 pruebas aprobadas y cero fallos.
- En un clon de `a7c196b`, Docker Compose levantó PostgreSQL y SeaweedFS con un
  puerto de escucha local y volúmenes exclusivos de prueba. Se comprobaron los
  diez registros de los recorridos, los filtros por actor, entidad y fecha, y
  los rechazos HTTP 400, 403 y 405. Tras `docker compose down` y
  `docker compose up --build` se recuperaron los mismos identificadores y
  contenidos.
- Una restricción temporal forzó un fallo al insertar un evento de
  desactivación. La API devolvió 500 y la cuenta siguió activa, con el
  historial intacto. La restricción se retiró al terminar la prueba.
- Al lanzar una recuperación y un restablecimiento forzado en paralelo, el
  restablecimiento terminó con 204 y la recuperación del código reemplazado
  devolvió 400. Al eliminar los metadatos de origen de otro código vigente en
  la base aislada, su finalización quedó registrada con origen `Unknown`.
  La prueba simula los datos legados posteriores a la migración.

Franklin revisó los hallazgos y aprobó el plan de corrección. La revisión
personal de los resultados y de esta bitácora queda pendiente de su
confirmación.

### Paralelo con Git

El registro siguiente salió de la prueba con Docker Compose. Se compara con el
commit `a7c196b` de esta rama.

| Campo de auditoría | Campo de Git | Comparación |
| --- | --- | --- |
| `actorId` | Autor | El evento identifica al Administrador de prueba mediante su UUID. Git guarda el nombre y el correo del autor del commit. |
| `action` | Mensaje | `UserDeactivated` es el nombre de la operación. El mensaje `Audit only actual user role changes (RF-AUD-04)` expresa el propósito de un cambio en el código. |
| `occurredAtUtc` | Fecha | El evento ocurrió a las `12:01:21.519364Z` del 30 de noviembre de 2026. Git guarda la fecha de autoría y la de creación del commit. |
| `id` | Identificador del commit | `5ba86a45-a378-484a-b3c6-fc4c7bf4e781` identifica la fila. `a7c196b` abrevia el hash del commit. |
| `entity` y `entityId` | Rutas afectadas | La entidad es `User` y su identificador es `d921cfe1-530b-4abe-aa1a-ede433860895`. Git ubica archivos como `ChangeUserRole.cs` en el árbol del proyecto. |
| `beforeValue` y `afterValue` | Diff | La auditoría conserva `{"active":true}` y `{"active":false}`. Git calcula las diferencias entre árboles y muestra líneas agregadas y eliminadas. |

Un registro de auditoría distingue al actor de la cuenta afectada. Un commit
conserva un árbol de archivos y las referencias a sus padres.
