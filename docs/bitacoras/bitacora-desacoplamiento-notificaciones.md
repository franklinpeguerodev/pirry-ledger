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
