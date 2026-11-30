# ADR 024 - Selective administrator email notifications

- **Estado:** aceptada por Franklin; política, preferencias y avisos temporales CLI implementados.
- **Fecha:** 2026-11-19
- **Requisitos:** RF-NOT-01, RF-NOT-03, RF-NOT-06, RF-NOT-07
- **Decide:** Franklin. **Redacta:** el agente.

## Contexto

Franklin reserva correo para atención administrativa prioritaria, evitando correo
por operaciones cotidianas. RF-NOT-06 exige ambos canales para toda notificación.

## Decisión

Administradores activos reciben correo por solicitud de permiso creada,
transferencia pendiente después de su vencimiento guardado y jornada vencida
sin cerrar.
Demás eventos aprobados mantienen solo aviso interno según matriz operativa.
Correo habilitado inicialmente, con preferencia individual. Desactivar cancela
pendientes notificables; reactivar solo afecta nuevos eventos. Bandeja permanece.
Revalidar antes de enviar; no se retira correo ya entregado a SMTP.
Activación y recuperación se conservan independientemente de esa preferencia.

## Enmienda autorizada por Franklin (2026-11-29)

El plazo se fija por transferencia al registrarla, en períodos de 24 horas
desde el registro UTC. Las transferencias históricas conservan cuatro días.
El detalle del aviso muestra el plazo que se aplicó al pago. La selección de
destinatarios, las preferencias y los canales siguen la decisión anterior.

## Alternativas consideradas

- Correo universal: cumple el enunciado, aumenta volumen.
- Preferencias por evento: más configuración que la solicitada.
- Selección fija: corresponde a prioridades del negocio, con desviación explícita.

## Consecuencias

ADR 032 concreta los avisos temporales mediante `ProcessOverdueNotifications`
y el comando combinado `--process-notifications`, ejecutado por el trabajador
de Compose con 30 segundos de espera entre invocaciones. Los comandos
independientes `--notify-overdue` y `--send-mail` también están disponibles.

Avisos temporales son únicos por elemento y detectados por CLI tras su límite.
Abono registrado por Administrador y resuelto por otro solo avisa internamente.
Esta selección se aparta de RF-NOT-06 también para Administradores. El ADR no
constituye excepción académica concedida ni evidencia de cumplimiento universal.
