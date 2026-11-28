# Auditoría — Asignación 3

Fecha de ejecución, 2026-11-28. Autor de estas verificaciones, el agente.
Franklin aprobó el plan y autorizó usar el Codespace existente.

Estado vigente: las tres correcciones están integradas y la aceptación del SHA
`ae6842d` terminó satisfactoriamente. Véase «Aceptación final del candidato
integrado» al final. Las secciones anteriores conservan la secuencia histórica:
sus estados pendientes, conteos y rutas temporales pertenecen a esas etapas.
La revisión personal de Franklin consistió en PR y resultados, sin ejecutar comandos.

## Versión y entorno comprobados

- Base auditada, `62cfc86148368396354dbee657adf370e782a274`, integración de PR 118.
  Los cambios desde `7e53a79`, versión de los contenedores existentes, son documentales.
- Rama local y remota de trabajo, `chore/assignment-3-audit`.
- Codespace, `verbose-train-q75x7x6pw4q9c99q5`, SDK .NET 10.0.403.
- Se usó la composición existente con `--env-file .env.example`, PostgreSQL,
  Host, mailer, Mailpit y SeaweedFS. Los datos anteriores eran sintéticos de Práctica 5.
- El acceso se realizó por GitHub CLI 2.106.0 y SSH después de la autorización
  de Franklin. Los intentos de control de Chrome fallaron antes de ejecutar comandos.
- La suite pasó 709 pruebas en siete proyectos, cero fallidas y cero omitidas.
  El registro Linux no contiene NU1900. La suite local también pasó 709 pruebas,
  con advertencias NU1900 incluso después de repetir con acceso de red.
- La compilación completa del Codespace terminó con cero errores y cero advertencias.
- La comprobación de referencias de los proyectos Core encontró cero referencias
  a Business. Esto comprueba la dirección de referencias declaradas.

Comandos ejecutados en Bash dentro del Codespace, desde la raíz del repositorio.

```sh
git rev-parse HEAD
dotnet --version
dotnet test pirry-ledger.slnx --configuration Release -v q
dotnet build pirry-ledger.slnx --configuration Release --no-restore -v q
docker compose --env-file .env.example ps
python3 scripts/audit/assignment-3.py --case all
```

Los registros de suite y compilación quedaron en `/tmp/pirry-assignment-3-baseline.log`
y `/tmp/pirry-assignment-3-build.log`. El script versionado reproduce H-01, H-02 y
H-03 y muestra resultados JSON. Se verificó su ejecución completa antes de
documentar el comando. Las respuestas observadas se transcriben abajo.

## Preparación y efectos de las comprobaciones

El script usa la API local del entorno de prueba y las credenciales de ejemplo
existentes, sin imprimirlas. Crea una sucursal y un Estándar sintéticos por
ejecución que incluya `encoding` o `grants`, y recibe la activación en Mailpit.
Los tokens y contraseñas generados se mantienen en memoria. Los sondeos iniciales
guardaron sus sesiones en archivos privados de `/tmp/pirry-assignment-3`.

La reproducción crea solicitudes, avisos, correos y concesiones identificables.
Se conservaron esos datos de prueba. Un primer intento de preparación ejecutó
Compose desde `/home/codespace` y falló al localizar `.env.example`, después de
crear una sucursal y dos cuentas sin activar. Se corrigió el directorio y se
preparó otro escenario. Ese fallo del comando queda registrado como incidente
del agente. Las cuentas iniciales permanecen en el entorno de prueba.

H-03 toma un bloqueo temporal de tabla sobre `per_permission_grants`. El script
comprueba que ambas inserciones esperan antes de liberarlo. Se ejecuta en el
entorno de pruebas, con ocho segundos de espera máxima de esa transacción.
El bloqueo conserva el esquema y permite observar una intercalación válida.
La repetición secuencial posterior aplica la solicitud que falló.

En la prueba de cola se detuvo temporalmente mailer y se restauró en `finally`.
Se insertaron dos filas sintéticas en la cola para controlar un destinatario
inválido y uno válido. Las preferencias administrativas se restauraron a su valor
anterior después de comprobar el canal desactivado. Se conservan todos los volúmenes.

## H-01 — El correo de texto plano muestra entidades HTML

Gravedad media. Afecta el texto recibido de los avisos administrativos y altera
acentos y nombres válidos. Requisitos RF-NOT-01, RF-NOT-03 y contenido visible de
los canales aprobados en ADR 023/024. La matriz original comparaba destinatarios
y canales, y omitía comparar el contenido entregado por ambos canales.

