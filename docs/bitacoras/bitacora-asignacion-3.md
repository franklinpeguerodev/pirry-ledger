# Bitácora de delegación — Asignación 3

## Preparación — 2026-11-28

Franklin entregó el enunciado y pidió primero un plan por feature y de ejecución.
Después confirmó que la política de canales de ADR 023/024 está aprobada y pidió
preparar el plan con las decisiones resueltas.

El agente leyó las cuatro páginas de la consigna, los criterios y requisitos de
Práctica 5 y los documentos de estado. Preparó [plan-ejecucion-asignacion-3.md](../hitos/asignacion-3/plan-ejecucion-asignacion-3.md),
la fuente académica transcrita y el contexto de esta iteración. Comprobó con Git
que `main` en `1fa48d2` y `develop` en `860d0fd` tienen el mismo contenido.
La rama de preparación parte de `develop` en
`860d0fd10f887d4a49c0ef4691737883c8d792c2`.

El agente corrigió el enfoque inicial a petición de Franklin, tomando la política
de canales aprobada como referencia funcional. Se conserva el requisito académico
original y su diferencia documentada.

Franklin pidió publicar el feature de planificación mediante PR si estaba listo.
El agente comprobó las cuatro páginas transcritas contra el PDF, las nueve rutas
de fuentes y solución referenciadas y el diff del contexto. Git no detectó errores
de espacios en ese diff. Las verificaciones funcionales, arranque y suite se
registrarán al ejecutarse en la auditoría. Esta entrada documenta la preparación.

## Hallazgos

El agente ejecutó la auditoría el 2026-11-28, sobre `62cfc86` en el Codespace
autorizado. Compilación, suite y sondeos se detallan en [auditoria-asignacion-3.md](../hitos/asignacion-3/auditoria-asignacion-3.md).
La suite local y la del Codespace pasaron 709 pruebas. Las verificaciones descritas
en estas entradas fueron realizadas por el agente. Franklin confirmó al cerrar
la revisión: «Revisé los PR y los resultados del agente; no ejecuté comandos».

### H-01 — Entidades HTML visibles en correo de texto plano

- **Hallazgo.** Gravedad media, contenido alterado en avisos de RF-NOT-01/03.
- **Qué se pidió.** La matriz de [criterios-notificaciones-reportes.md](../hitos/practica-5/criterios-notificaciones-reportes.md) en
  `62cfc86` pide verificar destinatarios y canales conforme a la política de negocio.
- **Qué entregó el agente.** `NotificationDeliveryStore` codifica el cuerpo como
  HTML y el transporte lo envía como texto plano. El script versionado mostró
  `Auditoría &` en bandeja y `Auditor&#237;a &amp;` en Mailpit para el mismo evento.
- **Por qué pasó.** El agente identifica una omisión de cobertura, los criterios
  y las pruebas de publicación comprobaban canales y cantidades y omitían el
  contraste del contenido Unicode realmente recibido. Franklin confirmó que
  ese caso faltaba en sus criterios y revisión inicial.
- **Corrección.** El agente la implementó después de que Franklin respondió «sí»
  a aprobar los tres planes y el ADR. Conserva texto al encolar y recupera el
  aviso original al reclamar pendientes anteriores. `PruebasDeTextoPlanoEnCola`
  compila sobre `62cfc86` y falla por contenido codificado; después pasa sus cuatro
  casos. La suite aislada pasó 713 pruebas. SMTP real conservó Unicode y el
  literal `&amp;`; el legado terminó Sent/1 y no se duplicó. Verificó el agente.
  Rama `fix/h-01-plain-text-notifications`; arreglo `5760cbbbd3c0`,
  bitácora `3b3ea5c108ed`.
- **Qué cambias.** Se agregó el criterio H-01 a los criterios de notificaciones,
  con comparación de bandeja y parte `text/plain`, tildes y `&`.

### H-02 — Formatos ambiguos de fechas aceptados por reportes

