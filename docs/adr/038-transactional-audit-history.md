# ADR 038 - Transactional audit history

- **Estado**. Aceptada.
- **Fecha**. 2026-11-29.
- **Requisitos**. RF-AUD-01 a RF-AUD-07, RD-03, RD-06, RD-07, RD-09, RD-11 y RD-12.
- **Decide**. Franklin. **Redacta**. El agente con autorización expresa.

## Contexto

La Pieza 6 debe atribuir cada cambio al usuario que lo ejecuta, conservar sus valores antes y después y
mantener el historial accesible al Administrador. La ADR 029 ya comparte una transacción local entre
módulos con contextos separados. La subida de documentos usa SeaweedFS según ADR 017.

## Decisión

- Cada caso de uso declara el evento mediante `IAuditWriter`, en Core.Contracts. Audit posee
  `aud_entries`. La transacción de PostgreSQL confirma o revierte la mutación y su registro juntos.
  La subida escribe primero el objeto en SeaweedFS y audita su incorporación al confirmar los metadatos.
  Un fallo posterior a la subida puede dejar un objeto sin referencia. La eliminación es lógica.
- Se guarda un par de valores `jsonb` definidos por evento. El estado previo de una subida es
  `Absent`. Los restablecimientos registran el estado y la marca del cambio. El código de recuperación
  conserva el iniciador administrativo para atribuir la finalización. Los códigos previos a la
  migración conservan el origen desconocido. Un restablecimiento forzado deja una entrada al invalidar
  la contraseña y otra cuando el titular completa el flujo.
- El filtro por usuario identifica al actor. Las fechas usan días civiles en la zona horaria del
  negocio, con fin exclusivo al comienzo del día siguiente. Se persisten instantes UTC.
- El módulo ofrece una operación de inserción interna y una consulta GET para Administrador.

## Alternativas consideradas

Los disparadores de PostgreSQL ofrecen atomicidad, pero requieren transportar la identidad de sesión
y deducir la intención de cambios de bajo nivel. Un registro al completar cada restablecimiento
dejaría sin evidencia las invalidaciones administrativas que el titular nunca completa. Los valores
en texto complicarían comprobar los cambios campo por campo. Filtrar por usuario afectado o por
días UTC respondería preguntas distintas a quién actuó y qué pasó durante el día local.

## Consecuencias

Los productores definen explícitamente los campos que pueden llegar al historial. La consulta usa el
catálogo de operaciones de AccessControl. Los registros históricos se ordenan por instante e
identificador y se consultan en páginas de hasta 100 entradas.