Preparación, crear un usuario sintético cuyo nombre contiene tilde y `&`, activar
la cuenta y solicitar `ViewSalesSummary`. Consultar la bandeja administrativa y
el texto del correo recibido realmente en Mailpit.

Reproducción independiente con el script versionado.

```sh
python3 scripts/audit/assignment-3.py --case encoding
```

La ejecución completa del script produjo lo siguiente para el mismo evento.

```text
Bandeja
A3 Auditoría & 3a5e36d0fa6d solicitó ViewSalesSummary. Sucursal: 87b42f3a-f5ed-4fcc-aa94-f1e49d88f3de.

Correo, parte text/plain
A3 Auditor&#237;a &amp; 3a5e36d0fa6d solicit&#243; ViewSalesSummary. Sucursal: 87b42f3a-f5ed-4fcc-aa94-f1e49d88f3de.
```

Se esperaba conservar los caracteres del contenido original en el correo de
texto plano. La causa está en `NotificationDeliveryStore.DeliverAsync`, que aplica
`WebUtility.HtmlEncode` antes de encolar. `MailKitEmailTransporter.SendAsync`
construye un `TextPart("plain")`, de modo que el cliente muestra las entidades
literalmente. El mismo camino atiende otros eventos administrativos por correo.

Estado, reproducido y pendiente de corrección. La regresión nueva y su contraste
contra el padre del arreglo quedan para la rama de corrección.

## H-02 — Fechas ambiguas se aceptan fuera del formato del contrato

Gravedad media. Una fecha de entrada puede interpretarse con otro orden de mes
y día y consultar otro período. Requisitos RF-REP-05 y RD-07. El contrato aprobado
en [business-report-contract.md](../practica-5/business-report-contract.md) exige `yyyy-MM-dd`. README publica ese formato
también para el reporte Core. Los criterios originales comprueban rangos
invertidos, fechas inválidas y extremos, y omiten el rechazo
de formatos de fecha distintos del publicado.

Peticiones ejecutadas con sesión administrativa.

```text
GET /api/reports/permission-requests?from=02%2F11%2F2026&to=02%2F12%2F2026
GET /api/reports/business/sales?from=02%2F11%2F2026&to=02%2F12%2F2026&grouping=Day
```

Ambas respondieron `200` con `from = 2026-02-11` y `to = 2026-02-12`. Se esperaba
rechazo controlado `400` por formato ajeno al contrato. El enlace automático de
parámetros `DateOnly` usa un análisis flexible con cultura invariante antes de
la validación del caso de uso. Los parámetros originales ya llegan convertidos.
Las demás rutas históricas de negocio usan el mismo tipo de enlace.

```sh
python3 scripts/audit/assignment-3.py --case dates
```

Estado, reproducido y pendiente de corrección. Se conservará el contrato de fechas
ISO al preparar la corrección y se probarán todas las rutas afectadas.

## H-03 — Dos aprobaciones válidas compiten al crear una concesión

Gravedad media. Una operación administrativa válida termina en `500` y exige
repetirla. Afecta RF-GP-03, RF-GP-05 y el flujo de resolución con notificaciones
RF-NOT-02. La consigna pide provocar solicitudes simultáneas. ADR 008 establece
que dos solicitudes distintas del mismo permiso dejan una concesión y actualizan
su fecha y autor. Los criterios anteriores omiten la concurrencia entre esas
dos solicitudes distintas, que bloquean filas de solicitud diferentes.

Preparación, un Estándar recién creado sin concesiones y dos solicitudes
pendientes de `ViewSalesSummary`. Sincronizar ambas aprobaciones antes de que
inserten la concesión y liberar la tabla. El script comprueba los dos bloqueos
de inserción en `pg_locks`, antes de continuar.

```sh
python3 scripts/audit/assignment-3.py --case grants
```

Resultado de la ejecución completa del script versionado.

| Solicitud | Respuesta inicial | Estado después de la concurrencia | Reintento secuencial |
|---|---|---|---|
| `9663adc2-a40d-4811-bfbd-0bf0b39d4148` | 204 | Applied | Operación completada |
| `a3ed571a-414e-4732-b4fb-7340d002a645` | 500, mensaje genérico | Pending | 204 |

Se esperaba que ambas aprobaciones válidas terminaran con `204`, conservando una
concesión y un aviso de resolución por solicitud. El registro del Host confirma
`23505` y `ux_per_permission_grants_user_permission`. Se extrajeron únicamente
esos indicadores del error interno para la evidencia.

`PermissionGrantRepository.SaveAsync` consulta si existe la concesión y después
inserta o actualiza. Dos transacciones pueden observar ausencia y ambas intentar
insertar. El bloqueo de `PermissionRequestRepository.FindByIdAsync` protege cada
solicitud individual. Las dos solicitudes de este caso tienen identificadores
distintos, por lo que ese bloqueo permite la carrera de la concesión compartida.