- **Hallazgo.** Gravedad media, RF-REP-05 y RD-07, formato ajeno al contrato aceptado.
- **Qué se pidió.** [business-report-contract.md](../hitos/practica-5/business-report-contract.md) exige `yyyy-MM-dd`. Los criterios
  RF-REP-05 de `62cfc86` piden rechazar rangos inválidos y respetar sus extremos.
- **Qué entregó el agente.** Enlace automático a `DateOnly`. Las dos peticiones
  del script con `02/11/2026` y `02/12/2026` respondieron `200` y consultaron
  del 11 al 12 de febrero. La evidencia conserva ambas rutas y fechas devueltas.
- **Por qué pasó.** El agente identifica un criterio incompleto, faltaba rechazar
  un formato que el analizador considera válido pero que el contrato excluye.
  Las pruebas anteriores validaban orden y obligatoriedad del rango. Franklin
  confirmó que los formatos ambiguos faltaban en sus criterios y revisión inicial.
- **Corrección.** El agente aplicó el análisis exacto aprobado por Franklin en
  las nueve rutas históricas. `PruebasDeFormatoDeFechaEnReportes` falló sus 27
  casos sobre el código anterior por recibir OK, y pasó después con BadRequest,
  sin lectura ni cambios. Suite aislada 736. HTTP real devolvió 400 en Core y
  negocio; ISO válido conservó ventas. Verificó el agente.
  Rama `fix/h-02-report-date-format`; arreglo `2b815fc52f4e`,
  bitácora `2cf4cb3f55df`. Esa fue la implementación inicial; Franklin rechazó
  su parseo en manejadores. La sustitución vigente `c0a0fd684686`, descrita abajo,
  enlaza IsoDate antes del manejador y quedó integrada mediante PR 122.
- **Qué cambias.** El criterio H-02 exige rechazar fechas ambiguas con `400` antes
  de consultar el origen, conservando el calendario RD para ISO válido.

### H-03 — Conflicto al crear concesiones concurrentes

- **Hallazgo.** Gravedad media, RF-GP-03/05 y flujo RF-NOT-02. Dos solicitudes
  distintas del mismo permiso y usuario producen respuestas `204` y `500`.
- **Qué se pidió.** ADR 008 conserva una concesión y reotorga sus sellos al aprobar
  otra solicitud del mismo permiso. La consigna exige provocar concurrencia.
  Los criterios de Práctica 5 en `62cfc86` exigen resolución atómica y conservación
  de datos ante rechazo.
- **Qué entregó el agente.** Un upsert mediante consulta y posterior inserción.
  La reproducción sincronizada confirmó `23505` sobre el índice único. La
  solicitud perdedora quedó Pending y su reintento posterior devolvió `204`.
- **Por qué pasó.** El arreglo previo de Asignación 2 cubrió la segunda aprobación
  secuencial. Faltaba el caso de dos solicitudes distintas que observan al mismo
  tiempo una concesión ausente. Franklin confirmó que las dos aprobaciones
  concurrentes de solicitudes distintas faltaban en sus criterios y revisión inicial.
- **Corrección.** Franklin eligió y autorizó el upsert atómico y su ADR 035 al
  aprobar las tres correcciones. El agente implementó la sentencia parametrizada,
  conservando identidad, sellos y transacción de ADR 008.
  `PruebasDeConcesionConcurrente` falló por 23505 en el código anterior y pasó
  después; el caso de reotorgamiento seguido conserva compatibilidad. Suite
  aislada 711. PostgreSQL real respondió 204/204 y dejó una concesión, dos Applied
  y dos avisos. Verificó el agente. Rama `fix/h-03-concurrent-permission-grants`;
  arreglo `45c5478628a6`, bitácora `53faa3d007e6`.
- **Qué cambias.** El criterio H-03 añade dos solicitudes distintas con ausencia
  inicial de concesión, dos aprobaciones concurrentes, una concesión y dos avisos.

## Atribución y revisión personal confirmadas

