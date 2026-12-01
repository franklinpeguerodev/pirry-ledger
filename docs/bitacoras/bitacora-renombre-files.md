# Bitácora del renombre a Files

## 2026-11-30 — Renombre de Documents

- **Solicitud.** Franklin aprobó renombrar el módulo del Core a `Files` y
  actualizar sus referencias, el README y la documentación. La gestión de
  imágenes del catálogo corresponde al segundo feature.
  Franklin pidió reunir todo el código en un commit para facilitar un rebase,
  seguido por un commit de referencias y otro de bitácora.
- **Resultado del agente.** Se actualizaron los cuatro proyectos, el proyecto
  xUnit, los namespaces, la solución y la composición del Host. El recurso
  `Document` conserva sus cuatro rutas, las reglas de acceso, el nombre de la
  tabla, la clave del objeto y los identificadores de auditoría.
- **Verificación del agente.** `dotnet test pirry-ledger.slnx --configuration Release`
  aprobó 859 pruebas, incluidas las 41 de Files, sin fallos ni omisiones.
  `dotnet build Src/Host/PirryLedger.Host --configuration Release --no-restore`
  terminó con cero errores. NuGet emitió advertencias NU1900 al consultar su
  índice de vulnerabilidades. EF no encontró cambios pendientes en el modelo
  y reconoció la migración `20261110233425_InitialDocumentsSchema`.
- **Persistencia.** En PostgreSQL aislado se aplicó el SQL idempotente de la
  migración, se insertó un documento de prueba y se ejecutó `dotnet ef database update`
  con el proyecto renombrado. EF indicó que la base ya estaba actualizada.
  PostgreSQL devolvió el documento con su misma clave y una sola entrada para
  esa migración. La prueba cubre el esquema y el registro SQL.
- **Verificación de Franklin.** Franklin aprobó el alcance y la compatibilidad
  de los contratos. La revisión del diff y de los resultados queda pendiente.
- **Segunda auditoría del agente.** Se actualizaron las referencias vigentes de
  configuración y arquitectura en el README y los ADR 036 y 037. La comparación
  de los 52 archivos de código y compilación con `develop` confirmó que sus
  cambios se limitan al renombre. El nombre anterior se conserva en evidencias
  de entregas pasadas y en las notas que identifican el renombre. La segunda
  ejecución de la suite Release volvió a aprobar las 859 pruebas.
- **Aceptación en el Codespace.** Franklin indicó usar el Codespace del proyecto
  con `develop` como base. El agente probó `f46ef29` y `17264bd` en
  copias aisladas con credenciales de prueba. En la instalación limpia se
  ejecutó `docker compose up --build -d` y se verificaron la subida, el listado,
  la descarga, el borrado lógico y los eventos `DocumentUploaded` y
  `DocumentDeleted`.
- **Actualización.** Se subió un documento en `develop`, se detuvo la composición
  con `docker compose down` y se arrancó Files con los mismos volúmenes. El
  dueño y el Administrador descargaron los mismos bytes. Otro usuario recibió
  `403` al descargar o eliminar el documento y al consultar Auditoría. El
  evento anterior coincidió con el guardado en `develop` y el nuevo evento
  de borrado identificó al dueño. PostgreSQL conservó la clave original del
  objeto y una sola entrada para la migración. El cambio posterior a la
  verificación se limita a registrar esta evidencia.