La transacción conservó Pending la solicitud que falló y evitó publicar su aviso
de éxito. La revisión acredita esa conservación. El defecto reproducido es el
error inesperado al aprobar una segunda solicitud distinta y válida.

Estado, reproducido y pendiente de decisión técnica y corrección.

## Otras comprobaciones ejecutadas

| Caso | Evidencia observada |
|---|---|
| Aviso administrativo marcado por Estándar | 404 y `readAtUtc` intacto. |
| Estándar B marca aviso de A | 404. |
| Dos marcas concurrentes de aviso propio | 204/204 y primera fecha conservada al repetir. |
| Cola consultada por Estándar | 403. |
| Correo administrativo desactivado | Un aviso interno nuevo, cero filas nuevas de correo. Preferencia restaurada. |
| Diez reportes sin sesión | Diez respuestas 401. |
| Diez reportes con Estándar | Diez respuestas 403. |
| Diez reportes con Administrador | Diez respuestas 200. |
| Sucursal sintética sin ventas | Total vendido cero y períodos vacíos. |
| Fechas ausentes, rango invertido, agrupación 99, producto vacío | 400 controlado. |
| Cola con limit 101 o rango UTC invertido | 400 controlado. |
| Dos procesadores reales simultáneos | Uno informa otro enviador activo. El otro toma dos mensajes, envía uno y registra un fallo. |
| Destinatario inválido `direccion@@invalida` | Pending con intentos 1, 2, 3 y 4; Failed con 5. |
| Ejecución posterior al quinto fallo | Failed conserva cinco intentos y error seguro de preparación/configuración. |
| Correo válido en esa cola | Sent, un intento y una sola recepción en Mailpit. |
| Publicación sin administradores activos | Arnés temporal con dobles y reloj falso, cero entregas y una transacción completada. |
| Hipótesis de fechas históricas con cambio horario | Los cuatro rangos consultados respondieron 200. La hipótesis de rechazo se descartó. |

Las pruebas nuevas de regresión por hallazgo siguen pendientes. La revisión SQL
de referencias/agregaciones y la suite existente acompañan los sondeos HTTP.
La aceptación final repetirá los seis frentes heredados, la persistencia después
de recrear contenedores y las verificaciones correspondientes a las correcciones.
Esta auditoría inicial conserva la evidencia anterior de Práctica 5 como antecedente.

## Plan concreto de correcciones para revisión de Franklin

1. `fix/h-01-plain-text-notifications`, conservar el texto original en
   `NotificationDeliveryStore.cs` y probar el cuerpo que llega a la cola con
   dobles de persistencia. Revisar los demás productores que usan ese camino.
2. `fix/h-02-report-date-format`, validar exactamente `yyyy-MM-dd` en
   `Reports.Api/EndpointRegistration.cs` y `BusinessReportEndpointRegistration.cs`,
   conservando la validación del rango en Application/Domain. Ampliar las pruebas
   HTTP de Core y negocio con formatos ambiguos e ISO válido.
3. `fix/h-03-concurrent-permission-grants`, corregir `PermissionGrantRepository.cs`
   con regresión de repositorio mediante dobles, más repetición PostgreSQL del
   escenario sincronizado. Mantener el identificador de la concesión existente,
   actualizar fecha/autor como ADR 008 y conservar la transacción de resolución.

Cada corrección llevará una prueba nueva que compile y falle por comportamiento
en su padre, un commit propio con H-XX y requisito, criterios y documentación
afectados, y un commit separado de bitácora. Los nombres de los archivos nuevos
de prueba se concretarán en su rama.

H-03 presenta dos alternativas para Franklin.

- Upsert atómico PostgreSQL con `INSERT ... ON CONFLICT DO UPDATE`, recomendado.
  Resuelve el conflicto en una sentencia y conserva la semántica actual de
  reotorgamiento. La implementación usa SQL específico de PostgreSQL.
- Serializar por usuario/permiso antes de consultar y guardar con EF. Conserva
  el mecanismo actual de entidades, pero exige otro bloqueo y su coordinación
  en cada camino que otorgue permisos.

La elección cambia el mecanismo de persistencia descrito en ADR 008. AGENTS.md
exige presentar las alternativas y obtener autorización antes de escribir un
ADR o implementar esa decisión. La decisión se documentará después de que
Franklin elija. Los planes H-01 y H-02 también quedan presentados para su revisión.

## Correcciones autorizadas y contraste automatizado — 2026-11-28

