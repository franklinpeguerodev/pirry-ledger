# Máquinas de estados

El sistema controla las transiciones independientes de factura, solicitud de
permiso y jornada de sucursal. Cada máquina resuelve sus transiciones en un
único componente. Si un par de estados no aparece en su tabla, la máquina lo
rechaza y el estado se conserva (RD-04).

## Máquina de estados de la factura

Es la máquina de estados propia del módulo de negocio. La entidad central es
`Invoice` y sus estados están declarados en `InvoiceState`. Todas las
transiciones se resuelven en un único componente: `InvoiceStateMachine`, cuya
tabla `AllowedTransitions` es la única fuente de verdad.

La implementación vigente declara siete estados en `InvoiceState`
(RF-NEG-03). Son `Draft`, `Issued`, `PendingVerification`, `Paid`, `InDebt`,
`Cancelled` y `NotDelivered`. `Issued` se le muestra al usuario como «pendiente».

`Draft` es el estado inicial del agregado en memoria, pero **no se persiste**:
el borrador vive solo en el cliente, porque guardarlo costaría una escritura por
cada ítem tocado y dejaría filas que nadie cierra. El servidor recibe la factura
completa y la guarda ya emitida, así que la fila nace en `Issued` y la
transición `Draft -> Issued` ocurre en la misma operación que la emisión.

### Transiciones permitidas

De los 49 pares posibles entre los siete estados, la tabla permite exactamente
trece:

| desde | hacia | quién la ejecuta | condición |
|---|---|---|---|
| `Draft` | `Issued` | Quien cobra | Tiene al menos un ítem. Aquí se marca si es delivery. |
| `Issued` | `Paid` | Quien cobra | Los pagos cubren el total y ninguno es transferencia. |
| `Issued` | `PendingVerification` | Quien cobra | Algún pago es transferencia. |
| `Issued` | `InDebt` | Quien cobra | Exige el nombre de la persona. |
| `Issued` | `Cancelled` | Quien cobra | Sin permiso: la factura todavía no se cobró. |
| `Issued` | `NotDelivered` | Quien cobra | La factura es de delivery. |
| `PendingVerification` | `Paid` | Administrador | Los pagos cubren el total. |
| `PendingVerification` | `InDebt` | Administrador | Transferencia rechazada. Exige el nombre de la persona. |
| `InDebt` | `Paid` | Estándar con acceso a la sucursal o Administrador en efectivo. Solo Administrador para confirmar transferencia. | Los pagos confirmados cubren el saldo y no queda una transferencia pendiente. |
| `Paid` | `Cancelled` | Administrador | Aprobar la solicitud de esa factura ejecuta la anulación. |
| `InDebt` | `Cancelled` | Administrador | Aprobar la solicitud de esa factura ejecuta la anulación. |
| `NotDelivered` | `Paid` | Estándar emisor, por recuperación | Delivery, pagos cubren total y ninguno es transferencia. |
| `NotDelivered` | `PendingVerification` | Estándar emisor, por recuperación | Delivery y algún pago es transferencia. |

Nueve de las trece filas comprueban su condición en la propia máquina, una
comprobación por fila y aislada en su método: si una se quita, la prueba de esa
fila se pone roja. La fila `PendingVerification -> Paid` es la excepción: su
condición la comprueba `Invoice.ConfirmTransfer` antes de pedir la transición,
porque es el agregado quien conoce los pagos acumulados, y la cubre
`ConfirmarUnaTransferenciaQueNoCubreElTotalSeRechaza`, no una prueba de la tabla.
Las dos filas de anulación no tienen condición de tabla: exigen el permiso y eso
lo resuelve el caso de uso. `Issued -> Cancelled` no lleva condición. La máquina
recibe los hechos de la tentativa en `InvoiceTransitionContext` (cantidad de
ítems, si es delivery, nombre del deudor, total, pagos acumulados y si hay
transferencia); no lee colecciones ni base de datos, así que se prueba sin
levantar la aplicación (RD-12).

El caso de uso comprueba el permiso de anulación para la factura concreta.
Para una concesión anterior vigente, el ADR 011 establece este orden: se
resuelve la transición en memoria, se consume la concesión y se guarda la
factura. Si falta la concesión, se solicita el permiso y la factura conserva
su estado persistido. La máquina se limita a decidir la transición (RF-NEG-09).

### Transiciones prohibidas

Los otros 36 pares se rechazan con `InvalidInvoiceTransitionException` y el
estado no cambia (RF-NEG-04). Agrupados por su origen:

- Desde `Draft` (6): hacia sí mismo, `PendingVerification`, `Paid`, `InDebt`,
  `Cancelled` y `NotDelivered`. Un borrador solo se emite.
- Desde `Issued` (2): hacia `Draft` y hacia sí mismo. Una factura emitida no
  vuelve a borrador.