Franklin confirmó el 2026-11-28: «Revisé los PR y los resultados del agente;
no ejecuté comandos». También confirmó que los tres casos descritos faltaban
en sus criterios y revisión inicial. La ejecución de comandos, pruebas,
SQL y SMTP se atribuye al agente; la revisión de los PR, observaciones de
diseño y decisiones se atribuye a Franklin. No se le atribuyen ejecuciones.

| Campo | Información trazable por hallazgo |
|---|---|
| Hallazgo | H-XX, título, gravedad y motivo, requisito/criterio y evidencia reproducible. |
| Qué se pidió | Instrucción o criterio original, fuente y SHA de Práctica 5. |
| Qué entregó el agente | Comportamiento observado, comando, esperado/obtenido y SHA. |
| Por qué pasó | Explicación revisada por Franklin sobre criterio ausente/ambiguo, instrucción incompleta o revisión insuficiente. |
| Corrección | Autor, instrucción real si fue delegada, archivos, commit, prueba nueva y fallo anterior/paso posterior. Verificaciones del agente y de Franklin con atribución y comandos. |
| Qué cambias | Cambio aplicado al contexto o criterios, ruta y commit donde se comprueba. |

Los seis campos de cada hallazgo y las ampliaciones H-01/02/03 de
[criterios-notificaciones-reportes.md](../hitos/practica-5/criterios-notificaciones-reportes.md) conservan las fuentes originales.
Cada corrección y su bitácora acompañaron el mismo PR en commits separados.

## Verificación conjunta de las correcciones

Las entradas siguientes conservan la secuencia histórica y las autorizaciones
de cada etapa. Los campos personales pendientes en ese momento se completan
con la confirmación de Franklin arriba; el cierre vigente se registra al final.

El agente ejecutó `dotnet test pirry-ledger.slnx --configuration Release -v q`
en el Codespace, 742 aprobadas, cero fallidas y omitidas. Reconstruyó con
`docker compose --env-file .env.example up --build -d` y repitió los tres casos
mediante `python3 scripts/audit/assignment-3.py --case all`.
Se comprobaron los seis frentes y la persistencia después de recrear contenedores,
con evidencia detallada en [auditoria-asignacion-3.md](../hitos/asignacion-3/auditoria-asignacion-3.md). Windows emitió NU1900.
Franklin autorizó y dirigió estas correcciones, pero aún no comunicó sus pruebas
personales ni su reflexión sobre la revisión inicial. Esos campos conservan
esa atribución pendiente. Franklin aprobó crear los commits y el agente
registró un arreglo y una bitácora por hallazgo. No se publicaron PR ni etiqueta.

## Autorización para registrar la evidencia

Franklin respondió «si esta todo probado y garantizado si» a la propuesta de
registrar auditoría, arreglos y bitácoras separados. El agente aclaró que las
pruebas ejecutadas respaldan los cambios y no constituyen garantía absoluta
de ausencia de errores. Se mantuvo el alcance de esa aprobación, creación
de commits locales. Los seis SHA de arreglos/bitácoras están en la auditoría.

## Comprobación adicional desde clon nuevo

El agente creó una copia nueva del repositorio en el Codespace, comprobó que
partía limpia de `62cfc86`, sin archivos de restauración previos ni .env, y aplicó
solo Src, Tests y ADR de los commits autorizados. Verificó los bytes contra los
blobs Git. Ejecutó `dotnet build pirry-ledger.slnx --configuration Release` y
`dotnet test pirry-ledger.slnx --configuration Release`. Resultado, compilación
sin advertencias ni errores y 742 aprobadas, cero fallidas y cero omitidas.
La copia de ensayo conserva los cambios aplicados como diff. La integración del
candidato de entrega sigue pendiente. No se atribuye esta prueba a Franklin.

## Registro de la auditoría

El agente registró la auditoría, criterios y evidencia en el commit
`8bca0d6724474070121649bd56ec67719f19cdf6`, con aprobación de Franklin.
Esta bitácora se incorpora en el commit siguiente, conservando la
separación exigida por el flujo del repositorio. No se publica la rama
ni se integra develop como parte de esta autorización.

