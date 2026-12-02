# Pirry Ledger

## Entrega final del backend

Pirry Ledger es el backend del proyecto final de Programación III (ITLA) para
la operación de un negocio de comida rápida con dos sucursales. La entrega
integró `develop` (`4b7945c`) en `main` (`7137880`) el 1 de diciembre de 2026.
[PR de entrega #151](https://github.com/franklinpeguerodev/pirry-ledger/pull/151)

El monolito modular en C#/.NET reúne seis piezas del Core: Control de Acceso,
Permisos, Files, Notificaciones, Reportes y Auditoría. Facturación gestiona las
facturas, los cobros, las deudas, los abonos, los gastos y los cierres de jornada.
El Host compone los módulos para un solo despliegue. PostgreSQL guarda los datos
operativos y el historial, SeaweedFS guarda los documentos y R2 aloja las fotos
privadas del catálogo. [Arquitectura](#2-qué-es-y-cómo-está-hecho)

El cierre integra el renombre de Documents a Files, el almacenamiento y la
auditoría de fotos del catálogo, el retiro del resumen de ventas de demostración
y la revisión de la guía de estados.
[Guía de máquinas de estados](docs/maquina-de-estados.md) ·
[Bitácora de entrega](docs/bitacoras/bitacora-entrega-final-backend.md)

La suite Release del candidato aprobó **868 pruebas**, con cero fallos y cero
omisiones. Docker Compose se verificó por separado para documentos e imágenes
en Codespaces. Queda pendiente verificar el candidato integrado con Compose,
incluido el retiro de la ruta de demostración. Antes del despliegue, confirmar
la publicación de una versión de Pirry Ledger Standard que retire los dos
accesos de demostración de **Mis solicitudes** y conserve la consulta de
solicitudes reales. [Cómo correr el proyecto](#1-cómo-correr-el-proyecto) ·
[Cómo probar cada criterio](#3-cómo-probar-cada-criterio-de-aceptación)

## Imágenes del catálogo

Files prepara las imágenes y gestiona su almacenamiento privado en R2.
Business conserva la imagen vigente del producto y la revisión que reciben
las tablets. Los permisos, las rutas, las variables de entorno y el formato
de las claves se conservan. Véase el
[ADR 039](docs/adr/039-catalog-image-files-and-audit.md).

Una subida fallida termina antes de escribir el cambio del catálogo. Si
PostgreSQL revierte después de la subida, la misma petición intenta retirar el
objeto nuevo. Tras confirmar un reemplazo o retiro, Files intenta borrar
la imagen anterior. Los fallos de borrado quedan en el log.

Un Administrador puede subir, reemplazar o quitar la foto con
`PUT /api/admin/products/{id}/image` y `DELETE /api/admin/products/{id}/image`.
La consulta `GET /api/audit?entity=Product` muestra los eventos
`ProductImageAdded`, `ProductImageReplaced` y `ProductImageRemoved`. Una foto
idéntica, comparada después de limpiar sus metadatos, conserva su revisión.

El módulo `Files` (`PirryLedger.Core.Files`, antes `Documents`) gestiona los
documentos. El contrato HTTP sigue en `/api/documents`. El renombre conserva
`doc_documents`, las claves de SeaweedFS, las variables de entorno y los eventos
`DocumentUploaded` y `DocumentDeleted`.

## Auditoría — Asignación 4

La implementación de la sexta pieza del Core quedó integrada en `develop` el
30 de noviembre de 2026 mediante el [PR #144](https://github.com/franklinpeguerodev/pirry-ledger/pull/144)
(`94e5463`). El cierre técnico incluye RF-AUD-01 a RF-AUD-07. La creación del tag
`asignacion-4` y la entrega en Moodle corresponden a Franklin.

El historial guarda los cambios confirmados. La consulta `GET /api/audit` exige un
Administrador; el servidor obtiene el actor de la sesión y nunca del cuerpo del
cliente. Cada entrada devuelve `id`, `actorId`, `action`, `entity`, `entityId`,
`occurredAtUtc`, `beforeValue` y `afterValue`. Los dos últimos son valores JSON
acotados al evento: no incluyen contraseñas, hashes, códigos de recuperación ni
claves de almacenamiento.

### Provocar eventos

Usa las rutas existentes con los roles indicados. Obtén los tokens con
`POST /api/auth/login` y crea un usuario Estándar con `POST /api/admin/users`;
la guía de autenticación y creación de usuarios está más abajo en este README.

| Evento | Quién y cómo |
|---|---|
| Aprobar o rechazar solicitud | Un Estándar crea `POST /api/permissions/requests` con `{"requestedPermission":"ChangePassword"}`. El Administrador llama `POST /api/permissions/requests/{id}/approve` o `/reject`; para rechazar envía `{"reason":"motivo"}`. La aprobación registra el estado final real, normalmente `Applied`. |
| Aprobar anulación de factura | Un Estándar solicita la anulación con `POST /api/billing/invoices/{id}/cancel`; el Administrador aprueba la solicitud correspondiente. La entrada identifica la solicitud y registra la transición confirmada. |
| Subir y eliminar documento | El usuario autenticado sube un archivo con `POST /api/documents`, como `multipart/form-data` en el campo `file`; luego el propietario o un Administrador ejecuta `DELETE /api/documents/{id}`. |
| Cambiar rol | El Administrador llama `POST /api/admin/users/{id}/role` con `{"role":"Administrator"}` o `{"role":"Standard","branchId":"<id-de-sucursal-física>"}`. El evento de cambio de rol se emite cuando cambia el rol. |
| Desactivar y reactivar | El Administrador llama `POST /api/admin/users/{id}/deactivate` y después `/reactivate`. |
| Recuperación propia | Un usuario llama `POST /api/auth/recovery` con `{"email":"<correo>"}`. Para un Estándar, el Administrador aprueba la solicitud `ResetPassword`; el titular completa `POST /api/auth/reset-password` con `{"code":"<codigo recibido>","password":"<nueva contraseña>"}`. El actor de la finalización es el titular. |
| Restablecimiento forzado | El Administrador llama `POST /api/admin/users/{id}/force-reset`; el titular completa `/api/auth/reset-password`. La primera entrada atribuye la invalidación al Administrador e indica si ya había un código vigente. También registra la versión de la credencial y la fecha del último cambio antes y después. La segunda entrada atribuye la finalización al titular y conserva el iniciador. |

### Consultar y verificar

`GET /api/audit` admite filtros independientes o combinados: `actorId`
(identidad del actor), `entity` (`User`, `Document`, `PermissionRequest` o `Product`),
`from` y `to` (`AAAA-MM-DD`), además de `offset` y `pageSize`. Las fechas son
días civiles de `PIRRY_LEDGER_BUSINESS_TIME_ZONE`; ambos extremos son inclusivos
y se comparan como instantes UTC. Si la zona salta la medianoche, el límite del
día usa el primer instante local válido. El orden es estable y `nextOffset` indica si
hay otra página. Ejemplo:

```powershell
$auditUrl = 'http://localhost:8090/api/audit?actorId=<uuid-del-actor>&entity=User&from=<AAAA-MM-DD>&to=<AAAA-MM-DD>&offset=0&pageSize=50'
Invoke-RestMethod -Uri $auditUrl -Headers $adminHeaders
```

Repite la misma consulta con un token Estándar: debe recibir `403`. Un rango
invertido, entidad, UUID o fecha inválidos reciben `400`. La aplicación solo
declara `GET /api/audit`; no hay rutas de modificación ni borrado del historial.

Para comprobar persistencia, guarda los identificadores y los valores de las
entradas. En el entorno de prueba ejecuta `docker compose down` y vuelve a
levantar con `docker compose up --build`. Consulta las mismas entradas y
compara los registros. La sección **Pruebas** incluye el comando de la suite.

La aceptación de `4e88bf5` pasó 859 pruebas Release desde un clon limpio.
Docker Compose verificó los diez registros, los filtros, el rechazo al
Estándar, la reversión de una desactivación al fallar su registro y la
persistencia tras recrear los contenedores. También se comprobaron la
paginación, el segundo restablecimiento con un código vigente y la consulta
de un día con salto de medianoche. El árbol integrado en `94e5463` coincide
con el verificado. Los pasos y resultados están en la
[bitácora de la Asignación 4](docs/bitacora-asignacion-4.md).

## Desacoplamiento de Facturación

Los proyectos de producción de Facturación usan sus propios proyectos y
Core.Contracts (RD-03). Cada ruta declara su operación con OperationMetadata.
El Host registra Facturación en el grupo de AccessControl. Las ocho rutas que
necesitan la identidad del usuario revalidan su operación mediante
ICurrentOperationAuthorization (RD-06, RF-CA-05, RF-CA-06 y RF-NEG-06).
La sincronización de imágenes declara su límite configurable por IP mediante
RequestRateLimitMetadata. La plantilla indica 20 solicitudes en diez minutos.

Para verificar las 33 rutas y la revocación durante una emisión, ejecuta la
suite Release indicada en la sección de pruebas. En Docker, usa los recorridos
de Facturación de este README con un Administrador y dos usuarios Estándar de
distintas sucursales. Comprueba la emisión, la consulta por sucursal y el
historial de pagos de deuda, que el Administrador puede ver en la factura.
El detalle de la ejecución está en la
[bitácora de Facturación](docs/bitacoras/bitacora-desacoplamiento-facturacion.md).

## Desacoplamiento del Core verificado

Los PR 128 a 131 quedaron integrados en `develop`. Notificaciones, Reportes,
Permisos y Files declaran la operación de cada ruta mediante
`OperationMetadata` de `Core.Contracts`. El Host registra los módulos en el
grupo protegido por AccessControl. Los casos de uso de Permisos y Files
revalidan la operación exacta a través de un contrato público (RD-01, RD-06).

El agente verificó el commit `c3ae221`. Pasaron 798 pruebas Release y 40
comprobaciones HTTP en Docker. El grafo de dependencias de los 16 proyectos de
producción de estos cuatro módulos contiene únicamente proyectos propios y
`Core.Contracts`. Los comandos y resultados están en la
[bitácora de cierre](docs/bitacoras/bitacora-desacoplamiento-documentos.md#2026-11-29--cierre-integrado-del-desacoplamiento-del-core).

## Aceptación integrada — Asignación 3

Los PR 119, 120, 122 y 123 están integrados en `develop`. El agente verificó el
commit `ae6842db6e1fbc3cc6755a31ff21aa12cae1de26` desde un clon limpio del Codespace:
compilación sin advertencias ni errores y **753 pruebas aprobadas**, cero fallidas
y omitidas. Docker se reconstruyó desde ese mismo commit y pasaron los seis
frentes acumulados, SMTP hacia Mailpit, fechas inválidas y concurrencia real.
La sesión, documento, ventas y cierre persistieron al recrear contenedores
conservando volúmenes. Evidencia en la [auditoría](docs/hitos/asignacion-3/auditoria-asignacion-3.md).

Franklin revisó los PR y los resultados del agente; confirmó que no ejecutó
comandos. Sus decisiones y la explicación de los casos omitidos están en la
[bitácora](docs/bitacoras/bitacora-asignacion-3.md). Las [bitácoras de trabajo](docs/bitacoras/)
están agrupadas por organización y para facilitar su consulta. En los tags
`asignacion-2` y `asignacion-3`, cada bitácora se conserva directamente en
`docs/`, tal como pidió el profesor para esas entregas.

## Corrección H-03 — Concesiones concurrentes

PostgreSQL resuelve la concesión por usuario y permiso mediante un upsert
parametrizado dentro de la transacción. Reotorgar conserva el identificador y
actualiza fecha, autor y la copia seguida por EF. ADR 035 complementa ADR 008.
Las regresiones `PruebasDeConcesionConcurrente` cubren la creación concurrente
y el reotorgamiento de una entidad ya seguida. H-01 y H-02 integradas se conservan.
La suite conjunta pasó **753 pruebas**, cero fallidas y omitidas, con
`dotnet test pirry-ledger.slnx --configuration Release`. Windows emitió NU1900.

## Corrección H-02 — Enlace de fechas ISO

Las nueve rutas históricas de reportes reciben parámetros `IsoDate` definidos
en Reports.Api. ASP.NET llama a su `TryParse` antes de ejecutar el manejador.
Acepta exactamente `yyyy-MM-dd` con cultura invariante. Los casos de uso siguen
recibiendo `DateOnly`; conservan las reglas de rango, calendario y agregación.
Un formato inválido produce `400` y el JSON con mensaje en español de la frontera
de errores común. No se convierten cadenas ni se lanza una excepción de formato
desde los manejadores.

La suite previa con H-01 y la sustitución de H-02 pasó **751 pruebas**,
cero fallidas y omitidas. Los 27 casos de regresión originales se conservan.
Se agregan siete pruebas unitarias de `IsoDate` y cuatro casos HTTP de error en
español con ambas configuraciones de `ThrowOnBadRequest`. Windows emitió NU1900.
El PR 121 anterior fue cerrado sin integrar y su implementación de parseo manual
se revirtió a petición de Franklin. La revisión está en la bitácora.

## Corrección H-01 — Asignación 3

Los correos notificables conservan el cuerpo original de texto plano. Al reclamar
un Pending creado antes del arreglo, la cola recupera el texto del aviso asociado.
Los correos sin aviso conservan su cuerpo literal y Sent sigue terminal.
`PruebasDeTextoPlanoEnCola` cubre cuatro casos. La solución con H-01 pasó 713
pruebas; las 742 corresponden a la composición anterior a la revisión de H-02.

## Auditoría — Asignación 3

La auditoría de `62cfc86` reprodujo tres hallazgos, contenido HTML visible en
correos de texto plano, formatos ambiguos de fechas en reportes y conflicto de
concesiones al aprobar solicitudes distintas concurrentemente.
Evidencia, gravedad, requisitos y planes de corrección en
[auditoria-asignacion-3.md](docs/hitos/asignacion-3/auditoria-asignacion-3.md). La política de canales
aprobada en ADR 023/024 sigue siendo la referencia funcional.

En el Codespace de prueba, con Python 3 y la composición activa configurada desde
`.env.example`, ejecutar desde la raíz del repositorio en su terminal Bash.

```sh
python3 scripts/audit/assignment-3.py --case all
```

El script crea sucursal, usuario, solicitudes, avisos y correos sintéticos y
muestra JSON de lo observado. Conserva esos datos. Para sincronizar la carrera
de concesiones toma un bloqueo temporal de ocho segundos sobre la tabla de
concesiones del entorno de pruebas. La autenticación usa la configuración de
ejemplo y la activación se recibe en Mailpit.

Franklin aprobó las tres correcciones y el upsert atómico con ADR 035.
Cada arreglo y su bitácora están registrados en commits separados. El PR 121
fue cerrado y sustituido por el enlace tipado del PR 122. Las cifras de 709,
742 y 751 corresponden a etapas anteriores a las 753 pruebas con que cerró
la Asignación 3.

## Revisión acumulada — Práctica 5

Las funcionalidades están integradas en develop. El 26 de noviembre de 2026
se verificó develop 7e53a79 (PR 115) en el Codespace autorizado:

- Docker construyó y arrancó Host, PostgreSQL, migrador, SeaweedFS, Mailpit y mailer.
- Suite Linux: 709 aprobadas, cero fallidas/omitidas; sin NU1900 en ese registro.
- Activación, recuperación, sesiones, roles, permisos y Billing probados contra Host.
- Documento descargado con el mismo SHA-256 después de recrear contenedores.
- SMTP hacia Mailpit y cinco intentos con fallo controlado; sexta pasada sin reenvío.
- Reportes Core/negocio, filtros, autorización, bandeja y preferencia comprobados.

Evidencia y comandos en [verificacion-docker-practica-5.md](docs/hitos/practica-5/verificacion-docker-practica-5.md).
La [revisión anterior](docs/hitos/practica-5/aceptacion-practica-5.md) conserva la matriz de requisitos
y sus comprobaciones PostgreSQL. No se leyó .env ni se ejecutó Python.
Para esta composición de prueba se usó la configuración de ejemplo versionada:

```powershell
docker compose --env-file .env.example up --build -d
```

El CLI emitió un aviso de GSSAPI ausente que no impidió la entrega a Mailpit.
No se verificó correo externo ni Kerberos. Faltan revisión final y autorización
de entrega; RF-NOT-06 mantiene la desviación ADR 023/024, sin excepción académica
registrada. No se creó el tag practica-5.

## Reportes del negocio — ADR 034

RF-REP-02/03/04/05. El contrato completo de parámetros, campos, cálculos y archivos
está en [business-report-contract.md](docs/hitos/practica-5/business-report-contract.md).
Todas las rutas GET /api/reports/business exigen Administrador.

| Ruta | Contenido |
|---|---|
| /sales | Ventas por jornada, semana lunes–domingo o mes calendario |
| /collections | Cobros de facturación por método, separados de abonos |
| /products | Unidades e importes históricos por nombre exacto |
| /exclusions | Anulaciones pendientes, efectivas y no entregados |
| /employees | Facturación por usuario y nombre histórico |
| /debts/pending | Deudas pendientes, por factura |
| /debts/settled | Deudas saldadas, por factura |
| /closings | Últimos cierres guardados y reaperturas informativas |
| /open-sales | Venta de jornadas actualmente abiertas |

from y to son obligatorios e inclusivos por fecha de jornada, excepto en
/open-sales. branchIds es repetible; omitir o seleccionar Todas incluye las
sucursales físicas. /sales exige grouping=Day, Week o Month. productNames
es repetible y exacto, admitido en ventas, productos y empleados.
Subconjunto de productos omite el bloque methods en JSON. Una factura con varios
productos se cuenta una vez en los totales. Históricos usan jornadas cerradas.
Abiertas tienen apartado independiente. Las etiquetas de sucursal usan directorio
actual; productos, empleados y datos de factura conservan sus valores emitidos.

Consultas comprobadas por HTTP:
GET /api/reports/business/sales?from=2026-11-24&to=2026-11-25&grouping=Day
GET /api/reports/business/closings?from=2026-11-24&to=2026-11-25&limit=1
GET /api/reports/business/open-sales

Deudas pendientes y saldadas son consultas independientes. Cierres y deudas
usan offset desde cero y limit predeterminado 50, máximo 100. Una página vacía
conserva los totales del filtro completo. La copia de una jornada reabierta se
identifica como Jornada reabierta y se excluye de closedTotals.

Cada respuesta se calcula en RepeatableRead de solo lectura. Las consultas de
Billing y anulaciones se incorporan por los participantes de la conexión común.
La siguiente página obtiene una lectura nueva. Se filtra y agrega en SQL y se
proyectan filas de la página; no se mantiene una tabla ni caché de reportes.
Los cálculos diarios alimentan agrupación semanal/mensual en backend.
Si falta el proveedor Billing, el reporte del negocio devuelve 404 controlado
y las funcionalidades del Core conservan su independencia.

Los resultados entre módulos no declaran reglas JSON. Reports construye las
páginas públicas sin los agregados internos BranchTotals y convierte las filas
que necesitan presentación: omisión de methods y etiqueta de jornada reabierta.
No se usa JsonIgnore para ocultar los totales internos. El contrato HTTP se mantiene.

Verificaciones originales del bloque de reportes, antes de la revisión acumulada:
dotnet test pirry-ledger.slnx --configuration Release --no-restore -v q
dotnet build Src/Host/PirryLedger.Host --no-restore -v q

Suite completa: 709 aprobadas, cero fallidas/omitidas. Build sin errores ni
advertencias. Pruebas cubren nueve rutas con 401/403, cifras y fechas, nombres,
métodos omitidos, páginas, reapertura y recuperación sin reescribir cierre.
Una mutación sumando el cierre reabierto fue detectada y se restauró la regla.

PostgreSQL real verificó agregaciones y todas las consultas con datos temporales.
Una segunda conexión confirmó cambios de factura y permiso mientras se leía:
la respuesta conservó sus cifras, la siguiente vio los cambios y un intento de
escritura dentro de la lectura fue rechazado. Datos temporales retirados.
En esa revisión no hubo envío ni Docker. La comprobación posterior del Codespace
está enlazada al inicio; queda revisión final.

## Reporte administrativo de solicitudes — ADR 033

RF-REP-01/03/04/05. GET /api/reports/permission-requests exige sesión de
Administrador. from y to son fechas obligatorias yyyy-MM-dd e incluyen ambos días
del calendario de la zona configurada. Filtra la fecha de solicitud y muestra el estado actual.
Una solicitud del 1 de noviembre aplicada después cuenta como Applied al volver
a consultar ese período. Cada solicitud se cuenta una sola vez.

Consulta comprobada por HTTP:
GET /api/reports/permission-requests?from=2026-11-01&to=2026-11-02

branchIds es opcional y permite repetir el parámetro para seleccionar varias
sucursales. Omitirlo selecciona todas. El identificador global Todas también
selecciona todas. Un UUID vacío o inexistente devuelve 400. Sin sesión devuelve
401; Estándar recibe 403. Fechas ausentes, mal formadas o invertidas devuelven
400. La última fecha admitida debe permitir calcular el inicio del día siguiente.

Respuesta con from, to, branches y counts. Cada sucursal tiene branchId,
branchName, isGlobal y counts. Cada counts incluye pending, approved, applied,
rejected y total, también con cero. Las sucursales seleccionadas sin solicitudes
se incluyen con cero. El grupo isGlobal corresponde a solicitudes administrativas
guardadas en Todas, contadas una vez. El counts general suma los grupos.
Los nombres de sucursal provienen del directorio actual de AccessControl.

Permissions agrupa por sucursal y estado en PostgreSQL después de filtrar rango
UTC y sucursales. Reports recibe agregados por Core.Contracts y compone el resultado.
El límite final SQL es exclusivo al inicio del día posterior. Reports tiene
Domain, Application, Infrastructure, Api y su propio proyecto de pruebas.
La implementación reutiliza dependencias existentes. No agrega tablas.

Verificación:
dotnet test pirry-ledger.slnx --configuration Release --no-restore -v q
dotnet build Src/Host/PirryLedger.Host --no-restore -v q

Pruebas cubren UTC/RD, extremos, ceros, estado único, sucursales, Todas,
rechazos sin consultar datos y autorización HTTP. Una mutación que omitía el
último día fue detectada y la regla se restauró. PostgreSQL real confirmó
GroupBy, rangos distintos, sucursales y estado actual con datos revertidos.
La enumeración de rutas incluye Reports y comprueba su declaración de acceso.
Los reportes del negocio están integrados; el estado de aceptación acumulada
se detalla al inicio y en docs/hitos/practica-5/aceptacion-practica-5.md.

## Sucursal obligatoria en solicitudes de permiso

RF-GP-01, RD-06 y RD-09. Cada solicitud conserva la sucursal al crearse.
Estándar requiere su sucursal física. Administrador registra Todas, incluido
un usuario ascendido que conserve una asignación física. El alcance se obtiene
del usuario autenticado en ambos caminos de creación. Ausencia de destinatario
activo, sucursal ausente, vacía o global para Estándar rechazan antes de guardar.
La fábrica exige Guid de sucursal y rechaza Guid.Empty.

RequirePermissionRequestBranch cambia branch_id a NOT NULL y agrega restricción
contra UUID vacío. La migración carece de valor predeterminado. Si existen datos
sin sucursal, deben corregirse con una atribución revisada antes de aplicarla.
El inventario del entorno configurado encontró cero solicitudes, cero nulas y cero
vacías. La migración se aplicó y PostgreSQL confirmó obligatoriedad sin default.

Las pruebas existentes ahora asignan sucursal física a sus Estándar y proporcionan
el directorio de identidad al gateway. Se conservan sus verificaciones originales.
Se agrega rechazo sin escritura para sucursal ausente/vacía/global y cobertura del
Administrador ascendido. ADR 030 documenta la corrección aprobada.

## Notificaciones de atraso y trabajador CLI — ADR 032

RF-NOT-03/08/09/12: Notifications detecta atrasos mediante contratos del Core;
Billing conserva las reglas y consulta exclusivamente sus datos. No hay envío
SMTP dentro de la facturación ni notificaciones push en esta entrega.

| Caso | Cuándo corresponde | Destinatarios y canales |
|---|---|---|
| Transferencia sin verificar | Ya superó su vencimiento UTC guardado, sigue en Registered y la factura no está anulada | Administradores activos: interno y correo según preferencia |
| Jornada sin cerrar | Sigue abierta al llegar su corte UTC guardado | Administradores activos: interno y correo según preferencia |

Incluye transferencias de ventas, pagos parciales al fiar y abonos de deudas.
Cada transferencia conserva el plazo que tenía al registrarse, aunque la factura
sea antigua. En el instante exacto del vencimiento todavía no se emite aviso.
Una solicitud de anulación pendiente permite el recordatorio. Las facturas
anuladas quedan excluidas. Cerrar o resolver pagos no depende del trabajador.
El bloqueo de emisión se valida al llegar el corte de la jornada.

OverdueNotificationRecord significa «control de aviso de atraso»: nueva tabla
not_overdue_notification_records, con id, event_key único y recorded_at_utc.
El modelo suma 22 tablas sin contar historial EF. No se agregan marcas a Billing,
FK entre módulos, paquetes, variables, auditoría ni historial de cierres.
La migración AddOverdueNotificationRecords se aplica con el mecanismo existente.

La clave estable tipo/origen se consume una sola vez, incluso sin Administradores
activos. Habilitar después una cuenta o correo no recupera ese evento. Persisten
además las restricciones únicas por evento/destinatario y correo/aviso. Repetir,
reiniciar o ejecutar simultáneamente no duplica avisos ni correos.

Cada ejecución confirma hasta 50 casos nuevos, ordenados por vencimiento.
Ya registrados, resueltos o fallidos no consumen el cupo. Las lecturas de
candidatos no están limitadas a 50 filas; el límite corresponde a generación.
Cada caso revalida el origen bajo su bloqueo de factura o sucursal y registra
control, avisos y correos en una transacción común. Un fallo revierte ese caso,
continúa con los demás y se informa en el resumen; podrá reintentarse después.
La lista de Administradores se consulta sin reutilizar seguimiento anterior.

Un solo trabajador CLI ejecuta revisión y luego cola SMTP. En Docker, mailer
repite --process-notifications y espera 30 segundos después de finalizar,
incluido el envío. No es un temporizador exacto cada 30 segundos: SMTP lento
retrasa la siguiente revisión. Esta espera también afecta activación y recuperación;
los avisos internos de operaciones normales siguen siendo inmediatos.

Con configuración de entorno y migraciones aplicadas, ejecutar una pasada:

```powershell
dotnet run --project Src/Host/PirryLedger.Host -- --notify-overdue
dotnet run --project Src/Host/PirryLedger.Host -- --process-notifications
dotnet run --project Src/Host/PirryLedger.Host -- --send-mail
```

--notify-overdue solo revisa y encola; --process-notifications revisa y después
envía hasta 50 correos; --send-mail conserva el envío sin revisar nuevos atrasos.
Los comandos terminan al completar una pasada; fuera de Docker, el operador debe
programar su ejecución. Si falla un caso, el combinado intenta igualmente SMTP
y termina con código 1; la cancelación de ejecución sí se propaga.

Antes de reclamar cada correo de atraso se comprueba su vigencia actual,
además de cuenta activa, rol y preferencia. Si se confirmó/rechazó el pago, se
anuló la factura o se cerró la jornada, Pending pasa a Cancelled sin consumir
intento. Aviso interno y control permanecen. Si falla comprobar la vigencia,
el correo sigue Pending y esa ejecución SMTP se interrumpe con error controlado;
no se interpreta el error como resolución. No se retira un correo ya aceptado.

Para provocar los eventos, registra una transferencia de venta o deuda y
déjala pendiente después de su vencimiento, o emite la primera factura de una
jornada y déjala abierta hasta su `issueDeadlineUtc`. Ejecuta la revisión y
consulta /api/notifications con cada Administrador y la cola administrativa.
Repetir la revisión conserva los mismos avisos. Resolver el origen antes de enviar
permite comprobar Cancelled sin intento. El límite temporal usa IClock UTC,
sin endpoint para alterar fechas del negocio.

Verificación de esta entrega:

```powershell
dotnet build Src/Host/PirryLedger.Host --no-restore -v q
dotnet test pirry-ledger.slnx --configuration Release --no-restore -v q
```

Build: 0 errores y una advertencia NU1900 por consulta de vulnerabilidades de
NuGet sin red. Suite completa: 659 aprobadas, 0 fallidas/omitidas. La mutación
temporal de «más de» a «desde 96 horas» produjo el fallo esperado en el límite;
se restauró y la suite pasó. Incluye cap, fallos aislados, vigencia SMTP y rechazo
sin cambios; los tests habituales no requieren base ni SMTP.
Otra mutación retiró las defensas de unicidad: repetir produjo dos eventos donde
se esperaba uno. Se restauraron ambas defensas y se repitió la suite de Notifications.

Comprobación separada en PostgreSQL real, con DI de producción y datos propios:
selección de venta/abono/parcial, exclusiones, bloqueos de factura y sucursal,
dos ejecuciones simultáneas sin duplicados, rollback y reintento individual,
y ausencia de entrega retroactiva. Se retiraron los datos temporales y no se
enviaron correos externos. Los tres comandos CLI se ejecutaron: revisión sin
casos existentes y fase SMTP bloqueada por otro enviador, sin tocar mensajes
existentes. En esa revisión Docker no estaba disponible. La ejecución posterior
en Codespace está enlazada al inicio; revisión final abierta.

## Cola de correos: cinco intentos y consulta — ADR 031

RF-NOT-09/10/11/12: el comando independiente procesa hasta 50 correos del lote,
con un intento por correo en cada ejecución. No agrega espera ni backoff; un
fallo conocido vuelve a Pending y el quinto termina en Failed. No hay reenvío
manual ni reintento de Failed, Sent, Cancelled o Uncertain.

| Estado persistido | Significado |
|---|---|
| Pending (0) | Espera otro intento, con menos de cinco realizados |
| Processing (1) | Se reclamó individualmente y aún no se guardó resultado |
| Sent (2) | SMTP confirmó aceptación; no garantiza lectura ni llegada al buzón |
| Cancelled (3) | Notificable retirado por preferencia o elegibilidad |
| Failed (4) | Se agotaron los cinco intentos conocidos |
| Uncertain (5) | No se pudo confirmar la entrega; no se reenvía automáticamente |

Solo trabaja un enviador. Una segunda ejecución termina con aviso de que ya hay
otro activo, sin reclamar mensajes. El bloqueo usa una transacción de coordinación
en conexión exclusiva, verificada antes de nuevos reclamos. No escribe datos de
negocio ni bloquea facturación, sucursales o avisos internos. La transacción se
mantiene durante el comando, incluido SMTP; no se agrega tabla ni configuración.
El bloqueo de sesión propuesto inicialmente falló en el entorno por reutilización
de sesiones; Franklin autorizó la adaptación y su prueba real está en la bitácora.

Al obtener el bloqueo, Processing dejados por ejecuciones interrumpidas pasan a
Uncertain. Cada resultado se guarda antes de continuar con el siguiente correo.
Si SMTP acepta pero guardar falla, el comando se interrumpe: la próxima ejecución
no vuelve a enviar ese Processing. Fallar al desconectar después de aceptación
no invalida Sent. Conexión/autenticación fallida o rechazo explícito permiten el
reintento limitado; perder la respuesta durante el envío produce Uncertain.
Si se pierde la conexión de coordinación, se aborta antes de nuevos reclamos.

La preferencia, cuenta activa y rol se revisan antes del intento. La cuenta se
consulta sin reutilizar entidades seguidas de envíos anteriores. Cancelar un
pendiente por inelegibilidad no consume intento. Activación/recuperación mantienen
su independencia de la preferencia, con el mismo límite y estados de entrega.

GET /api/notifications/email-queue requiere Administrador y sesión válida.
Estándar recibe 403; sin sesión, 401. No modifica la cola. Filtros opcionales:
status (nombre de estado), fromUtc/toUtc (fecha de creación UTC, inclusivas),
offset (desde cero) y limit (1–100, predeterminado 50). Fechas invertidas,
estado desconocido o paginación inválida producen 400. Respuesta con items y total.
Cada fila contiene id, recipient, subject, status, attempts, createdAtUtc,
sentAtUtc, lastAttemptAtUtc, statusChangedAtUtc y lastError seguro. No expone
cuerpos, enlaces/códigos de acceso, trazas ni respuestas SMTP crudas. Errores
históricos desconocidos se muestran como mensaje genérico.

Migración AddEmailQueueOutcomes: dos fechas UTC opcionales; no inventa fechas
históricas. Pendientes históricos con cinco o más intentos quedan Failed y no
se reclaman. Se conservan ordinales anteriores. Durante actualización no deben
coexistir enviadores antiguos que desconocen el bloqueo, límite y estado incierto.
No se agregan paquetes o variables. Recordatorios CLI implementados en ADR 032;
reportes implementados en ADR 033 y 034.

Verificación ejecutada:

```powershell
dotnet build pirry-ledger.slnx --no-restore -v q
dotnet test pirry-ledger.slnx --configuration Release --no-restore -v q
```

Build: 0 errores, una advertencia NU1900 por consulta de vulnerabilidades sin
acceso de red. Suite completa: 632 aprobadas, 0 fallidas/omitidas. Rojo inicial:
se esperaba Failed tras el quinto fallo y se obtuvo Pending; regla corregida.
Pruebas cubren límite, sexto intento rechazado, incertidumbre, exclusión, pérdida
de coordinación, rechazo sin cambios, autorización HTTP, filtros y errores seguros.

PostgreSQL: dos conexiones reales verificaron exclusión y liberación. Procesador
y repositorio reales en esquema temporal verificaron resultados, recuperación y
fallo al guardar aceptación, revirtiendo esquema y datos. SMTP de prueba local
verificó aceptación seguida de desconexión, rechazo explícito y pérdida de respuesta.
Sin entregas externas ni procesamiento de mensajes existentes. El comando real
--send-mail se verificó con bloqueo ocupado: terminó sin tomar mensajes.
Docker no se verificó en esa entrega; la comprobación posterior está enlazada al inicio.

## Eventos y preferencias de notificación — ADR 030

Solicitudes de permiso y operaciones de facturación publican avisos al guardar.
Solo reciben cuentas activas: significa habilitadas, aunque no tengan sesión
abierta. AccessControl entrega destinatarios por contrato; cada módulo conserva
sus propias tablas (RD-03). No se consulta ni modifica información de otro módulo.

| Evento | Destinatarios activos | Canales |
|---|---|---|
| Solicitud de permiso creada | Todos los Administradores | Interno y correo según preferencia |
| Permiso aprobado o rechazado | Solicitante, con motivo al rechazar | Interno |
| Transferencia registrada, venta o abono | Todos los Administradores | Interno |
| Transferencia de venta confirmada o rechazada | Emisor de la factura | Interno |
| Transferencia de abono confirmada o rechazada | Usuario que registró el abono | Interno, incluso si es Administrador |
| Factura dejada fiada o abono en efectivo | Todos los Administradores | Interno |
| Cada cierre de jornada | Todos los Administradores, indicando sucursal | Interno |

Una recuperación por transferencia produce el aviso de transferencia registrada.
Reabrir una jornada no produce aviso propio. Los recordatorios de más de cuatro
días y jornada vencida se procesan mediante el CLI del ADR 032 descrito arriba.

Cada Administrador consulta o cambia exclusivamente su preferencia:

| Método y ruta | Resultado |
|---|---|
| GET /api/notifications/email-preference | 200 con emailEnabled, inicialmente true |
| PUT /api/notifications/email-preference | Cuerpo obligatorio {"emailEnabled":false} o true; 204 |

Sin sesión: 401. Estándar: 403. Cuerpo sin emailEnabled o con null: 400 sin cambios.
No se acepta elegir otro destinatario. Desactivar cancela correos notificables
pendientes; reactivar afecta eventos nuevos. No afecta activación o recuperación.
Antes de SMTP se revalida cuenta activa, rol Administrador y preferencia; si ya
no corresponde, el correo queda Cancelled. No se retira un correo ya entregado.

La operación, aviso interno y correo en cola comparten una transacción PostgreSQL
explícita (ADR 029); SMTP corre aparte. La clave estable tipo/origen y el índice
único evento/destinatario evitan repetir avisos. Cada correo notificable referencia
un aviso con índice único. No existe tabla general de eventos; ADR 032 agrega
control específico de atrasos. Cada cierre válido
recibe identidad propia; solo se conserva el identificador del último cierre,
sin historial de revisiones. Las resoluciones de permisos leen el estado actual
bajo bloqueo de fila para impedir aprobaciones/rechazos simultáneos.

Migraciones AddNotificationDeliveryPolicy, AddPermissionRequestBranch y
AddBusinessDayClosingEvent: clave de evento, enlace de correo, preferencias,
sucursal conservada en solicitud y último identificador de cierre. No agregan
FK entre módulos ni reconstruyen datos históricos. Se aplican con el mecanismo
de migraciones existente; no hay variables ni paquetes nuevos.

El rechazo de una transferencia de venta exige ahora motivo:
`{"debtorName":"Luis Gomez","reason":"No se recibió la transferencia"}`.
El aviso identifica factura/pago y motivo; la autorización sigue siendo administrativa.

Verificación ejecutada:

```powershell
dotnet build pirry-ledger.slnx --no-restore -v q
dotnet test pirry-ledger.slnx --configuration Release --no-restore -v minimal
```

Build: 0 errores, una advertencia NU1900 por consulta de vulnerabilidades de NuGet
sin acceso de red. Suite: 612 aprobadas, 0 fallidas/omitidas. Incluye 19 casos de
publicación/política, cuatro de revalidación antes de SMTP, siete de eventos de
facturación, dos de selección activa, dos de solicitud/publicación atómicas y un
caso HTTP de preferencias con autorización real. Se comprobó en rojo que cambiar
la clave estable por una aleatoria duplica destinatarios (esperado 2, obtenido 4);
se restauró el código y la suite pasó.

Comprobación PostgreSQL separada con DI de producción y datos temporales:
publicación por permisos, ventas, abonos y cierres; preferencia/cancelación;
fallo de aviso revierte cobro/pagos; publicación concurrente sin duplicados;
resolución recarga estado y bloquea una segunda transacción. Datos propios
retirados o revertidos, sin ejecutar SMTP ni inspeccionar .env.

RF-NOT-06 conserva la desviación de negocio documentada en ADR 023/024:
el correo selectivo no equivale a cumplimiento universal ni excepción académica.
Cinco intentos, consulta administrativa y tratamiento incierto están implementados
como se describe arriba. ADR 032 completa los recordatorios temporales.

## Bandeja propia de notificaciones — RF-NOT-04, RF-NOT-05

Administrador y Estándar consultan exclusivamente sus avisos con sesión válida.
El destinatario se obtiene de la sesión; no se acepta un usuario desde la petición.

| Método y ruta | Comportamiento |
|---|---|
| GET /api/notifications | Avisos propios, más recientes primero; consultar no marca como visto |
| POST /api/notifications/{id}/read | Marca un aviso propio; devuelve 204 |
| POST /api/notifications/read-all | Marca los propios pendientes; devuelve 200 con marked |

Cada aviso devuelve id, subject, body, createdAtUtc y readAtUtc. Fecha de lectura
nula significa sin ver. Repetir el marcado conserva la primera fecha y no vuelve
a contar el aviso en marcado general. Aviso ajeno o inexistente responde 404 sin
modificar datos; sin sesión responde 401. No hay eliminación de avisos.

Migración AddInternalNotifications: tabla not_notifications con destinatario,
contenido y fechas UTC, e índice de consulta por usuario/fecha. No añade FK hacia
tablas de otros módulos. La cola SMTP existente permanece independiente.

```powershell
dotnet test Tests/PirryLedger.Core.Notifications.Tests/PirryLedger.Core.Notifications.Tests.csproj --no-restore --filter FullyQualifiedName~PruebasDeBandejaDeNotificaciones -v q
dotnet test Tests/PirryLedger.Business.Tests/PirryLedger.Business.Tests.csproj --no-restore --filter FullyQualifiedName~PruebasDeBandejaPorHttp -v q
```

Resultados: seis pruebas de bandeja y dos HTTP, con ambos roles y filtro real.
PostgreSQL verificado aparte: consulta sin lectura automática, marcado individual
y general por propietario, fecha inicial conservada desde contexto nuevo y aviso
ajeno intacto. Solo se retiraron los avisos temporales propios de la comprobación.

Los productores, destinatarios activos y preferencias se conectan mediante el
centro descrito arriba. La consulta mantiene lectura explícita y propiedad.

## Coordinación transaccional entre módulos — ADR 029

IApplicationTransaction permite ejecutar escrituras de varios módulos en una
sola transacción PostgreSQL. Cada módulo incorpora exclusivamente su propio
contexto mediante IModuleTransactionParticipant; conserva sus entidades y tablas.
La conexión compartida vive durante el ámbito de DI y no es propiedad de los
contextos individuales. Las llamadas anidadas comparten la transacción exterior.
Un fallo anidado obliga a revertir aunque el llamador capture la excepción.

El centro conecta eventos de negocio y adapta jornadas, abonos y permisos para
participar en esta transacción. SMTP conserva su proceso independiente. El
coordinador no requiere variables nuevas; las migraciones del centro se listan arriba.

Verificación sin PostgreSQL ni SMTP:

```powershell
dotnet test Tests/PirryLedger.Core.Notifications.Tests/PirryLedger.Core.Notifications.Tests.csproj --no-restore --filter FullyQualifiedName~PruebasDeTransaccionEntreModulos -v q
```

Resultado: cuatro pruebas aprobadas de conexión/transacción compartidas,
reversión y anidamiento. Verificación PostgreSQL separada con datos temporales:
fallo revierte escrituras de Billing y Permisos y descarta seguimiento;
la siguiente operación confirma ambos módulos. Datos propios retirados al terminar.

## Recuperación de delivery y ajustes de ventas — ADR 028

El Estándar emisor recupera una factura no entregada con
`POST /api/billing/invoices/{id}/recover`. Cuerpo de ejemplo:

```json
{"payments":[{"method":"Cash","amount":500}]}
```

Usa los mismos campos de pago que el cobro ordinario: Cash o Transfer; delivery
no admite receivedAmount ni cambio. Devuelve InvoiceResponse con 200. Efectivo
que cubre el total pasa a Paid; transferencia a PendingVerification y requiere
confirmación administrativa por la ruta existente de transferencias.

Sin sesión responde 401; Administrador 403; compañero u otra sucursal 404.
Solo se recupera NotDelivered: otra situación o repetir recuperación devuelve
400 sin agregar pagos. `/collect` rechaza la recuperación; es una acción distinta.
Se toman usuario y fecha del servidor, sin aceptar identidad del cuerpo.

Conserva factura, líneas, precios, emisión y jornada originales. Puede recuperarse
después del cierre sin abrir/reabrir caja. La jornada conserva su cierre guardado;
la venta recuperada corresponde a la jornada original para cálculos posteriores.

InvoiceSalesCalculation centraliza cifras de facturación usadas al cerrar.
Solicitar anulación excluye venta y efectivo, aprobar mantiene exclusión como
anulado y rechazar reincorpora a la jornada original. No entregado también queda
excluido hasta recuperarse. Las cifras separan transferencias confirmadas y
pendientes, fiado y exclusiones; abonos de deuda permanecen fuera del cierre.
Los eventos se conectan en el centro; reportes integrados en ADR 033 y 034.

Pruebas reproducibles sin PostgreSQL ni SMTP:

```powershell
dotnet test Tests/PirryLedger.Business.Tests/PirryLedger.Business.Tests.csproj --no-restore --filter "FullyQualifiedName~Recuperacion|FullyQualifiedName~AjustesDeVentas" -v q
dotnet test Tests/PirryLedger.Integration.Tests/PirryLedger.Integration.Tests.csproj --no-restore -v q
```

Incluyen ruta exclusiva, permisos reales, conservación de cierre, transferencia
verificada y exclusión/reincorporación mediante solicitudes reales de Permisos.
No requiere migración, paquete ni variable nuevos. Cancelled sigue terminal;
NotDelivered ahora tiene las dos salidas explícitas de recuperación.

## Deudas y abonos por sucursal — RF-NEG-06, RD-06

Estándar consulta y abona cualquier deuda de su sucursal, incluida la de otro
emisor y jornadas anteriores. No se agrupa por nombre. Conserva deudas saldadas.
No requiere caja abierta, no abre jornada y no suma abonos al cierre de ventas.
Administrador conserva alcance global. Facturas ordinarias siguen privadas por emisor.

| Método y ruta | Uso |
|---|---|
| GET /api/billing/debts | Resúmenes; Administrador puede filtrar branchId, Estándar solo su sucursal |
| GET /api/billing/debts/{id} | Saldo, pendiente de transferencia o deuda saldada; sin historial |
| POST /api/billing/invoices/{id}/payments | Abona a factura seleccionada; cuerpo con amount y method obligatorio: Cash o Transfer |
| GET /api/admin/debts/{id}/payments | Historial completo, incluidos rechazados y fecha de pago completo |
| POST /api/admin/debts/{id}/payments/{paymentId}/confirm | Administrador confirma transferencia seleccionada |
| POST /api/admin/debts/{id}/payments/{paymentId}/reject | Administrador rechaza; cuerpo con reason obligatorio |

El registro devuelve DebtSummary, no la factura completa del contrato anterior.
Un importe cero, negativo, con decimales inválidos o mayor al saldo se rechaza
completo. Efectivo reduce saldo inmediatamente. Transferencia deja saldo intacto
y hasPendingTransfer=true: se bloquea otro abono solo en esa factura hasta
confirmación/rechazo. También aplica cuando registra un Administrador; puede
confirmar el mismo. Si se rechaza, vuelve a permitir abonos y conserva motivo.
Anulación pendiente impide nuevos abonos.

Al completar saldo se pasa a Paid; en transferencia ocurre solo al confirmar.
paidAtUtc del historial usa fecha de registro del pago final, no confirmación.
El Estándar no recibe historial de pagos de deuda, fechas ni rechazados: ni en
la vista operativa ni dentro de sus respuestas ordinarias de factura. La fecha
de emisión sí identifica la factura; transferencia pendiente se indica sin historial.
Historial y resolución administrativa rechazan al Estándar con 403. Otra
sucursal no se consulta ni abona por ID. Todas las rutas requieren sesión.

Migración AddVerifiedDebtPayments agrega motivo y fecha/usuario de resolución,
e índice de abono por transferencia pendiente. No altera métodos de pagos históricos.

Pruebas sin PostgreSQL ni SMTP:

```powershell
dotnet test Tests/PirryLedger.Business.Tests/PirryLedger.Business.Tests.csproj --no-restore --filter FullyQualifiedName~PruebasDeAbonosPorTransferencia -v q
dotnet test Tests/PirryLedger.Business.Tests/PirryLedger.Business.Tests.csproj --no-restore --filter FullyQualifiedName~PruebasDeDeudasPorHttp -v q
```

Las pruebas HTTP usan consultas EF reales en memoria y sustituyen únicamente
el bloqueo PostgreSQL; la concurrencia física se verifica aparte. Se cubren
compañeros, sucursales, pagos pendientes, rechazo sin motivo, historial oculto,
deuda saldada, pagos con caja cerrada y confirmación por el propio Administrador.
Los avisos de abonos y los recordatorios temporales están conectados (ADR 030/032).

## Jornadas por sucursal — RD-04, RD-06, RD-09, RD-11

La primera factura abre la jornada de su sucursal en la fecha de la zona
configurada. Las ventas de madrugada conservan esa fecha. Al abrir se guarda
también el corte UTC, calculado a la hora local configurada del día siguiente.
Una jornada abierta que alcanza su corte bloquea emitir con `409` y
`code: ClosingRequired`.
Se pueden seguir resolviendo pendientes y cerrar. No se cierra automáticamente.
La reapertura conserva ese mismo corte. La migración calcula el de cada jornada
existente a partir de su fecha guardada, usando la regla original de Santo
Domingo a las 16:00 del día siguiente. Los cambios de zona u hora se aplican
cuando se abren jornadas nuevas.

| Método y ruta | Resultado |
|---|---|
| GET /api/billing/branches/{branchId}/business-days/current | Última jornada y cierre guardado, o null si no existe |
| POST /api/billing/branches/{branchId}/business-days/{id}/close | Cierra y devuelve último resumen; 409 con facturas/emisores inconclusos |
| POST /api/billing/branches/{branchId}/business-days/{id}/reopen | Reabre explícitamente antes del límite, sin jornada posterior |

Todas exigen sesión. Estándar solo opera su sucursal; Administrador selecciona
sucursal. Cierre revisa todos los emisores, sin ampliar acceso a facturas ajenas.
El aviso de pendientes incluye invoiceId, issuerId e issuerName, sin ítems/pagos.
Nombre del emisor se conserva desde sesión al emitir.

Emitir cuando la última cerrada aún puede reabrirse devuelve `409` con
`code: ReopenRequired`. El cliente debe consultar la jornada y solicitar
reapertura; no ocurre automáticamente. Después del límite abre una nueva.

El cierre guarda vendido, efectivo de ventas, transferencias confirmadas y
pendientes, fiado de esas ventas y exclusiones por anulación pendiente/aprobada
y no entrega. No suma abonos de deuda. Cambios posteriores no reescriben cierre.
Reabrir conserva cierre y fecha, con isReopened; nuevo cierre reemplaza anterior.
No se mantiene historial de cierres (auditoría futura).

Migración `AddBranchBusinessDays`: tabla de jornadas, último resumen, relación
interna de factura y nombre histórico del emisor. Exige tabla de facturas vacía;
no reconstruye jornadas anteriores. Sin paquetes o variables nuevos.

Pruebas sin PostgreSQL ni SMTP, con reloj falso y persistencia/dobles en memoria:

```powershell
dotnet test Tests/PirryLedger.Business.Tests/PirryLedger.Business.Tests.csproj --no-restore --filter FullyQualifiedName~Jornada -v q
```

Incluyen límite exacto, madrugada, reapertura, pendientes de compañero,
rechazo de otra sucursal, exclusión de abonos y anulación pendiente, y cierre
inmutable tras anular una venta. La prueba HTTP emite, intenta cierre ajeno,
recibe pendientes, cobra, cierra y reabre usando las rutas/filtro reales.
Notificaciones, recordatorios CLI y reportes están integrados. Sus contratos
actuales se describen en las secciones de ADR 030 a 034 al inicio del README.

## Propiedad de facturas por emisor — RF-NEG-06

Cada factura nueva conserva `issuedByUserId` obtenido de la sesión. En las
rutas ordinarias de facturas, un Estándar solo lista y opera las suyas de su
sucursal. Consultar o intentar modificar una ajena devuelve `404`, aunque sea
de un compañero de la misma sucursal. Administrador conserva alcance global.
Un Estándar ya asignado no puede trasladarse a otra sucursal.

La migración `AddInvoiceIssuer` exige que no haya facturas históricas sin
emisor; rechaza migrar si existen. No asigna identidades ficticias. La base
de trabajo se limpió antes, preservando usuarios y acceso.

Verificación automatizada sin PostgreSQL ni SMTP:

```powershell
dotnet test Tests/PirryLedger.Business.Tests/PirryLedger.Business.Tests.csproj --no-restore --filter FullyQualifiedName~PruebasDePropiedad -v q
dotnet test Tests/PirryLedger.Core.AccessControl.Tests/PirryLedger.Core.AccessControl.Tests.csproj --no-restore --filter FullyQualifiedName~PruebasDeSucursales -v q
```

La prueba HTTP emite con sesión de Ana y campos falsificados en el cuerpo;
verifica el emisor real y la sucursal de sesión. Juan, de esa misma sucursal,
no obtiene la factura ni puede concluirla; estado y pagos quedan intactos.
La consulta administrativa de todos los emisores también tiene prueba.
Las consultas específicas de deudas y abonos compartidos por sucursal ya están
descritas al inicio; no conceden acceso a reportes ni historial al Estándar.

## Estado implementado — Práctica 5

La anulación automática, las notificaciones, la cola con cinco intentos,
las jornadas por sucursal, los abonos y los reportes están implementados.
Sus contratos y reglas actuales se describen al inicio del README. La evidencia
de aceptación histórica corresponde a los SHA identificados en cada revisión.

- [Alcance](docs/current-iteration.md).
- [Reglas aprobadas](docs/hitos/practica-5/reglas-operativas-practica-5.md).
- [Criterios previos al desarrollo](docs/hitos/practica-5/criterios-notificaciones-reportes.md).
- [Ramas, archivos y verificaciones](docs/hitos/practica-5/plan-ejecucion-practica-5.md).

El correo selectivo tiene desviaciones expresas de RF-NOT-06 (ADR 023 y 024).
Se ejecutó la limpieza de datos operativos preservando usuarios, sucursales,
sesiones y códigos. Se retiraron las imágenes referidas; quedan objetos externos
sin registro pendientes de revisión. La evidencia y límites están en
[limpieza de datos](docs/hitos/practica-5/limpieza-datos-practica-5.md). No se aplicaron nuevas migraciones.

ERP para un negocio de comida rápida. Práctica 4 — El proyecto en un contenedor, el Manejador de documentos y una API externa.

En este punto el repositorio tiene la cola de email con su persistencia y un
comando para enviar lo pendiente. La API expone el alta de usuarios por el
Administrador con activación por correo, el inicio de sesión con su tabla de
sesiones, la recuperación de contraseña con aprobación del Administrador, la
administración de usuarios, la gestión de solicitudes de permiso, el módulo de
negocio con la máquina de estados de `Invoice` y el Manejador de documentos.
Todo el proyecto levanta con un solo comando de Docker, y los documentos se
guardan en SeaweedFS, la API externa, con su clave fuera del repositorio.

La administración de usuarios y facturas está ligada a sucursales. El
Administrador trabaja con alcance global mediante la sucursal especial
`Todas`; cada usuario Estándar pertenece a una sucursal física y solo puede
consultar u operar facturas de ella. Al emitir una factura se conserva el
nombre y la dirección de la sucursal como información histórica.

Este README está ordenado como se usa:

| # | Sección | Para qué |
|---|---|---|
| 1 | [Cómo correr el proyecto](#1-cómo-correr-el-proyecto) | De cero a la API levantada y verificada. |
| 2 | [Qué es y cómo está hecho](#2-qué-es-y-cómo-está-hecho) | Arquitectura, estructura y decisiones. |
| 3 | [Cómo probar cada criterio de aceptación](#3-cómo-probar-cada-criterio-de-aceptación) | Las pruebas, una por requisito. |
| 4 | [Referencia](#4-referencia) | Endpoints, base de datos y alcance. |

---

## Anulación automática de facturas al aprobar la solicitud

Para una factura pagada o en deuda, el estándar solicita la anulación con
`POST /api/billing/invoices/{id}/cancel`. El administrador aprueba la solicitud
con `POST /api/permissions/requests/{id}/approve`. Si recibe `204`, puede
consultar `GET /api/billing/invoices/{id}` y ver `state: Cancelled`. La solicitud
queda en `Applied`. Si la factura no se puede anular, la aprobación se rechaza
y la solicitud sigue pendiente. Las concesiones emitidas antes del cambio
se pueden consumir con la operación de anulación existente.


## 1. Cómo correr el proyecto

Todos los comandos están escritos para PowerShell en Windows. Sigue los pasos
en orden solo la primera vez; después, los pasos 5 a 8 son los que se repiten.

### Contenedor (Docker)

La forma recomendada: **no hace falta instalar nada salvo Docker**. Sirve igual
en Linux (incluido un GitHub Codespace) y en Windows.

1. Clona el repositorio y entra en él.
2. Copia el archivo de ejemplo:

   ```bash
   cp .env.example .env
   ```

   En PowerShell: `Copy-Item .env.example .env`

   Para probar activación y recuperación por correo, completa el usuario y la
   contraseña de prueba de [Mailpit](#leer-el-correo-pendiente).

3. Arranca todo con un solo comando:

   ```bash
   docker compose up --build
   ```

4. La aplicación responde en **<http://localhost:8090>**. En un Codespace, el
   puerto 8090 se reenvía solo y la misma dirección funciona en tu navegador.

   Para comprobar que está viva:

   ```bash
   curl -i http://localhost:8090/api/documents
   ```

   Debe responder `401` con `Sesion no valida.`: la ruta existe y exige sesión.

5. Para detener el proyecto:

   ```bash
   docker compose down
   ```

   Sin `-v`, los datos se conservan (los volúmenes `pirry-ledger-documents` y
   `pirry-ledger-db-data`). Con `docker compose down -v` se borra todo.

Qué levanta la composición y por qué:

| Servicio | Para qué |
|---|---|
| `db` | PostgreSQL 17. Solo visible dentro de la composición. |
| `seaweedfs` | La API externa: guarda los bytes de los documentos (ADR 017). Solo visible dentro. |
| `migrate` | Aplica el esquema con `--migrate` y termina; la API espera a que salga bien (ADR 018). |
| `app` | La API. Es el **único** servicio con puerto publicado (`8090`). |
| `mailer` | Ejecuta `--process-notifications` en bucle: revisa atrasos, envía correo y espera 30 s tras finalizar (ADR 032). |
| `mailpit` | La bandeja de correo de la composición. Sin puerto publicado (ADR 019). |

> **El bucle del enviador va en el `entrypoint`, no en el `command`.** La imagen
> ya trae `ENTRYPOINT ["dotnet", "PirryLedger.Host.dll"]`, y en Compose `command`
> no reemplaza al entrypoint: se le **agrega** como argumento. Con
> `command: ["sh","-c","while true; ..."]` el contenedor arrancaba la API en vez
> del enviador y no se enviaba ningún correo. Por eso el `mailer` usa
> `entrypoint: ["/bin/sh","-c"]` con el bucle en el `command`, y `migrate` usa
> `command: ["--migrate"]`. Está en el ADR 019.

El correo no se publica: se lee desde dentro de la red con el comando que
explica la sección [API externa](#api-externa-seaweedfs).

> El archivo `.env` no se versiona (RD-10). Este README nunca muestra su
> contenido; todos los nombres de variables están en `.env.example`.

Los pasos que siguen (Requisitos, Pasos 1 a 8) son el camino **sin** contenedor,
para trabajar en el código con la base local.

### Requisitos

- .NET SDK `10.0.400` (o una versión posterior de la misma banda, que
  `global.json` admite con `rollForward: latestFeature`). Aquí está instalada la
  `10.0.403` y `dotnet --version` la muestra.
- PostgreSQL 18, con una base `pirry_ledger` y un role que sea dueño de ella.
- Git.
- La herramienta global `dotnet-ef` `10.0.12`, solo para aplicar las
  migraciones.

Entity Framework Core en este proyecto necesita **dos piezas distintas**, que
no se reemplazan entre sí:

- **La herramienta global `dotnet-ef`** es el ejecutable `dotnet ef` que
  invoca el paso 5. Vive en tu perfil de usuario (`%USERPROFILE%\.dotnet\tools`)
  y se instala una sola vez por máquina. El repositorio fija su versión en
  `10.0.12` para que todas las copias del proyecto se comporten igual.
- **El paquete `Microsoft.EntityFrameworkCore.Design`** (`10.0.4` en este
  repositorio) lo referencian los proyectos de infraestructura para que
  `dotnet ef` pueda crear y ejecutar el `DbContext` de cada módulo. Lo baja
  `dotnet restore` desde los `.csproj`; **no se instala a mano** y la versión
  la Controla el repositorio, no la herramienta global.

Las versiones no coinciden a propósito: la herramienta global corre como
proceso aparte y el paquete se compila dentro de la aplicación. Mientras
`dotnet ef --version` responda `10.0.12`, el binario y el paquete son
compatibles aunque los números no sean iguales. Si quieres ver qué versión
del paquete está usando el proyecto, abre cualquiera de los dos
`.csproj` de infraestructura: `PirryLedger.Core.AccessControl.Infrastructure`
y `PirryLedger.Core.Notifications.Infrastructure`.

El Host además usa el paquete `DotNetEnv` para leer el archivo `.env` del paso
4. Tampoco hay que instalarlo a mano: `dotnet restore` (y el propio
`dotnet run`) lo baja desde `PirryLedger.Host.csproj`.

### Paso 1: instalar las herramientas

Instala .NET SDK `10.0.400` o superior, PostgreSQL 18 y Git. Después instala la herramienta
de Entity Framework una sola vez por usuario de Windows:

```powershell
dotnet tool install --global dotnet-ef --version 10.0.12
dotnet --version
dotnet ef --version
```

Debes obtener una versión `10.0.4xx` (aquí `10.0.403`) y Entity Framework `10.0.12`. Si `dotnet ef` ya
responde `10.0.12`, no vuelvas a ejecutar `dotnet tool install`; ejecuta solo
las comprobaciones de versión. Los paquetes `Design` y `DotNetEnv` ya están
declarados en los `.csproj` correspondientes; no ejecutes ningún otro
comando de instalación para ellos.

### Paso 2: clonar el repositorio

```powershell
git clone https://github.com/franklinpeguerodev/pirry-ledger.git
Set-Location pirry-ledger
git checkout develop
```

`develop` es la rama donde vive el trabajo: `main` queda detrás y solo se
actualiza cuando se integra. Para una entrega concreta, comprueba el tag
(`git tag`) y haz `git checkout practica-1` si es lo que pide la entrega.

### Paso 3: preparar PostgreSQL

Crea una base llamada `pirry_ledger` y un role que sea dueño de ella solo la
primera vez. PostgreSQL debe estar iniciado y accesible desde la máquina. No
guardes la contraseña en el repositorio: se usará mediante
`ConnectionStrings__PirryLedger`.

Conéctate primero con una cuenta que pueda crear rolees y bases de datos. En
`psql`, ejecuta:

```sql
CREATE roleE <usuario> WITH LOGIN PASSWORD '<contraseña>';
CREATE DATABASE pirry_ledger OWNER <usuario>;
```

Reemplaza `<usuario>` y `<contraseña>` por valores de tu entorno. Si el role o
la base ya existen, no ejecutes esas dos sentencias otra vez: produce un error
de objeto duplicado. En PostgreSQL, los nombres sin comillas se guardan en
minúsculas; por eso conviene usar un usuario como `pirry_ledger_app`.

Desde PowerShell puedes abrir `psql` así, si está disponible en el `PATH`:

```powershell
psql -U postgres -h 127.0.0.1 -d postgres
```

Cuando `psql` solicite la contraseña, escribe la del administrador de
PostgreSQL. Después de ejecutar el SQL, sal con `\q`.

### Paso 4: definir las variables de entorno

La aplicación lee todo de variables de entorno (RD-10). **Ninguna va en el
repositorio**: esta tabla es el nombre de cada una y para qué sirve; nunca
contiene valores reales.

| Variable | Para qué sirve |
|---|---|
| `ConnectionStrings__PirryLedger` | **Obligatoria.** Cadena de conexión a PostgreSQL: host, puerto, base de datos, usuario y contraseña. |
| `PIRRY_LEDGER_PUBLIC_BASE_URL` | **Obligatoria.** Dirección pública para construir los enlaces de activación. Admite HTTP y HTTPS. |
| `PORT` | **Obligatoria.** Puerto HTTP de Kestrel, entre 1 y 65535. Agrega `PORT=8090` a tu `.env` local existente. |
| `PIRRY_LEDGER_SMTP_HOST` | Servidor SMTP saliente, por ejemplo `smtp.gmail.com`. |
| `PIRRY_LEDGER_SMTP_PORT` | Puerto SMTP. Con `StartTls` suele ser `587`. |
| `PIRRY_LEDGER_SMTP_SECURITY` | Cómo se cifra el transporte: `StartTls`, `Ssl` o `Ninguno`. |
| `PIRRY_LEDGER_SMTP_USER` | Cuenta con la que se autentica el envío. |
| `PIRRY_LEDGER_SMTP_PASSWORD` | Contraseña de aplicación de esa cuenta. Nunca la contraseña de la cuenta. |
| `PIRRY_LEDGER_SMTP_FROM` | Dirección de email que aparece como remitente. |
| `PIRRY_LEDGER_FIRST_ADMIN_EMAIL` | email del primer Administrador. Ver [El primer Administrador](#el-primer-administrador). |
| `PIRRY_LEDGER_FIRST_ADMIN_PASSWORD` | Contraseña del primer Administrador. Cumple la política de RF-CA-14. |
| `PIRRY_LEDGER_FIRST_ADMIN_NAME` | Nombre que se muestra, de hasta 150 caracteres. Es obligatorio al configurar la cuenta inicial. |
| `PIRRY_LEDGER_R2_ACCOUNT_ID` | **Obligatoria.** Identificador de la cuenta de Cloudflare del bucket de imágenes. |
| `PIRRY_LEDGER_R2_ACCESS_KEY_ID` | **Obligatoria.** Clave de acceso del token de API de R2. |
| `PIRRY_LEDGER_R2_SECRET_ACCESS_KEY` | **Obligatoria.** Secreto del token de API de R2. |
| `PIRRY_LEDGER_R2_BUCKET` | **Obligatoria.** Nombre del bucket privado donde viven las imágenes. |
| `PIRRY_LEDGER_R2_ENDPOINT` | **Obligatoria.** Endpoint de R2, por ejemplo `https://<cuenta>.r2.cloudflarestorage.com`. |
| `PIRRY_LEDGER_IMAGE_SIGNATURE_MINUTES` | **Obligatoria.** Minutos que dura la firma de descarga. |
| `PIRRY_LEDGER_IMAGE_MAX_BYTES` | **Obligatoria.** Bytes máximos de una imagen. |
| `PIRRY_LEDGER_SESSION_HOURS` | **Obligatoria.** Horas de vigencia absoluta de una sesión. La plantilla indica 8. |
| `PIRRY_LEDGER_ACTIVATION_TOKEN_HOURS` | **Obligatoria.** Horas de vigencia del enlace de activación de un alta o reenvío. La plantilla indica 24. |
| `PIRRY_LEDGER_RECOVERY_CODE_HOURS` | **Obligatoria.** Horas de vigencia del código de recuperación. Este plazo también se muestra en el correo. La plantilla indica 4. |
| `PIRRY_LEDGER_AUTH_EMAIL_MAX_REQUESTS` | **Obligatoria.** Cupo por IP de recuperación y reenvío de activación. Cada ruta tiene su contador. La plantilla indica 5. |
| `PIRRY_LEDGER_AUTH_EMAIL_WINDOW_MINUTES` | **Obligatoria.** Ventana fija en minutos para recuperación y reenvío. La plantilla indica 10. |
| `PIRRY_LEDGER_IMAGE_SYNC_MAX_REQUESTS` | **Obligatoria.** Cupo por IP de la sincronización de imágenes. La plantilla indica 20. |
| `PIRRY_LEDGER_IMAGE_SYNC_WINDOW_MINUTES` | **Obligatoria.** Ventana fija en minutos para sincronizar imágenes. La plantilla indica 10. |
| `PIRRY_LEDGER_BUSINESS_TIME_ZONE` | **Obligatoria.** Zona horaria IANA para jornadas nuevas y fechas del reporte de permisos. La plantilla indica `America/Santo_Domingo`. |
| `PIRRY_LEDGER_BUSINESS_DAY_CUTOFF_LOCAL` | **Obligatoria.** Hora local de corte del día siguiente en formato de 24 horas `HH:mm`. La plantilla indica `16:00`. |
| `PIRRY_LEDGER_TRANSFER_OVERDUE_DAYS` | **Obligatoria.** Días enteros positivos de 24 horas para verificar una transferencia nueva de venta o abono. La plantilla indica 4. |

La conexión, la URL pública, el puerto interno, las siete claves de imágenes
y el tamaño máximo de documento son obligatorios para la API. Ante un dato
ausente o inválido, el mensaje de arranque indica qué función debes revisar.
Antes de actualizar una instalación existente, añade las tres vigencias a tu
`.env`. Cada valor debe ser un número entero positivo que permita calcular
una fecha de vencimiento válida. El Host aplica los cambios al arrancar con
la nueva configuración. Las credenciales ya emitidas conservan su fecha de
vencimiento. Con Compose, los cambios se cargan al recrear la API, por ejemplo
con `docker compose up -d --no-deps --force-recreate app` en una composición en marcha.

Para entregar correo, completa los seis ajustes SMTP. Si el grupo está incompleto
o es inválido, la aplicación sigue encolando y el trabajador indica que el envío
está deshabilitado. Para omitir la creación del primer
administrador, deja vacío el grupo completo. Si eliges crear la cuenta inicial,
completa los tres campos antes de arrancar (ADR 002).

#### Qué configuración usa cada proceso

| Proceso o módulo | Qué lee en la versión actual |
|---|---|
| Host ejecutado directamente | Lee `ConnectionStrings__PirryLedger`, `PORT`, la URL pública y las claves de las integraciones que registra al arrancar. |
| Docker Compose | Usa `POSTGRES_USER`, `POSTGRES_PASSWORD` y `POSTGRES_DB` para inicializar PostgreSQL y armar la conexión de la API, el migrador y el trabajador. Publica `PIRRY_LEDGER_HTTP_PUBLISHED_PORT` y reenvía al puerto que define `PORT`. La plantilla propone 8090 para ambos. |
| Administración de usuarios | El Host usa el grupo `PIRRY_LEDGER_FIRST_ADMIN_*` al arrancar para crear el primer administrador si corresponde. |
| Correo saliente | El trabajador usa el grupo `PIRRY_LEDGER_SMTP_*` para entregar correos. Las operaciones de la API los ponen en cola. |
| Billing | El Host aplica `PIRRY_LEDGER_IMAGE_SYNC_MAX_REQUESTS` y `PIRRY_LEDGER_IMAGE_SYNC_WINDOW_MINUTES` a la ruta de sincronización. |
| Files · Imágenes | Recibe los ajustes de R2 (`PIRRY_LEDGER_R2_*`), de tamaño (`PIRRY_LEDGER_IMAGE_MAX_BYTES`) y de vigencia de la firma (`PIRRY_LEDGER_IMAGE_SIGNATURE_MINUTES`). El Host los exige al arrancar. |
| Files · Documentos | Recibe el grupo `PIRRY_LEDGER_STORAGE_*` y el límite obligatorio `PIRRY_LEDGER_DOCUMENT_MAX_BYTES`. Las operaciones que necesitan SeaweedFS responden `503` cuando falta la configuración del almacenamiento. |
| Calendario | Billing guarda `business_date` e `issue_deadline_utc` al abrir la jornada. Avisos, emisión y reapertura usan ese corte. Reports interpreta los filtros de permisos con la zona vigente. |
| Transferencias | Billing guarda `verification_due_at_utc` desde el registro de cada transferencia. El trabajador usa ese vencimiento para seleccionar y revalidar los avisos. |

El [plan de configuración](docs/hitos/configuracion/plan-configuracion-entorno.md) registra los cambios aprobados para los siguientes PR. Esta sección describe el comportamiento vigente.

Para actualizar una instalación, agrega `PIRRY_LEDGER_DOCUMENT_MAX_BYTES`
a la configuración antes de arrancar la API. Usa un entero entre 1 y
2147483591 bytes. En Compose, define también
`PIRRY_LEDGER_HTTP_PUBLISHED_PORT` y, si usas SeaweedFS, el endpoint
`PIRRY_LEDGER_STORAGE_ENDPOINT`. Si cambias el puerto publicado, comprueba
que la URL pública siga siendo alcanzable y recrea el contenedor de la API.
Para ejecución directa, el endpoint de documentos debe ser alcanzable desde el Host.

Antes de arrancar una instalación existente con el calendario configurable,
agrega las dos claves obligatorias del calendario a su configuración. Si la
zona omite la hora de corte, se usa el primer minuto local válido posterior.
Si la repite, se usa su primera ocurrencia. El reporte de permisos incluye ambas
fechas del filtro, desde la medianoche local inicial hasta la siguiente
medianoche local después del último día, excluida. Los reportes de facturación
agrupan por la fecha guardada de cada jornada.

Business.Application calcula el corte UTC para la apertura y Reports.Application
convierte a UTC los límites del filtro de permisos. Business.Domain valida los
instantes de la jornada y Reports.Domain valida el rango de fechas. Ambos
proyectos de dominio se compilan de forma independiente.

Antes de actualizar una instalación existente, agrega
`PIRRY_LEDGER_TRANSFER_OVERDUE_DAYS` a su configuración. La migración conserva
las 96 horas originales de cada transferencia anterior. Si el nuevo plazo es
de dos días, una transferencia nueva registrada el martes a las 10:00 UTC
genera aviso solo si sigue pendiente después del jueves a las 10:00 UTC. El
contenido del aviso indica el plazo aplicado a esa transferencia.

#### Reglas fijas de acceso, cola y reportes

- La contraseña requiere al menos ocho caracteres con letras y números (RF-CA-14). Cinco fallos consecutivos bloquean la cuenta durante 15 minutos (RF-CA-19). El bloqueo cuenta fallos por cuenta y el límite de solicitudes públicas cuenta peticiones por IP y operación. [Requisitos de acceso](docs/requirements/access-control.md)
- La cola admite cinco intentos totales por correo y el lote ordinario procesa hasta 50 correos. El trabajador admite hasta 50 casos nuevos de atraso confirmados por pasada y espera 30 segundos después de completar el ciclo. [Reglas operativas](docs/hitos/practica-5/reglas-operativas-practica-5.md)
- Los listados de deudas y cierres devuelven 50 filas por página de forma predeterminada, con un máximo de 100. Los totales corresponden a todo el filtro aplicado. [Contrato de reportes](docs/hitos/practica-5/business-report-contract.md)

#### Preparar el archivo local

Al arrancar, la aplicación busca un archivo `.env` desde el directorio desde el
que lanzas el comando hacia arriba y carga sus variables. Ese archivo es la
**única** forma de definirlas que documenta este README. Si todavía no tienes
uno, créalo desde la plantilla (si ya existe, déjalo como está):

```powershell
if (-not (Test-Path .env)) { Copy-Item .env.example .env }
```

Edita `.env` y pon tus valores en las líneas que te interesen. Con eso basta:

- Vale para cualquier terminal y para cualquier comando: la API (paso 7), el DLL
  compilado y el enviador de email. No hay que repetir nada en cada sesión ni
  guardar nada en Windows.
- **Excepción: las migraciones (paso 6) no leen el `.env`.** `dotnet ef` no
  arranca la aplicación, sino la fábrica en tiempo de diseño de cada pieza, y esa
  fábrica lee la variable del entorno del proceso. El paso 6 explica cómo
  definirla en la terminal antes de migrar.
- Si no existe el `.env`, no es un error: la aplicación sigue buscando las
  variables en el entorno del sistema, y si tampoco están, avisa por el nombre
  de la que falta y se detiene (RD-08).
- `.env` está en el `.gitignore`: **nunca** se sube al repositorio. Sí se sube
  `.env.example`, la plantilla con las veinticinco variables, sus descripciones y
  valores de ejemplo. Nunca pongas un valor real en `.env.example`.
- Si un valor tiene espacios o el carácter `#`, ponlo entre comillas dobles.
- Si una variable ya está definida en el entorno del sistema (por ejemplo, un
  residuo de una versión anterior de este README), manda la del entorno y el
  `.env` no la pisa: bórrala de Windows para que mande el archivo. En un equipo
  limpio no hay ninguna definida.
- Las seis SMTP también viven en el `.env`: se completan en el paso
  [SMTP real con Gmail](#paso-opcional-smtp-real-con-gmail).

### Paso 5: compilar y ejecutar las pruebas

Antes de levantar la API, comprueba que el código compile y que las piezas se
puedan probar sin iniciar la aplicación. Puedes repetir estos comandos después
de cambios de código; no modifican la base de datos:

```powershell
dotnet build pirry-ledger.slnx --configuration Release
dotnet test pirry-ledger.slnx --configuration Release
```

Resultado esperado: `0 Errores`, `0 Advertencias` y todas las pruebas pasan.

### Paso 6: aplicar las migraciones

> **Con Docker no hace falta este paso.** La composición lo hace sola: el
> servicio `migrate` ejecuta `--migrate` y la API espera a que termine
> (ADR 018). Este paso es para trabajar sin contenedor, con tu base local.

Ejecuta estos comandos **solo la primera vez que prepares esta base de datos**,
o después de incorporar una migración nueva. EF Core registra las migraciones
aplicadas, así que volver a ejecutar `database update` no duplica tablas, pero
no es necesario repetirlo en cada arranque.

**Antes, define la cadena de conexión en esta misma terminal.** A diferencia de
la aplicación, `dotnet ef` no carga el `.env`: usa la fábrica en tiempo de diseño
de cada pieza, que lee la variable del entorno del proceso. Sustituye los
valores de ejemplo por los tuyos, los mismos que están en tu `.env`:

```powershell
$env:ConnectionStrings__PirryLedger = 'Host=localhost;Port=5432;Database=pirry_ledger;Username=<usuario>;Password=<contrasena>'
```

Esa línea solo vive en la terminal abierta. En otra terminal hay que repetirla.

Las cinco piezas, en este orden:

```powershell
dotnet ef database update --project Src/Core/PirryLedger.Core.AccessControl/PirryLedger.Core.AccessControl.Infrastructure
dotnet ef database update --project Src/Core/PirryLedger.Core.Notifications/PirryLedger.Core.Notifications.Infrastructure
dotnet ef database update --project Src/Core/PirryLedger.Core.Permissions/PirryLedger.Core.Permissions.Infrastructure
dotnet ef database update --project Src/Business/PirryLedger.Business/PirryLedger.Business.Infrastructure
dotnet ef database update --project Src/Core/PirryLedger.Core.Files/PirryLedger.Core.Files.Infrastructure
```

El modelo actual configura 22 tablas de módulo en la misma base.

| Módulo | Tablas |
|---|---|
| AccessControl (5) | `ac_users`, `ac_recovery_codes`, `ac_activation_tokens`, `ac_sessions`, `ac_branches` |
| Notifications (4) | `not_email_queue`, `not_notifications`, `not_notification_preferences`, `not_overdue_notification_records` |
| Permissions (2) | `per_permission_requests`, `per_permission_grants` |
| Business (10) | `bil_invoices`, `bil_invoice_items`, `bil_invoice_payments`, `bil_invoice_edits`, `bil_products`, `bil_product_images`, `bil_image_revision`, `bil_categories`, `bil_subcategories`, `bil_business_days` |
| Files (1) | `doc_documents` |

El índice `ux_per_permission_grants_user_permission` mantiene una concesión por
usuario y permiso. Reports obtiene sus datos mediante contratos y carece de tablas propias.

El orden de los comandos da igual: ninguna de esas tablas declara claves
foráneas hacia otra pieza, así que ninguna depende de que la otra exista. Las
de `bil_` sí se referencian entre ellas, pero dentro de la misma pieza, y las
aplica EF Core en el orden de sus migraciones. Está comprobado también
ejecutándolos en orden inverso.

Para comprobar que las cinco se aplicaron:

```sql
SELECT table_name FROM information_schema.tables
WHERE table_schema = 'public'
ORDER BY table_name;
```

El resultado incluye las 22 tablas anteriores y `__EFMigrationsHistory`,
administrada por EF Core, para un total de 23 tablas en ese esquema.

Registro histórico de las migraciones iniciales. En una instalación nueva se
aplican también las migraciones posteriores de cada módulo.

```
Applying migration '20261018191406_InitialSchema'.
Done.
```

```
Applying migration '20261018213308_InitialSchema'.
Done.
```

```
Applying migration '20261021024258_InitialSchema'.
Done.
```

```
Applying migration '20261029150722_InitialBusinessSchema'.
Done.
```

En una base que ya tenía las migraciones iniciales, los últimos cambios se
aplican así:

```
Applying migration '20261104162827_AddBranchesAndUserBranch'.
Done.
```

```
Applying migration '20261104162843_AddInvoiceBranchSnapshot'.
Done.
```

Los mensajes anteriores no son errores. `Acquiring an exclusive lock...` sale en todas
las ejecuciones. Y en una base recién creada, EF Core va primero a preguntar por
su tabla de migraciones, que todavía no existe, así que imprime un
`Failed executing DbCommand` con el `SELECT ... FROM "__EFMigrationsHistory"`
justo antes de aplicar. Si la base ya está al día la respuesta es otra:

```
No migrations were applied. The database is already up to date.
Done.
```

> Si ese último mensaje aparece en una base **nueva**, no significa que esté al
> día: significa que esa pieza no tiene ninguna migración que EF pueda descubrir.
> Se comprueba con `dotnet ef migrations list --project <la pieza>`, que tiene
> que listar al menos una migración. Una migración sin su archivo
> `.Designer.cs` (el que lleva los atributos `[Migration]` y `[DbContext]`)
> existe en el repositorio pero EF la ignora en silencio.

### Paso 7: arrancar la API

```powershell
dotnet run --project Src/Host/PirryLedger.Host --launch-profile http
```

Mantén esta terminal abierta. Con `PORT=8090`, Kestrel escucha en
`http://0.0.0.0:8090`. Desde esta máquina puedes abrir `http://localhost:8090`.
El perfil `http` configura el entorno de desarrollo.

En Render, configura `PORT=8090` y usa el dominio público HTTPS de tu servicio
como `PIRRY_LEDGER_PUBLIC_BASE_URL`. Render recibe HTTPS y reenvía por HTTP
al puerto interno. Comprueba el puerto en el log y abre un enlace de activación
recién generado para verificar el dominio público.

El proyecto del Host incluye un `appsettings.Development.json` local con la
configuración de logs para `ASPNETCORE_ENVIRONMENT=Development`. El archivo
**no se versiona**: lo ignora el `.gitignore` por diseño (mismo trato que
`appsettings.Staging.json` y los `appsettings.*.local.json`), para que nadie
termine subiendo al repositorio overrides de configuración pensados solo para
su máquina. Si necesitas uno, créalo a mano y mantenlo fuera del historial.

Si vas a abrir el enlace de activación desde otro dispositivo en la red local,
usa una URL alcanzable desde ese dispositivo, como `http://192.168.1.10:8090`.

Si falta `ConnectionStrings__PirryLedger`, `PIRRY_LEDGER_PUBLIC_BASE_URL` o
`PORT`, el arranque se detiene y muestra la variable que debes configurar.

Al arrancar, la semilla crea el primer Administrador si las variables
`PIRRY_LEDGER_FIRST_ADMIN_*` están definidas y todavía no existe ningún
Administrador. Las lee del `.env`, así que funciona desde cualquier terminal.

Devuelve `404` en cualquier ruta que no exista, porque el resto del sistema
todavía no está construido. De las rutas de esta iteración, `/me` sin cabecera
`Authorization` responde `401` y no `404`: la ruta existe, lo que falta es la
credencial.

### Paso 8: comprobar que funciona

En una segunda terminal, entra como el Administrador de la semilla y crea un
usuario Estándar con él. El alta ya no es pública: `POST /api/auth/register`
devuelve `404` y la cuenta se crea desde `POST /api/admin/users` (ADR 013).
Primero crea una sucursal física; la respuesta contiene el `id` que se usa al
crear el usuario.

```powershell
$credencialesAdmin = @{
    email = '<email-del-administrador>'
    password = '<password-del-administrador>'
} | ConvertTo-Json

$sesionAdmin = Invoke-RestMethod `
    -Uri 'http://localhost:8090/api/auth/login' `
    -Method Post `
    -ContentType 'application/json' `
    -Body $credencialesAdmin

$sucursal = @{
    name = 'Sucursal Centro'
    address = 'Calle Principal 100'
} | ConvertTo-Json

$branch = Invoke-RestMethod `
    -Uri 'http://localhost:8090/api/admin/branches' `
    -Method Post `
    -ContentType 'application/json' `
    -Headers @{ Authorization = "******" } `
    -Body $sucursal

$cuenta = @{
    name = 'Ana'
    email = 'ana@ejemplo.com'
    password = 'abc12345'
    branchId = $branch.id
} | ConvertTo-Json

Invoke-RestMethod `
    -Uri 'http://localhost:8090/api/admin/users' `
    -Method Post `
    -ContentType 'application/json' `
    -Headers @{ Authorization = "Bearer $($sesionAdmin.token)" } `
    -Body $cuenta
```

El alta responde `201` con el `id` de la cuenta creada y la cuenta queda
inactiva; el enlace de activación se encola en la cola de email. Si ese email
ya estaba registrado, la respuesta es `409`: usa otro email y repite.

El Administrador también puede listar y editar sucursales físicas:

```powershell
Invoke-RestMethod `
    -Uri "http://localhost:8090/api/admin/branches/$($branch.id)" `
    -Method Put `
    -ContentType 'application/json' `
    -Headers @{ Authorization = "******" } `
    -Body (@{
        name = 'Sucursal Centro'
        address = 'Calle Principal 101'
        active = $true
    } | ConvertTo-Json)
```

Una sucursal no puede desactivarse mientras tenga usuarios activos. Para
asignar una sucursal física a un usuario Estándar, el Administrador usa:

```powershell
Invoke-RestMethod `
    -Uri "http://localhost:8090/api/admin/users/$($cuenta.id)/branch" `
    -Method Post `
    -ContentType 'application/json' `
    -Headers @{ Authorization = "******" } `
    -Body (@{ branchId = $branch.id } | ConvertTo-Json)
```

El cambio de sucursal invalida las sesiones existentes del usuario; deberá
iniciar sesión de nuevo.

Para continuar necesitas el enlace de activación. Si configuraste [SMTP real con Gmail](#paso-opcional-smtp-real-con-gmail),
llega por email. Sin SMTP puedes leerlo directamente de la cola:

```sql
SELECT body FROM not_email_queue ORDER BY created_at_utc DESC LIMIT 1;
```

Abre el enlace recibido (`.../activate?token=<valor>`) y después prueba el login:

```powershell
$credenciales = @{
    email = 'ana@ejemplo.com'
    password = 'abc12345'
} | ConvertTo-Json

$sesion = Invoke-RestMethod `
    -Uri 'http://localhost:8090/api/auth/login' `
    -Method Post `
    -ContentType 'application/json' `
    -Body $credenciales

$sesion
```

Para comprobar que la sesión funciona (para que no dé `401`, la cuenta ya debe
estar activada):

```powershell
Invoke-RestMethod `
    -Uri 'http://localhost:8090/me' `
    -Headers @{ Authorization = "Bearer $($sesion.token)" }
```

Cuando esto responda, la instalación básica funciona: continúa con la sección
[3. Cómo probar cada criterio de aceptación](#3-cómo-probar-cada-criterio-de-aceptación).

### El primer Administrador

Desde ADR 013 **no hay alta pública**: los usuarios los crea un Administrador.
Eso hace la semilla todavía más necesaria, porque es la única forma de tener el
primer Administrador y, sin él, no se puede crear ninguna cuenta. También
siguen sin poder probarse sin un Administrador **RF-CA-08, RF-CA-19, RF-CA-20 y
RF-CA-21**: las cuatro son operaciones que solo un Administrador puede
ejecutar.

La solución es una semilla que corre en el arranque y lee las tres variables
`PIRRY_LEDGER_FIRST_ADMIN_*`. La decisión y las alternativas están en
`docs/adr/002-first-administrator.md`.

Cómo se comporta:

- **Es idempotente.** Con el grupo completo y válido, la aplicación crea la
  cuenta solo si aún no existe un administrador.
- **No cambia la contraseña de un Administrador que ya existe.** Cambiar
  `PIRRY_LEDGER_FIRST_ADMIN_PASSWORD` en el `.env` **no** cambia la contraseña
  de la cuenta creada: la semilla no la toca. Para empezar de nuevo con otra
  contraseña hay que borrar el volumen de la base
  (`docker compose down -v`, solo cuando no hay nada que conservar) y volver a
  arrancar. Con la composición, la contraseña de la cuenta de ejemplo es la de
  `.env.example`.
- **El Administrador nace active.** No llega por email, así que no hay enlace
  de activación que abrir.
- **No promueve cuentas que ya existen.** Si el email de la semilla ya está
  registrado como Estándar, lo dice en consola y no toca la cuenta.
- **Respeta la política de contraseñas** (RF-CA-14): al menos 8 caracteres, con
  letras y números.
- **Configura el grupo completo o déjalo vacío.** Si falta correo, contraseña
  o nombre al completar alguno, el arranque se detiene y te pide revisar los
  datos del primer administrador. Esto se comprueba también en instalaciones
  que ya tienen un administrador. Con los tres campos vacíos o ausentes,
  el servicio arranca y omite la creación inicial.


La primera vez imprime:

```
Se creó el primer administrador.
```

Con la composición de Docker, el Administrador de ejemplo se crea en el primer
arranque con el correo y la contraseña de `.env.example`
(`admin@pirry.local` / `Admin1234!`). Son valores de ejemplo a la vista: no son
un secreto, y el README los usa en sus ejemplos.

La segunda vez no imprime nada, porque ya hay uno. Y con esa contraseña puedes
iniciar sesión y obtener un token (usa el email y la contraseña que definiste
en `PIRRY_LEDGER_FIRST_ADMIN_*`):

```powershell
$credenciales = @{ email = '<email-del-administrador>'; password = '<password-del-administrador>' } | ConvertTo-Json
Invoke-RestMethod -Uri 'http://localhost:8090/api/auth/login' -Method Post `
  -ContentType 'application/json' `
  -Body $credenciales
```


### API externa (SeaweedFS)

La API externa es **SeaweedFS**, un almacenamiento de objetos de código abierto
(licencia Apache-2.0) que habla el **protocolo S3**. Corre como un servicio más de
la composición (`seaweedfs`) y es donde viven los bytes de los documentos.

- **Qué operación la usa:** el Manejador de documentos. `POST /api/documents`
  guarda el archivo en SeaweedFS y `GET /api/documents/{id}/download` lo lee de
  ahí. No es un reenvío de la respuesta del proveedor: la aplicación decide qué
  se acepta (tamaño y archivo vacío), genera la clave del objeto (`documents/` +
  un `Guid` nuevo) y decide quién puede ver cada documento (ADR 017).
- **La clave:** el par de credenciales de SeaweedFS viaja en variables de
  entorno desde el `.env` que **no** se versiona. Ningún commit, ni el
  `Dockerfile`, ni `docker-compose.yml`, ni la imagen contienen la clave: el
  compose solo referencia `${VARIABLE}`.
  Compose pasa el par a SeaweedFS como `AWS_ACCESS_KEY_ID` y
  `AWS_SECRET_ACCESS_KEY`, los nombres que usa su API local compatible con S3.
  El despliegue funciona sin una cuenta de AWS.

| Variable | Para qué | Valor en la composición |
|---|---|---|
| `PIRRY_LEDGER_STORAGE_ACCESS_KEY` | Clave de acceso de SeaweedFS | La del `.env` |
| `PIRRY_LEDGER_STORAGE_SECRET_KEY` | Secreto de SeaweedFS | El del `.env` |
| `PIRRY_LEDGER_STORAGE_BUCKET` | Bucket de los documentos | `pirry-ledger-documents` |
| `PIRRY_LEDGER_STORAGE_ENDPOINT` | Endpoint S3 | `http://seaweedfs:8333` (ejemplo de la plantilla) |
| `PIRRY_LEDGER_DOCUMENT_MAX_BYTES` | Tope obligatorio de una subida, en bytes | `5242880` (5 MiB de ejemplo) |

#### Los bytes viven en un volumen con nombre

RF-DOC-05: los archivos no están dentro de la imagen. Están en el volumen
`pirry-ledger-documents`, que la composición monta en `/data` de SeaweedFS:

```bash
docker volume inspect pirry-ledger-documents
docker compose exec seaweedfs ls -la /data
docker compose exec seaweedfs du -ah /data | sort -h | tail -12
```

Para ver el contenido de un documento directamente desde el almacenamiento, la
API de archivos de SeaweedFS (el filer) contesta por HTTP dentro de la red:

```bash
# el objeto: bucket + clave (documents/{guid})
docker compose exec seaweedfs wget -qO- \
  "http://localhost:8888/pirry-ledger-documents/documents/<guid>"

# el contenido del bucket
docker compose exec seaweedfs wget -qO- "http://localhost:8888/pirry-ledger-documents/?pretty=y"
```

Para explorar con un cliente interactivo (dentro del shell: `ls /`,
`ls /pirry-ledger-documents`, `cat /pirry-ledger-documents/documents/<guid>`):

```bash
docker compose exec seaweedfs weed shell -filer=localhost:8888
```

> `weed filer` no sirve para mirar: es el comando que **arranca** un filer, y
> dentro del contenedor choca con el que ya está corriendo
> (`resource temporarily unavailable` sobre el LevelDB). El cliente es
> `weed shell`.

La descarga por la API y la lectura directa devuelven lo mismo: el objeto se
guarda tal cual, sin transformar.

`docker compose down` (sin `-v`) no toca ese volumen: al volver a arrancar, el
documento sigue listado y se descarga.

#### Leer el correo pendiente

Para probar la activación y la recuperación en Compose, escribe un usuario y
una contraseña exclusivos de prueba en `PIRRY_LEDGER_MAILPIT_USER` y
`PIRRY_LEDGER_MAILPIT_PASSWORD` dentro de tu `.env`. Usa valores sin espacios
ni dos puntos. Conserva las referencias de la plantilla en
`PIRRY_LEDGER_SMTP_USER` y `PIRRY_LEDGER_SMTP_PASSWORD` para que el trabajador
use ese mismo par. Si Compose ya está en marcha, recrea Mailpit y el trabajador
con `docker compose up -d --force-recreate mailpit mailer`.

La bandeja escucha dentro de la composición y se lee con:

```bash
docker compose exec mailpit wget -qO- http://localhost:8025/api/v1/messages
```

De ahí salen el enlace de activación (apunta a `http://localhost:8090`, la
dirección pública) y el código de recuperación que viaja en el cuerpo.

El trabajador corre `--process-notifications`: revisa atrasos, procesa correo y
espera 30 segundos tras finalizar antes de repetir. Después de crear un usuario
o pedir recuperación, hay que esperar la siguiente pasada y la aceptación SMTP.
Cuando el envío está deshabilitado, el trabajador conserva los mensajes
pendientes sin consumir intentos y sigue revisando los avisos internos.

#### Ejemplo de la respuesta

Subir un documento (el archivo es de prueba; cualquier tipo vale):

```bash
echo "hola desde el codespace" > prueba.txt
curl -i -X POST http://localhost:8090/api/documents \
  -H "Authorization: Bearer <token>" \
  -F "file=@prueba.txt"
```

Respuesta `201` **obtenida en el Codespace el 2026-11-11**, con el registro que
pide RF-DOC-01: nombre, tipo, tamaño, fecha y quién lo subió, más la sucursal de
la sesión. La sucursal es `Todas` porque quien subió es el Administrador:

```json
{
  "id": "e22f5459-371e-46db-ac8d-f4d9e6e15ca6",
  "name": "prueba.txt",
  "contentType": "text/plain",
  "sizeBytes": 24,
  "uploadedByUserId": "f5b90f48-ca06-48f1-884a-e6ec99bde964",
  "branchId": "00000000-0000-0000-0000-000000000001",
  "uploadedAtUtc": "2026-11-11T00:54:59.6800718Z"
}
```

Listar (`GET /api/documents`) devuelve un arreglo con esa misma forma:

```json
[
  {
    "id": "e22f5459-371e-46db-ac8d-f4d9e6e15ca6",
    "name": "prueba.txt",
    "contentType": "text/plain",
    "sizeBytes": 24,
    "uploadedByUserId": "f5b90f48-ca06-48f1-884a-e6ec99bde964",
    "branchId": "00000000-0000-0000-0000-000000000001",
    "uploadedAtUtc": "2026-11-11T00:54:59.680071Z"
  }
]
```

Descargar (`GET /api/documents/{id}/download`) devuelve los bytes como adjunto,
también verificado en el Codespace:

```http
HTTP/1.1 200 OK
Content-Length: 24
Content-Type: application/octet-stream
Content-Disposition: attachment; filename=prueba.txt; filename*=UTF-8''prueba.txt
```

y el cuerpo es `hola desde el codespace`, el mismo texto que se subió. Eliminar
(`DELETE /api/documents/{id}`) responde `204`.

> La fecha de la lista trae seis decimales y la de la subida siete: PostgreSQL
> guarda microsegundos. Es la misma fecha, redondeada al guardarse.

#### Rechazo controlado: sin clave o con la API caída

La sección 1.4 del enunciado pide que, sin clave o con la API caída, la
operación devuelva un rechazo comprensible y **el resto del proyecto siga
funcionando**. Se comprueba con estos dos comandos.

Sin la clave (se borran las dos líneas de `PIRRY_LEDGER_STORAGE_*` del `.env` y
se recrea la aplicación):

```bash
docker compose up -d --force-recreate app
curl -i -X POST http://localhost:8090/api/documents -H "Authorization: Bearer <token>" -F "file=@factura.pdf"
```

```json
{"message":"El almacenamiento de documentos no está configurado. Revisa el README."}
```

Con SeaweedFS parado:

```bash
docker compose stop seaweedfs
curl -i -X POST http://localhost:8090/api/documents -H "Authorization: Bearer <token>" -F "file=@factura.pdf"
```

```json
{"message":"El almacenamiento de documentos no está disponible en este momento."}
```

```bash
docker compose start seaweedfs
```

En los dos casos el código es `503`, el mensaje no lleva trazas ni rutas (RD-08)
y el resto de las operaciones del proyecto siguen respondiendo.

> Nota de la entrega: los dos rechazos se deben a que SeaweedFS es un servicio
> **autoalojado** en la composición. Con la clave de ejemplo de `.env.example` la
> subida funciona, porque esa misma clave configura el servidor; el rechazo por
> clave no aparece. Los dos casos de arriba son los que sí existen y los que se
> verifican en la revisión.

### Cómo enviar el email pendiente

El enviador es un proceso aparte (RF-NOT-09). Puede ejecutarse con la API en
marcha o detenida; mantiene el protocolo y los límites del ADR 031 descritos arriba.

```powershell
dotnet run --project Src/Host/PirryLedger.Host -- --send-mail
```

El resumen distingue tomados, enviados, fallos definitivos, inciertos y cancelados.
Los errores conocidos muestran texto controlado. Solo Pending con menos de cinco
intentos admite otra ejecución; inciertos nunca vuelven automáticamente a Pending.
Si ya existe un enviador activo, el comando informa y termina sin tomar mensajes.
Este último caso se comprobó con el comando real y un bloqueo ocupado, sin enviar
correos existentes. La aceptación/rechazo SMTP se probó por separado en loopback.

### Paso opcional: SMTP real con Gmail

Este paso solo es necesario si vas a probar el envío SMTP real. Gmail no debe
recibir la contraseña normal de tu cuenta: necesitas una **contraseña de
aplicación** creada en la configuración de seguridad de Google. Usa una cuenta
de prueba, si es posible. [Documentación de Google](https://support.google.com/mail/answer/185833?hl=es-419).

Las seis variables SMTP se definen, como todas las demás, **en el `.env`** y en
ningún otro sitio: no tocas Windows ni la terminal. La plantilla del paso 4 ya
las trae con valores de ejemplo, así que solo te queda lo tuyo:

| Variable | Qué poner |
|---|---|
| `PIRRY_LEDGER_SMTP_HOST` | Déjalo en `smtp.gmail.com`. |
| `PIRRY_LEDGER_SMTP_PORT` | Déjalo en `587`. |
| `PIRRY_LEDGER_SMTP_SECURITY` | Déjalo en `StartTls`. |
| `PIRRY_LEDGER_SMTP_USER` | Tu cuenta de prueba, dos veces (aquí y en `FROM`). |
| `PIRRY_LEDGER_SMTP_PASSWORD` | La contraseña de aplicación, **entre comillas dobles**, porque puede contener espacios. |
| `PIRRY_LEDGER_SMTP_FROM` | La misma cuenta de prueba: es la dirección que aparece como remitente. |

En el `.env` teórico, esas seis líneas se ven así:

```env
PIRRY_LEDGER_SMTP_HOST=smtp.gmail.com
PIRRY_LEDGER_SMTP_PORT=587
PIRRY_LEDGER_SMTP_SECURITY=StartTls
PIRRY_LEDGER_SMTP_USER=<tu-cuenta-de-prueba@gmail.com>
PIRRY_LEDGER_SMTP_PASSWORD="<password-de-aplicacion>"
PIRRY_LEDGER_SMTP_FROM=<tu-cuenta-de-prueba@gmail.com>
```

Si prefieres no escribir la contraseña a mano, este bloque la lee sin mostrarla
ni dejarla en el historial de la terminal y la escribe en `.env`, reemplazando
la línea si ya existe (no la duplica) o añadiéndola al final si falta:

```powershell
$segura = Read-Host -Prompt 'password de aplicacion SMTP' -AsSecureString
$credencial = New-Object System.Net.NetworkCredential('', $segura)
$plana = $credencial.Password -replace '\s', ''

$clave = 'PIRRY_LEDGER_SMTP_PASSWORD'
$linea = '{0}="{1}"' -f $clave, $plana
$ruta = Join-Path (Get-Location) '.env'
$lineas = [System.Collections.Generic.List[string]]::new()
[System.IO.File]::ReadAllLines($ruta) | ForEach-Object {
    if ($_ -match "^$clave=") { $lineas.Add($linea) } else { $lineas.Add($_) }
}
if ($lineas -notcontains $linea) { $lineas.Add($linea) }
[System.IO.File]::WriteAllLines($ruta, $lineas, (New-Object System.Text.UTF8Encoding($false)))

$segura = $null
$credencial = $null
$plana = $null
$lineas = $null
$linea = $null
```

Vuelve a arrancar la API después de editar el archivo: las variables se leen al
arrancar, no en cada petición.

Dos avisos:

- Si alguna de esas seis variables quedara definida como variable de entorno de
  Windows (versión antigua de este README), bórrala: el entorno manda sobre el
  `.env` y esa variable ignoraría el archivo.
- No escribas la contraseña de aplicación en el README, en el código, en
  comandos guardados ni en commits.

---

## 2. Qué es y cómo está hecho

### Qué es Pirry Ledger

Pirry Ledger es el ERP de un negocio de comida rápida con dos sucursales y 2–3
empleados por sucursal. Se usara a diario desde una tablet y contara con una vista personalizada para los dueños del negocio y es también el
proyecto de la asignatura Programación III.

El proyecto se armó por capas, y cada capa es una pieza del Core o del módulo
de negocio, con su tabla y su suite de pruebas:

1. **Control de acceso** (Práctica 1): alta de usuarios por el Administrador
   con activación por email, inicio y cierre de sesión, recuperación de
   contraseña con aprobación del Administrador, administración de usuarios y la
   cola mínima de email saliente.
2. **Gestión de permisos** (Asignación 2): las solicitudes de permiso con su
   máquina de estados, las aprobaciones y las concesiones.
3. **Módulo de negocio** (Práctica 3): la máquina de estados de `Invoice`, las
   facturas con sus ítems, pagos e historial, y el consumo de una concesión al
   anular.
4. **Files** (Manejador de documentos de la Práctica 4): subir, listar, descargar y
   eliminar de forma lógica documentos de cualquier tipo, con los bytes en un
   volumen con nombre y el proyecto entero levantando con un solo comando de
   Docker.

La Práctica 5 añadió Notificaciones y Reportes. Notificaciones fue la
primera API en migrar al filtro común, seguida por las diez rutas de Reportes.
Después se migraron Permisos y se aplicó la revalidación por operación a las
cuatro rutas de documentos. En la entrega final el módulo se llama `Files` y
también prepara y almacena las imágenes del catálogo. Auditoría es la sexta
pieza del Core y conserva el historial de cambios confirmados.
[Estado de la entrega](docs/current-iteration.md)

### Arquitectura: monolito modular

Un solo despliegue, módulos con límites estrictos y dependencia en una sola
dirección (RD-03). La prueba mental: borrar `Src/Business` y el Core debe seguir
compilando.

```mermaid
flowchart TD
    Host["PirryLedger.Host<br/>composición, API y comandos CLI"]
    AC["PirryLedger.Core.AccessControl<br/>(Domain, Application, Infrastructure, Api)"]
    NOT["PirryLedger.Core.Notifications<br/>(Domain, Application, Infrastructure, Api)"]
    PERM["PirryLedger.Core.Permissions<br/>(Domain, Application, Infrastructure, Api)"]
    FILES["PirryLedger.Core.Files<br/>(Domain, Application, Infrastructure, Api)"]
    REP["PirryLedger.Core.Reports<br/>(Domain, Application, Infrastructure, Api)"]
    AUD["PirryLedger.Core.Audit<br/>(Domain, Application, Infrastructure, Api)"]
    BUS["PirryLedger.Business<br/>(Domain, Application, Infrastructure, Api)"]
    CON["PirryLedger.Core.Contracts<br/>(autorización, persistencia, archivos, auditoría y otros contratos)"]

    Host --> AC
    Host --> NOT
    Host --> PERM
    Host --> FILES
    Host --> REP
    Host --> AUD
    Host --> BUS
    AC --> CON
    NOT --> CON
    PERM --> CON
    FILES --> CON
    REP --> CON
    AUD --> CON
    BUS --> CON
```

Reglas que se ven en ese diagrama:

- **RD-01**. Cada pieza expone sus propios endpoints. El Host obtiene un grupo
  con `app.MapAuthorizedRoutes()` y registra AccessControl, Notifications,
  Permissions, Reports, Business, Files y Audit sobre ese grupo. AccessControl
  instala el filtro común. Notificaciones, Reportes, Permisos y Files
  declaran sus operaciones con `OperationMetadata` de `Core.Contracts` (ADR 036).
- **RD-02**: la lógica de negocio vive en Domain y Application, nunca en los
  endpoints. En la capa Api solo se traduce HTTP a una llamada de caso de uso.
- **RD-03**. Los proyectos de Business referencian sus propias capas y
  `Core.Contracts`. Business usa `IPrivateImageFiles` para el almacenamiento
  y `IAuditWriter` para registrar los cambios de catálogo.
- **Dependencias de acceso entre módulos**. Notifications.Api, Reports.Api,
  Permissions.Api y Files.Api usan el contrato de operación y compilan sin
  AccessControl.Api. Permisos y Files piden la revalidación de su operación
  mediante Core.Contracts (ADR 037). Permisos resuelve la sucursal con el
  directorio compartido. Business declara sus operaciones mediante
  `OperationMetadata` y el Host registra sus rutas en el grupo autorizado.
- **RD-12**: cada pieza tiene su proyecto de pruebas en `Tests/` y corre sin
  levantar la API.
- Un solo reloj inyectable `IClock` para todo el sistema (RD-11); ninguna clase
  llama a `DateTime.UtcNow` por su cuenta.

Cada módulo se capa igual: `Domain` (entidades y reglas), `Application` (casos
de uso), `Infrastructure` (PostgreSQL, migraciones, SMTP) y `Api` (endpoints).
`PirryLedger.Host` es composición y nada más: arranca la aplicación, registra
los módulos, lee la configuración obligatoria, fija la dirección de escucha con
`PORT` y despacha los comandos de correo, atrasos y migración.

La compilación aislada de Notificaciones se comprueba desde la raíz del
repositorio.

```powershell
dotnet build Src/Core/PirryLedger.Core.Notifications/PirryLedger.Core.Notifications.Api/PirryLedger.Core.Notifications.Api.csproj --configuration Release --verbosity quiet
```

El grafo de proyectos restaurado contiene Core.Contracts, Notifications.Application
y Notifications.Domain. La suite Release cubre los rechazos de acceso, la
bandeja propia y los códigos de enrutamiento de las rutas protegidas.
[ADR 036](docs/adr/036-shared-operation-authorization.md)

La compilación aislada de Reportes se comprueba desde la raíz del repositorio.

```powershell
dotnet build Src/Core/PirryLedger.Core.Reports/PirryLedger.Core.Reports.Api/PirryLedger.Core.Reports.Api.csproj --configuration Release --verbosity quiet
```

El grafo restaurado contiene Core.Contracts, Reports.Application y Reports.Domain.
Las pruebas de Reportes comprueban las diez operaciones, el acceso administrativo,
el enlace de fechas ISO y los resultados por sucursal.

### Estructura del repositorio

```
pirry-ledger/
├── global.json                     Fija el SDK .NET 10.0.400 (rollForward: latestFeature)
├── pirry-ledger.slnx               Solución con todos los proyectos
├── .env.example                    Plantilla de variables de entorno (el .env real no se sube)
├── docker-compose.yml              Composición: base, SeaweedFS, migración, API, correo (Práctica 4)
├── Dockerfile                      Imagen de la API (etapa de compilación + etapa de ejecución)
├── .dockerignore                   Lo que no entra en la imagen (.git, bin/, obj/, Tests/, .env)
├── docs/
│   ├── current-iteration.md        Alcance de la iteración actual
│   ├── maquina-de-estados.md       Transiciones de facturas, permisos, jornadas y correo
│   ├── assignments/                Briefs de las asignaciones (qué se entrega, rúbrica, cómo se entrega)
│   ├── adr/                        Decisiones técnicas y enmiendas aprobadas
│   ├── bitacoras/                  Bitácoras de trabajo
│   ├── hitos/                      Documentación por práctica o asignación
│   │   ├── practica-5/
│   │   └── asignacion-3/
│   └── requirements/               Requisitos originales
├── Src/
│   ├── Core/
│   │   ├── PirryLedger.Core.Contracts/          Contratos de autorización, persistencia, archivos, auditoría y otros módulos
│   │   ├── PirryLedger.Core.AccessControl/      Domain, Application, Infrastructure, Api
│   │   ├── PirryLedger.Core.Notifications/      Domain, Application, Infrastructure, Api
│   │   ├── PirryLedger.Core.Permissions/       Domain, Application, Infrastructure, Api (Asignación 2)
│   │   ├── PirryLedger.Core.Reports/           Domain, Application, Infrastructure, Api
│   │   ├── PirryLedger.Core.Files/             Documentos en SeaweedFS e imágenes privadas en R2
│   │   └── PirryLedger.Core.Audit/             Domain, Application, Infrastructure, Api (Asignación 4)
│   ├── Business/
│   │   └── PirryLedger.Business/                Domain (Invoice, máquina de estados), Application, Infrastructure, Api
│   └── Host/
│       └── PirryLedger.Host/                    Composición + comandos CLI de correo, atrasos y migración
└── Tests/
    ├── PirryLedger.Business.Tests/              Proyecto de pruebas xUnit
    ├── PirryLedger.Core.AccessControl.Tests/    Proyecto de pruebas xUnit
    ├── PirryLedger.Core.Audit.Tests/            Proyecto de pruebas xUnit
    ├── PirryLedger.Core.Files.Tests/            Proyecto de pruebas xUnit (Práctica 4)
    ├── PirryLedger.Core.Notifications.Tests/    Proyecto de pruebas xUnit
    ├── PirryLedger.Core.Permissions.Tests/      Proyecto de pruebas xUnit
    ├── PirryLedger.Core.Reports.Tests/          Proyecto de pruebas xUnit
    └── PirryLedger.Integration.Tests/           Integración real Business ↔ Permissions (sección 3.13)
```

Las pruebas usan dobles en memoria y un reloj falso: no necesitan base de datos
ni servidor SMTP. La suite de integración es la excepción deliberada: no
sustituye a Business ni a Permissions, solo ejecuta sus repositorios reales
sobre EF Core en memoria.

### Mapa de requisitos de esta iteración

| Flujo | Requisitos | Sección para probarlos |
|---|---|---|
| **Alta de usuarios y activación** | **RF-CA-01, 02, 14, 15, 16, 17** | **[3.1](#31-alta-de-usuarios-y-activación)** |
| Sesión | RF-CA-03, 07, 18 | [3.2](#32-sesión) |
| **Contraseñas (recuperación, forzado, cambio)** | **RF-CA-09, 10, 11, 12, 13, 22** | **[3.3](#33-contraseñas)** |
| **rolees y administración de usuarios** | **RF-CA-04, 05, 06, 08, 19, 20, 21** | **[3.4](#34-administración-de-usuarios)** |
| Cola de email saliente | RF-NOT-08, 09, 12, 13 | [3.5](#35-cola-de-email) |
| Máquina de estados del negocio | RF-NEG-03, 04, 05, 09, RD-04 | [3.6](#36-máquina-de-estados-del-negocio) |
| **Gestión de permisos** | **RF-GP-01 … RF-GP-07**, RD-04, RD-07, RD-09, RD-12 | **[3.8](#38-gestión-de-permisos-rf-gp-01-a-rf-gp-07)** |
| **Operaciones del negocio (facturas)** | **RF-NEG-02, RF-NEG-06**, RF-GP-01, RD-01, RD-02, RD-06 | **[3.12](#312-operaciones-del-negocio-protegidas-por-acceso-rf-neg-02-rf-neg-06-rf-gp-01-rd-06)** |
| **Integración Business ↔ Permissions** | **RF-NEG-06**, RF-GP-05, RD-03, RD-12 | **[3.13](#313-integración-real-entre-business-y-permissions-rf-neg-06)** |
| Reglas de diseño transversales | RD-05 … RD-12 | [3.7](#37-trazabilidad-de-reglas-de-diseño) |
| **Imágenes del catálogo** | ADR 015 | [3.15](#315-imágenes-del-catálogo) |
| **Manejador de documentos** | **RF-DOC-01 … RF-DOC-05**, RD-06, RD-07, RD-09, RD-11, RD-12 | [Contenedor](#contenedor-docker) y [API externa](#api-externa-seaweedfs) |
| **Proyecto en un contenedor** | Sección 1.2 y 1.3 del enunciado de la Práctica 4; RD-09, RD-10 | [Contenedor](#contenedor-docker) |

> **Asignación 2** — además de Práctica 1, esta iteración entrega la pieza
> `PirryLedger.Core.Permissions` (solicitudes de permiso, RF-GP-01 a RF-GP-07) con
> su suite de pruebas, su migración propia y su sección
> [3.8](#38-gestión-de-permisos-rf-gp-01-a-rf-gp-07), donde está cómo provocar
> cada criterio. La tabla de arriba y los enlaces a las secciones 3.x cubren
> ambas.

> **Práctica 3** — esta entrega añade el módulo Business completo (la máquina de
> estados, las reglas de la factura y sus operaciones por HTTP) y el consumo de
> una concesión de permiso al anular. Las secciones [3.6](#36-máquina-de-estados-del-negocio),
> [3.10](#310-reglas-de-la-factura-y-persistencia-rf-neg-02-rd-07-rd-09),
> [3.11](#311-consumo-de-una-concesión-de-permiso-rf-gp-05-rf-neg-06-adr-011) y
> [3.12](#312-operaciones-del-negocio-protegidas-por-acceso-rf-neg-02-rf-neg-06-rf-gp-01-rd-06)
> y [3.13](#313-integración-real-entre-business-y-permissions-rf-neg-06)
> son suyas.

> **Endurecimiento del Core** — después de la Práctica 3, el Control de acceso
> se endureció: los usuarios los crea un Administrador (ADR 013), una cuenta
> bloqueada se desbloquea por API (RF-CA-19) y **todo cambio de contraseña de
> un Estándar exige aprobación** (ADR 014). Las secciones [3.1](#31-alta-de-usuarios-y-activación),
> [3.3](#33-contraseñas) y [3.4](#34-administración-de-usuarios) cuentan cómo
> provocar cada uno, y [3.14](#314-límite-de-solicitudes-por-ip) explica el
> límite por IP de los dos flujos que mandan correo.

> **Práctica 4** — esta entrega añade el Manejador de documentos (pieza 3 del
> Core), la composición de Docker con la base y SeaweedFS, la supervivencia de
> los datos a `docker compose down` y la API externa con su clave fuera del
> repositorio. Las secciones [Contenedor](#contenedor-docker) y
> [API externa](#api-externa-seaweedfs) son suyas, y el comportamiento del
> manejador está en [Endpoints del Manejador de documentos](#endpoints-del-manejador-de-documentos)
> y en las ADR 017 a 020.

### Decisiones documentadas

Convención de los ADR: nombre de archivo y título en inglés, contenido en español.

| Decisión | ADR |
|---|---|
| Credencial de sesión: token opaco, tabla `ac_sessions` y `CredentialVersion` | `docs/adr/001-session-credential.md` |
| Primer Administrador: semilla desde variables de entorno en el arranque | `docs/adr/002-first-administrator.md` |
| Trazabilidad del cambio de contraseña (`PasswordChangedAtUtc`) | `docs/adr/003-password-change-traceability.md` |
| Columnas de AccessControl en snake_case, declaradas con `HasColumnName` | `docs/adr/004-snake-case-column-naming.md` |
| Puerto HTTP desde `PORT` y URL pública para los enlaces de activación | `docs/adr/020-listen-address-inside-a-container.md` |
| Variables de entorno de desarrolelo local desde un archivo `.env` cargado con `DotNetEnv` | `docs/adr/006-local-env-configuration.md` |
| Enviador de correo: comando CLI `--send-mail` en el Host, no servicio en segundo plano | `docs/adr/007-mail-sender-cli-command.md` |
| Concesiones de permisos viven en su propia tabla `per_permission_grants`, independiente de `per_permission_requests` | `docs/adr/008-permission-grants-table.md` |
| Cambiar el role invalida las sesiones abiertas vía `CredentialVersion`, igual que cambiar la contraseña o desactivar | `docs/adr/009-role-changes-invalidate-sessions.md` |
| El `role` de las respuestas viaja como texto, no como número | `docs/adr/010-role-as-text-in-responses.md` |
| La anulación consume la concesión `CancelInvoice:<id>` antes de guardar, y sin concesión se rechaza | `docs/adr/011-consume-permission-grant.md` |
| La operación de negocio pide el permiso por un contrato de `Core.Contracts`, y el `403`/`409` distingue "recién pedido" de "ya pendiente" | `docs/adr/012-request-permission-from-business.md` |
| Los usuarios los crea un Administrador; no hay alta pública, y el desbloqueo de una cuenta bloqueada es una operación idempotente | `docs/adr/013-admin-created-users.md` |
| Todo cambio de contraseña de un Estándar exige aprobación de un Administrador, y la aprobación ocurre antes de que el código llegue al correo | `docs/adr/014-password-change-permission.md` |
| Imágenes del catálogo: bucket privado en Cloudflare R2, firma de descarga y sincronización por cursor de revisión | `docs/adr/015-imagenes-del-catalogo.md` |
| Firma del cuerpo completo en las subidas a R2, en lugar de la firma por bloques | `docs/adr/016-full-payload-signing-for-r2-uploads.md` |
| Files guarda los documentos en SeaweedFS mediante S3, con una clave generada por el servidor y borrado lógico | `docs/adr/017-document-storage-in-seaweedfs.md` |
| Las migraciones se aplican dentro de la composición, con el comando `--migrate` y el servicio `migrate` | `docs/adr/018-migrations-inside-the-composition.md` |
| El correo de la composición: bandeja local sin puerto publicado y enviador en un proceso aparte | `docs/adr/019-email-inside-the-composition.md` |
| Files prepara y almacena las fotos. Business confirma el cambio del catálogo y su evento dentro de la misma transacción PostgreSQL. | `docs/adr/039-catalog-image-files-and-audit.md` |

---

## 3. Cómo probar cada criterio de aceptación

Hay tres formas de probar: las pruebas automatizadas, la guía HTTP manual y las
consultas SQL que cada sección indica.

### Guía HTTP manual

`Src/Host/PirryLedger.Host/PirryLedger.Host.http` es una guía de regresión
manual que recorre los 15 endpoints de AccessControl con sus rechazos, en el
orden de las secciones 3.1 a 3.4 y con el bloqueo de RF-CA-19 al final. Se
ejecuta con el cliente HTTP de VS Code (extensión REST Client) o con el de
JetBrains.

Para usarla:

1. Levanta la API (paso 7).
2. Completa una sola vez el bloque `--- Entradas ---` del archivo. El usuario
   estándar ya viene fijado en `ana@ejemplo.com`; el email y la contraseña del
   Administrador se copian de tu `.env` (`PIRRY_LEDGER_FIRST_ADMIN_*`, paso 4).
   No los escribas en el archivo ni en ningún sitio compartido.
3. Envía las peticiones de arriba hacia abajo. Hay **tres pausas de correo**: el
   token de activación y los dos códigos de recuperación no llegan en ninguna
   respuesta HTTP, porque existen solo dentro del email en cola (RF-NOT-08). La
   guía indica la consulta SQL con la que se leen.
4. La guía pide además **dos ids de solicitud de permiso**, que tampoco vienen
   de ninguna respuesta: la de `ResetPassword` y la de `ChangePassword`. Se
   leen de la lista de pendientes que la propia guía pide.
5. La última sección bloquea la cuenta quince minutos; ejecútala al final.

La guía no cubre tres cosas, a propósito: las reglas que la API no puede
alcanzar (el último Administrador active) y las que dependen del reloj
(expiración de sesión de 8 h) están en las pruebas unitarias; el enviador de
emails se prueba con `-- --send-mail` (sección 3.5); y los hashes, los
contadores y los estados de la cola se comprueban con las consultas SQL de cada
sección.

Si dos corridas seguidas superan el cupo por IP de `recovery` o
`resend-activation`, la ruta responde `429` (sección 3.14).

### Guía HTTP de la Práctica 2

`Src/Host/PirryLedger.Host/PirryLedger.Practica2.http` es la guía completa de la
Práctica 2: 72 peticiones que recorren por HTTP las siete reglas de Gestión de
permisos (RF-GP-01 a 07), repiten los cuatro frentes de Control de acceso de la
revisión acumulada y dejan como comando lo que un archivo HTTP no puede
ejecutar (la suite y los seis defectos plantados).

Para usarla:

1. Levanta la API (paso 7).
2. Ejecuta una vez la SQL de reinicio del encabezado del archivo. Borra el
   usuario de prueba (`practica2@ejemplo.com`) y las filas de permisos del
   Administrador; no toca ninguna otra cuenta.
3. Completa el bloque `--- Entradas ---`: el usuario Estándar ya viene fijado y
   el correo y la contraseña del Administrador se copian de tu `.env`
   (`PIRRY_LEDGER_FIRST_ADMIN_*`, paso 4).
4. Envía las peticiones de arriba hacia abajo. Hay **dos pausas**, las dos del
   correo en cola: el token de activación y el código de recuperación. La guía
   indica la consulta SQL con la que se leen.
5. Al final, corre los comandos de las secciones §4 y §5 del archivo: la suite
   completa y cada etiqueta de defecto.

Cada petición dice en su título el código HTTP que debe devolver. El archivo
termina con las comprobaciones de contenido que no se ven en un código de
estado y con el checklist de la rúbrica.

> **Esta guía es el registro de la Práctica 2 y no se ha tocado.** Sus tres
> peticiones a `POST /api/auth/register` responden `404` desde ADR 013 y su
> escenario de recuperación de contraseña ya no es el vigente desde ADR 014. Se
> deja así a propósito: es la evidencia de lo que se entregó en esa práctica.
> La colección `PirryLedger.Permissions.http` también es histórica. Ambas
> colecciones incluyen la demostración retirada del resumen de ventas.
> Para comprobar la API actual, usa [la guía HTTP manual](#guía-http-manual) y
> [la sección de Gestión de permisos](#38-gestión-de-permisos-rf-gp-01-a-rf-gp-07).

### Pruebas

Desde la raíz de un clon limpio, este único comando restaura y ejecuta toda la suite:

```powershell
dotnet test pirry-ledger.slnx --configuration Release
```

La entrega final se verificó en `develop` (`4b7945c`) con **868 pruebas** en ocho
proyectos: AccessControl (248), Audit (5), Business (367), Files (66),
Integración (7), Notifications (80), Permissions (64) y Reports (31). Cero
fallidas y omitidas. NuGet emitió `NU1900` al consultar su índice de
vulnerabilidades. [Evidencia de entrega](docs/bitacoras/bitacora-entrega-final-backend.md)

En la Asignación 3 (`ae6842d`) se aprobaron **753 pruebas** en siete proyectos: AccessControl (172),
Notifications (78), Permissions (60), Reports (30), Business (366),
Documentos (40) e Integración (7). Cero fallidas y omitidas. Son pruebas xUnit
con dobles y reloj falso donde corresponde, sin base de datos ni SMTP reales
y sin arrancar el Host (RD-12). La integración Business/Permissions usa EF Core
en memoria. Las regresiones H-01/02/03 están incluidas en ese mismo comando.

El clon nuevo del Codespace compiló sin advertencias ni errores con SDK 10.0.403.
Las comprobaciones PostgreSQL, SMTP y persistencia se ejecutaron por separado
sobre Docker; sus resultados están en la auditoría de Asignación 3.

### Defectos

La suite se mide por si falla cuando el código tiene un defecto. Cada defecto se
planta en un commit que cuelga del tag de su práctica, se etiqueta
`practica-N-defecto-M` y no toca ningún archivo de pruebas. Con el defecto
plantado, `dotnet test pirry-ledger.slnx` falla en las pruebas que indica la
tabla; sobre el tag de la práctica todas pasan.

#### Práctica 3 (`practica-3`)

Los cuatro defectos del enunciado (`docs/assignments/practica-3.md`, sección
1.3). Los nombres de las pruebas de esta tabla se obtuvieron plantando cada
defecto y corriendo la suite, no leyendo el código.

| Defecto | Qué se planta | Pruebas que lo detectan | Qué comprueban |
|---|---|---|---|
| 1 (RF-NEG-04) | `InvoiceStateMachine.cs:20`: añade `Issued -> Draft` a `AllowedTransitions`, la primera transición prohibida de la tabla. | `UnaTransicionProhibidaSeRechazaYNoCambiaElEstado` (caso `Issued → Draft`) y `LaTablaPermiteExactamenteTreceDeLosCuarentaYNuevePares` | Que la transición se rechace sin cambiar el estado y que la tabla permita exactamente 13 de los 49 pares. |
| 2 (RF-NEG-05) | `InvoiceStateMachine.cs:30`: añade `Cancelled -> Issued`, una salida de un estado terminal. | `UnaTransicionProhibidaSeRechazaYNoCambiaElEstado` (caso `Cancelled → Issued`), `LaTablaPermiteExactamenteTreceDeLosCuarentaYNuevePares` y `AnuladaNoTieneSalidas` | Que `Cancelled` sea terminal y no tenga salidas. |
| 3 (RF-NEG-03) | `InvoiceStateMachine.cs:62`: elimina la llamada a `EnsureHasAtLeastOneItem` en `Draft -> Issued`, así que se puede emitir una factura sin ítems. | `EmitirSinItemsSeRechazaYNoCambiaElEstado`, `EmitirSinItemsSeRechazaYNoCreaNada` y `EmitirSinItemsSeRechazaYNoGuardaNada` | Que emitir sin ítems se rechace, no cambie el estado y no guarde nada. |
| 4 (RF-NEG-06) | `CancelInvoice.cs:44`: sustituye la llamada a `_permissions.ConsumeAsync(...)` por `var consumed = true;`, así que una factura `Paid` o `InDebt` se anula sin permiso. | Las cuatro de `PirryLedger.Integration.Tests`: `AnularUnaFacturaPagadaSeRechazaMientrasLaSolicitudNoEstaAprobada`, `AprobarLaSolicitudAnulaLaFacturaEnLaMismaOperacion`, `ElPermisoDeUnaFacturaNoHabilitaLaAnulacionDeOtra` y `UnSegundoIntentoDeAnularNoDuplicaLaSolicitudPendiente`; más `AnularUnaFacturaPagadaConsumeElPermisoYAnula`, `AnularSinPermisoCreaLaSolicitudYRechaza` y `AnularSinPermisoConUnaSolicitudPendienteNoLaDuplicaYRechaza` en `PirryLedger.Business.Tests`. | Que la anulación consulte Permissions, pida el permiso cuando no hay concesión y no guarde la factura. |

Para ver un defecto: `git checkout practica-3-defecto-N`, correr
`dotnet test pirry-ledger.slnx` y comprobar que falla al menos una de las pruebas
de su fila. `git diff practica-3 practica-3-defecto-N --stat` muestra que el
commit solo toca código de Business y ningún archivo de pruebas.

#### Práctica 2 (`practica-2`)

Los seis defectos de la variante A (`docs/assignments/practica-2-defectos.md`) se plantan
uno por uno en un commit que cuelga de `practica-2`, se etiqueta
`practica-2-defecto-N` y no toca ningún archivo de pruebas. Con el defecto
plantado, el comando de arriba falla en la prueba que se indica; sobre
`practica-2` todas pasan.

| Defecto | Qué se planta | Prueba que lo detecta | Qué comprueba esa prueba |
|---|---|---|---|
| 1 (RF-GP-06) | `ApprovePermissionRequest.cs:62`: la guarda pasa de «lanza si el estado no es `Pending`» a «lanza solo si es `Rejected`», así que una solicitud ya aprobada o aplicada se vuelve a aprobar. | `AprobarUnaSolicitudYaAprobadaNoCambiaElEstado` | Que una segunda aprobación se rechace y el estado siga en `Applied`. |
| 2 (RF-GP-06) | `PermissionRequestStateMachine.cs:28`: añade `Rejected -> Applied` a la tabla. | `RejectedNoTieneSalidas` y `SoloLasTresTransicionesDeLaTablaSonValidas` | Que `Rejected` no tenga salidas y que solo las tres transiciones de la tabla sean válidas. |
| 3 (RF-GP-07) | `ApprovePermissionRequest.cs:71` y `RejectPermissionRequest.cs:62`: elimina la comparación de identidades. | `UnAdministradorNoPuedeAprobarSuPropiaSolicitud`, `UnEstandarAscendidoNoPuedeAprobarSuPropiaSolicitud` y `UnAdministradorNoPuedeRechazarSuPropiaSolicitud` | Que nadie resuelva una solicitud creada por él mismo, ni al aprobar ni al rechazar. |
| 4 (RF-GP-02) | `PermissionRequestRepository.cs:43`: el filtro pasa de «el solicitante es quien consulta» a «el solicitante no es quien consulta». | `ListarPorSolicitanteDevuelveSoloLasSolicitudesDeEseSolicitante` | Que la consulta devuelva solo las solicitudes del usuario que consulta. |
| 5 (RF-GP-06) | `PermissionRequestStateMachine.cs:28`: añade `Approved -> Pending` a la tabla. | `SoloLasTresTransicionesDeLaTablaSonValidas` | Que una solicitud aprobada no vuelva a `Pending`: solo las tres transiciones de la tabla son válidas. |
| 6 (RF-GP-04) | `PermissionRequest.cs:99`: elimina `RejectionReason = reason;`. | `RechazarUnaSolicitudPendienteLaPasaARechazadaConMotivo` | Que la solicitud rechazada guarde el motivo escrito. |

Para ver un defecto: `git checkout practica-2-defecto-N`, correr
`dotnet test pirry-ledger.slnx` y comprobar que falla al menos una de las pruebas
de su fila. `git diff practica-2 practica-2-defecto-N --stat` muestra que el
commit solo toca código de Gestión de permisos y ningún archivo de pruebas.

### Recorrido con Docker: los seis frentes

Con `docker compose up --build` no hay SMTP real ni usuario previo. Dos cosas
cambian respecto de las secciones 3.1 a 3.12 (que usan `dotnet run`):

- **El Administrador de ejemplo ya existe.** `.env.example` trae
  `PIRRY_LEDGER_FIRST_ADMIN_EMAIL=admin@pirry.local` y
  `PIRRY_LEDGER_FIRST_ADMIN_PASSWORD=Admin1234!`; el arranque crea esa cuenta
  (ADR 002). Es un valor de ejemplo, no un secreto: está a la vista en el
  archivo versionado.
- **El correo se lee de Mailpit**, no de una cuenta real:

  ```bash
  docker compose exec mailpit wget -qO- http://localhost:8025/api/v1/messages
  ```

  De ahí se copian el enlace de activación y el código de recuperación.

El primer paso, con la sesión del Administrador de ejemplo:

```bash
curl -s -X POST http://localhost:8090/api/auth/login \
  -H "Content-Type: application/json" \
  -d '{"email":"admin@pirry.local","password":"Admin1234!"}'
```

Devuelve `{"token":"..."}`. Ese token es el de los seis frentes:

| Frente | Sección con los cuerpos exactos |
|---|---|
| Alta de usuarios y activación por correo | [3.1](#31-alta-de-usuarios-y-activación) |
| Inicio y cierre de sesión | [3.2](#32-sesión) |
| Rechazo de un Estándar en una operación de Administrador | [3.4](#34-administración-de-usuarios) |
| Recuperación de contraseña | [3.3](#33-contraseñas) |
| Solicitudes de permiso: crear, aprobar, rechazar y transiciones fuera de la tabla | [3.8](#38-gestión-de-permisos-rf-gp-01-a-rf-gp-07) |
| Módulo de negocio: operación válida y transición prohibida | [3.12](#312-operaciones-del-negocio-protegidas-por-acceso-rf-neg-02-rf-neg-06-rf-gp-01-rd-06) |

Los documentos se prueban aparte, con la sección
[API externa](#api-externa-seaweedfs) y [Endpoints del Manejador de documentos](#endpoints-del-manejador-de-documentos).

### Preparación común

Casi todas las pruebas manuales necesitan lo mismo:

1. La API levantada (paso 7) y una cuenta **activada** (paso 8).
2. Para las operaciones administrativas, el token del Administrador de la
   semilla (sección [El primer Administrador](#el-primer-administrador)).

Cuando una prueba pide `<token-del-administrador>` o `<token-del-estandar>`,
obtenlo del login:

```powershell
$sesion = Invoke-RestMethod -Uri 'http://localhost:8090/api/auth/login' -Method Post `
  -ContentType 'application/json' -Body (@{ email = '<email>'; password = '<password>' } | ConvertTo-Json)

$adminHeaders = @{ Authorization = "Bearer $($sesion.token)" }
```

### 3.1 Alta de usuarios y activación

Desde ADR 013 **no hay alta pública**. El alta la hace un Administrador con
`POST /api/admin/users`, y `POST /api/auth/register` devuelve `404`: ya no
existe. La decisión y sus alternativas están en
`docs/adr/013-admin-created-users.md`.

Reutiliza `$branch.id` de la sucursal física creada en el paso 8. El alta exige
una sucursal activa y física, además de nombre, correo y contraseña.

```powershell
$alta = @{
    name = 'Ana'
    email = 'ana@ejemplo.com'
    password = 'abc12345'
    branchId = $branch.id
} | ConvertTo-Json

Invoke-RestMethod -Uri http://localhost:8090/api/admin/users -Method Post `
  -Headers $adminHeaders -ContentType 'application/json' -Body $alta
```

```
201  {"id":"9f1c2d3e-4a5b-6c7d-8e9f-0a1b2c3d4e5f"}
```

Sin `Authorization` la respuesta es `401`; con la sesión de un Estándar es
`403`. Sin token de Administrador el alta no se ejecuta.

#### RF-CA-01 — el alta acepta un email libre y rechaza el duplicado

Crea un usuario con un email cualquiera. Después repite el alta con el mismo
email, también en mayúsculas: la primera vez responde `201` con el `id` y el
duplicado responde `409` con un mensaje genérico que no dice qué dato falla.

```sql
SELECT email, active FROM ac_users ORDER BY email;
```

Hay una sola fila por email, sin importar si se escribió en mayúsculas o con
espacios alrededor.

El cuerpo **no** lleva `role`. El modelo `CreateUserRequest` no tiene esa
propiedad, así que un cliente que envíe `"role": "Administrator"` obtiene un
`Standard` igual: la única puerta al rol de Administrador es RF-CA-08
(§3.4).

#### RF-CA-02 — la contraseña no se guarda en claro

```sql
SELECT email, left(password_hash, 40) AS inicio FROM ac_users;
```

El hash empieza por `$argon2id$v=19$m=...` y **no** contiene la contraseña. Cada
fila tiene un hash distinto aunque dos usuarios usen la misma contraseña, porque
el salt es por usuario.

La fecha del último cambio de contraseña se conserva en
`password_changed_at_utc`. Es `NULL` para una cuenta que todavía usa la
contraseña inicial y se actualiza en UTC al cambiarla por recuperación, cambio
autenticado o restablecimiento forzado. Este campo ofrece trazabilidad mínima
sin guardar la contraseña. Esta marca se incorporó en la práctica inicial.
El historial de restablecimientos llegó con la Asignación 4. La decisión sobre
la marca está en [ADR 003](docs/adr/003-password-change-traceability.md).

#### RF-CA-14 — la contraseña tiene al menos 8 caracteres, con letras y números

```powershell
# Menos de 8 caracteres -> 400
Invoke-RestMethod -Uri http://localhost:8090/api/admin/users -Method Post -Headers $adminHeaders -Body (@{ name='A'; email='a@ejemplo.com'; password='abc12' } | ConvertTo-Json) -ContentType 'application/json'
# Solo letras -> 400
Invoke-RestMethod -Uri http://localhost:8090/api/admin/users -Method Post -Headers $adminHeaders -Body (@{ name='A'; email='b@ejemplo.com'; password='abcdefgh' } | ConvertTo-Json) -ContentType 'application/json'
```

Ambas respuestas son `400` con un mensaje en español; en ningún caso se crea la
cuenta ni se encola un email.

#### RF-CA-15 — la cuenta nace inactiva y el enlace es de un solo uso

Tras el alta, antes de abrir el enlace:

```sql
SELECT active FROM ac_users;   -- false
SELECT body FROM not_email_queue ORDER BY created_at_utc DESC LIMIT 1;
```

El email trae `<PIRRY_LEDGER_PUBLIC_BASE_URL>/activate?token=<64 caracteres
hexadecimales>`. En la tabla de tokens solo está el SHA-256:

```sql
SELECT left(token_hash, 20) FROM ac_activation_tokens;   -- SHA-256, no el token
```

Y con la cuenta todavía inactiva, el inicio de sesión se rechaza diciendo
exactamente que lo está:

```powershell
$credenciales = @{ email = 'ana@ejemplo.com'; password = 'abc12345' } | ConvertTo-Json
Invoke-WebRequest -Uri http://localhost:8090/api/auth/login -Method Post -Body $credenciales -ContentType 'application/json'
```

Resultado esperado: `401` con `{"message":"La cuenta no esta activada."}`.

Este mensaje **sí** es distinto del de credenciales incorrectas, y solo se
alcanza con la contraseña correcta. Es lo que exige RF-CA-15. Con la contraseña
equivocada la respuesta es la genérica, aunque la cuenta siga inactiva: así el
mensaje no sirve para averiguar qué emails están registrados, porque hace
falta conocer la contraseña para llegar a él.

#### RF-CA-16 — el enlace activa la cuenta y no se reutiliza

Abre el enlace del email: responde `200 {"activated":true}` y la cuenta queda
`active = true`. Ábrelo otra vez y responde `400`.

```sql
SELECT used_at_utc FROM ac_activation_tokens;   -- con fecha tras el primer uso
```

Un token inexistente, uno ya usado y uno recortado devuelven el mismo `400`, para
no revelar si ese enlace existió.

El token de activación vence según `PIRRY_LEDGER_ACTIVATION_TOKEN_HOURS`.
Para comprobarlo sin esperar, modifica solo `expires_at_utc` del token de prueba a una hora anterior
a `now()` y repite la petición: debe responder `400` y la cuenta debe seguir
inactiva.

```sql
UPDATE ac_activation_tokens SET expires_at_utc = now() - interval '1 hour'
WHERE used_at_utc IS NULL;
```

#### RF-CA-17 — el reenvío es idéntico exista o no el email

Compara estas cuatro peticiones: la respuesta debe ser el mismo `202` con el
mismo body `{"sent":true}` en los cuatro casos.

```powershell
$resendActivation = 'http://localhost:8090/api/auth/resend-activation'
Invoke-WebRequest $resendActivation -Method Post -Body (@{email='ana@ejemplo.com'}|ConvertTo-Json) -ContentType 'application/json'    # pendiente de activar
Invoke-WebRequest $resendActivation -Method Post -Body (@{email='nadie@ejemplo.com'}|ConvertTo-Json) -ContentType 'application/json' # ese email no existe
Invoke-WebRequest $resendActivation -Method Post -Body (@{email='esto-no-es-email'}|ConvertTo-Json) -ContentType 'application/json' # mal formado
Invoke-WebRequest $resendActivation -Method Post -Body (@{email='ana@ejemplo.com'}|ConvertTo-Json) -ContentType 'application/json'    # ya activa
```

Son cuatro y no cinco porque son cuatro las salidas del caso de uso: el email
mal formado, el email que no existe, la cuenta ya activa y la cuenta pendiente.
Solo la cuarta genera algo. "Cuenta activa con un token vivo" no es un quinto
caso: activar la cuenta es justamente lo que deja el token sin usar, así que una
cuenta activa nunca tiene un token vivo que reenviar. La cuarta petición se
ejecuta **después** de activar con RF-CA-16.

Que el enlace nuevo sirva y el viejo no:

```sql
SELECT u.email, count(t.id) AS tokens_vivos
FROM ac_users u
LEFT JOIN ac_activation_tokens t
  ON t.user_id = u.id AND t.used_at_utc IS NULL
GROUP BY u.email;
```

`tokens_vivos` cuenta solo los tokens sin usar. El usuario pendiente de activar
tiene **uno solo**: al reenviar se invalidó el anterior, y los tokens ya
gastados siguen en la tabla con su `used_at_utc` puesto.

### 3.2 Sesión

#### RF-CA-03 — iniciar sesión devuelve un token y no revela qué cuentas existen

Necesitas una cuenta **activada**. Si aún no tienes una, registra
`ana@ejemplo.com` con la contraseña `abc12345` y abre el enlace como explica
RF-CA-16.

Con la aplicación en marcha, en otra terminal:

```powershell
$credenciales = @{ email = 'ana@ejemplo.com'; password = 'abc12345' } | ConvertTo-Json
Invoke-RestMethod -Uri http://localhost:8090/api/auth/login -Method Post -Body $credenciales -ContentType 'application/json'
```

Resultado esperado: un token de 43 caracteres, sin `+`, `/` ni `=` (32 bytes del
generador del sistema en base64url).

Ahora bien, un email que no existe y una contraseña equivocada tienen que ser
indistinguibles:

```powershell
Invoke-RestMethod -Uri http://localhost:8090/api/auth/login -Method Post `
  -Body (@{ email = 'nadie@ejemplo.com'; password = 'abc12345' } | ConvertTo-Json) `
  -ContentType 'application/json'
```

Resultado esperado: `401` con el mismo mensaje que el intento con contraseña
equivocada. Si los mensajes o el tiempo de respuesta fueran distintos, el
endpoint serviría para enumerar las cuentas que existen. Por eso el caso de uso
verifica la contraseña contra un hash señuelo cuando el email no existe: los dos
caminos ejecutan la misma operación de Argon2.

#### RF-CA-07 — el usuario autenticado conoce su nombre, email y role

```powershell
$sesion = Invoke-RestMethod -Uri http://localhost:8090/api/auth/login -Method Post -Body $credenciales -ContentType 'application/json'
Invoke-RestMethod -Uri http://localhost:8090/me -Headers @{ Authorization = "Bearer $($sesion.token)" }
```

Resultado esperado: `name`, `email` y `role`. Nunca el hash de la contraseña,
ni el token, ni `credencialVersion`.

Y sin cabecera:

```powershell
Invoke-RestMethod -Uri http://localhost:8090/me
```

Resultado esperado: `401` con `Sesion no valida.`

#### RF-CA-18 — cerrar sesión invalida esa credencial

```powershell
Invoke-RestMethod -Uri http://localhost:8090/api/auth/logout -Method Post -Headers @{ Authorization = "Bearer $($sesion.token)" }
Invoke-RestMethod -Uri http://localhost:8090/me -Headers @{ Authorization = "Bearer $($sesion.token)" }
```

El `logout` responde `204` y la segunda llamada responde `401`. Cerrar una
sesión no cierra las demás del mismo usuario: un empleado puede tener el móvil y
el portátil abiertos a la vez.

#### RF-CA-19 — cinco intentos fallidos bloquean la cuenta quince minutos, y el
Administrador la desbloquea

```powershell
1..5 | ForEach-Object {
  Invoke-RestMethod -Uri http://localhost:8090/api/auth/login -Method Post `
    -Body (@{ email = 'ana@ejemplo.com'; password = 'malaclave1' } | ConvertTo-Json) `
    -ContentType 'application/json'
}
```

Ahora la contraseña correcta se sigue rechazando:

```powershell
Invoke-RestMethod -Uri http://localhost:8090/api/auth/login -Method Post -Body $credenciales -ContentType 'application/json'
```

Resultado esperado: `401` con **el mismo mensaje** que los intentos fallidos
(`Email o contrasena incorrectos.`). Un mensaje propio confirmaría que ese
email existe. Pasados quince minutos el bloqueo se levanta solo y entra con la
contraseña correcta. Ese inicio correcto reinicia el contador:

```sql
SELECT failed_attempts, locked_until_utc
FROM ac_users
WHERE email = 'ana@ejemplo.com';
```

Resultado esperado después del login correcto: `failed_attempts = 0` y
`locked_until_utc` sin valor.

El bloqueo también se levanta sin esperar, a petición del Administrador
(ADR 013):

```powershell
Invoke-RestMethod -Uri http://localhost:8090/api/admin/users/<id>/unlock `
  -Method Post -Headers $adminHeaders
```

Responde `204` siempre que el usuario exista, esté bloqueado o no: es
idempotente, porque el Administrador pidió un estado y no una transición.
Repetir la llamada responde `204` otra vez, no `400`. No toca el hash de la
contraseña ni invalida sesiones.

```sql
SELECT failed_attempts, locked_until_utc
FROM ac_users
WHERE email = 'ana@ejemplo.com';
```

Resultado esperado tras el desbloqueo: `failed_attempts = 0` y
`locked_until_utc` sin valor, igual que después de un login correcto.

Las pruebas automatizadas usan `IClock` para comprobar el momento exacto en
que vence una sesión con la vigencia configurada.

### 3.3 Contraseñas

Desde ADR 014 **todo cambio de contraseña de un Estándar exige la aprobación
de un Administrador**. La aprobación se pide antes de que el código llegue al
correo, de modo que "tener un código válido" significa "haber sido aprobado".
Un Administrador está exento para su propia contraseña: con un solo
Administrador, y dado que nadie puede resolver su propia solicitud (RF-GP-07),
exigirle aprobación encerraría el sistema.

La decisión y sus alternativas están en
`docs/adr/014-password-change-permission.md`.

#### RF-CA-09 — solicitar recuperación sin revelar si el email existe

Solicita la recuperación con un email existente y con uno inexistente. Ambas
peticiones responden `202` con el mismo body.

```powershell
$recuperacion = @{ email = 'ana@ejemplo.com' } | ConvertTo-Json
Invoke-RestMethod -Uri http://localhost:8090/api/auth/recovery `
  -Method Post -Body $recuperacion -ContentType 'application/json'
```

Para un **Estándar** esa petición no genera código ni encola correo: crea una
solicitud de permiso `ResetPassword` en estado `Pending`. Se ve aquí:

```sql
SELECT requested_permission, state
FROM per_permission_requests
WHERE requested_permission = 'ResetPassword';
```

El Administrador la aprueba con las rutas de la sección
[3.8](#38-gestión-de-permisos-rf-gp-01-a-rf-gp-07), y **en ese momento** se
emite el código y se encola el correo:

```powershell
Invoke-RestMethod -Uri "http://localhost:8090/api/permissions/requests/<id>/approve" `
  -Method Post -Headers $adminHeaders
```

Para un **Administrador** no hay nada que aprobar: la petición emite el código y
encola el correo directamente.

Ahora sí, ejecuta el enviador (`--send-mail`) y usa el código recibido en:

```powershell
$restablecer = @{ code = '<codigo recibido>'; password = 'nueva12345' } | ConvertTo-Json
Invoke-RestMethod -Uri http://localhost:8090/api/auth/reset-password `
  -Method Post -Body $restablecer -ContentType 'application/json'
```

El restablecimiento consume la concesión `ResetPassword`, que es de un solo uso.

#### RF-CA-10 — el código es de un solo uso y vence

Ejecuta el enviador, usa el código recibido una vez y repite exactamente la
misma petición. La primera llamada cambia la contraseña. La segunda responde
`400` y conserva la contraseña. El código se almacena como SHA-256 y el plazo
empieza al emitirlo. El correo comunica la misma vigencia que se usa para
calcular la fecha de vencimiento, a partir de `PIRRY_LEDGER_RECOVERY_CODE_HOURS`.

Para comprobar el vencimiento sin esperar la vigencia completa, acorta la fecha solo en
la fila de prueba y repite la petición: debe responder `400` y la contraseña no
cambia.

```sql
UPDATE ac_recovery_codes SET expires_at_utc = now() - interval '1 hour'
WHERE used_at_utc IS NULL;
```

#### RF-CA-11 — una recuperación reemplaza la contraseña anterior

Después de un restablecimiento exitoso, inicia sesión con la contraseña anterior
y con la nueva. La anterior responde `401`; la nueva devuelve un token válido.

#### RF-CA-12 — cambiar la contraseña invalida sesiones existentes

Con una sesión abierta, completa un restablecimiento o un cambio autenticado y
repite una llamada protegida usando el token anterior. Debe responder `401`.
La fecha `password_changed_at_utc` queda registrada en UTC, pero no se crea un
historial de auditoría completo.

#### RF-CA-13 — restablecimiento forzado

Con el token de Administrador y el `id` del usuario:

```powershell
Invoke-RestMethod `
  -Uri 'http://localhost:8090/api/admin/users/<id>/force-reset' `
  -Method Post -Headers $adminHeaders
```

La contraseña anterior deja de funcionar inmediatamente, el nuevo código se
encola y la concesión `ResetPassword` queda creada: el Administrador **es** la
aprobación, así que este atajo no pasa por ninguna solicitud. El usuario
completa el cambio mediante `/api/auth/reset-password`.

Repetir el `force-reset` no acumula concesiones ni códigos: la concesión se
actualiza y el código anterior queda invalidado.

#### RF-CA-22 — cambio autenticado

```powershell
$cambio = @{ currentPassword = 'abc12345'; newPassword = 'nueva12345' } | ConvertTo-Json
Invoke-RestMethod -Uri http://localhost:8090/api/auth/change-password `
  -Method Post -Headers @{ Authorization = "Bearer $($sesion.token)" } `
  -Body $cambio -ContentType 'application/json'
```

Si falta uno de los dos campos la respuesta es `400` con
`{"message":"La contrasena es obligatoria."}`; si la contraseña actual no
coincide es `400` con `{"message":"La contrasena actual no es correcta."}` y la
contraseña no cambia. El cambio aplica la misma política mínima de RF-CA-14 e
invalida las sesiones previas.

Para un **Estándar** el cambio sin aprobación se rechaza, y el motivo se
distingue del `400` de arriba:

| Situación | Código | Cuerpo |
|---|---|---|
| No hay concesión: se acaba de crear la solicitud | `403` | `{"message":"Se envio una solicitud para cambiar su contrasena. Un Administrador debe aprobarla."}` |
| Ya había una solicitud pendiente | `409` | `{"message":"Ya hay una solicitud pendiente para cambiar su contrasena."}` |

El mensaje es el mismo en los dos casos que el de la anulación de facturas
(ADR 012): el `403` dice "acabo de pedirlo" y el `409` dice "ya lo pediste". La
contraseña no cambia en ninguno de los dos, y con la contraseña actual
equivocada **no se gasta la concesión**: la verificación de la contraseña actual
corre antes de consumirla.

La solicitud se aprueba como cualquier otra de la sección
[3.8](#38-gestión-de-permisos-rf-gp-01-a-rf-gp-07), y al aprobarla se concede
`ChangePassword`. Con la concesión, la misma petición responde `204` y la
concesión se consume: un cambio de contraseña aprobado no habilita un segundo.

### 3.4 Administración de usuarios

La semilla del primer Administrador descrita arriba permite probar las siete
rutas administrativas. Obtén el token del Administrador y sigue.

#### RF-CA-21 y RF-CA-05 — listar usuarios y proteger operaciones administrativas

```powershell
$adminHeaders = @{ Authorization = "Bearer <token-del-administrador>" }
Invoke-RestMethod -Uri 'http://localhost:8090/api/admin/users' `
  -Headers $adminHeaders
```

El resultado contiene únicamente `id`, `name`, `email`, `role`, `active` y
`createdAtUtc`. El `role` viaja como texto (`"Administrator"` o `"Standard"`),
no como número (ADR 010). Nunca contiene hashes, tokens ni `credentialVersion`.

Sin `Authorization`, las rutas administrativas responden `401`. La exigencia de
acceso se declara en un único punto en `RoleRequirements.cs`; cada ruta usa
un metadato para identificar su operación. El servidor exige que cada ruta de
aplicación declare su operación y pertenezca al grupo protegido.

#### RF-CA-04 — todo usuario tiene exactamente un role

Crea un usuario nuevo con `POST /api/admin/users` y revisa el resultado del
listado administrativo:

```sql
SELECT email, role FROM ac_users ORDER BY created_at_utc DESC LIMIT 1;
```

El alta siempre crea el role `Standard`; no acepta un role enviado por el
cliente. El único cambio posterior es la operación administrativa de RF-CA-08.

#### RF-CA-06 — un usuario Estándar no puede ejecutar operaciones de Administrador

Obtén el token de un usuario Estándar e invoca manualmente una ruta
administrativa, sin depender de ninguna interfaz:

```powershell
Invoke-WebRequest `
  -Uri 'http://localhost:8090/api/admin/users' `
  -Headers @{ Authorization = 'Bearer <token-del-estandar>' }
```

Resultado esperado: `403`. La autorización se comprueba en el servidor, aunque
la petición se construya directamente con PowerShell.

#### RF-CA-08 — cambiar el role

Usa el `id` de otro usuario obtenido del listado:

```powershell
Invoke-RestMethod `
  -Uri 'http://localhost:8090/api/admin/users/<id>/role' `
  -Method Post -Headers $adminHeaders -ContentType 'application/json' `
  -Body '{"role":"Administrador"}'
```

Un Administrador no puede cambiarse su propio role. Un role inexistente produce
`400`. Un usuario Estándar recibe `403`, incluso si construye la petición
manualmente.

El cambio invalida la sesión del usuario afectado (`CredentialVersion` se
incrementa): tras un cambio de role, el usuario debe volver a iniciar sesión
para que su siguiente petición refleje el nuevo role. Lo mismo ocurre al
cambiar la contraseña (RF-CA-12) o al desactivar la cuenta (RF-CA-20). Ver
`docs/adr/009-role-changes-invalidate-sessions.md`.

#### RF-CA-20 — desactivar y reactivar

```powershell
Invoke-RestMethod `
  -Uri 'http://localhost:8090/api/admin/users/<id>/deactivate' `
  -Method Post -Headers $adminHeaders

Invoke-RestMethod `
  -Uri 'http://localhost:8090/api/admin/users/<id>/reactivate' `
  -Method Post -Headers $adminHeaders
```

Desactivar invalida las sesiones abiertas del usuario objetivo. Un Administrador
no puede desactivarse ni desactivar al último Administrador active. Repetir una
operación de status produce `400`, no un `500`.

### 3.5 Cola de email

#### RF-NOT-08 — la operación no necesita servidor de email

Deja el email sin configurar y comprueba que encolar funciona igual. Una fila
nace en `Pending` sin que ninguna operación abra una conexión SMTP.

```sql
SELECT status, attempts FROM not_email_queue ORDER BY created_at_utc DESC;
```

`status = 0` es `Pending` y `attempts = 0`.

#### RF-NOT-09 — el envío ocurre en un proceso aparte

Inserta un email pendiente con cualquier cliente SQL y ejecuta el enviador. El
paso a `Enviado` ocurre solo cuando el comando corre, nunca al encolar.

```sql
INSERT INTO not_email_queue (id, recipient, subject, body, status, attempts, created_at_utc)
VALUES (gen_random_uuid(), '<recipient>', 'Prueba', 'body de prueba', 0, 0, now());
```

Después del envío, `status = 2` y `sent_at_utc` tiene valor.

#### RF-NOT-12 — no se reenvía un email ya enviado

El procesador solo reclama Pending con menos de cinco intentos. Sent y Uncertain
quedan fuera de toda nueva ejecución. Dos enviadores no toman trabajo al mismo
tiempo: el segundo informa bloqueo ocupado. El resultado se verifica con pruebas
y PostgreSQL como se documenta en la sección de cola del ADR 031.

#### RF-NOT-13 — las credenciales vienen de variables de entorno

Deja un email pendiente (el alta de un usuario deja pendiente su email de
activación) y quita la contraseña SMTP de la configuración: borra o vacía la
línea `PIRRY_LEDGER_SMTP_PASSWORD` de tu `.env`. Si en algún momento la
definiste además como variable de entorno de Windows, bórrala también de ahí:
el entorno manda sobre el `.env` y el archivo se quedaría sin efecto.

```powershell
dotnet run --project Src/Host/PirryLedger.Host -- --send-mail
```

Con configuración incompleta, SmtpConfiguration.IsConfigured es false y el
transporte registra un fallo conocido con mensaje controlado. No se imprimen
usuario, contraseña, host, respuesta SMTP cruda ni traza. Al quinto fallo termina
en Failed. La consulta administrativa nunca devuelve el cuerpo con enlaces de acceso.
La prueba de configuración real incompleta sobre la cola operativa no se ejecutó
en esta entrega, para no procesar correos existentes; el transporte local y los
dobles prueban clasificación, persistencia y límite por separado.

### 3.6 Máquina de estados del negocio

La máquina de la factura tiene siete estados, trece transiciones permitidas y
treinta y seis prohibidas, y cada fila de esas tablas tiene su prueba. Se
verifica sin base de datos y sin levantar la aplicación (RF-NEG-03, RF-NEG-04,
RF-NEG-05, RF-NEG-09, RD-04, RD-12).

Documentación: `docs/maquina-de-estados.md`. Código: `InvoiceStateMachine.cs`,
`InvoiceTransitionContext.cs` con `Invoice.cs` e `InvoiceState.cs` en
`Src/Business/PirryLedger.Business/PirryLedger.Business.Domain/`. Pruebas:
`Tests/PirryLedger.Business.Tests/MaquinaDeEstados/`.

Verifica en ese orden:

1. **La entidad central tiene sus siete estados declarados en un solo lugar**
   (RF-NEG-03): `InvoiceState` declara `Draft`, `Issued`, `PendingVerification`,
   `Paid`, `InDebt`, `Cancelled` y `NotDelivered`.
2. **Las transiciones permitidas están declaradas en un solo sitio**
   (RF-NEG-04, RD-04): `InvoiceStateMachine` tiene una única lista
   `AllowedTransitions` con las trece filas de la tabla de
   `docs/maquina-de-estados.md`. Ningún otro punto del código cambia el estado.
3. **Hay transiciones explícitamente prohibidas y un estado terminal**
   (RF-NEG-05): los otros treinta y seis pares lanzan
   `InvalidInvoiceTransitionException` sin cambiar el estado. `Cancelled` no
   tiene salidas; `NotDelivered` admite las dos de recuperación del ADR 028.
4. **Las condiciones de las filas se comprueban de verdad**: emitir sin ítems,
   cobrar sin cubrir el total, cobrar con transferencia, dejar una deuda sin
   nombre o marcar como no entregada una factura que no es de delivery se
   rechazan con `InvoiceConditionNotMetException` y el estado no cambia.

```powershell
dotnet test Tests\PirryLedger.Business.Tests\PirryLedger.Business.Tests.csproj
```

Salida actual: **286 pruebas superadas**, 0 con error en Billing, incluidas
máquina, reglas, persistencia y casos de uso. Los nombres dicen qué prueba cada una: `EmitirUnaFacturaConItemsEsValido`,
`UnaTransicionProhibidaSeRechazaYNoCambiaElEstado(desde: Issued, hacia: Draft)`,
`AnuladaNoTieneSalidas`, `NoEntregadaSoloAdmiteLasSalidasDeRecuperacion`,
`EmitirSinItemsSeRechazaYNoCambiaElEstado`, entre otras.

Para ver que la suite puede fallar, quita la línea
`EnsureHasAtLeastOneItem(from, to, context);` del caso
`(InvoiceState.Draft, InvoiceState.Issued)` de `InvoiceStateMachine` y vuelve a
ejecutar el comando: `EmitirSinItemsSeRechazaYNoCambiaElEstado` se pone roja.
Restaura la línea y vuelve a verde. Esa línea es la que elimina el defecto 3.

No hay endpoint HTTP para la máquina de estados: es una pieza interna del
módulo Business. Los endpoints que la exponen están en la sección 3.12 y no
deciden transiciones: llaman al agregado, que delega en la máquina.

### 3.7 Trazabilidad de reglas de diseño

| Regla | Evidencia verificable |
|---|---|
| RD-04 | Toda transición de `Invoice` pasa por `InvoiceStateMachine`; la lista única `AllowedTransitions` es la única que decide (sección 3.6). |
| RD-05 | Las contraseñas se almacenan con hash y sal; las consultas SQL de RF-CA-02 muestran hashes, nunca contraseñas. |
| RD-06 | Las rutas administrativas rechazan con `403` a un usuario Estándar aunque invoque la API manualmente (RF-CA-06). |
| RD-07 | Toda entrada externa se valida antes de usarse: emails mal formados, contraseñas débiles y estados inválidos producen respuestas Controladas (RF-CA-14, RF-CA-20); un cuerpo JSON ilegible responde `400` y un `Content-Type` no admitido responde `415`, ambos con mensaje controlado (sección 3.9). La imagen que se sube se valida por sus bytes, no por el `Content-Type` declarado, y un archivo demasiado grande responde `413` (sección 3.15). |
| RD-08 | Las respuestas de error no exponen trazas, rutas locales, consultas SQL ni la cabecera `Authorization` de la petición, ni en desarrollo ni en producción (sección 3.9). Los errores del bucket de imágenes responden `503` con un mensaje genérico, sin el nombre del bucket ni el endpoint (sección 3.15). |
| RD-09 | Usuarios y estados viven en PostgreSQL y sobreviven al reinicio de la aplicación. La clave y la versión de cada imagen del catálogo también (sección 3.15). |
| RD-10 | La conexión, el primer Administrador, SMTP y el bucket de imágenes se configuran mediante variables de entorno (sección 1, paso 4). Las siete del bucket son obligatorias: sin alguna, la aplicación no arranca y dice cuál falta. |
| RD-11 | Las fechas de dominio, tokens, sesiones y cambios de contraseña se registran en UTC mediante `IClock`. |
| RD-12 | AccessControl, Notifications, Permissions, Files y Business tienen suites unitarias que corren sin levantar la API completa (`dotnet test`). |

### 3.8 Gestión de permisos (RF-GP-01 a RF-GP-07)

Sigue los pasos 1 a 7 para levantar la API. El permiso de demostración
`ViewSalesSummary` y su ruta `GET /api/permissions/sales-summary` se retiraron.
La ruta devuelve `404`. Crear o aprobar una solicitud de ese permiso devuelve
`400`. Las solicitudes anteriores se conservan y el Administrador puede
rechazar las pendientes. Se conservan también las concesiones y los eventos de
auditoría registrados, sin migración de datos.

Antes de desplegar este cambio, publica una versión de `pirry-ledger-standard`
que retire los botones **Solicitar acceso al resumen** y **Ver resumen de
ejemplo** de **Mis solicitudes**. Las versiones que todavía muestran esos
botones recibirán `400` al solicitar el permiso y `404` al abrir el resumen.

Antes de empezar necesitas un usuario **activado** (paso 8) y el token del
Administrador (sección [El primer Administrador](#el-primer-administrador)).

#### RF-GP-01 — un Estándar crea una solicitud y nace en Pendiente

```powershell
$solicitud = Invoke-RestMethod -Uri 'http://localhost:8090/api/permissions/requests' -Method Post `
  -Headers $estHeaders -ContentType 'application/json' `
  -Body (@{ requestedPermission = 'ChangePassword' } | ConvertTo-Json)
```

```
202  {"id":"4b08f67b-60f3-440b-8e15-ad789927bea2"}
```

La solicitud nace en `Pending`. Un permiso que no está en el catálogo se
rechaza con `400` y un mensaje en español, sin crear nada:

```
400  {"message":"El permiso solicitado no existe."}
```

Sin cabecera `Authorization` responde `401` y `{"message":"Sesion no valida."}`.

#### RF-GP-02 — el Administrador ve las pendientes; el Estándar, no las de otros

```powershell
Invoke-RestMethod -Uri 'http://localhost:8090/api/permissions/requests/mine' -Headers $estHeaders
Invoke-RestMethod -Uri 'http://localhost:8090/api/permissions/requests/pending' -Headers $adminHeaders
```

El Estándar recibe `200` con **sus** solicitudes y solo las suyas (el filtro por
solicitante vive en el caso de uso, no en la ruta). Con el mismo usuario
Estándar, la lista global responde:

```
403  {"message":"No tiene permisos para esta operacion."}
```

y el Administrador recibe `200` con todas las que están en `Pending`.

#### RF-GP-03 — aprobar registra quién y cuándo

```powershell
Invoke-WebRequest -Uri "http://localhost:8090/api/permissions/requests/$($solicitud.id)/approve" `
  -Method Post -Headers $adminHeaders
```

```
204
```

```sql
SELECT state, approver_id, approved_at_utc, applied_at_utc
FROM per_permission_requests WHERE id = '<id>';
```

Vuelve `Applied`, con `approver_id` y las dos marcas de tiempo. El aprobador y
el instante los escribe `PermissionRequest.Approve` desde el reloj inyectable
(RD-11), nunca desde la petición.

#### RF-GP-04 — rechazar exige motivo escrito

Sin motivo, o con el motivo vacío, el rechazo **no** se completa:

```
400  {"message":"El motivo del rechazo es obligatorio."}
```

Con motivo, responde `204` y la solicitud queda en `Rejected` con el motivo
guardado:

```sql
SELECT state, approver_id, rejection_reason FROM per_permission_requests WHERE id = '<id>';
```

#### RF-GP-05 — el permiso queda aplicado sin ninguna intervención extra

Después de aprobar `ChangePassword`, el solicitante puede cambiar su contraseña
una vez con `POST /api/auth/change-password`. La sección 3.3 explica el cuerpo
de la petición y cómo comprobar que se consumió la concesión. Facturación aplica
`CancelInvoice:<id>` al aprobar la solicitud y la factura queda en `Cancelled`
en esa misma operación, como se describe en la sección de anulación de facturas.

Para consultar la concesión de cambio de contraseña antes de consumirla:

```sql
SELECT u.email, g.permission_name, g.granted_by_user_id, g.granted_at_utc
FROM per_permission_grants g JOIN ac_users u ON u.id = g.user_id;
```

Una fila por par `(usuario, permiso)`: si el mismo usuario recibe otra
aprobación del mismo permiso, la fila se actualiza en lugar de duplicarse (el
índice único `ux_per_permission_grants_user_permission` lo impide).

#### RF-GP-06 — solo las transiciones de la tabla

Aprobar dos veces la misma solicitud se rechaza y **el estado no cambia**:

```
400  {"message":"Solo se pueden aprobar solicitudes en estado Pendiente."}
```

```sql
SELECT state FROM per_permission_requests WHERE id = '<id>';   -- Applied
```

Lo mismo al aprobar una solicitud ya rechazada: `400` y sigue en `Rejected`. La
tabla de transiciones vive entera en `PermissionRequestStateMachine` (RD-04).

#### RF-GP-07 — nadie resuelve su propia solicitud

**Camino realista (principal).** Un Estándar crea una solicitud, mientras está
`Pending` se le asciende a Administrador, vuelve a iniciar sesión y aun así no
puede resolverla. La regla compara identidades, no roles.

```powershell
# 1. El Estándar crea la solicitud y se queda con el id.
# 2. El Administrador lo asciende (RF-CA-08). Esto invalida su sesión (ADR 009).
Invoke-WebRequest -Uri "http://localhost:8090/api/admin/users/$idEstandar/role" `
  -Method Post -Headers $adminHeaders -ContentType 'application/json' `
  -Body (@{ role = 'Administrator' } | ConvertTo-Json)

# 3. Con el token viejo ya no hay sesión válida.
Invoke-WebRequest -Uri 'http://localhost:8090/me' -Headers $estHeaders
# 401  {"message":"Sesion no valida."}

# 4. Vuelve a iniciar sesión: el token nuevo ya trae el rol nuevo.
Invoke-RestMethod -Uri 'http://localhost:8090/me' -Headers $estHeadersNuevo
# 200  {"name":"Ana","email":"ana@ejemplo.com","role":"Administrator"}

# 5. Intenta aprobar su propia solicitud.
Invoke-WebRequest -Uri "http://localhost:8090/api/permissions/requests/$id/approve" `
  -Method Post -Headers $estHeadersNuevo
# 400  {"message":"No puede resolver su propia solicitud de permiso."}
```

La solicitud sigue en `Pending` y el Administrador original sí puede
resolverla (`204`).

**Camino directo (comprobación corta).** Un Administrador crea una solicitud
para sí mismo e intenta resolverla:

```powershell
Invoke-WebRequest -Uri "http://localhost:8090/api/permissions/requests/$idPropia/approve" `
  -Method Post -Headers $adminHeaders
# 400  {"message":"No puede resolver su propia solicitud de permiso."}
```

Lo mismo al rechazar. Un detalle de orden: si el motivo va vacío, la respuesta
es la del motivo (`"El motivo del rechazo es obligatorio."`), porque la
validación del motivo corre antes que la de auto-resolución; con motivo
presente, la respuesta es la de RF-GP-07.

Un Estándar que intenta aprobar, sin haber sido ascendido, recibe `403` y no un
`400`: el filtro de rol act��a antes de llegar al caso de uso (RD-06).

#### RD-09 — las solicitudes sobreviven al reinicio

Crea una solicitud, anota su estado y para la aplicación (Ctrl+C). Vuelve a
levantarla (paso 7) y comprueba que la solicitud sigue ahí:

```sql
SELECT state, approver_id, rejection_reason, created_at_utc
FROM per_permission_requests ORDER BY created_at_utc;
```

Lo mismo con `per_permission_grants`: las concesiones sobreviven porque las
dos tablas están en PostgreSQL, no en memoria.

#### Nombres de la pieza

El enunciado llama a esta entidad `SolicitudPermiso` y a sus estados `Pendiente`,
`Aprobada`, `Aplicada` y `Rechazada`. En el código, en inglés:

| Enunciado | En el código | Dónde |
|---|---|---|
| `SolicitudPermiso` | `PermissionRequest` | `PirryLedger.Core.Permissions.Domain` |
| `Pendiente` | `PermissionRequestState.Pending` | `PirryLedger.Core.Permissions.Domain.Enums` |
| `Aprobada` | `PermissionRequestState.Approved` | ídem |
| `Aplicada` | `PermissionRequestState.Applied` | ídem |
| `Rechazada` | `PermissionRequestState.Rejected` | ídem |
| Tabla de concesiones | `PermissionGrant` (`per_permission_grants`) | ADR 008 |

### 3.9 Rechazo controlado de la entrada (RD-07, RD-08)

Toda petición con un cuerpo JSON que no se puede leer, o con un `Content-Type`
que la ruta no admite, se rechaza con un mensaje controlado. La respuesta **nunca**
lleva una traza de pila, una ruta de fichero, una consulta SQL ni la cabecera
`Authorization` de la petición, y es idéntica en desarrollo y en producción.

| Entrada | Respuesta | Cuerpo |
|---|---|---|
| Cuerpo ausente, `null`, JSON mal formado o un array donde se espera un objeto | `400` | `{"message":"El cuerpo de la peticion no es valido."}` |
| `Content-Type` distinto de `application/json` (o ausente) en una ruta con cuerpo | `415` | `{"message":"El tipo de contenido debe ser application/json."}` |
| Ruta que no existe | `404` | sin cuerpo |
| Falta la credencial | `401` | `{"message":"Sesion no valida."}` |
| Rol insuficiente | `403` | `{"message":"No tiene permisos para esta operacion."}` |

Para comprobarlo con la API levantada (paso 7):

```powershell
# Cuerpo JSON que no se puede leer -> 400 controlado
Invoke-WebRequest -Uri 'http://localhost:8090/api/auth/login' -Method Post `
  -ContentType 'application/json' -Body '{esto no es json'

# Content-Type que la ruta no admite -> 415 controlado
Invoke-WebRequest -Uri 'http://localhost:8090/api/auth/login' -Method Post `
  -ContentType 'application/x-www-form-urlencoded' -Body 'x=1'
```

Las dos peticiones anteriores **no** devuelven una traza: el cuerpo de la
respuesta es el JSON de la tabla. El mismo comportamiento está cubierto por las
pruebas de `Tests/PirryLedger.Core.AccessControl.Tests/Credencial/PruebasDeManejoDeErroresHttp.cs`,
que corren sin levantar la API.

### 3.10 Reglas de la factura y persistencia (RF-NEG-02, RD-07, RD-09)

Las reglas del negocio viven en el agregado `Invoice`, en el dominio, y se
verifican sin base de datos, sin SMTP y sin levantar la aplicación (RD-12).
Aquí cada criterio se provoca con la suite; los endpoints que exponen estas
reglas por HTTP están en la sección 3.12.

Código: `Src/Business/PirryLedger.Business/PirryLedger.Business.Domain/Entities/`
(`Invoice.cs`, `InvoiceItem.cs`, `InvoicePayment.cs`, `InvoiceEdit.cs`) y
`PirryLedger.Business.Infrastructure/Persistence/`. Pruebas:
`Tests/PirryLedger.Business.Tests/Reglas/` y `.../Persistencia/`.

| Criterio | Qué hace el código | Prueba que lo demuestra |
| Catálogo de productos | `Product` valida nombre, descripción, precio y estado; se persiste en `bil_products` y solo un producto activo puede entrar en una factura | `PruebasDeProductos` |
|---|---|---|
| Emitir exige al menos un ítem y guarda el total | `Issue` rechaza la lista vacía y suma precio por cantidad | `EmitirGuardaLaFacturaConSusItemsYSuTotal`, `EmitirSinItemsSeRechazaYNoCreaNada` |
| El delivery se marca al emitir | `Issue(..., isDelivery)` guarda la marca | `EmitirUnaFacturaDeDeliveryGuardaLaMarca` |
| Cantidad positiva, precio no negativo y dos decimales exactos | `InvoiceItem.Create` valida; nunca redondea | `UnItemConCantidadCeroSeRechaza`, `UnItemConPrecioNegativoSeRechaza`, `UnPrecioConTresDecimalesSeRechaza` |
| Cobro dividido en efectivo con recibido y cambio | `Collect` acepta varios pagos y calcula el cambio | `CobrarEnEfectivoGuardaElRecibidoYElCambio` |
| El recibido no puede ser menor que el monto ni los pagos exceder el total | `Collect` rechaza ambos casos sin cambiar el estado | `CobrarConRecibidoMenorQueElMontoSeRechaza`, `CobrarConUnPagoQueExcedeElTotalSeRechaza` |
| En delivery solo se guarda el monto | `Collect` rechaza recibido y cambio en delivery | `UnaFacturaDeDeliveryNoRegistraRecibidoNiCambio`, `CobrarUnaFacturaDeDeliveryEnEfectivoGuardaSoloElMonto` |
| Cualquier transferencia manda la factura a verificación pendiente | `Collect` mira si algún pago es `Transfer` | `CobrarConTransferenciaPasaAVerificacionPendiente`, `CobrarConEfectivoYTransferenciaPasaAVerificacionPendiente` |
| La deuda exige nombre, de 120 caracteres como máximo | `NormalizeDebtorName` recorta y valida | `DejarComoDeudaSinNombreSeRechaza`, `UnNombreDeDeudorDemasiadoLargoSeRechaza` |
| Un abono solo se registra si la factura está en deuda y no pasa de lo que se debe | `RegisterDebtPayment` comprueba el estado y el saldo antes de agregar | `AbonarUnaFacturaQueNoEstaEnDeudaSeRechaza`, `AbonarUnaFacturaPagadaSeRechazaYNoRegistraElPago`, `UnAbonoMayorQueLoQueSeDebeSeRechaza` |
| Abono nuevo conserva Cash o Transfer, sin recibido ni cambio | `InvoicePayment.Debt` valida método; transferencia queda pendiente | `UnAbonoEnEfectivoConservaMetodoSinRecibidoNiCambio`, `TransferenciaRegistradaNoReduceSaldoYBloqueaMasAbonos` |
| El abono que cubre el total deja la factura pagada | `RegisterDebtPayment` transiciona antes de agregar el pago | `ElAbonoQueCubreElTotalPasaAPagada` |
| Confirmar una transferencia exige verificación pendiente y que cubra el total | `ConfirmTransfer` valida estado y saldo | `ConfirmarUnaTransferenciaFueraDeVerificacionPendienteSeRechaza`, `ConfirmarUnaTransferenciaQueNoCubreElTotalSeRechaza` |
| Rechazar una transferencia deja el pago rechazado, no cuenta y pasa a deuda | `RejectTransfer` solo corre desde verificación pendiente | `RechazarLaTransferenciaDejaElPagoRechazadoYPasaADeuda`, `RechazarUnaTransferenciaFueraDeVerificacionPendienteSeRechaza` |
| Solo una factura de delivery puede quedar no entregada | `MarkAsNotDelivered` delega en la máquina | `MarcarNoEntregadaUnaFacturaQueNoEsDeliverySeRechaza`, `UnaFacturaEnVerificacionPendienteNoSeMarcaComoNoEntregada` |
| Editar solo en `Issued`, con al menos un ítem, con historial e invocación al puerto de aviso | `EditItems` valida, reemplaza los ítems, registra quién y cuándo e invoca `IInvoiceEditedNotifier`; producción registra `NoOpInvoiceEditedNotifier` | `EditarLosItemsDeUnaFacturaEmitidaGuardaElHistorial`, `EditarSinItemsSeRechazaYNoCambiaLaFactura`, `EditarLosItemsFueraDeIssuedSeRechaza`, `EditarAvisaAlAdministradorUnaVez` comprueba la llamada al doble del puerto |
| La factura se guarda y se recupera con sus ítems, pagos e historial | El repositorio y `BusinessDbContext` escriben las cuatro tablas `bil_` | `UnaFacturaGuardadaSeRecuperaConSusItemsYPagosYSuHistorial` |
| El esquema usa snake_case y `numeric(12,2)` | Las configuraciones de EF fijan tabla, columna y tipo | `ElEsquemaUsaNombresEnSnakeCase` |

```powershell
dotnet test Tests\PirryLedger.Business.Tests\PirryLedger.Business.Tests.csproj
```

Salida esperada: **134 pruebas superadas**, 0 con error.

Para ejecutar solo una familia, sin tocar el código:

```powershell
dotnet test Tests\PirryLedger.Business.Tests\PirryLedger.Business.Tests.csproj --filter "FullyQualifiedName~PruebasDeCobro"
dotnet test Tests\PirryLedger.Business.Tests\PirryLedger.Business.Tests.csproj --filter "FullyQualifiedName~PruebasDeDeuda"
dotnet test Tests\PirryLedger.Business.Tests\PirryLedger.Business.Tests.csproj --filter "FullyQualifiedName~PruebasDePersistencia"
```

**Para ver que la suite puede fallar.** Quita la guarda
`if (State != InvoiceState.InDebt)` de `RegisterDebtPayment` en `Invoice.cs` y
vuelve a ejecutar el comando: `AbonarUnaFacturaQueNoEstaEnDeudaSeRechaza` se pone
roja y las otras 133 siguen verdes. Restaura la guarda y vuelve a verde. Lo mismo
pasa con `if (items.Count < 1)` en `EditItems`: sin ella falla
`EditarSinItemsSeRechazaYNoCambiaLaFactura`.

**La persistencia.** La factura se guarda en cuatro tablas propias
(`bil_invoices`, `bil_invoice_items`, `bil_invoice_payments` y
`bil_invoice_edits`), con la migración `20261029150722_InitialBusinessSchema`
que se aplica con el cuarto comando del paso 6. Las columnas siguen
`docs/adr/004-snake-case-column-naming.md`: `debtor_name`, `unit_price`,
`received_amount`, `registered_by_user_id`, `edited_by_user_id`. La prueba de
ida y vuelta usa EF InMemory y comprueba que la factura vuelve con su estado,
sus ítems, sus pagos y su historial; la prueba de esquema construye el modelo de
Npgsql **sin abrir conexión** y comprueba los nombres de tabla y columna y el
tipo `numeric(12,2)`. El guardado real contra PostgreSQL se ejercita en la
sección 3.12.

**Un defecto que apareció al probar por HTTP.** Las cuatro entidades tienen la
clave `Guid` generada por el dominio, pero el modelo no lo declaraba: por
convención EF marca las claves `Guid` como generadas por la base
(`ValueGeneratedOnAdd`). Con esa convención, una fila hija nueva que se agrega a
una factura ya cargada se tomaba por una fila existente y se guardaba con
`UPDATE ... WHERE id = <guid nuevo>`; contra PostgreSQL eso afecta cero filas y
responde `DbUpdateConcurrencyException`, es decir un `500`. EF InMemory no lo
detecta porque su `UPDATE` de una fila inexistente no falla. Las cuatro
configuraciones declaran ahora `ValueGeneratedNever()`, y
`PruebasDePersistencia` lo fija con `UnPagoNuevoDeUnaFacturaCargadaSeGuardaComoFilaNueva`
y `LasClavesLasGeneraElDominioYNoLaBase`. No hay migración: el esquema no
cambia, solo cómo interpreta EF la clave.

La factura se opera por HTTP. La edición invoca `IInvoiceEditedNotifier` y su
implementación de producción, `NoOpInvoiceEditedNotifier`, termina sin generar
un aviso. La prueba de edición comprueba la invocación del puerto mediante un
doble. Los reportes de ventas están implementados conforme a ADR 034; el reporte
de ganancia corresponde a una ampliación posterior.

---

### 3.11 Consumo de una concesión de permiso (RF-GP-05, RF-NEG-06, ADR 011)

Esta sección cubre la pieza de Permissions que la anulación consume. El consumo
se prueba aquí desde la suite; el flujo HTTP completo, con el `403` y el `409`
que piden el permiso, está en la sección 3.12.

Código: `Src/Core/PirryLedger.Core.Contracts/Permissions/PermissionNames.cs`
(construye y valida el nombre), `Src/Core/PirryLedger.Core.Permissions/.../Domain/PermissionCatalog.cs`
(catálogo), `.../Application/Ports/IPermissionGrantRepository.cs`,
`.../Infrastructure/Persistence/PermissionGrantRepository.cs` y
`.../Infrastructure/Security/EfPermissionAuthority.cs`. Pruebas:
`Tests/PirryLedger.Core.Permissions.Tests/Catalogo/PruebasDelCatalogoDePermisos.cs`
y `.../Concesiones/PruebasDeConsumoDeConcesion.cs`.

#### Convención del nombre

El permiso de anular una factura se llama `CancelInvoice:<id de la factura>`,
con el GUID en formato `D` y en minúsculas. Son 50 caracteres y caben en el
`varchar(64)` de `permission_name` (ADR 008). La forma es canónica: mayúsculas,
llaves o espacios se rechazan, para que una factura tenga un solo nombre.

```powershell
# En código (Core.Contracts):
PermissionNames.CancelInvoice(Guid.Parse("11111111-1111-1111-1111-111111111111"))
# => "CancelInvoice:11111111-1111-1111-1111-111111111111"
```

#### El catálogo

`PermissionCatalog` acepta dos clases de nombre: los fijos (`ChangePassword` y `ResetPassword`)
y los que cumplen la regla `CancelInvoice:<guid canónico>`. Cualquier otro
nombre se rechaza con `400` al crear la solicitud. La convención está
implementada dos veces a propósito (`PermissionNames` en Contracts y
`PermissionCatalog` en el dominio), para no crear la referencia
`Permissions.Domain -> Core.Contracts`; la prueba
`PruebasDelCatalogoDePermisos` ata las dos.

#### El consumo

`IPermissionAuthority` gana `ConsumeAsync(userId, permissionName)`:

- borra el par `(user_id, permission_name)` y devuelve `true` si había una fila,
  `false` si no;
- no lanza cuando no hay concesión: \"no tenía el permiso\" es un resultado
  normal, y el mensaje lo decide el caso de uso de la anulación;
- con usuario vacío o nombre vacío devuelve `false` sin tocar la base;
- solo borra el par del usuario que llama.

El orden en la anulación es: resolver la transición a `Cancelled` en memoria,
consumir la concesión, guardar la factura. Si el consumo devuelve `false`, se
rechaza antes de guardar y se pide el permiso (ADR 012). Si el guardado falla
después del consumo, la concesión se pierde (coste aceptado). Sin migración: la
tabla y el índice único ya existen (ADR 008).

#### Cómo probarlo

```powershell
dotnet test Tests\PirryLedger.Core.Permissions.Tests\PirryLedger.Core.Permissions.Tests.csproj
```

Salida esperada: **52 pruebas superadas**, 0 con error (48 anteriores + 2 de
catálogo de contraseñas + 2 de emisión del código al aprobar, descontando
solapamientos: el total del proyecto es 52).

Para ejecutar solo una familia:

```powershell
dotnet test Tests\PirryLedger.Core.Permissions.Tests\PirryLedger.Core.Permissions.Tests.csproj --filter "FullyQualifiedName~PruebasDelCatalogoDePermisos"
dotnet test Tests\PirryLedger.Core.Permissions.Tests\PirryLedger.Core.Permissions.Tests.csproj --filter "FullyQualifiedName~PruebasDeConsumoDeConcesion"
```

**Para ver que la suite puede fallar.** Comenta la línea
`_context.PermissionGrants.Remove(grant)` en `PermissionGrantRepository.ConsumeAsync`
y vuelve a ejecutar el comando: `ConsumirUnaConcesionLaBorraYDevuelveTrue` se pone
roja (la fila sigue en la base) y las otras 47 siguen verdes. Restaura la línea
y vuelve a verde. Lo mismo con la guarda `if (userId == Guid.Empty ...)` de
`EfPermissionAuthority.ConsumeAsync`: sin ella, `LaAutoridadNoConsumeConUsuarioVacio`
falla.

#### Qué NO incluye todavía

La prueba de la carrera de dos consumos simultáneos contra PostgreSQL sigue
pendiente, y la carrera de dos solicitudes de permiso tampoco está cerrada con un
índice único parcial (ADR 012). El aviso al Administrador cuando llega una
solicitud nueva es de la semana 10 (RF-NEG-07).

---

### 3.12 Operaciones del negocio protegidas por acceso (RF-NEG-02, RF-NEG-06, RF-GP-01, RD-06)

Las salidas históricas de esta sección se obtuvieron contra PostgreSQL local.
Los ejemplos de petición se ajustaron al contrato actual mediante revisión del
código; esta corrección documental requiere una nueva ejecución HTTP para
renovar su evidencia. Las rutas viven en
`Src/Business/PirryLedger.Business/PirryLedger.Business.Api/` (RD-01) y solo
traducen HTTP a un caso de uso (RD-02). El acceso no se decide en el endpoint:
cada ruta declara **qué operación es** con `OperationMetadata` y el filtro
consulta la tabla única de `RoleRequirements` (RF-CA-05), la misma de las
secciones 3.4 y 3.8.

#### Las doce rutas y su acceso

| Método | Ruta | Operación | Acceso |
|---|---|---|---|
| `POST` | `/api/billing/invoices` | `IssueInvoice` | `Standard` |
| `POST` | `/api/billing/invoices/{id}/collect` | `CollectInvoicePayment` | `Standard` |
| `POST` | `/api/billing/invoices/{id}/debt` | `LeaveInvoiceAsDebt` | `Standard` |
| `PUT` | `/api/billing/invoices/{id}/items` | `EditInvoiceItems` | `Standard` |
| `POST` | `/api/billing/invoices/{id}/not-delivered` | `MarkInvoiceAsNotDelivered` | `Standard` |
| `POST` | `/api/billing/invoices/{id}/cancel` | `CancelInvoice` | `Standard` |
| `POST` | `/api/billing/invoices/{id}/transfers/confirm` | `ConfirmInvoiceTransfer` | `Administrator` |
| `POST` | `/api/billing/invoices/{id}/transfers/reject` | `RejectInvoiceTransfer` | `Administrator` |
| `POST` | `/api/billing/invoices/{id}/payments` | `RegisterDebtPayment` | `AnySession`, con alcance de sucursal |
| `GET` | `/api/billing/invoices` | `ListInvoices` | `AnySession` |
| `GET` | `/api/billing/invoices/{id}` | `GetInvoice` | `AnySession` |
| `GET` | `/api/billing/invoices/{id}/edits` | `ListInvoiceEdits` | `Administrator` |

`AccessLevel.Standard` es nuevo en esta fase: exige el rol de cajero y, al revés
que `Administrator`, también rechaza a un Administrador. Lo demuestra
`UnAdministradorNoEjecutaUnaOperacionDeCajero`. La prueba
`TodaRutaDeclaraSuOperacion` recorre las rutas reales de `MapBusiness()` igual
que hace con las de acceso y permisos: si una ruta se queda sin declarar, la
suite se pone roja y el mensaje nombra la ruta.

Las dos rutas de lectura declaran `AnySession` (RF-NEG-06). No son rutas sin
comprobación: el conjunto de roles del sistema es cerrado —`Administrator` y
`Standard`—, así que `AnySession` significa «cualquiera de los dos» y el conjunto
de roles admitidos es el conjunto completo de roles que existen. Exigir un rol
concreto dejaría fuera al otro y rompería el uso real: el cajero y el
Administrador acceden según el alcance del repositorio. El Estándar consulta
sus propias facturas de su sucursal; el Administrador tiene alcance global
(ADR 025). Las consultas de deudas tienen su contrato por sucursal (ADR 027).

#### Preparación

Necesitas un usuario **Estándar** activado (paso 8) y el token del Administrador
de la semilla ([El primer Administrador](#el-primer-administrador)). El cajero es
un usuario normal: con el Administrador no se puede emitir ni cobrar, porque esas
operaciones son de mostrador.

Para no repetir `try/catch` en cada llamada, define un ayudante que devuelva el
código y el cuerpo también cuando la respuesta es un rechazo:

```powershell
$base = 'http://localhost:8090'

function Pedir([string]$metodo, [string]$ruta, $cabeceras, $cuerpo) {
    $peticion = @{ Uri = "$base$ruta"; Method = $metodo; Headers = $cabeceras }
    if ($null -ne $cuerpo) {
        $peticion.ContentType = 'application/json'
        $peticion.Body = ($cuerpo | ConvertTo-Json -Depth 8)
    }
    try {
        $r = Invoke-WebRequest @peticion
        [pscustomobject]@{ Codigo = [int]$r.StatusCode; Cuerpo = $r.Content }
    }
    catch {
        $respuesta = $_.Exception.Response
        $texto = (New-Object System.IO.StreamReader($respuesta.GetResponseStream())).ReadToEnd()
        [pscustomobject]@{ Codigo = [int]$respuesta.StatusCode; Cuerpo = $texto }
    }
}

$estHeaders = @{ Authorization = "Bearer $tokenDelEstandar" }
$adminHeaders = @{ Authorization = "Bearer $tokenDelAdministrador" }
$producto = Invoke-RestMethod -Uri "$base/api/admin/products" -Method Post `
    -Headers $adminHeaders -ContentType 'application/json' `
    -Body (@{ name = 'Combo'; description = 'Producto para la prueba'; price = 500 } | ConvertTo-Json)
$combo = @{ isDelivery = $false; items = @(@{ productId = $producto.id; quantity = 1 }) }
```

#### Emitir, cobrar y anular con permiso (RF-NEG-02, RF-NEG-06, RF-GP-01)

El recorrido emite y cobra una factura, solicita la anulación, comprueba el
rechazo del segundo intento y aprueba la solicitud. La aprobación anula la
factura automáticamente (ADR 022).

```powershell
$r = Pedir Post '/api/billing/invoices' $estHeaders $combo
$factura = ($r.Cuerpo | ConvertFrom-Json).id

Pedir Post "/api/billing/invoices/$factura/collect" $estHeaders `
    @{ payments = @(@{ method = 'Cash'; amount = 500; receivedAmount = 500 }) } | Out-Null

Pedir Post "/api/billing/invoices/$factura/cancel" $estHeaders $null
Pedir Post "/api/billing/invoices/$factura/cancel" $estHeaders $null

$pendientes = Invoke-RestMethod -Uri "$base/api/permissions/requests/pending" -Headers $adminHeaders
$solicitud = $pendientes | Where-Object { $_.requestedPermission -eq "CancelInvoice:$factura" }
Invoke-RestMethod -Uri "$base/api/permissions/requests/$($solicitud.id)/approve" -Method Post -Headers $adminHeaders

Pedir Get "/api/billing/invoices/$factura" $estHeaders $null
```

Lo que devuelve cada llamada:

| Llamada | Código | Cuerpo |
|---|---|---|
| Emitir | `201` | La factura completa, en estado `Issued` y con `total` 500.00 |
| Cobrar en efectivo | `200` | `state` `Paid`, `paidAmount` 500.00, `balance` 0.00 |
| Anular sin permiso | `403` | `{"message":"Se envió una solicitud de permiso para anular esta factura. Un Administrador debe aprobarla."}` |
| Consultar tras el rechazo | `200` | La factura **sigue** en `Paid`: el rechazo no cambió nada |
| Anular otra vez | `409` | `{"message":"Ya se envió una solicitud de permiso para anular esta factura; espera la aprobación del Administrador."}` |
| Aprobar la solicitud | `204` | Sin cuerpo |
| Consultar tras la aprobación | `200` | `state` `Cancelled` |

El `403` y el `409` no son un capricho: el primero dice "acabo de pedirlo" y el
segundo "ya lo habías pedido, no hace falta repetirlo". Solo una solicitud
`Pending` bloquea; una `Rejected` deja volver a pedir el permiso (ADR 012). La
factura no cambia en ninguno de los dos rechazos porque el caso de uso consume la
concesión y pide el permiso **antes** de guardar (ADR 011).

Así se ve una factura anulada por este camino:

```json
{"id":"af06bdde-c974-4631-922a-e4016ae7ef0c","state":"Cancelled","isDelivery":false,"issuedAtUtc":"2026-10-31T13:13:43.829192Z","total":500.00,"paidAmount":500.00,"balance":0.00,"debtorName":null,"items":[{"id":"28ce00f9-84f6-4d68-b517-453c87e9e6aa","name":"Combo","unitPrice":500.00,"quantity":1,"lineTotal":500.00}],"payments":[{"id":"dd1af380-45bd-4956-939c-4889240ddc97","kind":"Sale","method":"Cash","status":"Confirmed","amount":500.00,"receivedAmount":500.00,"changeAmount":0.00,"registeredAtUtc":"2026-10-31T13:13:43.9692Z","registeredByUserId":"e3f24770-4944-45b7-961e-37511dcb3394"}]}
```

Y así se comprueba en la base que la solicitud quedó aprobada y que la concesión
no sobrevive al uso:

```sql
SELECT requested_permission, state FROM per_permission_requests WHERE requested_permission LIKE 'CancelInvoice:%';
SELECT count(*) FROM per_permission_grants WHERE permission_name LIKE 'CancelInvoice:%';
```

```
 CancelInvoice:af06bdde-c974-4631-922a-e4016ae7ef0c | Applied
 concesiones_restantes = 0
```

#### Deuda, abonos y transferencias (RF-NEG-02)

```powershell
$r = Pedir Post '/api/billing/invoices' $estHeaders $combo
$deuda = ($r.Cuerpo | ConvertFrom-Json).id
Pedir Post "/api/billing/invoices/$deuda/debt" $estHeaders @{ debtorName = 'Ana Perez' } | Out-Null

```

- Dejar en deuda: `200`, `state` `InDebt`, `debtorName` `Ana Perez`, `balance` 500.00.
- Para abonar se usa ahora el contrato de Práctica 5 descrito al inicio: amount
  y method obligatorio, respuesta DebtSummary. Estándar de la sucursal también
  puede abonar. Las pruebas HTTP reproducibles sustituyen el ejemplo anterior
  sin método y no atribuyen una ejecución manual nueva a esta sección.

Una transferencia nace en verificación pendiente y solo el Administrador la
resuelve:

```powershell
$r = Pedir Post '/api/billing/invoices' $estHeaders $combo
$transferencia = ($r.Cuerpo | ConvertFrom-Json).id
Pedir Post "/api/billing/invoices/$transferencia/collect" $estHeaders `
    @{ payments = @(@{ method = 'Transfer'; amount = 500 }) } | Out-Null

Pedir Post "/api/billing/invoices/$transferencia/transfers/confirm" $estHeaders $null | Out-Null
Pedir Post "/api/billing/invoices/$transferencia/transfers/confirm" $adminHeaders $null | Out-Null
```

- Cobrar con transferencia: `200`, `state` `PendingVerification`.
- Confirmar con el cajero: `403`.
- Confirmar con el Administrador: `200`, `state` `Paid`.
- Rechazar (`/transfers/reject` con `{"debtorName":"Luis Gomez","reason":"No llegó"}`): `200`, `state`
  `InDebt`, y la transferencia queda `Rejected`, así que no cuenta para el pagado.

#### Delivery, edición e historial (RF-NEG-02)

```powershell
$r = Pedir Post '/api/billing/invoices' $estHeaders @{ isDelivery = $true; items = $combo.items }
$delivery = ($r.Cuerpo | ConvertFrom-Json).id
Pedir Post "/api/billing/invoices/$delivery/not-delivered" $estHeaders $null | Out-Null

$r = Pedir Post '/api/billing/invoices' $estHeaders $combo
$editable = ($r.Cuerpo | ConvertFrom-Json).id
$productoEditado = Invoke-RestMethod -Uri "$base/api/admin/products" -Method Post `
    -Headers $adminHeaders -ContentType 'application/json' `
    -Body (@{ name = 'Combo nuevo'; description = 'Producto para la edición'; price = 700 } | ConvertTo-Json)
Pedir Put "/api/billing/invoices/$editable/items" $estHeaders `
    @{ items = @(@{ productId = $productoEditado.id; quantity = 1 }) } | Out-Null

Pedir Get "/api/billing/invoices/$editable/edits" $adminHeaders $null | Out-Null
Pedir Get "/api/billing/invoices/$editable/edits" $estHeaders $null | Out-Null
```

- Marcar no entregada: `200`, `state` `NotDelivered`. Sobre una factura que no es
  de delivery: `400`, `La factura no puede pasar de Paid a NotDelivered.`
- Editar ítems: `200`, `state` `Issued` y `total` 700.
- Historial de edición con el Administrador: `200` con una edición. Con el
  cajero: `403`.

#### Los rechazos que importan (RD-06, RD-07)

- **Sin sesión**: `GET /api/billing/invoices` responde `401` con
  `{"message":"Sesion no valida."}`.
- **Rol insuficiente**: un Administrador emitiendo responde `403` con
  `{"message":"No tiene permisos para esta operacion."}`, igual que un cajero
  confirmando una transferencia.
- **Factura inexistente**: `404` con `{"message":"La factura indicada no existe."}`.
- **Transición prohibida**: `400` con el mensaje de la máquina de estados, sin
  traza ni detalle interno.

#### La salida real del recorrido completo

Estas son las 28 llamadas del guion, tal como salieron contra la API:

```
Emitir (cajero)                        201  state=Issued | total=500
Cobrar efectivo (cajero)               200  state=Paid | paidAmount=500 | balance=0.00
Anular sin permiso (cajero)            403  message=Se envió una solicitud de permiso para anular esta factura. Un Administrador debe aprobarla.
Estado tras el rechazo                 200  state=Paid
Anular otra vez sin permiso            409  message=Ya se envió una solicitud de permiso para anular esta factura; espera la aprobación del Administrador.
Pendientes (admin)                     200  permiso=CancelInvoice:af06bdde-c974-4631-922a-e4016ae7ef0c estado=Pending
Aprobar la solicitud (admin)           204
Anular con permiso (cajero)            200  state=Cancelled
Anular una factura ya anulada          400  message=La factura no puede pasar de Cancelled a Cancelled.
Dejar en deuda (cajero)                200  state=InDebt | debtorName=Ana Perez | balance=500.00
Histórico anterior a Práctica 5: abono parcial admin          200  state=InDebt | paidAmount=100 | balance=400.00
Histórico anterior a Práctica 5: abono total admin            200  state=Paid | paidAmount=500.00 | balance=0.00
Histórico anterior a Práctica 5: abono con cajero             403  (restricción reemplazada por alcance de sucursal)
Marcar no entregada (cajero)           200  state=NotDelivered
No entregada sin delivery              400  message=La factura no puede pasar de Paid a NotDelivered.
Editar items (cajero)                  200  state=Issued | total=700
Historial de edicion (admin)             200  ediciones=1
Historial de edicion (cajero)          403  message=No tiene permisos para esta operacion.
Cobrar con transferencia (cajero)      200  state=PendingVerification
Confirmar transferencia (cajero)       403  message=No tiene permisos para esta operacion.
Confirmar transferencia (admin)        200  state=Paid
Cobrar con transferencia (2)           200  state=PendingVerification
Rechazar transferencia (admin)         200  state=InDebt | debtorName=Luis Gomez
Emitir con rol de Administrador        403  message=No tiene permisos para esta operacion.
Listar facturas (cajero)                 200  facturas=6
Consultar una factura (admin)          200  state=Cancelled
Consultar una factura inexistente      404  message=La factura indicada no existe.
Listar sin sesion                      401  message=Sesion no valida.
```

Los mensajes `Sesion no valida.` y `No tiene permisos para esta operacion.` son
los que hoy devuelve Control de acceso: están escritos sin tildes en el código.

#### Las pruebas de esta fase

```powershell
dotnet test Tests\PirryLedger.Business.Tests\PirryLedger.Business.Tests.csproj
dotnet test Tests\PirryLedger.Core.AccessControl.Tests\PirryLedger.Core.AccessControl.Tests.csproj
```

Salida esperada: **134 pruebas** en Business y **147** en Control de acceso, 0 con
error. Las familias se pueden correr por separado:

```powershell
dotnet test Tests\PirryLedger.Business.Tests\PirryLedger.Business.Tests.csproj --filter "FullyQualifiedName~PruebasDeCasosDeUso"
dotnet test Tests\PirryLedger.Core.AccessControl.Tests\PirryLedger.Core.AccessControl.Tests.csproj --filter "FullyQualifiedName~PruebasDelPuntoUnicoDeAcceso"
```

**Para ver que la suite puede fallar.** Quita la línea del `ConsumeAsync` de
`CancelInvoice` (deja `var consumed = true;`) y vuelve a correr Business: las tres
pruebas de anulación se ponen rojas, porque una factura pagada se anularía sin
permiso. Es la verificación del defecto 4 del enunciado. Restaura la línea y
vuelve a verde. Lo mismo con una ruta: quita el metadato de operación de un
endpoint de `MapBusiness()` y `TodaRutaDeclaraSuOperacion` se pone roja nombrando
la ruta, por ejemplo `/api/billing/invoices/{id:guid}/not-delivered`.

#### Qué NO incluye todavía

- El aviso al Administrador cuando se edita una factura o llega una solicitud de
  permiso: el puerto existe con una implementación vacía (RF-NEG-07, semana 10).
- Los reportes de ventas del día, inversión y ganancia.
- La prueba de las carreras (dos consumos o dos solicitudes simultáneas) contra
  PostgreSQL.
- Cualquier interfaz de usuario: esta entrega se consume como API.

---

### 3.13 Integración real entre Business y Permissions (RF-NEG-06)

La sección 1.4 del enunciado pide una prueba de integración entre las dos
piezas, sin dobles que sustituyan a ninguna de ellas y sin levantar la
aplicación. Vive en `Tests/PirryLedger.Integration.Tests/` y compone:

- **Business real**: `CancelInvoice`, `IssueInvoice`, `CollectInvoicePayment`,
  `InvoiceRepository` y `BusinessDbContext` sobre EF Core en memoria.
- **Permissions real**: `PermissionRequestGateway`, `EfPermissionAuthority`,
  `ApprovePermissionRequest`, `PermissionRequestRepository`,
  `PermissionGrantRepository` y `PermissionsDbContext`, también en memoria.
- **AccessControl**: `Login` y `Authenticate` reales, para que el token del
  Administrator que aprueba salga del mismo caso de uso que en producción. Solo
  se sustituyen sus dos puertos de persistencia (`IUserRepository`,
  `ISessionRepository`) por clases en memoria, igual que hace la suite de
  Permissions: AccessControl no es la pieza que se integra y sus 147 pruebas ya
  cubren esa parte.

Cada operación abre un `DbContext` nuevo, como el scope de una petición HTTP.
No es un detalle de estilo: `CancelInvoice` cambia la factura a `Cancelled` en
memoria, consume la concesión y solo después guarda; con un contexto compartido
un rechazo podría dejar el cambio a medias y la prueba no distinguiría «no se
guardó» de «se guardó y no lo leímos».

```powershell
dotnet test Tests\PirryLedger.Integration.Tests\PirryLedger.Integration.Tests.csproj
```

Salida esperada: **4 pruebas superadas**, 0 con error. Cada una prueba una cara:

| Prueba | Qué demuestra |
|---|---|
| `AnularUnaFacturaPagadaSeRechazaMientrasLaSolicitudNoEstaAprobada` | Cara uno: sin concesión, la anulación se rechaza (`403`, `AlreadyPending = false`), la factura sigue `Paid` y queda una sola solicitud `Pending` con el nombre `CancelInvoice:<id>`. |
| `AprobarLaSolicitudAnulaLaFacturaEnLaMismaOperacion` | Cara dos: al aprobar, la factura queda anulada, la solicitud aplicada y no queda una concesión pendiente de consumo. |
| `ElPermisoDeUnaFacturaNoHabilitaLaAnulacionDeOtra` | El permiso es por factura: el de la primera no anula la segunda, que pide el suyo; el de la primera sigue sirviendo para la primera. |
| `UnSegundoIntentoDeAnularNoDuplicaLaSolicitudPendiente` | El primer intento crea la solicitud (`403`) y el segundo encuentra una pendiente (`409`); sigue habiendo una sola y la factura no cambia. |

**Para ver que esta suite detecta el defecto 4.** En
`Src/Business/PirryLedger.Business/PirryLedger.Business.Application/UseCases/CancelInvoice.cs`,
sustituye la llamada a `_permissions.ConsumeAsync(...)` por `var consumed = true;`
y corre el comando de arriba: las cuatro pruebas de integración se ponen rojas,
porque una factura pagada se anularía sin permiso. Las tres pruebas de anulación
de `PirryLedger.Business.Tests` también fallan. Restaura la línea y vuelve a
verde.

Esta suite no cubre las carreras (dos consumos simultáneos de la misma
concesión) ni la persistencia contra PostgreSQL: eso se verifica en la sección
[3.12](#312-operaciones-del-negocio-protegidas-por-acceso-rf-neg-02-rf-neg-06-rf-gp-01-rd-06)
con la API levantada.

---

### 3.14 Límite de solicitudes por IP

El cupo y la ventana de `POST /api/auth/recovery` y
`POST /api/auth/resend-activation` se configuran con las claves
`PIRRY_LEDGER_AUTH_EMAIL_*`. Cada ruta lleva un contador separado por IP de
conexión. La sincronización de imágenes usa su propio cupo y ventana mediante
`PIRRY_LEDGER_IMAGE_SYNC_*`.

Define los cuatro valores al actualizar una instalación. Los cupos admiten
enteros positivos de hasta 2147483647 y las ventanas admiten enteros de 1 a
35791394 minutos. El Host valida los valores al arrancar. Los contadores se
guardan en memoria y empiezan de cero al recrear la API.

Al superar el cupo, la respuesta es `429` con la cabecera `Retry-After`:

```
429  {"message":"Demasiadas solicitudes. Intente de nuevo mas tarde."}
```

`Retry-After` lleva los segundos que quedan para que termine la ventana, que
es lo que el cliente necesita para saber cuándo reintentar.

Con los valores de la plantilla, haz seis peticiones seguidas a la misma ruta:

```powershell
1..6 | ForEach-Object {
  Invoke-WebRequest -Uri http://localhost:8090/api/auth/resend-activation -Method Post `
    -Body (@{ email = 'ana@ejemplo.com' } | ConvertTo-Json) -ContentType 'application/json'
}
```

Las cinco primeras responden `202` y la sexta responde `429`. Pasados diez
minutos, la ventana se reinicia sola y la API vuelve a responder `202`.

El límite es **por IP y por ruta**: otra IP no se ve afectada, y la recuperación
y el reenvio de activación llevan cada uno su propio contador. Las rutas que no
declaran límite no se tocan.

La IP es la de la conexión. Hoy no hay proxy inverso delante de la API
(ADR 005), así que esa es la del cliente real; cuando lo haya, decidir si se
confía en `X-Forwarded-For` es una decisión aparte.

La implementación está en
`Src/Core/PirryLedger.Core.AccessControl/PirryLedger.Core.AccessControl.Api/Auth/RequestRateLimitMiddleware.cs`
y las pruebas en
`Tests/PirryLedger.Core.AccessControl.Tests/Credencial/PruebasDeLimiteDeSolicitudes.cs`.
El reloj del límite es el `IClock` inyectable (RD-11), así que la ventana de diez
minutos se recorre en las pruebas sin esperar.

```powershell
dotnet test Tests\PirryLedger.Core.AccessControl.Tests\PirryLedger.Core.AccessControl.Tests.csproj --filter "FullyQualifiedName~PruebasDeLimiteDeSolicitudes"
```

### 3.15 Imágenes del catálogo

Cada producto del catálogo puede tener una foto. Business registra la
asociación en `bil_product_images`. Files prepara los bytes y los guarda en un
bucket **privado** de Cloudflare R2 (ADR 015 y ADR 039).

Lo que resuelve:

- La **clave** y la **versión** de la imagen viven en la base de datos propia.
  La versión es el `sha256` de los bytes guardados y la calcula el servidor.
- El bucket es **privado**: no hay URL pública. Para leer una foto hace falta
  una **firma** que genera el servidor.
- La firma dura `PIRRY_LEDGER_IMAGE_SIGNATURE_MINUTES` (la plantilla propone 15) y
  **solo se firma lo que el cliente no tiene**.
- El cliente **no dice qué fotos tiene**: manda el **cursor** que el servidor le
  dio la última vez y recibe lo que cambió. El delta lo calcula el servidor con
  su propio historial, así que el backend no depende de lo que afirme el
  cliente.
- Al subir la foto se le **quitan los metadatos** (EXIF, XMP, IPTC y texto de
  PNG): una foto de celular no sale del sistema con las coordenadas GPS.
- **Solo un Administrador** sube, reemplaza o quita fotos. Cualquier sesión
  válida las puede ver y sincronizar. El rechazo por rol ocurre **en el
  servidor**, antes de que la ruta lea el archivo: una petición de un Estándar
  con una foto de 6 MiB recibe `403` y no `413`.
- Antes de leer el archivo se comprueba que **el producto existe y está
  activo**: una subida a un producto que no existe recibe `404` sin leer el
  cuerpo.

#### Preparación

Hace falta un bucket **privado** en Cloudflare y un token de API de R2 limitado
a ese bucket, con lectura y escritura de objetos. Las siete variables van en el
`.env` (paso 4). Si falta alguna, el arranque muestra el siguiente
mensaje. Revisa las siete claves de imágenes de la tabla de configuración.

```powershell
dotnet run --project Src\Host\PirryLedger.Host
```

```
Para iniciar el servicio, completa la configuración del almacenamiento y los límites de las imágenes del catálogo.
```

Con el bucket listo, la migración añade las dos tablas nuevas:

```powershell
$env:ConnectionStrings__PirryLedger = 'Host=localhost;Port=5432;Database=pirry_ledger;Username=<usuario>;Password=<contrasena>'
dotnet ef database update --project Src/Business/PirryLedger.Business/PirryLedger.Business.Infrastructure
```

#### Subir una foto

Con el token de un Administrador y la foto en el disco:

```powershell
curl.exe -X PUT "http://localhost:8090/api/admin/products/$id/image" `
  -H "Authorization: Bearer $token" `
  -F "file=@C:\ruta\combo.jpg"
```

```
{"productId":"...","imageKey":"products/.../....jpg","version":"9f2c...","contentType":"image/jpeg","sizeBytes":48213,"revision":12}
```

Lo que se puede ver en cada caso:

| Qué se manda | Qué responde |
|---|---|
| Una JPEG, PNG o WebP de hasta 5 MiB | `200` con la clave y la versión |
| Un archivo que no es una imagen | `415` |
| Una imagen con la estructura rota | `415` |
| Un archivo de más de 5 MiB | `413` |
| Un producto que no existe | `404` |
| Un producto inactivo | `400` |
| La misma foto otra vez | `200` sin cambios: no se sube ni se borra nada |
| El token de un Estándar | `403` |

Un archivo que no es una imagen se descubre por sus **bytes**, no por el
`Content-Type` que declara la petición: un texto con `Content-Type: image/jpeg`
se rechaza con `415`.

#### Ver y sincronizar las fotos

El catálogo lleva la referencia de cada foto, pero **nunca una firma**:

```powershell
Invoke-RestMethod -Uri http://localhost:8090/api/billing/products `
  -Headers @{ Authorization = "Bearer $token" }
```

```json
[ { "id": "...", "name": "Combo", "description": "...", "price": 500, "isActive": true,
    "imageKey": "products/.../....jpg", "imageVersion": "9f2c..." } ]
```

La sincronización devuelve lo que cambió desde el cursor:

```powershell
Invoke-RestMethod -Uri http://localhost:8090/api/billing/product-images/sync `
  -Method Post -Headers @{ Authorization = "Bearer $token" } `
  -ContentType 'application/json' -Body '{"since":12}'
```

```json
{ "fullSync": false,
  "revision": 15,
  "upserts": [ { "productId": "...", "imageKey": "...", "version": "...",
                 "contentType": "image/jpeg", "sizeBytes": 48213,
                 "signedUrl": "https://...&X-Amz-Signature=...", "expiresAtUtc": "..." } ],
  "removed": [ "products/.../....jpg" ] }
```

- `upserts` son las fotos que el cliente **no** tiene, con su firma. La firma
  caduca en `expiresAtUtc`.
- `removed` son las claves que el cliente tiene que **borrar** de su caché: las
  fotos que se quitaron y las de los productos que se desactivaron.
- Sin `since` (o con `since` ausente) la respuesta es una **sincronización
  completa**: `fullSync` vale `true`, vienen todas las fotos de los productos
  activos y `removed` viene vacío. El cliente borra su caché y la reconstruye.
- Un `since` posterior a la revisión actual se rechaza con `400`: ese cursor no
  lo emitió el servidor.

El cursor es un número que emite el servidor. Como el servidor lleva un
contador global de revisiones y reserva el número **en la misma transacción**
que escribe el cambio, las revisiones se confirman en orden: el cliente no se
puede saltar ningún cambio por el camino.

Cuando un producto se desactiva, su foto sale del conjunto y el cliente la
borra. El archivo **sigue en el bucket**: al reactivarlo, el producto la vuelve
a necesitar y la foto vuelve a entrar en el conjunto.

#### Quitar una foto

```powershell
curl.exe -X DELETE "http://localhost:8090/api/admin/products/$id/image" `
  -H "Authorization: Bearer $token"
```

Responde `204`. Si el producto no tiene foto, `404`.

#### Límites

| Límite | Valor |
|---|---|
| Cuerpo de una petición, en general | 1 MiB |
| Cuerpo de la subida de una foto | 5 MiB + 64 KiB de cabeceras del formulario |
| Tamaño de una foto | 5 MiB (`PIRRY_LEDGER_IMAGE_MAX_BYTES`) |
| Duración de la firma | 15 minutos (`PIRRY_LEDGER_IMAGE_SIGNATURE_MINUTES`) |
| Sincronizaciones por IP | Cupo y ventana de `PIRRY_LEDGER_IMAGE_SYNC_*`. Ejemplo de la plantilla de 20 cada 10 minutos (`429` con `Retry-After`). |

Los cinco MiB están pensados para una foto de 1920×1080 en JPEG, WebP o PNG
razonable.

El límite de la sincronización va **por IP y por ruta**: con una tablet por
sucursal, la IP identifica al mostrador, así que el límite no bloquea a otro
empleado de la misma sucursal. Una tablet que abre la aplicación unas pocas
veces no llega a veinte.

#### Lo que no incluye

- **Los metadatos se quitan, pero la imagen no se re-codifica.** Un archivo
  pequeño que declara unas dimensiones enormes no se decodifica nunca: se
  comprueban los bytes mágicos y la estructura, no los píxeles. Un archivo con
  la estructura correcta pero que no se puede mostrar se guarda igual.
- **El contenido de la foto no se revisa.** Se comprueba que sea una imagen
  estructuralmente válida y se le quitan los metadatos, pero **no** se busca
  texto ni se decodifica. Los bytes que quedan fuera de la imagen se
  descartan: en JPEG y en PNG, los que van después del final; en WebP, los que
  van después del tamaño que declara la cabecera RIFF. Un WebP que declara más
  bytes de los que tiene se rechaza con `415`.
- **Los objetos huérfanos se quedan en el bucket.** Si el borrado de un objeto
  falla, el objeto ocupa espacio y nada más: se anota su clave en el log. No
  hay limpieza automática todavía.
- **La caché y las miniaturas del teléfono** son trabajo del cliente, que es la
  siguiente iteración.

#### Las pruebas

```powershell
dotnet test Tests/PirryLedger.Business.Tests/PirryLedger.Business.Tests.csproj --configuration Release --filter "FullyQualifiedName~Imagenes"
dotnet test Tests/PirryLedger.Core.Files.Tests/PirryLedger.Core.Files.Tests.csproj --configuration Release --filter "FullyQualifiedName~PruebasDeAlmacenamientoDeImagen|FullyQualifiedName~PruebasDeMetadatosDeImagen|FullyQualifiedName~PruebasDeDependencias"
```

Business prueba el historial, la subida, la auditoría, la activación y la
sincronización. Files prueba la preparación, la firma y los límites entre
proyectos. Las suites usan dobles y se ejecutan sin PostgreSQL ni un bucket
real (RD-12).

Las pruebas de acceso (`PruebasDeAccesoALasRutasDeImagenes`) sí levantan la
aplicación, pero en memoria (`TestServer`): hacen peticiones HTTP de verdad
contra las rutas de verdad, con la cabecera `Authorization` y el filtro de
acceso de verdad. Comprueban que sin sesión la respuesta es `401`, que el
token de un Estándar recibe `403`, que el del Administrador sube la foto, y
que la sincronización aplica el límite configurado por IP.

---

## 4. Referencia

### Endpoints de acceso Control
| Método | Ruta | Qué hace |
|---|---|---|
| `POST` | `/api/auth/resend-activation` | Reenvía el enlace. La respuesta es idéntica exista o no el email. Límite por IP de `PIRRY_LEDGER_AUTH_EMAIL_*` (`429` con `Retry-After`). |
| `GET` | `/activate?token=<valor>` | Activa la cuenta con el token del enlace. |
| `POST` | `/api/auth/login` | Devuelve el token de sesión en el body de la respuesta. |
| `POST` | `/api/auth/logout` | Cierra la sesión del token que llega en la cabecera. Responde `204` siempre. |
| `POST` | `/api/auth/recovery` | Pide la recuperación. Para un Estándar crea una solicitud `ResetPassword` pendiente; para un Administrador emite el código. Responde igual exista o no el email. Límite por IP de `PIRRY_LEDGER_AUTH_EMAIL_*` (`429` con `Retry-After`). |
| `POST` | `/api/auth/reset-password` | Consume el código y establece una contraseña nueva. El plazo depende de la configuración que había al emitirlo. |
| `POST` | `/api/auth/change-password` | Cambia la contraseña propia y exige la contraseña actual. Un Estándar necesita la concesión `ChangePassword` (`403` al pedirla, `409` si ya hay una pendiente). |
| `GET` | `/me` | Nombre, email y role del usuario autenticado. Exige `Authorization: Bearer <token>`. |

### Endpoint de auditoría

| Método | Ruta | Qué hace |
|---|---|---|
| `GET` | `/api/audit` | Consulta administrativa del historial, filtrable por `actorId`, `entity`, `from` y `to`; paginación con `offset` y `pageSize`. No expone operaciones de escritura. |

### Endpoints de la Asignación 2 (gestión de permisos)

Estos endpoints llegaron con el PR #39 (`feature/permissions-pipeline`) y hoy
forman parte de la API junto con los de Control de acceso. La lista siguiente
es la **API vigente de esta pieza**; la sección 3.8 explica cómo provocar cada
uno de sus criterios. Los tokens son los mismos que en la sección anterior.

| Método | Ruta | Qué hace |
|---|---|---|
| `POST` | `/api/permissions/requests` | Crea una solicitud de permiso. Cuerpo `{"requestedPermission":"ChangePassword"}`. Responde `202` con el id. |
| `GET` | `/api/permissions/requests/mine` | Lista las solicitudes del solicitante actual. Responde `200`. |
| `GET` | `/api/permissions/requests/pending` | Lista solicitudes en `Pending`. Exige `Administrator`. |
| `POST` | `/api/permissions/requests/{id}/approve` | Aprueba una solicitud pendiente. Aplica el permiso en la misma operación. Responde `204`. |
| `POST` | `/api/permissions/requests/{id}/reject` | Rechaza con motivo escrito. Cuerpo `{"reason":"..."}`. Responde `204`. |

### Catálogo de productos

| Método | Ruta | Qué hace |
|---|---|---|
| `POST` | `/api/admin/products` | Crea un producto. Cuerpo `{"name":"Combo","description":"...", "price":500}`. Exige `Administrator`. Responde con la referencia de su imagen si la tiene. |
| `PUT` | `/api/admin/products/{id}` | Actualiza nombre, descripción y precio. Exige `Administrator`. |
| `POST` | `/api/admin/products/{id}/active` | Activa o desactiva un producto. Cuerpo `{"isActive":false}`. Exige `Administrator`. |
| `GET` | `/api/billing/products` | Lista el catálogo. Cualquier sesión válida. Cada producto lleva `imageKey` e `imageVersion`, que son `null` si no tiene foto. Nunca lleva firmas. |
| `PUT` | `/api/admin/products/{id}/image` | Sube o reemplaza la foto. `multipart/form-data` con la parte `file`. Exige `Administrator`. Responde `200` con la clave, la versión y la revisión. Si el producto no existe, `404`; si está inactivo, `400`: en los dos casos el archivo no se lee. |
| `DELETE` | `/api/admin/products/{id}/image` | Quita la foto. Exige `Administrator`. Responde `204` o `404` si no tenía foto. |
| `POST` | `/api/billing/product-images/sync` | Sincroniza las fotos. Cuerpo `{"since":12}` o vacío para una sincronización completa. Cualquier sesión válida. Responde con `upserts` (las fotos nuevas, con su firma) y `removed` (las claves que hay que borrar). Límite por IP de `PIRRY_LEDGER_IMAGE_SYNC_*` (`429` con `Retry-After`). |

### Endpoints del Manejador de documentos

Pieza 3 del Core. Todas exigen `Authorization: Bearer <token>`; ninguna se abre
sin sesión.

| Método | Ruta | Qué hace |
|---|---|---|
| `POST` | `/api/documents` | Sube un documento. `multipart/form-data` con una sola parte llamada `file`, de cualquier tipo, hasta el límite documental configurado. Responde `201` con el registro. `400` sin archivo o con el archivo vacío; `413` si supera el tope; `503` si el almacenamiento no está configurado o no responde. |
| `GET` | `/api/documents` | Lista. Un Estándar ve solo los suyos; un Administrator ve los de todos. Nunca incluye eliminados. Responde `200`. |
| `GET` | `/api/documents/{id}/download` | Descarga los bytes como adjunto. Solo el dueño o un Administrator: a otro Estándar se le rechaza con `403`. `404` si no existe o está eliminado; `503` si el almacenamiento falla. |
| `DELETE` | `/api/documents/{id}` | Eliminación lógica: el registro y el objeto siguen existiendo y el documento sale del listado. Solo el dueño o un Administrator. Responde `204`; `403` a otro Estándar; `404` si no existe. |

### Endpoints del negocio (facturas)

Estos endpoints llegaron con la fase 4 de la Práctica 3
(`feature/business-operations`). La sección 3.12 explica cómo provocar cada
criterio y qué rol exige cada uno. Todos piden `Authorization: Bearer <token>`.

| Método | Ruta | Qué hace |
|---|---|---|
| `POST` | `/api/billing/invoices` | Exige `Standard` y toma su sucursal de la sesión. Emite una factura seleccionando productos activos. Cuerpo `{"isDelivery":false,"items":[{"productId":"<guid>","quantity":1}]}`. Responde `201` con la factura y conserva el nombre/precio aplicados. |
| `POST` | `/api/billing/invoices/{id}/collect` | Cobra la factura. Cuerpo `{"payments":[{"method":"Cash","amount":500,"receivedAmount":600}]}`. Responde `200`. |
| `POST` | `/api/billing/invoices/{id}/debt` | Deja la factura en deuda. Cuerpo `{"debtorName":"Ana Perez","payments":[]}`. Responde `200`. |
| `PUT` | `/api/billing/invoices/{id}/items` | Reemplaza los ítems de una factura emitida y guarda el historial. Responde `200`. |
| `POST` | `/api/billing/invoices/{id}/not-delivered` | Marca como no entregada una factura de delivery. Responde `200`. |
| `POST` | `/api/billing/invoices/{id}/cancel` | Anula. Desde `Issued` responde `200`; desde `Paid` o `InDebt` exige la concesión `CancelInvoice:<id>` y, si no la hay, responde `403` o `409` con el mensaje del permiso. |
| `POST` | `/api/billing/invoices/{id}/transfers/confirm` | Confirma una transferencia en verificación pendiente. Exige `Administrator`. Responde `200`. |
| `POST` | `/api/billing/invoices/{id}/transfers/reject` | Rechaza la transferencia y deja la factura en deuda. Cuerpo `{"debtorName":"...","reason":"..."}`; motivo obligatorio. Exige `Administrator`. Responde `200`. |
| `POST` | `/api/billing/invoices/{id}/payments` | Registra abono: amount y method (Cash o Transfer). Estándar de sucursal o Administrador; responde 200 con DebtSummary. |
| `GET` | `/api/billing/invoices` | Lista las facturas con sus ítems y pagos. Cualquier sesión válida. Responde `200`. |
| `GET` | `/api/billing/invoices/{id}` | Devuelve una factura. Cualquier sesión válida. Responde `200` o `404`. |
| `GET` | `/api/billing/invoices/{id}/edits` | Historial de edición. Exige `Administrator`. Responde `200`. |

### Endpoints de administración

| Método | Ruta | Qué hace |
|---|---|---|
| `POST` | `/api/admin/users` | Crea un usuario y encola el email de activación. Cuerpo `{"name":"...","email":"...","password":"...","branchId":"<guid de sucursal física activa>"}`, sin `role`. Responde `201` con el `id`. |
| `GET` | `/api/admin/users` | Lista usuarios con role y status. Exige Administrador. |
| `POST` | `/api/admin/users/{id}/role` | Cambia el role de otro usuario. Exige Administrador. |
| `POST` | `/api/admin/users/{id}/deactivate` | Desactiva otro usuario e invalida sus sesiones. Exige Administrador. |
| `POST` | `/api/admin/users/{id}/reactivate` | Reactiva otro usuario. Exige Administrador. |
| `POST` | `/api/admin/users/{id}/unlock` | Desbloquea una cuenta bloqueada. Responde `204` siempre, sea cual sea su estado. Exige Administrador. |
| `POST` | `/api/admin/users/{id}/force-reset` | Invalida la contraseña anterior, concede `ResetPassword` y encola un código nuevo. Exige Administrador. |

### Esquema de la base de datos

Las cinco piezas comparten la misma base PostgreSQL, pero cada una es dueña de
sus propias tablas. Las tres tablas de tokens y sesiones pertenecen a
AccessControl; la cola pertenece a Notifications; las dos de solicitudes y
concesiones pertenecen a Permissions; las de facturas, el catálogo y las
imágenes pertenecen a Business; y `doc_documents` pertenece al Manejador de
documentos. La cola de email no tiene una clave foránea hacia `ac_users`: el
vínculo entre ambos módulos ocurre mediante la operación que encola el email, no
mediante una relación directa entre tablas. Lo mismo pasa con las facturas y con
los documentos: no hay clave foránea hacia `ac_users` ni hacia `ac_branches`,
porque una pieza no puede depender de las tablas de otra (RD-03).

```mermaid
erDiagram
    ac_users {
        uuid id PK
        string name
        string email UK
        string password_hash
        string role
        boolean active
        datetime created_at_utc
        datetime password_changed_at_utc "nullable"
        int credential_version
        int failed_attempts
        datetime locked_until_utc "nullable"
    }

    ac_recovery_codes {
        uuid id PK
        uuid user_id FK
        string code_hash
        datetime issued_at_utc
        datetime expires_at_utc
        datetime used_at_utc "nullable"
    }

    ac_activation_tokens {
        uuid id PK
        uuid user_id FK
        string token_hash
        datetime issued_at_utc
        datetime expires_at_utc
        datetime used_at_utc "nullable"
    }

    ac_sessions {
        uuid id PK
        uuid user_id FK
        string token_hash
        datetime issued_at_utc
        datetime expires_at_utc
        datetime closed_at_utc "nullable"
        int credential_version
    }

    not_email_queue {
        uuid id PK
        string recipient
        string subject
        string body
        int status
        int attempts
        datetime created_at_utc
        datetime sent_at_utc "nullable"
        string last_error "nullable"
    }

    per_permission_requests {
        uuid id PK
        uuid requester_id
        string requested_permission
        string state
        uuid approver_id "nullable"
        string rejection_reason "nullable"
        datetime created_at_utc
        datetime approved_at_utc "nullable"
        datetime applied_at_utc "nullable"
        datetime rejected_at_utc "nullable"
    }

    per_permission_grants {
        uuid id PK
        uuid user_id
        string permission_name
        datetime granted_at_utc
        uuid granted_by_user_id "nullable"
    }

    bil_invoices {
        uuid id PK
        int state
        datetime issued_at_utc
        boolean is_delivery
        string debtor_name "nullable"
    }

    bil_invoice_items {
        uuid id PK
        uuid invoice_id FK
        string name
        numeric unit_price
        int quantity
    }

    bil_invoice_payments {
        uuid id PK
        uuid invoice_id FK
        int kind
        int method
        int status
        numeric amount
        numeric received_amount "nullable"
        numeric change_amount "nullable"
        datetime registered_at_utc
        uuid registered_by_user_id
        datetime resolved_at_utc "nullable"
        uuid resolved_by_user_id "nullable"
        string rejection_reason "nullable"
    }

    bil_invoice_edits {
        uuid id PK
        uuid invoice_id FK
        datetime edited_at_utc
        uuid edited_by_user_id
        int item_count
    }

    bil_products {
        uuid id PK
        string name UK
        string description "nullable"
        numeric price
        boolean is_active
        bigint image_revision
    }

    bil_product_images {
        uuid id PK
        uuid product_id FK
        string image_key
        string version
        string content_type
        int size_bytes
        bigint revision_added
        bigint revision_removed "nullable"
        datetime created_at_utc
        datetime removed_at_utc "nullable"
    }

    bil_image_revision {
        int id PK
        bigint value
    }

    doc_documents {
        uuid id PK
        string name
        string content_type
        bigint size_bytes
        uuid uploaded_by
        uuid branch_id
        string storage_key UK
        datetime uploaded_at_utc
        datetime deleted_at_utc "nullable"
        uuid deleted_by "nullable"
    }

    ac_users ||--o{ ac_recovery_codes : "tiene"
    ac_users ||--o{ ac_activation_tokens : "tiene"
    ac_users ||--o{ ac_sessions : "tiene"
    bil_invoices ||--o{ bil_invoice_items : "tiene"
    bil_invoices ||--o{ bil_invoice_payments : "tiene"
    bil_invoices ||--o{ bil_invoice_edits : "tiene"
    bil_products ||--o{ bil_product_images : "tiene"
```

`password_hash`, `code_hash` y `token_hash` almacenan hashes, no
valores secretos en claro. `status` de `not_email_queue` usa `0 = Pending`,
`1 = Processing` y `2 = Sent`. `state` de `per_permission_requests` usa
`Pending`, `Approved`, `Applied` y `Rejected`.

En las tablas de facturas, `state` de `bil_invoices` guarda el ordinal de
`InvoiceState` y `kind`, `method` y `status` de `bil_invoice_payments` los de
sus enums: `0 = Sale, 1 = Debt`; `0 = Cash, 1 = Transfer, 2 = None`;
`0 = Registered, 1 = Confirmed, 2 = Rejected`. Los cuatro montos
(`unit_price`, `amount`, `received_amount` y `change_amount`) son
`numeric(12,2)`: dos decimales exactos, nunca redondeados.

### Tabla de documentos

`doc_documents` (ADR 017): el registro del Manejador de documentos. Los bytes
**no** están aquí; están en SeaweedFS, en el volumen `pirry-ledger-documents`.

| Columna | Para qué |
|---|---|
| `id` | `uuid`, clave primaria. |
| `name` | `varchar(255)`. El nombre original del archivo. Se guarda para mostrarlo y para la descarga; nunca se usa como ruta. |
| `content_type` | `varchar(255)`. El tipo declarado por el cliente. Es informativo: no se confía en él al servir el archivo. |
| `size_bytes` | `bigint`. Tamaño de los bytes guardados. El máximo se toma de la configuración al subir. |
| `uploaded_by` | `uuid`. Quién lo subió. Sin clave foránea (RD-03); la identidad viene de la sesión. |
| `branch_id` | `uuid`. La sucursal de la sesión. Para un Administrador es la sucursal global `Todas` (`00000000-0000-0000-0000-000000000001`). |
| `storage_key` | `varchar(255)`, único. La clave del objeto en SeaweedFS: `documents/{guid}`. |
| `uploaded_at_utc` | `timestamp with time zone`. Del reloj inyectado (RD-11). |
| `deleted_at_utc` | `timestamp with time zone`, nulo mientras está vigente. La eliminación es lógica (RF-DOC-04). |
| `deleted_by` | `uuid`, nulo mientras está vigente. Quién lo eliminó. |

Índices: `ux_doc_documents_storage_key` (único), `ix_doc_documents_uploader`
(`uploaded_by`, `uploaded_at_utc`) para el listado de un Estándar y
`ix_doc_documents_deleted_at` para excluir los eliminados.

### Tablas de las imágenes del catálogo

| Tabla | Columna | Para qué |
|---|---|---|
| `bil_product_images` | `id` | `uuid`, clave primaria. Es también la parte variable de la clave del objeto en el bucket. |
| | `product_id` | `uuid`, clave foránea a `bil_products` con borrado en cascada. |
| | `image_key` | `varchar(255)`. La clave del objeto: `products/{productId}/{id}.{ext}`. |
| | `version` | `varchar(64)`. El `sha256` de los bytes guardados, en hexadecimal minúsculas. |
| | `content_type` | `varchar(32)`. `image/jpeg`, `image/png` o `image/webp`. |
| | `size_bytes` | `integer`. Tamaño de los bytes guardados. |
| | `revision_added` | `bigint`. Revisión global en la que la foto entró al conjunto. |
| | `revision_removed` | `bigint`, nullable. Revisión en la que salió del conjunto; vacía mientras siga dentro. |
| | `created_at_utc`, `removed_at_utc` | Del reloj inyectable (RD-11). |
| `bil_image_revision` | `id` | `integer`, clave primaria. Siempre vale `1`: es una sola fila. |
| | `value` | `bigint`. El contador global de revisiones. |

El índice único `ux_bil_product_images_vigente` es **parcial**: cubre
`product_id` donde `revision_removed IS NULL`, así que un producto tiene como
mucho una foto vigente. Las fotos que ya salieron del conjunto se quedan como
historial y puede haber varias para el mismo producto.

El historial de revisiones permite sincronizar las tablets. Cada subida
inserta una fila y el retiro registra la revisión en la fila anterior. Los
eventos con el actor del cambio se conservan en `aud_entries`, en la misma
transacción PostgreSQL que confirma el cambio del catálogo (ADR 039).

Las cuatro columnas que apuntan a un usuario (`requester_id`, `approver_id`,
`user_id` y `granted_by_user_id`) **no tienen clave foránea** en la base: la
integridad la aporta la aplicación, que toma las dos identidades de la sesión
autenticada y no del cuerpo de la petición. La razón está en
`docs/current-iteration.md`, sección "Deferred".

La tabla `ac_sessions` de esta fase queda así:

| Columna | Tipo | Para qué |
|---|---|---|
| `id` | `uuid` | Clave primaria. |
| `user_id` | `uuid` | Dueño de la sesión. Clave foránea con borrado en cascada. |
| `token_hash` | `varchar(128)` | SHA-256 del token en hexadecimal. **Único**, nunca el token en claro. |
| `issued_at_utc` | `timestamptz` | Cuándo se creó la sesión. |
| `expires_at_utc` | `timestamptz` | Vencimiento absoluto calculado al emitir la sesión con la vigencia configurada. |
| `closed_at_utc` | `timestamptz` | Cuándo se cerró. Nulo si sigue abierta. |
| `credential_version` | `integer` | Copia de la del usuario al emitirla. Si no coinciden, la sesión ya no vale. |

Índices: único sobre `token_hash`, uno sobre `user_id` y uno sobre
`expires_at_utc` para poder limpiar las vencidas más adelante.

La tabla `ac_users` conserva `password_changed_at_utc` como `timestamptz`
nullable. Permanece en `NULL` mientras la cuenta conserve su contraseña inicial y
se actualiza desde `Cambiarpassword` cuando la contraseña se reemplaza por
recuperación, cambio autenticado o restablecimiento forzado.

`not_email_queue` tiene las columnas que exige el diseño: `id`,
`recipient`, `subject`, `body`, `status`, `attempts`, `created_at_utc`,
`sent_at_utc` y `last_error`, además de los vínculos notificables y las fechas
`last_attempt_at_utc` y `status_changed_at_utc`. Práctica 5 escribe error seguro,
limita intentos y expone metadatos solo al Administrador (ADR 031).

### Qué NO incluye

- **Limpieza de las sesiones vencidas.** Las filas se quedan en `ac_sessions`.
  El índice sobre `expires_at_utc` está para hacerlo después; esta fase no borra nada
  por su cuenta.
- **Renovación de la sesión.** El vencimiento es absoluto: usar el token no lo
  estira. Se decidió así a propósito y está en
  `docs/adr/001-session-credential.md`.
- **Reenvío manual de fallidos o inciertos.** La cola de Práctica 5 permite
  consultar esos estados, sin volver a enviar mensajes terminales.
- **Registros de auditoría** de las operaciones administrativas (RF-CA-08,
  RF-CA-13 y RF-CA-20). Se incorporaron posteriormente en la Asignación 4.
- **Frontend.** El frontend es la aplicación Flutter, en los repositorios
  `pirry-ledger-mobile` (fuera de este repositorio). La API sigue siendo el
  contrato.
- **Limpieza automática de los objetos huérfanos** del bucket de imágenes. Si el
  borrado de un objeto falla, el objeto se queda ahí y se anota su clave en el
  log (ADR 015).
- **Miniaturas y varios tamaños** de la misma foto, y la re-codificación de la
  imagen. Se guarda el archivo tal cual, con los metadatos quitados.
- **La caché del cliente** de las imágenes: es trabajo del teléfono, que es la
  siguiente iteración.
- **Auditoría de subidas y eliminaciones de documentos** (RF-DOC-06). Se
  incorporó posteriormente con la Pieza 6 en la Asignación 4.
- **Documentos adjuntos a una entidad del negocio** (RF-NEG-10): es opcional y
  hoy no está en uso.
- **Firmas de descarga y acceso directo del cliente a SeaweedFS.** La descarga
  pasa por la API, que es donde se comprueba la propiedad del documento.
- **Borrado físico de los documentos y limpieza de objetos huérfanos.** La
  eliminación es lógica: el registro y el objeto siguen existiendo (RF-DOC-04).
- **Despliegue en la nube.** Esta versión corre en Docker; el despliegue queda
  fuera de la práctica.

### Clasificación del catálogo

La migración crea las tablas de clasificación vacías. El Administrador crea las categorías y subcategorías. Standard consulta la clasificación guardada.
Los productos existentes aparecen como **Sin categoría** hasta que se les
asigne una subcategoría. Al crear o editar un producto, la descripción es
obligatoria.

| Método | Ruta | Uso |
| --- | --- | --- |
| GET | /api/billing/categories | Lista las categorías con sus subcategorías. Requiere sesión. |
| POST | /api/admin/categories | Crea una categoría. Cuerpo `{"name":"Comidas"}`. |
| PUT | /api/admin/categories/{id} | Cambia el nombre de una categoría. |
| POST | /api/admin/categories/{id}/subcategories | Crea una subcategoría. Cuerpo `{"name":"Postres"}`. |
| PUT | /api/admin/categories/{id}/subcategories/{subcategoryId} | Cambia el nombre de una subcategoría. |

Las escrituras de clasificación requieren el rol Administrador. Las rutas de
productos aceptan `subcategoryId` al crear o editar. En una edición, omitir
el campo conserva la asignación y enviar `null` la quita.

`GET /api/billing/products` admite `categoryId`, `subcategoryId` y
`unclassified=true`. La consulta sin filtros devuelve el catálogo completo.
Una edición con descripción vacía o subcategoría inexistente responde
`400`. Un usuario Standard que intenta crear una categoría recibe `403`.

La suite que verifica estas rutas y el control de acceso se ejecuta con
`dotnet test pirry-ledger.slnx --no-restore`.

Verificación del fix: dotnet test pirry-ledger.slnx --configuration Release --no-restore -v q
aprobó 663 pruebas. La mutación que conservaba sucursal física al ascender a
Administrador hizo fallar su prueba y se restauró antes de la suite completa.
