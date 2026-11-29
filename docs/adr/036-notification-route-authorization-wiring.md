# ADR 036 - Notification route authorization wiring

- **Estado** aceptada mediante la aprobación del plan con «desacopla» el 2026-11-28.
- **Fecha** 2026-11-28
- **Requisitos** RD-01, RD-06, RD-12, RF-CA-05, RF-CA-06.
- **Decide** Franklin. **Redacta** el agente.

## Contexto

Notifications.Api referenciaba AccessControl.Api para usar WithAccess en sus
seis rutas. Franklin pidió independencia entre las APIs y aprobó comenzar por
Notificaciones, en una rama desde develop. La decisión amplía el alcance de
trabajo después del cierre de Asignación 3.

WithAccess añade el metadato OperationMetadata y el filtro de autorización.
RoleRequirements define los roles. El Host registra además el middleware que
rechaza rutas de negocio sin operación declarada.

## Decision

MapNotifications recibe un argumento obligatorio protectRoute de tipo
Func<RouteHandlerBuilder, Operation, RouteHandlerBuilder>. Se rechaza null
antes de registrar rutas. Cada ruta entrega su constructor y su Operation a
esa función. El Host proporciona AccessFilter.WithAccess. Los dos consumidores
de pruebas usan la misma composición.

Notifications.Api referencia su Application y Core.Contracts. El contrato
Operation ya existe. La función usa los tipos de ASP.NET Core disponibles en
la capa API. AccessControl conserva la implementación del filtro, la lectura
de credenciales, los metadatos y las decisiones de acceso. El Host conecta
estas piezas mediante una llamada de registro.

## Alternativas consideradas

- Inyectar la función de protección, elegida. Conserva un solo mecanismo que
  añade conjuntamente declaración y filtro. El compilador exige el argumento
  en cada consumidor y el módulo puede compilar de forma independiente.
- Compartir un metadato en Contracts y conectar filtros globalmente. Permite
  declarar rutas con independencia de AccessControl. Requiere cambiar la
  conexión del filtro y comprobar que cada metadato queda protegido.
- Conservar la referencia directa. Mantiene el registro existente y exige
  compilar Notifications.Api junto con AccessControl.Api.

## Consecuencias

El registro del módulo depende de una función suministrada por el consumidor.
Su implementación debe instalar la protección. El Host y los servidores de
prueba pasan AccessFilter.WithAccess y las pruebas HTTP verifican esa conexión.
El middleware existente bloquea una ruta de negocio sin operación declarada.
Un consumidor alternativo deberá respetar el mismo contrato de composición.

Se verifican las seis asociaciones método/ruta/operación, los rechazos sin
sesión, la cola administrativa, la identidad de la bandeja y una autenticación
por consulta. La compilación aislada y el grafo restaurado verifican la
independencia directa y transitiva. La bitácora registra la evidencia real y
las limitaciones de la aceptación local.