Franklin aprobó las tres correcciones y el upsert atómico PostgreSQL con su ADR.
La decisión de H-03 queda cerrada en ADR 035, complementario a ADR 008. Los estados
«pendiente» anteriores describen la auditoría previa a esa autorización.

Cada rama parte de `62cfc86`. Las pruebas nuevas compilaron sobre el código
anterior y fallaron por comportamiento. No se debilitó ninguna prueba existente.

| Hallazgo | Regresión nueva | Antes | Después y suite aislada |
|---|---|---|---|
| H-01 | `PruebasDeTextoPlanoEnCola` | Dos casos de encolado recibieron entidades HTML. El caso de reclamo legado recibió el cuerpo codificado; el caso sin aviso ya pasaba. | Cuatro casos aprobados. Notifications 78; solución 713. |
| H-02 | `PruebasDeFormatoDeFechaEnReportes` | 27 casos devolvieron OK donde se esperaba BadRequest. | 27 aprobados; solución 736. Rechazo antes de abrir lectura y sin cambios. |
| H-03 | `PruebasDeConcesionConcurrente` | La concurrencia falló con `23505: concesión duplicada`; el caso secuencial ya pasaba. | Dos aprobados; solución 711. Conserva identidad y copia seguida por EF. |

Las clases pertenecen respectivamente a Notifications.Tests, Business.Tests y
Permissions.Tests/Concesiones. Usan dobles relacionales y reloj fijo donde hay
tiempo, sin PostgreSQL ni SMTP reales. H-02 usa el servidor HTTP de pruebas del
módulo. El contraste real se ejecuta por separado en el Codespace.

Comandos ejecutados desde la raíz de cada worktree, con el filtro H01, H02 o H03
correspondiente y después la suite completa.

```powershell
dotnet test pirry-ledger.slnx --configuration Release --filter H01 -v q
dotnet test pirry-ledger.slnx --configuration Release --filter H02 -v q
dotnet test pirry-ledger.slnx --configuration Release --filter H03 -v q
dotnet test pirry-ledger.slnx --configuration Release -v q
```

Windows emitió NU1900 por acceso al índice de vulnerabilidades NuGet. La suite
conjunta del Codespace pasó 742 pruebas, cero fallidas y cero omitidas. El árbol
combina las ocho rutas de código y pruebas de las tres ramas sobre `62cfc86`.

```sh
dotnet test pirry-ledger.slnx --configuration Release -v q
docker compose --env-file .env.example up --build -d
python3 scripts/audit/assignment-3.py --case all
```

La composición reconstruida arrancó, con migrador de salida cero. El script
mostró cuerpo de bandeja idéntico al correo SMTP para H-01; ambas fechas ambiguas
de H-02 respondieron 400; H-03 respondió 204/204, ambas Applied y cero reintentos.
Solicitudes corregidas H-03: `8209ca37-b1c1-495e-9f4a-ad6e3ed3ba44` y
`16a0804e-ea99-4658-8b86-746d5f633562`.

La primera captura con tee no pudo guardar en un directorio temporal inexistente.
El script sí terminó y emitió los resultados anteriores. Ese error de captura
no se atribuye a la aplicación. Los registros de tests y construcción están en
`/tmp/pirry-assignment-3-corrected-tests.log` y
`/tmp/pirry-assignment-3-corrected-build.log`.

H-01 conserva también pendientes anteriores leyendo el texto del aviso asociado
al reclamar la fila. Mantiene literales como `&amp;`; no aplica decodificación
HTML indiscriminada. H-02 conserva agregación, calendario y rangos publicados.
H-03 participa en la transacción existente y usa el índice único actual.

Autor de correcciones y verificaciones descritas: el agente. La comprobación
personal de Franklin, los SHA de corrección y la reproducción sobre sus padres
exactos se registran después de revisar y crear los commits. La aceptación
completa del candidato y su etiqueta siguen sujetas al flujo aprobado.

## Aceptación acumulada sobre el árbol corregido — 2026-11-28

El agente ejecutó el arnés temporal `/tmp/assignment-3-acceptance.py`, luego
recreó contenedores conservando volúmenes y ejecutó
`/tmp/assignment-3-post-recreation.py`. Ambos terminaron con código cero.
Son comprobaciones operativas independientes de la suite xUnit versionada.
Se usaron nuevas cuentas, sucursal, producto, factura y documento sintéticos.
El estado privado del arnés contiene sesión y quedó fuera del repositorio.

