# Bitácora del desacoplamiento de Facturación

## 2026-11-29 — Migración de Business.Api

Franklin pidió verificar el acoplamiento de Business con los módulos del Core,
usar el mismo método de desacoplamiento y presentar un plan. Autorizó su ejecución. La base fue develop 30292d0, que ya incorpora
el cierre del Core en el PR 132.

El agente migró las 33 declaraciones de ruta a OperationMetadata (ADR 036) y
las ocho segundas lecturas de sesión a ICurrentOperationAuthorization (ADR 037).
El límite por IP de sincronización de imágenes se declaró con metadatos de
Core.Contracts. El mismo middleware aplica la ventana y genera el código 429.
Business.Api declara su propio cuerpo de error con el campo message.

### Verificación de la solución

- La compilación Release de Business.Api reportó cero advertencias y errores.
  La revisión de obj/project.assets.json confirmó que los cuatro proyectos de
  producción de Business solo alcanzan proyectos de Business y Core.Contracts
  (RD-03 y RD-12).
- Se compararon método, plantilla y operación con las 33 declaraciones de
  30292d0. Las 33 pruebas de metadatos aprobaron en la aplicación de prueba.
- Al cambiar temporalmente la operación revalidada en la emisión, la prueba de
  revocación falló con 403 en lugar de 401. Al restaurar IssueInvoice se
  comprobó el rechazo 401 y las dos lecturas de sesión. Los casos existentes de
  AccessControl también verificaron el rechazo por operación distinta
  (RD-06, RF-CA-05, RF-CA-06 y RF-NEG-06).
- dotnet test pirry-ledger.slnx --configuration Release terminó con 832
  aprobadas, cero fallidas y cero omitidas. NuGet emitió NU1900 porque no
  pudo consultar los datos de vulnerabilidad desde el equipo local.

### Verificación en Docker

El primer intento reutilizó los nombres fijos de los volúmenes del Codespace.
La compilación y el arranque pasaron. El login de prueba recibió 401 y la
prueba se detuvo en ese punto. Docker rechazó el borrado de los volúmenes
porque seguían en uso. El agente comprobó que ambos seguían presentes y
corrigió la configuración de aceptación para validar los nombres exclusivos
de los volúmenes antes del arranque.

La ejecución final usó una copia de develop 30292d0 con los cambios de
producción de la rama, .env.example como fuente de configuración y datos de
prueba. docker compose up --build --detach --wait --wait-timeout 120
terminó correctamente con una imagen, un puerto de loopback y dos volúmenes
propios. El recorrido terminó con 44 comprobaciones HTTP aprobadas.

Se verificó la activación de dos usuarios Estándar con Mailpit, el rechazo
401 al emitir sin sesión y el 403 al emitir con Administrador o al crear
productos con Estándar. El listado del Administrador confirmó que las
emisiones rechazadas no crearon facturas. La emisión válida guardó la
identidad del emisor y la sucursal del Estándar. El Administrador pudo ver
la factura y los abonos de deuda, y el Estándar de la otra sucursal no
obtuvo la factura. La consulta del Estándar de la sucursal omitió el historial
de abonos. Tras veinte sincronizaciones de imágenes, la siguiente devolvió
429 con Retry-After. El transportador SMTP reportó que faltaba una biblioteca
de Kerberos y ambas activaciones llegaron a Mailpit.

docker compose down --volumes terminó con código 0 y retiró los dos
volúmenes exclusivos de la ejecución final.

Franklin autorizó la ejecución. Los comandos, las pruebas y sus resultados en
esta entrada corresponden al agente. La revisión del resultado queda pendiente.
