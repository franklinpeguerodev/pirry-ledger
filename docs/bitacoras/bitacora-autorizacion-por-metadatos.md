# Bitácora de autorización por metadatos

## 2026-11-29 — Primera fase con Notificaciones

Franklin eligió la alternativa 2 y autorizó iniciar el primer trabajo, abrir
un PR por feature y esperar su autorización después de cada PR. La rama
feature/operation-metadata-authorization parte de develop aab5fd1. GitHub
confirmó que el PR 127 se cerró sin integrarse.

El agente reutilizó las pruebas de comportamiento del PR cerrado como línea
base. Las primeras 20 pruebas dirigidas pasaron en Release, antes de cambiar
la composición. Se añadió OperationMetadata en Core.Contracts. El Host
registra los módulos en un grupo protegido por el filtro de AccessControl.
WithAccess sigue declarando la operación durante la migración. Las seis
rutas de Notifications.Api usan el metadato directamente y el proyecto
referencia su Application y Core.Contracts.

La comprobación después del enrutado exige la operación y el grupo de
autorización a cada ruta de aplicación. OpenAPI declara su condición de
infraestructura al registrarse. La excepción no se deduce de la URL.
El enrutador conserva sus respuestas sintéticas.

## Verificación del agente

- **RD-01**. La compilación aislada en Release de Notifications.Api terminó
  con cero advertencias y cero errores. En obj/project.assets.json se
  comprobaron Core.Contracts, Notifications.Application y Notifications.Domain
  como únicas dependencias de proyecto.
- **RD-06, RF-CA-05 y RF-CA-06**. Las seis asociaciones de método, ruta y
  operación se verificaron. Pasaron los seis rechazos anónimos, las
  comprobaciones de acceso a la cola, la bandeja propia y la lectura con una
  sola consulta de sesión. El rechazo de marcar un aviso ajeno dejó los datos
  intactos.
- **RD-07 y RD-08**. Los casos HTTP de enlace y enrutamiento devolvieron
  400, 405 y 415 donde correspondía. Las pruebas comprueban el rechazo de una
  ruta sin operación, el rechazo de una operación fuera del grupo y la
  admisión de la ruta de infraestructura declarada.
- **RD-12**. La suite completa con
  `dotnet test pirry-ledger.slnx --configuration Release --verbosity quiet`
  terminó con 773 pruebas correctas, cero fallos y cero omisiones. NuGet
  emitió NU1900 al consultar los datos de vulnerabilidades. El Host compiló
  en Release con cero errores y siete advertencias NU1900.

Se deshabilitó temporalmente el rechazo por falta de grupo. La prueba
UnaOperacionFueraDelGrupoNoEjecutaSuManejador falló porque el middleware
permitió continuar sin lanzar la excepción esperada. Se restauró la
comprobación y la suite completa pasó.

## Aceptación con Docker

El agente clonó el candidato fb61bb1 en un directorio temporal del Codespace.
Docker Compose 5.6.1 usó un nombre de proyecto, un puerto de loopback, una
imagen y volúmenes separados. Se usó .env.example con valores temporales
generados para esa composición. Se ejecutó `docker compose up --build`
en segundo plano con espera de los servicios y, después, de la respuesta
del listener HTTP. El primer intento consultó el listener demasiado pronto.

Se comprobaron las migraciones y el arranque. Las seis rutas anónimas
devolvieron 401. Cuerpo inválido, método no permitido y tipo de contenido no
admitido devolvieron 400, 405 y 415. El inicio de sesión de Administrador,
la bandeja, la cola y el perfil autenticado devolvieron 200. El cierre
de sesión devolvió 204 y reutilizar esa credencial devolvió 401. Las cinco
primeras solicitudes de reenvío devolvieron 202 y la sexta devolvió 429.

## Revisión de Franklin

Franklin aprobó iniciar la primera fase. Las verificaciones anteriores fueron
ejecutadas por el agente. La revisión del PR y la autorización para iniciar
Reportes quedan a cargo de Franklin.