## Preparación del PR H-01 después de la auditoría

Franklin comunicó que aprobó el PR 119 y autorizó abrir el siguiente. El agente
comprobó que 119 está integrado en develop, commit `2291226`, y preparó H-01.
La rama conserva los commits `5760cbbbd3c0` y `3b3ea5c108ed` y sus pruebas xUnit.
Se conciliaron README, contexto, criterios y bitácora para preservar la auditoría
integrada y los tres hallazgos. El código de producción y la regresión H-01 no
cambian durante esa conciliación. La comprobación de los commits originales y
su padre conserva las evidencias ya registradas.

Franklin autorizó expresamente sincronizar H-01 e incorporar develop para
abrir su PR. El agente creó el commit de sincronización `392fafe51f11b5998a6f0e04e33f50226c3f1398`.
Antes de sincronizar, se ejecutó
`dotnet test pirry-ledger.slnx --configuration Release -v q`.
Pasaron 713 pruebas, cero fallidas. La sincronización conserva idénticos
Src, Tests, global.json y solución respecto a `3b3ea5c108ed`. La diferencia
de develop desde `62cfc86` también era documental. Windows emitió NU1900.
La conciliación conserva los tres hallazgos y las referencias originales.
La autorización corresponde a la rama H-01; su PR queda para revisión.

## Preparación del PR H-02 después de H-01

Franklin comunicó que aprobó H-01 y autorizó continuar con el siguiente PR.
El agente comprobó que el PR 120 está integrado en develop en `1709d6f`.
H-02 conserva el arreglo `2b815fc52f4e` y su bitácora `2cf4cb3f55df`.
La conciliación propuesta preserva la auditoría integrada, H-01 y las tres
entradas de hallazgo. La regresión H-02 mantiene sus 27 casos HTTP xUnit sin
base de datos ni SMTP reales. Se mantiene el formato ISO publicado y los ADR
033 y 034. La suite combinada pasó 740 pruebas, cero fallidas y omitidas.

Franklin autorizó expresamente sincronizar H-02 con develop, comprobar la
suite, publicar la rama y abrir su PR. El agente creó la sincronización
`b7bd7d406c083e8276ee973c50ffc3c3417ea850`. Se ejecutó
`dotnet test pirry-ledger.slnx --configuration Release -v q` con el árbol
combinado antes de crear ese commit: 740 aprobadas, cero fallidas y omitidas.
Windows emitió NU1900 al consultar el índice de vulnerabilidades NuGet.
Se cotejaron los archivos de producción y pruebas con sus commits originales.
H-01 y la auditoría integradas se conservan; la corrección H-03 sigue aparte.
La sincronización se hizo en H-02. La fusión de su PR en develop y el
siguiente PR quedan sujetos a la autorización de Franklin.

## H-02 — Revisión solicitada por Franklin y enlace tipado

- **Hallazgo.** Se conserva H-02, gravedad media, RF-REP-05 y RD-07. La revisión
  adicional trata la organización del arreglo de ese mismo hallazgo.
- **Qué se pidió.** Franklin cuestionó el parseo de datos en los parámetros del
  manejador. Después indicó: «cerre el pr revierte ese commit y hazlo como debe ser».
  La propuesta previa era un tipo IsoDate de Reports.Api con TryParse estricto.
- **Qué entregó el agente.** La implementación anterior rechazaba formatos ajenos
  al contrato, pero llamaba ParseDate desde los manejadores de las nueve rutas.
  Franklin cerró el PR 121 sin integrarlo. Su implementación de endpoints se
  revirtió en `f28388e97c891f4f993c61c7cd73bc9e54c7d968`, conservando los 27 casos.
- **Por qué pasó.** El agente eligió el cambio mínimo y consideró suficiente que
  la validación estuviera en API. La revisión de Franklin señaló la ubicación
  de la conversión dentro del manejador. Esta observación de diseño fue hecha
  por Franklin; las ejecuciones de pruebas descritas fueron hechas por el agente.
