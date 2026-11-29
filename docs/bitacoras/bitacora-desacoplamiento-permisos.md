# Bitácora del desacoplamiento de Permisos

## 2026-11-29 — Revalidación y directorio de sucursales

El agente verificó que el PR 129 estaba integrado en develop y creó
feature/decouple-permissions desde f0dbc7e. Franklin eligió conservar las dos
comprobaciones con la credencial dentro de AccessControl y usar el directorio
existente para resolver la sucursal global. El ADR 037 registra la decisión.

La revisión encontró cinco casos de uso HTTP de Permisos que revalidaban
por token. Facturación usa un contrato separado para solicitar un permiso
en nombre del usuario. La implementación preserva la entrada de ese contrato.
Las seis rutas conservan sus operaciones y declaran metadatos del ADR 036.

El filtro autoriza la petición y AccessControl retiene la credencial en su
contexto interno. Permisos pide la revalidación de la operación exacta.
AccessControl lee sesión y usuario sin seguimiento en esa comprobación
para observar una revocación confirmada. Los casos de uso conservan los
controles de transición y autorresolución. Permisos consulta IBranchDirectory
para guardar el alcance físico o global. Esa resolución añade una lectura de
sucursal en la creación de una solicitud.

El commit 361b1d2 agrupa el contrato, el registro, las lecturas actuales
y sus pruebas porque forman una sola comprobación. El commit 58f8c0f
actualiza juntos los casos de uso, sus consumidores y sus pruebas para
que las firmas y el cableado compilen en cada commit.

## Verificación local

- La línea base aprobó 67 pruebas de Permisos e Integración. Antes de cambiar
  el módulo, un cambio deliberado de la operación de aprobación por la de
  rechazo hizo fallar el caso correspondiente. Los otros cinco casos pasaron.
  Se restauró la operación y pasaron las 69 pruebas del punto único de acceso.
- Las pruebas de revalidación comprueban 401 al cerrar la sesión entre filtro
  y segunda lectura y 403 al usar una autorización de otra operación. Las
  pruebas del caso de uso verifican que la solicitud queda Pendiente y que
  no se guarda ninguna concesión. Al omitir temporalmente la comparación de
  operaciones, la prueba recibió 204 en vez de 403. Se restauró la comparación
  y las dos pruebas dirigidas volvieron a pasar.
- Se inspeccionó obj/project.assets.json de API, Application e Infrastructure
  de Permisos. Cada grafo contiene sus proyectos y Core.Contracts.
- API e Infrastructure compilaron por separado en Release con cero errores.
  API tuvo cero advertencias e Infrastructure tuvo una NU1900.
- La solución compiló en Release con cero errores. Pasaron las 793 pruebas
  Release, con cero fallos y cero omisiones. NuGet emitió advertencias NU1900
  durante la consulta de los datos de vulnerabilidades.

Los comandos ejecutados fueron

```powershell
dotnet build pirry-ledger.slnx --configuration Release --verbosity quiet
dotnet test pirry-ledger.slnx --configuration Release --no-restore --verbosity quiet
dotnet build Src/Core/PirryLedger.Core.Permissions/PirryLedger.Core.Permissions.Api/PirryLedger.Core.Permissions.Api.csproj --configuration Release --no-restore --verbosity quiet
dotnet build Src/Core/PirryLedger.Core.Permissions/PirryLedger.Core.Permissions.Infrastructure/PirryLedger.Core.Permissions.Infrastructure.csproj --configuration Release --no-restore --verbosity quiet
```

## Aceptación con Docker

El agente clonó 852af0e en un Codespace. El primer arranque encontró el
servicio Docker indisponible. El segundo esperó a que respondiera
`docker info` y ejecutó `docker compose up --build` con imagen, volúmenes
y puerto separados. Las migraciones y el arranque pasaron.

Pasaron 20 peticiones HTTP. El alta, envío de correo mediante Mailpit y
activación permitieron autenticar a un Estándar. El usuario pudo crear y
consultar sus solicitudes y recibió 403 en los listados administrativos,
aprobación y rechazo. La solicitud quedó Pendiente tras esos rechazos.
El Administrador aprobó la primera y el Estándar pudo ejecutar la operación
concedida. La segunda quedó Rechazada. La solicitud del Administrador fue
aceptada y su intento de autoaprobación devolvió 400.

## Revisión de Franklin

Franklin aprobó la fase y eligió la revalidación interna y el directorio.
El agente ejecutó las verificaciones. La revisión del PR y la autorización
para iniciar Documentos corresponden a Franklin.
