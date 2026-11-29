# Bitácora del desacoplamiento de Notifications.Api

## 2026-11-28 — RD-01, RD-06, RD-12, RF-CA-05 y RF-CA-06

### Solicitud y autorización

Franklin pidió un plan con rama y commits para independizar Notifications.Api
de AccessControl.Api. Después del plan ordenó «desacopla». El plan incluía la
función obligatoria de protección suministrada por el Host, ADR 036,
documentación, pruebas y esta bitácora. La rama parte del develop local a56967b.

### Resultado del agente

En feature/decouple-notifications-api, Notifications.Api referencia su
Application y Core.Contracts. MapNotifications exige protectRoute. El Host y
los dos consumidores de pruebas pasan AccessFilter.WithAccess. Las seis rutas
declaran sus operaciones mediante esa función, que instala el filtro existente.

Los commits previos de esta rama son

- 62d1c2d — pruebas de autorización de las rutas.
- 3c2659c — desacoplamiento y actualización de los tres consumidores.
- 90c6606 — README, alcance autorizado, índice y ADR 036.

### Verificación ejecutada por el agente

Desde la raíz del repositorio se ejecutó

```powershell
dotnet build Src/Core/PirryLedger.Core.Notifications/PirryLedger.Core.Notifications.Api/PirryLedger.Core.Notifications.Api.csproj --configuration Release --verbosity quiet
dotnet test pirry-ledger.slnx --configuration Release --verbosity quiet
dotnet build pirry-ledger.slnx --configuration Release --no-restore --verbosity quiet
```

La compilación aislada terminó con cero advertencias y cero errores. La
compilación de la solución terminó con cero errores y 13 advertencias NU1900.
NuGet no pudo consultar su índice para obtener datos de vulnerabilidad. Un
reintento de las pruebas dirigidas con acceso ampliado también produjo NU1900.

La suite completa aprobó 768 pruebas, con cero fallos y cero omisiones

| Proyecto | Correctas |
|---|---|
| AccessControl | 179 |
| Permissions | 60 |
| Notifications | 78 |
| Reports | 30 |
| Documents | 40 |
| Business | 374 |
| Integration | 7 |

Se inspeccionaron las bibliotecas de tipo project del archivo restaurado
Src/Core/PirryLedger.Core.Notifications/PirryLedger.Core.Notifications.Api/obj/project.assets.json.
Se obtuvieron Core.Contracts/1.0.0, Notifications.Application/1.0.0 y
Notifications.Domain/1.0.0. Una comprobación PowerShell rechazaba cualquier
dependencia cuyo nombre contuviera AccessControl y terminó correctamente.

Las pruebas añadidas cubren las seis asociaciones método/ruta/operación,
los seis rechazos HTTP sin sesión, rechazo de Estándar antes de consultar la
cola, consulta administrativa, bandeja propia, una consulta de sesión por
lectura y rechazo de marcar un aviso ajeno sin cambiar los avisos. Otra prueba
verifica que una ruta sin operación declarada queda bloqueada antes del manejador.
La prueba previa de preferencias HTTP también pasó con la composición nueva.

### Correcciones y prueba que detecta una regresión

Antes del refactor se cambió deliberadamente InspectEmailQueue por
ListOwnNotifications en la ruta de cola. La prueba dirigida de correspondencia
terminó con un fallo y cinco casos correctos. Se restauró la operación y los
siete casos dirigidos de AccessControl pasaron antes de guardar el primer commit.

El primer intento de los seis casos anónimos falló porque faltaban servicios
que ASP.NET Core resuelve antes del filtro. Se registraron instancias sin
construir, siguiendo el patrón del repositorio, para que el rechazo ocurra
antes de usar los casos de uso. Los nueve casos HTTP dirigidos, incluida la
prueba previa de preferencias, pasaron antes del refactor y en la suite final.

### Revisión de Franklin

Franklin autorizó la ejecución del plan. La revisión del código y de esta
bitácora sigue pendiente. Las ejecuciones descritas corresponden al agente.

### Pendientes de aceptación

Se intentó docker compose up --build. PowerShell informó que docker no se
reconoce como comando y tampoco existe en la ubicación habitual de Docker
Desktop. El arranque y las peticiones contra contenedores quedan pendientes.
Los casos HTTP descritos se ejecutaron con TestServer y dobles en memoria.
La publicación requiere revisión de esta bitácora y autorización de Franklin.

## 2026-11-28 — Revisión documental posterior al cambio

Franklin pidió revisar todos los documentos para detectar descripciones
desactualizadas por el desacoplamiento. El agente examinó los 79 documentos
versionados obtenidos mediante git ls-files, buscando el registro de rutas,
las referencias entre APIs, los contratos y las descripciones de Notificaciones.
Doce documentos contenían referencias pertinentes. Se contrastaron con los
proyectos de las APIs, los seis registros del Host y MapNotifications.

El README conservaba una descripción de arquitectura que invocaba
MapNotifications sin argumentos y afirmaba que carecía de rutas. Se corrigieron
el registro, las seis rutas, las dependencias por capa y el diagrama de módulos.
La sección actual y current-iteration identifican el desacoplamiento y sus
resultados locales. La aceptación de Asignación 3 conserva su SHA y sus 753
pruebas como evidencia de ese cierre.

ADR 007 contiene una aclaración de evolución que enlaza ADR 036 y sitúa su
descripción original de rutas en 2026-10-04. Las menciones de MapNotifications
sin argumentos en las bitácoras de Asignación 2 y Práctica 4 pertenecen a sus
entradas históricas. Las descripciones de Business.Api y Permissions.Api se
contrastaron con sus referencias actuales.

Se verificaron los enlaces añadidos con Test-Path, las referencias de los
proyectos, los seis métodos de registro del Host y git diff --check. La revisión
cambia documentación. La evidencia de compilación y 768 pruebas de la entrada
anterior corresponde a la implementación. La aceptación con Docker y la revisión
de Franklin siguen pendientes.

En la revisión final se cotejó el árbol del README con los directorios de
Src/Core y Tests. Se incorporaron el módulo Reports y su proyecto de pruebas.
La entrada de docs/adr remite al índice que incluye ADR 036.

## 2026-11-28 — Revisión antes de publicar

Franklin pidió verificar el código y la documentación y publicar el PR.
El agente actualizó la rama sobre origin/develop aab5fd1 y resolvió los
conflictos del README y de current-iteration.md conservando la reorganización
documental del PR 126. Los tres commits de la primera entrada pasaron a ser
0cbbff7, 2d7ab5d y 67e144a, respectivamente.

La repetición de la suite Release con --no-restore pasó 768 pruebas, con cero
fallos y omisiones y con advertencias NU1900. Se comprobó que el rebase
conservó los archivos C#, proyectos y solución del árbol probado.