- Desde `PendingVerification` (5): hacia `Draft`, `Issued`, sí mismo, `Cancelled`
  y `NotDelivered`. Una transferencia pendiente se resuelve o no se toca.
- Desde `Paid` (6): hacia `Draft`, `Issued`, `PendingVerification`, sí mismo,
  `InDebt` y `NotDelivered`. Una factura pagada solo puede anularse con permiso.
- Desde `InDebt` (5): hacia `Draft`, `Issued`, `PendingVerification`, sí mismo y
  `NotDelivered`.
- Desde `Cancelled` (7): todos. Es terminal.
- Desde `NotDelivered` (5): `Draft`, `Issued`, `InDebt`, `Cancelled` y sí mismo.
  Solo admite las dos transiciones de recuperación.

Están incluidas las siete transiciones que dejan el estado igual
(`Draft -> Draft`, `Paid -> Paid`, …): la máquina no es idempotente y repetir una
operación falla en lugar de "no hacer nada".

`Paid -> Cancelled` era la transición prohibida de la Práctica 1. Ahora está
permitida con un permiso aprobado para esa factura, y por eso `Paid` dejó de ser
terminal.

La aprobación y la anulación automática se guardan en la misma transacción.
La solicitud queda en `Applied` y la factura en `Cancelled`. Si la factura
no se puede anular, la solicitud sigue pendiente. Las concesiones emitidas
antes del cambio conservan el flujo de consumo del ADR 011.

### Estados terminales

`Cancelled` es terminal (RF-NEG-05): no tiene ninguna transición saliente.
Desde Práctica 5, `NotDelivered` se recupera mediante operación exclusiva por
su Estándar emisor, conservando factura, fecha y jornada originales (ADR 028).
El cobro ordinario no permite esta recuperación. Transferencia espera la
verificación administrativa existente; no se modifica el cierre guardado.

## Máquina de estados de la solicitud de permiso

Es la máquina de la pieza de permisos. La entidad central es
`PermissionRequest` y sus estados están declarados en `PermissionRequestState`.
Todas las transiciones se resuelven en un único componente:
`PermissionRequestStateMachine`, cuya tabla `AllowedTransitions` es la única
fuente de verdad. Los dos casos de uso que resuelven una solicitud comprueban
antes que esté en `Pending`, y lo hacen para poder rechazarla con un mensaje que
nombra la operación (`Solo se pueden aprobar solicitudes en estado Pendiente.`);
la transición, en cambio, solo la decide esta clase: un par que no esté en la
tabla lanza `InvalidPermissionRequestTransitionException`.

| desde | hacia | quién la ejecuta | condición |
|---|---|---|---|
| `Pending` | `Approved` | Administrador | La solicitud está en `Pending`. Queda registrado quién aprobó y cuándo. |
| `Approved` | `Applied` | El sistema | Automática, en la misma operación que aprueba. Registra el instante de aplicación. Para `CancelInvoice:<id>`, ejecuta la anulación de la factura (ADR 022). Para los demás permisos, crea o actualiza la concesión (ADR 008/035). |
| `Pending` | `Rejected` | Administrador | Exige un motivo escrito y no vacío. |

### Transiciones prohibidas y terminales

- De los dieciséis pares posibles entre los cuatro estados, la tabla permite
  exactamente tres. Las otras trece combinaciones están prohibidas, incluidas
  las que dejan el estado igual (`Pending -> Pending`, por ejemplo).
- `Pending -> Applied` está prohibida: la aplicación ocurre después de la
  aprobación, no en lugar de ella.
- `Approved -> Pending` y `Approved -> Rejected` están prohibidas: una solicitud
  ya resuelta no vuelve atrás ni se resuelve dos veces. Es lo que hace que
  aprobar dos veces la misma solicitud se rechace sin cambiar el estado
  (RF-GP-06).
- `Rejected -> Pending`, `Rejected -> Approved` y `Rejected -> Applied` están
  prohibidas.
- `Applied` y `Rejected` son terminales: no tienen transiciones salientes
  declaradas.

RF-GP-07 no es una transición. La regla de que nadie resuelve su propia
solicitud la comprueba el caso de uso antes de pedir el cambio de estado, y
compara identidades (el `Id` del solicitante contra el `Id` del resolutor), no
roles.

### Independencia de la otra máquina

Las dos máquinas no comparten código, ni tipos, ni enums (RF-NEG-09). Viven en
proyectos distintos y se compilan por separado: `InvoiceState` y
`InvoiceStateMachine` en el módulo de negocio, `PermissionRequestState` y
`PermissionRequestStateMachine` en la pieza de permisos, cada una con su propia
excepción de transición inválida. Si una gana un estado, la otra no se entera, y
al revés. Dos pruebas lo comprueban, una en cada suite: el dominio del módulo de
negocio (`PirryLedger.Business.Domain`) no referencia ningún ensamblado de
permisos ni de control de acceso, y la máquina de permisos no vive en un
ensamblado de negocio.

