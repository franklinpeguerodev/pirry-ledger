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

## H-01 — Entidades HTML visibles en correo de texto plano

- **Hallazgo.** Gravedad media, contenido alterado en avisos de RF-NOT-01/03.
- **Qué se pidió.** La matriz de `criterios-notificaciones-reportes.md` en
  `62cfc86` pide verificar destinatarios y canales conforme a la política de negocio.
- **Qué entregó el agente.** `NotificationDeliveryStore` codifica el cuerpo como
  HTML y el transporte lo envía como texto plano. El script versionado mostró
  `Auditoría &` en bandeja y `Auditor&#237;a &amp;` en Mailpit para el mismo evento.
- **Por qué pasó.** El agente identifica una omisión de cobertura, los criterios
  y las pruebas de publicación comprobaban canales y cantidades y omitían el
  contraste del contenido Unicode realmente recibido. Franklin debe confirmar
  su explicación de la revisión original.
- **Corrección.** El agente la implementó después de que Franklin respondió «sí»
  a aprobar los tres planes y el ADR. Conserva texto al encolar y recupera el
  aviso original al reclamar pendientes anteriores. `PruebasDeTextoPlanoEnCola`
  compila sobre `62cfc86` y falla por contenido codificado; después pasa sus cuatro
  casos. La suite aislada pasó 713 pruebas. SMTP real conservó Unicode y el
  literal `&amp;`; el legado terminó Sent/1 y no se duplicó. Verificó el agente.
  Rama `fix/h-01-plain-text-notifications`; arreglo `5760cbbbd3c0`.
- **Qué cambias.** Se agregó el criterio H-01 a los criterios de notificaciones,
  con comparación de bandeja y parte `text/plain`, tildes y `&`.

### Aceptación conjunta complementaria

El agente verificó los seis frentes en la composición reconstruida del Codespace.
El documento conservó identificador y SHA-256 después de down/up sin borrar
volúmenes. La venta ISO conservó una factura y 100 de efectivo. H-01 conservó
también un Pending legado sin duplicación y H-03 dejó una concesión, dos Applied
y dos avisos en PostgreSQL real. Evidencia conjunta en la rama de auditoría.
La prueba de esta rama por sí sola se distingue del árbol conjunto de 742 tests.

### Autorización y registro

Franklin autorizó crear los commits después de recibir la evidencia de
pruebas y aceptación. El agente creó el arreglo `5760cbbbd3c086e77b86b3c7039230746e5fe7b6`,
con padre exacto `62cfc86148368396354dbee657adf370e782a274`. La regresión
final ya se ejecutó sobre ese código padre, falló por comportamiento y
pasó con el arreglo. Esta entrada se registra en un commit separado.
La autorización y la revisión de evidencia no se atribuyen como pruebas
personales ejecutadas por Franklin. La publicación sigue pendiente.
