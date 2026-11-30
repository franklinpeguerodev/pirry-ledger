# Asignación 4 — Historial de auditoría

Programación III · TDS-007 · ITLA · 2026-C-3 · Bloque 5 · Semana 12 · Individual.

Resumen verificado contra la consigna «Asignación 4 — Historial de auditoría:
quién cambió qué y cuándo». El plazo se consulta en Moodle.

| Criterio | Puntos |
| --- | ---: |
| RF-AUD-01 a RF-AUD-05. Eventos con todos sus campos, incluidos los valores anterior y nuevo y el origen del restablecimiento. | 1.5 |
| RF-AUD-06 y RF-AUD-07. Consulta exclusiva del Administrador, tres filtros, último día incluido e historial sin operaciones que lo editen o borren. | 1.0 |
| Pruebas independientes por tipo de evento, autorización e inmutabilidad, ejecutables con un comando desde un clon limpio. | 1.0 |
| Bitácora con un error real del agente, su corrección y la comparación campo por campo con Git. | 1.5 |

Los requisitos literales están en [RF-AUD-01 a RF-AUD-07](../requirements/audit.md).
Se aplican RD-03, RD-06, RD-07, RD-09, RD-11 y RD-12. El profesor comprobará
el acceso directo, la validación de filtros y la persistencia tras ejecutar
`docker compose down` sin `-v` y levantar la aplicación. La sección **Auditoría**
del README debe reproducir todos los eventos y el uso de cada filtro.

La entrega en Moodle indica la URL del repositorio y el tag `asignacion-4`.
El punto etiquetado incluye [la bitácora](../bitacora-asignacion-4.md).