Las rutas de Facturación declaran su operación mediante `OperationMetadata`
de `Core.Contracts`. El Host registra las rutas en el grupo autorizado de
Control de acceso. Ese grupo aplica la tabla central `RoleRequirements` para
comprobar sesión y rol (RF-CA-05, RF-NEG-06). Véase el
[ADR 036](adr/036-shared-operation-authorization.md).

## Jornadas por sucursal — Práctica 5

La jornada es una entidad independiente de `Invoice` y tiene dos estados,
`Open` y `Closed`. El [ADR 026](adr/026-branch-business-day-transactions.md)
documenta la persistencia y el bloqueo.

| Desde | Hacia | Quién | Condición |
|---|---|---|---|
| Sin jornada | Abierta | Quien emite | Primera factura válida; apertura y factura en misma transacción |
| Abierta | Cerrada | Estándar de sucursal o Administrador | Sin facturas en `Issued`, salvo las que tienen una solicitud de anulación pendiente |
| Cerrada | Abierta | Estándar de sucursal o Administrador | Acción explícita; última jornada, sin posterior y antes del límite |
| Cerrada vencida | Nueva abierta | Quien emite | La primera factura válida al llegar al corte o después crea una jornada con la fecha local de la emisión |

`BusinessDay.Close` y `BusinessDay.Reopen` delegan los cambios entre abierta y
cerrada en `BusinessDayStateMachine`. `ManageBusinessDays` comprueba el alcance
de sucursal y las facturas inconclusas al cerrar. La apertura de una nueva
jornada se coordina con la emisión de la factura mediante `IBusinessDayRepository`.
Las filas «Sin jornada» y «Cerrada vencida» crean una entidad nueva. Las otras
dos filas cambian el estado de una jornada existente.

Una jornada abierta sigue abierta al vencer y bloquea las nuevas emisiones
hasta que se cierre. Al abrirla, `BusinessDayCalendar` calcula y guarda en UTC
el corte del día siguiente a su fecha comercial (RD-11). Usa la zona
`PIRRY_LEDGER_BUSINESS_TIME_ZONE` y la hora local
`PIRRY_LEDGER_BUSINESS_DAY_CUTOFF_LOCAL`. La plantilla usa
`America/Santo_Domingo` y `16:00`. Los cambios de configuración se aplican a
las jornadas nuevas. La emisión y la reapertura consultan el corte guardado.

Reabrir mantiene fecha y último resumen, identificado como reabierto; cerrar
de nuevo reemplaza el resumen. No existe historial de revisiones en esta fase.
Pendientes de transferencia, fiadas, no entregadas, anuladas y solicitudes
pendientes de anulación permiten cerrar. Factura Issued sin conclusión bloquea
e identifica factura/emisor sin conceder al compañero acceso para modificarla.

## Abonos de deuda — Práctica 5

Los abonos no agregan estados a Invoice. Efectivo se registra confirmado;
transferencia se registra pendiente sin reducir saldo ni pasar a Paid.
Una pendiente bloquea nuevos abonos en esa factura. Confirmar el pago final
usa la transición existente InDebt -> Paid; rechazar deja InDebt y conserva
saldo, con motivo obligatorio. Los metadatos del pago guardan resolución y actor.
La fecha de pago completo es su registro, sin cambiar emisión ni jornada.
El historial solo se expone al Administrador. Véase ADR 027.

## Correo notificable — Práctica 5

Desactivar correo cancela únicamente pendientes vinculados a avisos de ese
Administrador (Pending -> Cancelled). Antes de enviar, una cuenta inactiva,
un cambio de rol o preferencia deshabilitada cancela el pendiente antes de
reclamarlo (Pending -> Cancelled), sin consumir intento. Activación/recuperación
no se vinculan a esos avisos.
Esta ampliación no cambia las transiciones de factura. ADR 031 completa la cola:

| Desde | Hacia | Condición |
|---|---|---|
| Pending | Processing | Reclamo persistido individual, menos de cinco intentos |
| Processing | Sent | SMTP confirma aceptación y se guarda resultado |
| Processing | Pending | Fallo conocido con menos de cinco intentos |
| Processing | Failed | Quinto fallo conocido |
| Processing | Uncertain | Resultado desconocido o procesamiento interrumpido |

Sent, Cancelled, Failed y Uncertain no admiten otro reclamo. Solo el enviador
que obtiene el bloqueo de coordinación recupera Processing anteriores como
Uncertain. Un fallo al guardar aceptación interrumpe el comando y conserva el
Processing persistido; no se convierte falsamente en un fallo reenviable.

ADR 032 incorpora otra condición de Pending -> Cancelled: el origen del atraso
ya se resolvió cuando se comprueba antes del reclamo. No consume intento.
Un error al comprobar no cambia estado ni equivale a resolución.
El control OverdueNotificationRecord se inserta una vez por tipo/origen junto
con aviso y correo; no tiene transiciones ni cambia factura, pago o jornada.
