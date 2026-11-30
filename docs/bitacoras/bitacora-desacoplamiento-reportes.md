# Bitácora del desacoplamiento de Reportes

## 2026-11-29 — Segunda fase de autorización por metadatos

Franklin confirmó la aprobación del PR 128 y autorizó continuar. El agente
verificó en GitHub que el PR estaba integrado y abrió feature/decouple-reports-api
desde develop b1be57e. Esta fase aplica el ADR 036 a Reportes.

Las diez rutas GET de Reports.Api pasaron de WithAccess a OperationMetadata.
El proyecto referencia Core.Contracts para declarar las operaciones.
Las rutas siguen en el grupo que protege AccessControl. Las consultas,
los casos de uso y el enlace de fechas ISO se conservan.

## Verificaciones

La nueva prueba de correspondencia verifica método, patrón y operación para
las diez rutas. Antes de migrarlas se sustituyó deliberadamente ViewSalesReport
por ViewCollectionReport en la ruta de ventas. Nueve casos pasaron y el de ventas
falló por la diferencia de operación. Se restauró la declaración y se aplicó
el cambio a metadatos.

Una comparación de ambos archivos de registro contra develop confirmó que
el cambio se limita a reemplazar WithAccess por el metadato y retirar la
importación de AccessControl.Api.

Las pruebas HTTP existentes comprueban el rechazo sin sesión y el rechazo del
rol Estándar, las consultas con Administrador y los filtros de rango y sucursal
(RF-REP-04 y RF-REP-05).

El agente ejecutó los comandos desde la raíz del repositorio.

```powershell
dotnet build Src/Core/PirryLedger.Core.Reports/PirryLedger.Core.Reports.Api/PirryLedger.Core.Reports.Api.csproj --configuration Release --verbosity quiet
dotnet test pirry-ledger.slnx --configuration Release --verbosity quiet
```

La compilación aislada terminó con cero advertencias y cero errores.
Se inspeccionaron las bibliotecas de tipo proyecto en el archivo restaurado
obj/project.assets.json de Reports.Api. El resultado contenía Core.Contracts,
Reports.Application y Reports.Domain. La comprobación descartó AccessControl
en el grafo directo y transitivo.

La suite Release aprobó 783 pruebas, con cero fallos y cero omisiones.
NuGet emitió advertencias NU1900 por la consulta de datos de vulnerabilidades.

## Aceptación con Docker

Se clonó a05eee7 en el Codespace. Se ejecutó `docker compose up --build`
en un proyecto aislado, con imagen, puerto de loopback y volúmenes propios.
El primer intento confundió el identificador fijo de la sucursal global
con el de una sucursal inexistente. El 200 recibido correspondía al alcance
global definido por el proyecto. El agente corrigió el guion para probar
ambos comportamientos por separado.

En la repetición pasaron las migraciones, el arranque y 28 comprobaciones
HTTP. Las diez rutas devolvieron 401 sin sesión y 200 con Administrador.
El filtro por sucursal devolvió únicamente la sucursal creada, y el alcance
global la incluyó. Sucursal inexistente, fecha no ISO, fecha ausente y rango
invertido devolvieron 400. Se retiraron los recursos del proyecto aislado.

## Revisión de Franklin

Franklin aprobó el paso a Reportes. Las verificaciones fueron ejecutadas por
el agente. La revisión de este PR y la autorización para iniciar Permisos
corresponden a Franklin.