- **Corrección.** El agente implementó IsoDate.TryParse en Reports.Api.Binding.
  ASP.NET enlaza fechas antes del manejador y este solo entrega DateOnly al caso
  de uso. Se reutiliza la frontera de errores común sin modificar AccessControl.
  Los 27 casos fallaron sobre la reversión por recibir OK y ahora pasan. Se
  agregaron siete pruebas unitarias y cuatro HTTP de error en español con
  ThrowOnBadRequest true/false. Una mutación permisiva provocó tres fallos
  unitarios y se restauró. Los 38 casos H-02 pasan y la suite completa pasó 751,
  cero fallidas y omitidas. Windows emitió NU1900. El arreglo vigente es
  `c0a0fd684686de6ee7cda7003723ab4a7168f1d1`. Las verificaciones descritas son del agente.
  La compilación explícita con
  `dotnet build pirry-ledger.slnx --configuration Release --no-restore` terminó
  con cero errores y cinco advertencias NU1900.
- **Qué cambias.** Los criterios H-02 exigen enlace tipado anterior al manejador,
  casos unitarios del tipo, error JSON en español en ambos modos de binding y
  ninguna consulta o cambio ante rechazo. README, contexto, ADR 033/034 y la
  auditoría distinguen la implementación cerrada de su sustitución.

### Commits de la sustitución

La reversión `f28388e97c891f4f993c61c7cd73bc9e54c7d968` retira únicamente la implementación
manual del commit original y conserva las regresiones y la auditoría.
El arreglo `c0a0fd684686de6ee7cda7003723ab4a7168f1d1` implementa el enlace tipado.
Su padre exacto es esa reversión, sobre cuyo código los 27 casos HTTP
fallaron con Expected BadRequest y Actual OK. Los casos originales se
conservan y pasan con el arreglo, junto a las once comprobaciones nuevas.
Esta bitácora se registra en un commit separado. El PR 121 permanece cerrado.
No se incorporó H-03 ni se fusionó la rama en develop.

## Preparación del PR H-03 después del enlace tipado de H-02

Franklin comunicó que aprobó H-02 y autorizó continuar con el siguiente PR.
El agente comprobó que el PR 122 está integrado en develop en `d02d15a`.
H-03 conserva el arreglo `45c5478628a6` y su bitácora `53faa3d007e6`.
La conciliación propuesta preserva la auditoría integrada, H-01 y el enlace ISO
tipado de H-02. Las dos regresiones de H-03 usan dobles relacionales y no requieren
base de datos ni SMTP reales. ADR 035 y la actualización de ADR 008 corresponden
a la alternativa atómica aprobada por Franklin. La suite conjunta pasó 753
pruebas; las comprobaciones PostgreSQL previas conservan sus SHA y atribución.

Franklin autorizó expresamente sincronizar H-03 con develop, comprobar la
suite, publicar la rama y abrir únicamente su PR. El agente registró la
sincronización `baa665ff056a98a9a400a076be68f93096b6f1f8`. Se ejecutó
`dotnet test pirry-ledger.slnx --configuration Release` antes del commit:
753 aprobadas, cero fallidas y omitidas. Windows emitió NU1900.
La concesión y sus regresiones conservan el código original ya verificado
con dobles y PostgreSQL. H-01 y el nuevo H-02 tipado permanecen intactos.
Se conserva la atribución de las pruebas al agente y de la revisión y
autorización a Franklin. La fusión del PR y la etiqueta no están autorizadas.

## Cierre de aceptación y revisión personal — 2026-11-28

Franklin pidió continuar después de la integración de las correcciones. El agente
confirmó PR 123 integrado en `ae6842db6e1fbc3cc6755a31ff21aa12cae1de26`, creó un
clon limpio de ese SHA y ejecutó build y el comando Release del README:
753 aprobadas, cero fallidas/omitidas, compilación sin advertencias ni errores.
Repitió los fallos por comportamiento sobre los padres exactos de los arreglos
vigentes H-01, H-02 tipado y H-03. La tabla final de la auditoría contiene sus SHA.