| Frente | Resultado observado |
|---|---|
| Alta/activación | Login sin activar 401; activación 200; reutilización 400; login posterior correcto. |
| Sesiones/roles | Anónimo 401; administración desde Estándar 403; logout 204; sesión revocada 401. |
| Recuperación | Solicitud ResetPassword aprobada 204, código recibido por SMTP y usado 204; sesión anterior 401; reutilización 400; nuevo login correcto. |
| Permisos | Aprobar 204; repetir 400 y Applied conservado; rechazar otra solicitud 204 y Rejected. |
| Billing/jornadas | Emitir 201 abre jornada; cierre inconcluso 409/UnfinishedInvoices; cobrar Paid/100; segundo cobro 400 conserva Paid/100; cerrar, reabrir y cerrar correctos. |
| Documento | Subir 201 y descargar 200; recrear contenedores sin -v; descarga 200 con el mismo identificador y SHA-256. |

Comandos ejecutados en Bash del Codespace, desde `/workspaces/pirry-ledger`.

```sh
python3 /tmp/assignment-3-acceptance.py
docker compose --env-file .env.example down
docker compose --env-file .env.example up -d
python3 /tmp/assignment-3-post-recreation.py
docker compose --env-file .env.example ps -a
```

Documento `e73145fa-0cf9-4711-88a7-88f913f1c03c`, SHA-256 antes y después
`86a5f716178aff2ed4dfbcd831e755ac51ecc81db6154f57119073feb9f329fa`.
La sesión persistió. Reporte ISO de la sucursal sintética para 2026-11-28
conservó una factura, vendido 100 y efectivo 100 después de recrear.

H-01 adicional: con mailer detenido se preparó solo una fila Pending de la
fixture con cuerpo codificado como el productor anterior. El CLI restauró el
texto del aviso, conservó el literal `&amp;`, terminó Sent con un intento y una
segunda pasada no agregó recepción. Mailer fue restaurado en finally.

H-03 adicional: SQL sobre PostgreSQL real confirmó **una concesión, dos solicitudes
Applied y dos avisos de aprobación** para la pareja de solicitudes identificada
en la sección anterior. Esta lectura se hizo también después de recrear.

Estado final de contenedores: Host, mailer y SeaweedFS activos; PostgreSQL y
Mailpit saludables; migrador Exited (0). Se preservaron ambos volúmenes y los
datos sintéticos. No se verificó proveedor de correo externo ni almacenamiento
R2, que no forman parte de esta composición de prueba.

Franklin autorizó crear los commits después de recibir la evidencia. Las tres
correcciones y sus bitácoras ya están registradas en ramas separadas. Quedan la
verificación personal de Franklin y su explicación de la revisión original,
la publicación e integración y el tag cuando se autorice.

## Revisión previa a los commits

Se repitió el contraste con los archivos de producción exactos de HEAD `62cfc86`
y las pruebas finales nuevas, conservando copias y restaurando los arreglos en
finally. H-01 falló tres casos y aprobó el caso sin aviso; luego pasó los cuatro.
H-02 falló 27 y después pasó 27. H-03 falló la concurrencia y aprobó el caso
secuencial; después pasó los dos. Los códigos de salida fueron 1 en rojo y 0 en
verde. No se presenta un fallo de compilación como evidencia de regresión.

La compilación explícita del árbol conjunto con
`dotnet build pirry-ledger.slnx --configuration Release -v q` terminó con cero
errores y cero advertencias. El registro de sus 742 pruebas contiene cero NU1900.

Las correcciones H-01 y H-03 superan la guía de 100–200 líneas principalmente
por los dobles relacionales necesarios para ejercitar los repositorios reales
sin base de datos. Se conserva cada arreglo junto a su regresión como una unidad
lógica. La auditoría también excede la guía porque conserva evidencia reproducible
de los tres hallazgos y su aceptación. Las bitácoras se preparan aparte.

## Commits autorizados por Franklin

Cada arreglo tiene como padre exacto `62cfc86148368396354dbee657adf370e782a274`.
La prueba final sobre ese padre falló por comportamiento y pasó con el
arreglo. La bitácora se registra en el commit siguiente de cada rama.

| Hallazgo | Rama | Arreglo | Bitácora |
|---|---|---|---|
| H-01 | `fix/h-01-plain-text-notifications` | `5760cbbbd3c086e77b86b3c7039230746e5fe7b6` | `3b3ea5c108ed4ea798dfc921a582224043cacbc4` |
| H-02 | `fix/h-02-report-date-format` | `2b815fc52f4e89bd38975ba96f87b520738be954` | `2cf4cb3f55dfc33e140e19cd8742c2a43cba0233` |
| H-03 | `fix/h-03-concurrent-permission-grants` | `45c5478628a684928b288bdf079a6d11fe4b705c` | `53faa3d007e6af5a4d5c88c418710b37d304d278` |

