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

## H-02 — Formatos ambiguos de fechas aceptados por reportes

- **Hallazgo.** Gravedad media, RF-REP-05 y RD-07, formato ajeno al contrato aceptado.
- **Qué se pidió.** `business-report-contract.md` exige `yyyy-MM-dd`. Los criterios
  RF-REP-05 de `62cfc86` piden rechazar rangos inválidos y respetar sus extremos.
- **Qué entregó el agente.** Enlace automático a `DateOnly`. Las dos peticiones
  del script con `02/11/2026` y `02/12/2026` respondieron `200` y consultaron
  del 11 al 12 de febrero. La evidencia conserva ambas rutas y fechas devueltas.
- **Por qué pasó.** El agente identifica un criterio incompleto, faltaba rechazar
  un formato que el analizador considera válido pero que el contrato excluye.
  Las pruebas anteriores validaban orden y obligatoriedad del rango. Franklin
  debe confirmar su explicación de por qué la revisión original lo dejó pasar.
- **Corrección.** El agente aplicó el análisis exacto aprobado por Franklin en
  las nueve rutas históricas. `PruebasDeFormatoDeFechaEnReportes` falló sus 27
  casos sobre el código anterior por recibir OK, y pasó después con BadRequest,
  sin lectura ni cambios. Suite aislada 736. HTTP real devolvió 400 en Core y
  negocio; ISO válido conservó ventas. Verificó el agente.
  Rama `fix/h-02-report-date-format`; arreglo `2b815fc52f4e`.
- **Qué cambias.** El criterio H-02 exige rechazar fechas ambiguas con `400` antes
  de consultar el origen, conservando el calendario RD para ISO válido.

### Aceptación conjunta complementaria

El agente verificó los seis frentes en la composición reconstruida del Codespace.
El documento conservó identificador y SHA-256 después de down/up sin borrar
volúmenes. La venta ISO conservó una factura y 100 de efectivo. H-01 conservó
también un Pending legado sin duplicación y H-03 dejó una concesión, dos Applied
y dos avisos en PostgreSQL real. Evidencia conjunta en la rama de auditoría.
La prueba de esta rama por sí sola se distingue del árbol conjunto de 742 tests.

### Autorización y registro

Franklin autorizó crear los commits después de recibir la evidencia de
pruebas y aceptación. El agente creó el arreglo `2b815fc52f4e89bd38975ba96f87b520738be954`,
con padre exacto `62cfc86148368396354dbee657adf370e782a274`. La regresión
final ya se ejecutó sobre ese código padre, falló por comportamiento y
pasó con el arreglo. Esta entrada se registra en un commit separado.
La autorización y la revisión de evidencia no se atribuyen como pruebas
personales ejecutadas por Franklin. La publicación sigue pendiente.
