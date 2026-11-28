# Bitácora de delegación — Asignación 3

## Preparación — 2026-11-28

Franklin entregó el enunciado y pidió primero un plan por feature y de ejecución.
Después confirmó que la política de canales de ADR 023/024 está aprobada y pidió
preparar el plan con las decisiones resueltas.

El agente leyó las cuatro páginas de la consigna, los criterios y requisitos de
Práctica 5 y los documentos de estado. Preparó `plan-ejecucion-asignacion-3.md`,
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

Se registra debajo el hallazgo de esta rama y sus seis campos. La auditoría
general y los demás hallazgos se preparan en sus ramas correspondientes.

| Campo | Información por registrar |
|---|---|
| Hallazgo | H-XX, título, gravedad y motivo, requisito/criterio y evidencia reproducible. |
| Qué se pidió | Instrucción o criterio original, fuente y SHA de Práctica 5. |
| Qué entregó el agente | Comportamiento observado, comando, esperado/obtenido y SHA. |
| Por qué pasó | Explicación revisada por Franklin sobre criterio ausente/ambiguo, instrucción incompleta o revisión insuficiente. |
| Corrección | Autor, instrucción real si fue delegada, archivos, commit, prueba nueva y fallo anterior/paso posterior. Verificaciones del agente y de Franklin con atribución y comandos. |
| Qué cambias | Cambio aplicado al contexto o criterios, ruta y commit donde se comprueba. |

Las instrucciones y verificaciones personales de Franklin se incorporan cuando
él las proporciona. Cada entrada acompaña el PR de su hallazgo en un commit propio.

## H-03 — Conflicto al crear concesiones concurrentes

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
  tiempo una concesión ausente. Esta es la explicación técnica propuesta por
  el agente, pendiente de la reflexión personal de Franklin.
- **Corrección.** Franklin eligió y autorizó el upsert atómico y su ADR 035 al
  aprobar las tres correcciones. El agente implementó la sentencia parametrizada,
  conservando identidad, sellos y transacción de ADR 008.
  `PruebasDeConcesionConcurrente` falló por 23505 en el código anterior y pasó
  después; el caso de reotorgamiento seguido conserva compatibilidad. Suite
  aislada 711. PostgreSQL real respondió 204/204 y dejó una concesión, dos Applied
  y dos avisos. Verificó el agente. Rama `fix/h-03-concurrent-permission-grants`;
  arreglo `45c5478628a6`.
- **Qué cambias.** El criterio H-03 añade dos solicitudes distintas con ausencia
  inicial de concesión, dos aprobaciones concurrentes, una concesión y dos avisos.

### Aceptación conjunta complementaria

El agente verificó los seis frentes en la composición reconstruida del Codespace.
El documento conservó identificador y SHA-256 después de down/up sin borrar
volúmenes. La venta ISO conservó una factura y 100 de efectivo. H-01 conservó
también un Pending legado sin duplicación y H-03 dejó una concesión, dos Applied
y dos avisos en PostgreSQL real. Evidencia conjunta en la rama de auditoría.
La prueba de esta rama por sí sola se distingue del árbol conjunto de 742 tests.

### Autorización y registro

Franklin autorizó crear los commits después de recibir la evidencia de
pruebas y aceptación. El agente creó el arreglo `45c5478628a684928b288bdf079a6d11fe4b705c`,
con padre exacto `62cfc86148368396354dbee657adf370e782a274`. La regresión
final ya se ejecutó sobre ese código padre, falló por comportamiento y
pasó con el arreglo. Esta entrada se registra en un commit separado.
La autorización y la revisión de evidencia no se atribuyen como pruebas
personales ejecutadas por Franklin. La publicación sigue pendiente.
