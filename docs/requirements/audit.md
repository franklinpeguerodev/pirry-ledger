# Audit history

Source: [Assignment 4](../assignments/asignacion-4.md). The requirement and acceptance-criterion text is reproduced from the original PDF.

| ID | Requisito | Criterio de aceptación |
| --- | --- | --- |
| RF-AUD-01 | Cada registro guarda usuario que actuó, acción, entidad afectada, identificador, fecha y hora, valor anterior y valor nuevo. | Un registro al que le falte cualquiera de esos datos no cumple. |
| RF-AUD-02 | Se audita toda resolución de solicitud de permiso. | Queda registrado quién aprobó o rechazó qué y cuándo. |
| RF-AUD-03 | Se audita toda subida y eliminación de documento (RF-DOC-06). | Ambas acciones generan registro. |
| RF-AUD-04 | Se audita todo cambio de rol y toda desactivación o reactivación de usuario (RF-CA-08, RF-CA-20). | El registro muestra el valor anterior y el nuevo. |
| RF-AUD-05 | Se audita todo restablecimiento de contraseña (RF-CA-13). | Identifica si lo inició el propio usuario o un Administrador. Nunca guarda la contraseña ni el código. |
| RF-AUD-06 | El registro de auditoría no se modifica ni se elimina desde la aplicación. | No existe ninguna operación de edición ni de borrado sobre él. |
| RF-AUD-07 | Consulta filtrable por usuario, por entidad y por rango de fechas. | Reservada al Administrador; un usuario Estándar recibe rechazo. |
