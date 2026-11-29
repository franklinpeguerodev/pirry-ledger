# Bitácora del desacoplamiento de Documentos

## 2026-11-29 — Cuarta fase de autorización por metadatos

Franklin aprobó el PR 130 y autorizó continuar. El agente confirmó su
integración y creó feature/decouple-documents desde develop 7ee9e05.
La fase aplica ADR 036 y ADR 037.

Las cuatro rutas declaran su operación con OperationMetadata. Cada caso de
uso revalida la operación exacta a través de Core.Contracts. Documentos
conserva la regla de propiedad y el acceso administrativo. Se actualizaron
API, Application y los consumidores de pruebas en un mismo commit para
mantener compilables los cambios de firma.

## Verificación local

- Las cuatro asociaciones de método, ruta y operación se verificaron. Al
  declarar temporalmente la descarga como una operación de listado, falló
  solo el caso de descarga. Se restauró su operación original.
- Las pruebas conservan la cobertura de propietario, permisos de
  administrador, listado filtrado y borrado lógico. Una prueba nueva valida
  que cerrar la sesión entre la autorización y la eliminación conserva el
  registro activo y los bytes del objeto, sin guardar cambios.
- API, Application e Infrastructure compilaron por separado en Release sin
  errores. API y Application tuvieron cero advertencias. Infrastructure solo
  emitió NU1900 por la consulta de datos de vulnerabilidades de NuGet.
- El grafo restaurado de cada proyecto de producción de Documentos,
  Notificaciones, Reportes y Permisos contiene sus proyectos y Core.Contracts.
- La suite completa en Release aprobó 798 pruebas, con cero fallos y
  cero omisiones. NuGet emitió advertencias NU1900.
- El Host también compiló en Release con cero errores y siete NU1900.

Se ejecutó `dotnet test pirry-ledger.slnx --configuration Release --verbosity quiet`.
Para la compilación por proyecto se ejecutó `dotnet build` sobre el csproj de
cada capa, con `--configuration Release --no-restore --verbosity quiet`.
Las referencias se verificaron en sus archivos restaurados
`obj/project.assets.json`.

## Aceptación con Docker

El agente clonó f3b0003 en un directorio temporal del Codespace y ejecutó
`docker compose up --build` con imagen, puerto de loopback y volúmenes
aislados. Las migraciones y el arranque pasaron.

Pasaron 26 comprobaciones HTTP. Las cuatro rutas rechazaron peticiones sin
sesión. Dos usuarios Estándar se activaron mediante Mailpit. El filtro por
dueño ocultó archivos ajenos y sus descargas y borrados se rechazaron.
Un Administrador pudo listar ambos documentos y descargar el del Estándar.
El formulario inválido y el límite de tamaño devolvieron 400 y 413.

La descarga conservó su tipo genérico de adjunto y el SHA-256 de los bytes
coincidió antes y después de recrear el Host y SeaweedFS. El borrado lógico
devolvió 204. Se verificaron el 404 posterior, la exclusión del listado y la
presencia de la fila marcada como eliminada en PostgreSQL.

## Revisión de Franklin

Franklin autorizó avanzar a Documentos. El agente ejecutó las verificaciones.
La revisión del PR y su integración corresponden a Franklin antes de
comprobar el resultado acumulado en develop.

## Revisión del registro de dependencias antes de integrar

Franklin pidió revisar todos los registros de Documentos. Los cuatro casos
de uso tienen un constructor público y sus dependencias están registradas.
El agente sustituyó las cuatro fábricas por AddScoped<T>, con resolución
por constructor dentro de cada petición.

El DbContext se configura con la cadena que recibe el módulo. La selección
del almacenamiento se resuelve al registrar el módulo, según la configuración
disponible. El repositorio, la migración y ambos adaptadores de almacenamiento
ya se registraban por tipo.

El Host compiló en Release con cero errores. Pasaron de nuevo las 798 pruebas
Release con cero fallos y omisiones. Se ejecutó
`dotnet test pirry-ledger.slnx --configuration Release --no-restore --verbosity quiet`.
NuGet emitió advertencias NU1900 durante la consulta de datos de vulnerabilidades.

Se verificó el commit d5a99fb con Docker en un clon aislado. El Host resolvió
los cuatro casos por constructor. Subir devolvió 201, listar y descargar 200,
y eliminar 204. El listado incluyó el documento recién subido y los bytes
descargados coincidieron con el archivo original.