Franklin aprobó registrar la auditoría y estos commits tras recibir los
resultados de pruebas. La aprobación no se atribuye como comprobación
personal ejecutada por él. No se publicó ni fusionó ninguna de estas ramas.

## Comprobación adicional desde clon nuevo de los commits

Después de crear los seis commits autorizados, el agente los transfirió en un
bundle al Codespace, sin publicarlos en GitHub. El arnés temporal
`/tmp/verify-a3-clean-clone.py` creó `/tmp/pirry-a3-clean-73a0d6066e7d` desde el
repositorio existente y seleccionó `62cfc86`. Comprobó estado Git limpio,
ausencia de .env y de project.assets.json antes de aplicar cambios.

Aplicó exclusivamente Src, Tests y docs/adr de las tres ramas cuyos SHA finales
figuran en la tabla. Comparó cada archivo cambiado con su blob Git, byte por byte,
y guardó un manifiesto SHA-256. README, contexto y bitácora de cada rama no forman
parte de esta composición temporal de código. La copia de ensayo queda con diff;
la verificación no crea una fusión ni un commit de entrega.

Comandos ejecutados por el arnés desde el clon nuevo.

```sh
dotnet build pirry-ledger.slnx --configuration Release
dotnet test pirry-ledger.slnx --configuration Release
```

Ambos terminaron con código cero. Compilación, cero advertencias y cero errores.
Suite, **742 aprobadas, cero fallidas y cero omitidas**, sin NU1900.
Registros, `/tmp/pirry-assignment-3/clean-clone-build.log` y
`/tmp/pirry-assignment-3/clean-clone-tests.log`; resultado y manifiesto en
`/tmp/pirry-assignment-3/clean-clone-result.json`.

Esta comprobación adicional evita depender de bin/obj o restauraciones de los
worktrees anteriores y conserva los archivos exactos de los arreglos registrados.
El candidato que finalmente se integre y etiquete se verificará en su SHA de
entrega cuando Franklin autorice ese paso. Continúan pendientes publicación,
integración, etiqueta y los campos personales de revisión de Franklin.

## Sustitución de H-02 después de la revisión de Franklin

Franklin cuestionó la conversión manual de fechas dentro de los manejadores,
cerró el PR 121 sin integrarlo y pidió revertir esa implementación y usar enlace
tipado. Se revirtió la parte de endpoints de `2b815fc52f4e`, preservando los 27
casos de regresión y la auditoría aprobada. La reversión es
`f28388e97c891f4f993c61c7cd73bc9e54c7d968`.

Sobre esa reversión los 27 casos compilaron y fallaron por comportamiento:
Expected BadRequest, Actual OK. No hubo errores de compilación. La sustitución
usa `Reports.Api.Binding.IsoDate` con TryParse exacto antes del manejador. Los
casos de uso reciben DateOnly y la frontera común mantiene 400 y JSON en español.

Se añadieron siete casos unitarios en `PruebasDeFechaIso` y cuatro HTTP en
`PruebasDeFormatoDeFechaEnReportes`, sin modificar ni debilitar los 27 originales.
Los cuatro nuevos comprueban Core y negocio con ThrowOnBadRequest false y true,
sin lecturas ni cambios y con el mensaje común en español. Los unitarios corren
sin servidor, base de datos ni SMTP. Reports.Tests referencia la API de su propio
módulo para ejercitar el tipo; no se agregó paquete ni proyecto.

Se sustituyó temporalmente TryParseExact por TryParse permisivo en el tipo para
probar la sensibilidad de sus pruebas. Tres de los siete casos unitarios fallaron
por admitir fechas fuera del contrato; se restauró el archivo byte por byte.
Los 38 casos de H-02 pasan con el enlace exacto.

Comandos ejecutados desde la raíz de la rama H-02:

```powershell
dotnet test Tests/PirryLedger.Business.Tests/PirryLedger.Business.Tests.csproj --configuration Release --no-restore --filter H02 -v normal
dotnet test Tests/PirryLedger.Core.Reports.Tests/PirryLedger.Core.Reports.Tests.csproj --configuration Release --no-restore --filter H02 -v normal
dotnet test pirry-ledger.slnx --configuration Release --filter H02 -v q
dotnet test pirry-ledger.slnx --configuration Release
dotnet build pirry-ledger.slnx --configuration Release --no-restore
```