El agente reconstruyó Docker desde el candidato y repitió los seis frentes,
reportes, fechas inválidas, SMTP y concurrencia. Después de recrear contenedores
sin borrar volúmenes persistieron sesión, documento con igual SHA-256, ventas,
cierre, una concesión y dos solicitudes Applied con sus dos avisos. Los arneses
operativos terminaron con código cero; no sustituyen las regresiones xUnit.

Para cerrar los campos personales se preguntó cómo verificó Franklin las
correcciones y si los tres casos faltaban en sus criterios/revisión inicial.
Respondió: «Revisé los PR y los resultados del agente; no ejecuté comandos» y
«Sí, esos casos faltaban en mis criterios y revisión». Estas respuestas completan
«Por qué pasó» en H-01, H-02 y H-03. La revisión de diseño de H-02 y la decisión
de H-03 fueron suyas; las ejecuciones descritas fueron del agente.

El agente preparó el cierre de README, contexto, plan, auditoría y estado de
ADR 035 en la rama H-03 existente, cuyo árbol previo coincide con el integrado.
Esta bitácora se registra como commit separado en el mismo PR de cierre. No se
modificó producción ni pruebas. Los cambios preventivos H-01/02/03 ya están
visibles en [criterios-notificaciones-reportes.md](../hitos/practica-5/criterios-notificaciones-reportes.md). Se conserva la política
aprobada ADR 023/024. Franklin autorizó los dos commits de cierre, su publicación
y la apertura del PR con «haz el pr». Su revisión final del PR queda pendiente;
no se creó etiqueta ni se entregó en Moodle.

El cierre documental quedó registrado en `0d17f6d`,
`Record final acceptance for H-01, H-02 and H-03 (RD-12)`. Antes de registrar
ambos commits se revisaron estado y diff preparado; `git diff --staged --check`
terminó sin errores. Este segundo commit conserva la bitácora separada.

## Organización de las bitácoras después de la entrega

Franklin pidió reunir las once bitácoras y actualizar los documentos que las citan.
Al revisar los enunciados, el agente detectó que el profesor exigió una ruta
concreta en los tags de las asignaciones 2 y 3. Franklin aprobó conservar esa
indicación y agrupar las copias de trabajo por organización y legibilidad.
El agente verificó con `git ls-tree` que ambos tags locales contienen el archivo
exigido y trasladó las nueve bitácoras que aún estaban directamente en `docs/`.

## Organización de los documentos por hito

Franklin pidió usar `docs/hitos/` para agrupar los planes, criterios y evidencias
de Práctica 5 y Asignación 3, y actualizar las referencias necesarias. El agente
trasladó los siete documentos a las subcarpetas de cada hito y ajustó las rutas
desde el README, la iteración, los requisitos y las bitácoras. Los enunciados
conservan la ruta original de los criterios que indicó el profesor y añaden una
nota con su ubicación actual por organización y legibilidad.

El agente comprobó los siete traslados y la resolución de 38 enlaces locales y
31 referencias a hitos con un verificador temporal en Python. Comparó el cuerpo
original de los dos enunciados con HEAD y revisó las cinco menciones de la ruta
anterior de los criterios, presentes en las consignas y sus notas de ubicación.
`git diff --check` terminó sin errores. Franklin autorizó el alcance de esta
organización; las comprobaciones descritas corresponden al agente.

Franklin amplió después el traslado para incluir las reglas operativas de
Práctica 5. El agente las ubicó en
[docs/hitos/practica-5/reglas-operativas-practica-5.md](../hitos/practica-5/reglas-operativas-practica-5.md)
y actualizó las referencias del README, la iteración, los requisitos, el plan y
los criterios, además de los enlaces desde las propias reglas al contexto y al
contrato de reportes. Este octavo documento completa el alcance ampliado.

Franklin solicitó incluir también el contrato de reportes del negocio en el hito
de Práctica 5. El agente trasladó `business-report-contract.md` a esa carpeta y
actualizó las referencias del README, la iteración, las reglas, los criterios,
el plan, la auditoría y las bitácoras. El conjunto pasa a nueve documentos.

