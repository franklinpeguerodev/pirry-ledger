# ADR 035 - Atomic permission grant upsert

- **Estado:** aceptada por Franklin, implementada e integrada en PR 123; verificada con dobles y PostgreSQL.
- **Fecha:** 2026-11-28
- **Requisitos:** RF-GP-03, RF-GP-05, RF-NOT-02, RD-09, RD-12. Hallazgo H-03.
- **Decide:** Franklin. **Redacta:** el agente, con autorización expresa.

## Contexto

La auditoría de Asignación 3 reprodujo dos aprobaciones válidas para solicitudes
distintas del mismo usuario y permiso. Ambas observaron una concesión ausente.
Una respondió 204 y otra 500 por `23505` en el índice único de concesiones.
La segunda funcionó al reintentarla de forma secuencial.

ADR 008 define una concesión por usuario/permiso y el reotorgamiento de sus
sellos. Su implementación inicial consultaba antes de insertar o actualizar.
El bloqueo de la solicitud protege una fila diferente en cada aprobación.

Se presentaron a Franklin el upsert atómico PostgreSQL y la serialización por
usuario/permiso previa al camino EF existente. Franklin autorizó el primero y
este ADR después de revisar los tres hallazgos.

## Decisión

`PermissionGrantRepository.SaveAsync` usa en PostgreSQL una sentencia
parametrizada `INSERT ... ON CONFLICT (user_id, permission_name) DO UPDATE`.
El conflicto actualiza `granted_at_utc` y `granted_by_user_id`. `RETURNING *`
recupera la fila persistida con su identificador original.

La operación participa en la transacción de resolución existente. Si se llama
al repositorio fuera de una transacción, abre una propia que abarca el upsert y
el guardado de otros cambios pendientes del contexto. Confirma después de ese
guardado. Un error deja la reversión a la transacción que corresponde.

Si la concesión ya está seguida por EF, se actualizan sus valores actuales y
originales con la fila retornada. Así la copia del contexto conserva identidad
y sellos y evita una escritura posterior basada en valores anteriores.

El proveedor EF en memoria conserva su camino de consulta y guardado para los
consumidores y pruebas existentes. La regresión nueva ejercita el repositorio
relacional con conexiones simuladas, restricción de unicidad y sincronización
de dos operaciones. PostgreSQL real verifica la intercalación por separado.

## Alternativas consideradas

- **Upsert atómico PostgreSQL, elegida.** El índice único existente resuelve la
  concurrencia en una sentencia y conserva el reotorgamiento de ADR 008. El SQL
  depende de PostgreSQL, que es el proveedor de producción del proyecto.
- **Serialización por usuario/permiso antes de consultar.** Permite conservar
  el flujo EF de lectura y modificación. Añade otro bloqueo y exige coordinar
  todos los caminos de otorgamiento con ese bloqueo.
- **Reintento después de `23505`.** Exige recuperar la transacción fallida y
  reconstruir la operación. El upsert evita ese conflicto esperado directamente.

## Consecuencias

Se conserva una concesión por par, el identificador existente, las tablas y el
índice único de ADR 008. Las solicitudes distintas pueden quedar Applied y cada
una publica su aviso en la misma transacción de su resolución. La actualización
de sellos corresponde al reotorgamiento efectivamente ejecutado.

La corrección incorpora una prueba que falla sobre el código anterior por la
inserción duplicada simulada. Se prueba también una concesión previamente seguida
por EF. El escenario real comprueba las dos respuestas 204 y sus avisos. La
evidencia está en la bitácora y en la auditoría de Asignación 3. La suite conjunta
actualizada sobre H-01 y el enlace tipado de H-02 pasó 753 pruebas antes del PR.
El código de la concesión coincide con el verificado previamente en PostgreSQL.

La aceptación final de develop `ae6842d` pasó 753 pruebas desde clon limpio,
sin advertencias ni errores de compilación. El despliegue construido desde ese
SHA respondió 204/204 sin reintentos y conservó una concesión, dos solicitudes
Applied y dos avisos también después de recrear contenedores sin borrar volúmenes.