El primer comando documenta el rojo de la reversión y el segundo el rojo de la
mutación deliberada. La suite completa del árbol con H-01 y esta revisión de
H-02 pasó **751 pruebas, cero fallidas y cero omitidas**. Windows emitió NU1900.
La compilación explícita terminó con cero errores y cinco advertencias NU1900.
Registros locales ignorados: `.tmp/h02-reverted-red.log`,
`.tmp/h02-binding-mutation-red.log`, `.tmp/h02-binding-targeted.log` y
`.tmp/h02-binding-full.log`.

La evidencia desplegada y las 742 pruebas de la composición anterior se conservan
como antecedentes de sus SHA. Esta sustitución se verificó con la suite y el
servidor HTTP en memoria; no se atribuye un despliegue nuevo a esa evidencia.
El commit de la sustitución vigente se registra en la siguiente entrada de la
bitácora. H-03 sigue fuera de esta rama y requiere su revisión separada.

## Preparación de H-03 sobre los PR integrados 119, 120 y 122

Franklin autorizó incorporar develop en H-03, comprobar la suite, publicar la
rama y abrir su PR. La base incorporada es `d02d15a`, con H-01 y el enlace tipado
de H-02 aprobados. Se conciliaron los cuatro documentos compartidos conservando
los tres hallazgos y sus evidencias. La producción y las pruebas de cada arreglo
se cotejaron con sus blobs originales, normalizando únicamente finales de línea.

`PermissionGrantRepository` y `PruebasDeConcesionConcurrente` conservan el código
del arreglo `45c5478628a6` y su bitácora `53faa3d007e6`. La evidencia PostgreSQL
anterior de 204/204, una concesión y dos avisos corresponde a ese mismo código.
No se atribuye un despliegue nuevo a la sincronización.

Se ejecutó `dotnet test pirry-ledger.slnx --configuration Release` sobre el árbol
con H-01, H-02 tipado y H-03: **753 aprobadas, cero fallidas y cero omitidas**.
El registro local ignorado es `.tmp/h03-pr-ready-tests.log`. Windows emitió
advertencias NU1900 al consultar el índice de vulnerabilidades NuGet.
La fusión del PR y la verificación final del SHA de entrega quedan para su etapa.

## Aceptación final del candidato integrado — 2026-11-28

Franklin integró PR 119, 120, 122 y 123. SHA comprobado:
`ae6842db6e1fbc3cc6755a31ff21aa12cae1de26`. El agente creó un clon nuevo en
`/workspaces/pirry-ledger/.tmp/final-a3-ae6842d/source`, seleccionó ese commit
y comprobó Git limpio, ausencia de .env y de project.assets.json antes de restaurar.
No aplicó parches ni compuso archivos de ramas. SDK .NET 10.0.403.

```sh
dotnet build pirry-ledger.slnx --configuration Release
dotnet test pirry-ledger.slnx --configuration Release
```

Ambos retornaron cero. Compilación: cero advertencias y errores. Suite:
**753 aprobadas, cero fallidas y cero omitidas**, sin NU1900. Distribución:
AccessControl 172, Notifications 78, Permissions 60, Reports 30, Business 366,
Documentos 40 e Integración 7.

### Regresiones finales sobre los padres exactos

En clones separados se seleccionó el padre exacto de cada arreglo vigente y se
copió únicamente su archivo de regresión desde el SHA integrado. Ningún archivo
de producción se reemplazó. Todos los casos compilaron; salida 1 por comportamiento.

| Hallazgo | Arreglo vigente | Padre exacto | Resultado anterior |
|---|---|---|---|
| H-01 | `5760cbbbd3c086e77b86b3c7039230746e5fe7b6` | `62cfc86148368396354dbee657adf370e782a274` | Tres fallos por texto HTML; uno compatible aprobado. |
| H-02 | `c0a0fd684686de6ee7cda7003723ab4a7168f1d1` | `f28388e97c891f4f993c61c7cd73bc9e54c7d968` | 27 fallos: Expected BadRequest, Actual OK. |
| H-03 | `45c5478628a684928b288bdf079a6d11fe4b705c` | `62cfc86148368396354dbee657adf370e782a274` | Un fallo por 23505; reotorgamiento compatible aprobado. |

Comandos ejecutados desde la raíz del clon de cada padre, con el archivo de prueba final:

```sh
dotnet test Tests/PirryLedger.Core.Notifications.Tests/PirryLedger.Core.Notifications.Tests.csproj --configuration Release --filter H01
dotnet test Tests/PirryLedger.Business.Tests/PirryLedger.Business.Tests.csproj --configuration Release --filter FullyQualifiedName~H02FechaFueraDeIsoRechazaSinConsultarNiModificarDatos
dotnet test Tests/PirryLedger.Core.Permissions.Tests/PirryLedger.Core.Permissions.Tests.csproj --configuration Release --filter H03
```