Franklin pidió una última revisión de referencias y autorizó registrar los
commits si quedaba limpia. El agente revisó 605 archivos de texto y comprobó
46 enlaces locales. Las once menciones de rutas anteriores corresponden a los
enunciados originales y sus notas de ubicación. Comprobó también la presencia de
los nueve documentos en hitos, las once bitácoras en su carpeta, los encabezados
de los documentos trasladados y el cuerpo original de ambos enunciados.
`git diff --check` terminó sin errores. Las verificaciones fueron ejecutadas por
el agente. El traslado y sus referencias se registran juntos, y esta entrada
de bitácora lleva su propio commit, conforme a las instrucciones del repositorio.

## Corrección documental contrastada con el código

**Qué pidió Franklin.** Contrastar documentos e implementación, considerar las
enmiendas de los ADR y corregir la documentación con el código como referencia.
Después de recibir la lista de inconsistencias autorizó las correcciones y sus
commits atómicos. El agente aplicó esa autorización en `docs/organize-logbooks`.

**Qué devolvió el agente.** Corrigió los ejemplos de alta, emisión y edición
para usar sucursal y productos del catálogo; actualizó el inventario de 22 tablas,
las diez variables obligatorias, Reports y las dependencias de acceso. Ajustó las
tablas de estados, el estado de las funcionalidades integradas y el metadato de
implementación del ADR 024 con referencia al ADR 032. La edición de facturas
queda descrita como invocación de un puerto cuyo adaptador de producción es vacío.

**Qué se corrigió de la revisión.** El agente había interpretado la rama del
manejador de emisión para Administrador como una operación accesible por ese rol.
Al contrastarla con `RoleRequirements`, comprobó que `IssueInvoice` exige
`Standard`. La documentación refleja ese acceso efectivo. También encontró otro
ejemplo antiguo en la edición de ítems y lo convirtió a `productId` y `quantity`.

**Verificación del agente.** Contrastó 22 nombres de tabla con `ToTable`, los
contratos de petición con los modelos y la autorización con la tabla central.
El analizador de PowerShell aceptó los tres bloques de ejemplos corregidos.
Un verificador temporal comprobó 46 enlaces locales, el texto académico y la
decisión de canales del ADR 024 frente a `c8cc3fa`. Los controles de Git
`git diff --check` y `git diff --staged --check` terminaron sin errores antes
de registrar los cambios. La evidencia de esta corrección es estática; los
ejemplos HTTP ajustados requieren una nueva ejecución para renovar sus resultados.

**Participación de Franklin.** Solicitó la revisión, recibió las inconsistencias
y autorizó su corrección y registro. Las comprobaciones técnicas descritas en
esta entrada fueron realizadas por el agente.

**Commits de corrección.** `d70491d` corrige los contratos de petición;
`6093099`, arquitectura, configuración y tablas; `a3fe0a9`, transiciones;
`64470f2`, estado de funcionalidades y avisos; `3238191`, el ejemplo de edición.
Esta entrada se registra en un commit propio. Las correcciones documentales
quedan resueltas y las reglas reflejadas corresponden al código y a los ADR vigentes.

### Revisión final de los guiones HTTP

Franklin pidió una última revisión y la apertura del PR hacia `develop`.
El agente corrigió el puerto local de las tres colecciones (`b861802`) y
las cinco peticiones de alta administrativa de Host y Permisos (`80086a4`,
RF-CA-01). Ambas colecciones permiten listar las sucursales para elegir una
física activa. El guion de Práctica 2 identifica su contrato histórico,
comprobado en la etiqueta `practica-2`.

El agente revisó los cuerpos HTTP contra el código sin enviar las peticiones.
Ejecutó `dotnet test pirry-ledger.slnx --configuration Release --no-restore`.
Pasaron 753 pruebas, con cero fallos y cero omitidas. NuGet emitió avisos
NU1900 al consultar los datos de vulnerabilidades. `git diff --check` pasó.
