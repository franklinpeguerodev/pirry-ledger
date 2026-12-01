# ADR 038 - Transactional audit history

- **Estado**. Aceptada.
- **Fecha**. 2026-11-29.
- **Requisitos**. RF-AUD-01 a RF-AUD-07, RD-03, RD-06, RD-07, RD-09, RD-11 y RD-12.
- **Decide**. Franklin. **Redacta**. El agente con autorización expresa.

## Contexto

El módulo productor se llamaba `Documents` al aprobar este ADR y ahora se llama
`Files`. Los eventos `DocumentUploaded` y `DocumentDeleted` conservan sus
nombres y su entidad `Document`. Véase el
[registro del renombre](../bitacoras/bitacora-renombre-files.md).

La Pieza 6 debe conservar la identidad del actor, la acción, la entidad, su
identificador, el instante UTC y valores estructurados anterior y nuevo para
los eventos exigidos. Las operaciones que producen esos cambios ya pertenecen
a Permissions, Files y AccessControl. El Core debe seguir independiente de
Business (RD-03), y una mutación no puede confirmarse sin su entrada de
auditoría.

ADR 029 establece el coordinador explícito de transacciones locales de
PostgreSQL y la incorporación de contextos propios por módulo. ADR 017 define
la persistencia y eliminación lógica de documentos almacenados en SeaweedFS.

## Decisión

- Audit es una pieza independiente de `Src/Core/PirryLedger.Core.Audit`, con Domain,
  Application, Infrastructure y Api. Posee su contexto, tabla, migración,
  inserción y consulta. `Core.Contracts/Audit` expone el contrato mínimo de
  escritura a productores; no expone entidades de módulos ni detalles de EF.
- Cada caso de uso auditado requiere un escritor y `IApplicationTransaction`.
  Audit participa mediante `IModuleTransactionParticipant`; el cambio y su
  registro se confirman o revierten juntos. Una composición sin escritor o
  transacción válida falla al iniciar.
- La identidad del actor procede de la autorización vigente o del flujo de
  recuperación validado, nunca de datos de identidad enviados por el cliente.
  Los instantes provienen de `IClock`. Cuando mutación y registro describen el
  mismo hecho, comparten la misma captura de tiempo.
- Los valores anterior y nuevo son JSON estructurado y limitado a los campos
  de cada evento. La subida representa el estado previo como inexistente. No
  se serializan entidades completas, solicitudes, contraseñas, hashes ni
  códigos de recuperación.
- La resolución de una recuperación propia conserva al titular como origen.
  Un restablecimiento forzado registra la invalidación con el Administrador
  iniciador; la finalización genera una segunda entrada atribuida al titular y
  conserva el iniciador. Las filas de códigos anteriores a esta migración
  reciben origen desconocido y mantienen su vencimiento. La emisión y la
  finalización bloquean primero la cuenta. La finalización lee de nuevo el
  código bajo bloqueo tras obtener la cuenta para detectar su reemplazo. Al
  forzar el restablecimiento, se consulta si ya había un código vigente bajo
  el mismo bloqueo de cuenta. La entrada conserva la versión de credencial y
  la marca del cambio antes y después de la invalidación.
- El filtro de usuario representa al actor. Las fechas representan días
  civiles en `PIRRY_LEDGER_BUSINESS_TIME_ZONE`; el extremo superior es el
  comienzo exclusivo del día siguiente. Se guardan instantes UTC. La
  conversión usa `LocalTimeBoundary`, compartido con Reportes, para resolver
  las horas inexistentes o ambiguas.
- Files conserva el orden de ADR 017: el objeto se escribe en SeaweedFS
  antes de insertar metadatos; metadatos y evento se confirman juntos. Los
  bytes no participan de la transacción PostgreSQL. La eliminación continúa
  siendo lógica.
- La aplicación permite insertar y consultar entradas administrativas, pero
  no ofrece operaciones para editar o eliminar el historial.

## Alternativas consideradas

- **Coordinador explícito de ADR 029, elegido.** Comparte una transacción
  PostgreSQL local entre los contextos participantes y hace visible la
  atomicidad en los casos de uso. Requiere que todas las escrituras relevantes
  incorporen el contexto Audit y un escritor obligatorio.
- **Disparadores de base de datos.** Darían atomicidad, pero no expresan de
  forma fiable el actor autenticado ni la intención del cambio y obligarían a
  transportar contexto de autorización a SQL.
- **Auditar después de confirmar.** Es más simple, pero permite que el cambio
  sobreviva aunque falle la entrada de historial.
- **Valores de texto o entidades serializadas.** No garantizan una comparación
  campo por campo y podrían exponer datos que no deben persistirse.
- **Completar recuperación sin guardar origen.** Pierde la atribución de una
  invalidación forzada que el titular no llega a completar. Marcar los códigos
  existentes como de origen propio cambiaría información histórica que no se
  conoce.

## Consecuencias

La migración de Audit añade una tabla append-only e índices de consulta. La
migración de AccessControl añade únicamente metadatos anulables de origen e
iniciador para preservar códigos pendientes existentes. Los contextos de
Permissions, Files, AccessControl, Notifications y Audit usan el
coordinador existente cuando una operación los necesita.

Las pruebas usan escritores en memoria y dobles explícitos de transacción; las
pruebas PostgreSQL verifican reversión real y compatibilidad de migraciones.
La consulta administrativa usa orden estable por instante e identificador y
paginación acotada.