El comando completo de la suite en el candidato aprobó esas regresiones. Los
casos unitarios de IsoDate se contrastaron antes con la mutación permisiva
descrita en la revisión H-02; no se presenta un tipo ausente como un fallo válido.

### Docker y seis frentes sobre el mismo SHA

Se cargaron en el entorno del proceso los valores sintéticos de `.env.example`,
sin crear ni leer .env. Desde el clon integrado se ejecutó:

```sh
docker compose up --build -d
python3 scripts/audit/assignment-3.py --case all
docker compose down
docker compose up -d
docker compose ps -a
```

Imagen del Host: `sha256:589f50aa2afffc4e98ddb4bd6a742e76b78a93b3fb072b7ebe69b578e3650e53`.
Los arneses operativos temporales `final-a3-runtime-check.py` y
`final-a3-acceptance.py`, en `/workspaces/pirry-ledger/.tmp/`, terminaron con cero.
Complementan las regresiones xUnit versionadas; no forman parte de la suite.

| Frente | Resultado observado en el candidato |
|---|---|
| Alta/activación | Sin activar 401; activar 200; reutilizar enlace 400; login posterior correcto. |
| Sesiones/roles | Anónimo 401, Estándar en administración 403, logout 204/sesión 401. Promover y degradar invalidan las sesiones anteriores; nuevo login refleja rol y sucursal. |
| Recuperación | Solicitud 202, aprobación 204, código recibido en Mailpit y usado 204; sesión anterior 401, reutilización 400 y nuevo login correcto. |
| Permisos | Aprobar 204; repetir 400 conserva Applied; rechazar otra 204/Rejected. Aprobar CancelInvoice anula automáticamente la factura, sin repetición manual. |
| Billing/jornadas | Emitir 201 abre jornada; cierre inconcluso 409; cobrar Paid/100; segundo cobro 400 conserva importe. Factura anulada conserva estado ante cobro rechazado. Cerrar/reabrir/cerrar correcto. |
| Documentos | Subir 201/descargar 200; después de recrear contenedores descarga idéntica con el mismo identificador. |

Diez reportes respondieron 401/403/200 para anónimo/Estándar/Administrador.
Rango sin datos: vendido cero y períodos vacíos. H-02 respondió 400 en ambas
rutas con fechas ambiguas y, adicionalmente, con `hola` y `2026-02-30`, con el
mensaje JSON común en español. ISO válido conservó el reporte de ventas.

H-01: cuerpo recibido por SMTP idéntico a bandeja, con tildes y `&`. Un Pending
sintético preparado con la codificación anterior recuperó el cuerpo original,
conservó el literal `&amp;`, terminó Sent/1 y la segunda pasada no duplicó correo.
El mailer se restauró al finalizar.

H-03: respuestas 204/204, ambas Applied, sin reintentos. Solicitudes
`f1684eca-0f41-4a31-9fc9-184d22c3f67f` y
`89c68df9-6f5a-4628-8278-52dcee018088`. SQL posterior a la recreación
confirmó una concesión, dos solicitudes Applied y dos avisos de aprobación.

Documento `0eb010a1-c19d-4b06-810e-b60485bfa571`; SHA-256 antes y después:
`e8ef9693ed31112cdbe1283529fed7c450cf8b657570c9a1a3d5b66f2a125d04`.
Persistieron sesión, venta de 100 en efectivo y cierre con vendido/efectivo 100
y anulado 100 en la sucursal sintética `b45e11da-3f40-41d9-82cc-7e29c19a50ce`,
fecha de jornada 2026-11-28. Se conservaron los volúmenes
`pirry-ledger-db-data` y `pirry-ledger-documents`.

Estado final: Host, mailer y SeaweedFS activos, PostgreSQL/Mailpit saludables y
migrador Exited (0). Git del clon fuente continuó limpio. Los resultados públicos
y logs quedaron en `/workspaces/pirry-ledger/.tmp/final-a3-ae6842d`; se copiaron
localmente solo los siete JSON públicos bajo `.tmp/final-a3-`. El archivo privado
de sesión no se imprimió, copió ni versionó. Las rutas antiguas de /tmp son
antecedentes y no se requieren para esta evidencia final.

Todas estas ejecuciones fueron realizadas por el agente. Franklin revisó los PR
y resultados, sin ejecutar comandos, y confirmó los casos omitidos en sus criterios
y revisión inicial. La política ADR 023/024 aprobada se conserva. No se verificaron
SMTP externo ni R2. Franklin autorizó registrar los dos commits del cierre y
abrir su PR para revisión. La etiqueta `asignacion-3` y la entrega todavía
requieren autorización.
