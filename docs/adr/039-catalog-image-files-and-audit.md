# ADR 039 - Catalog image files and audit

- **Estado**. Aceptada.
- **Fecha**. 2026-12-01.
- **Requisitos**. RD-01, RD-03, RD-06 a RD-12 y RF-AUD-01 a RF-AUD-07.
- **Decide**. Franklin. **Redacta**. El agente.

## Contexto

El ADR 015 ubicó en Business la preparación de imágenes y su adaptador de R2.
Files ya es dueño del almacenamiento técnico de documentos. El catálogo
necesita conservar la sincronización y registrar quién cambió una foto.

## Decisión

- Files valida, quita metadatos, calcula la versión de los bytes limpios,
  guarda y firma mediante `IPrivateImageFiles` en Core.Contracts. Conserva
  el formato de claves y la configuración del despliegue.
- Business conserva el producto, la foto vigente y sus revisiones. Valida
  al actor mediante AccessControl y confirma el cambio junto con su evento
  en PostgreSQL mediante el coordinador del ADR 029. Una imagen idéntica
  conserva su revisión. Files firma después de cerrar la lectura del delta.
- Una subida rechazada por R2 termina la operación antes de persistir cambios
  del catálogo. Si falla PostgreSQL tras la subida, la petición intenta
  borrar el objeto nuevo una vez comprobado que quedó sin referencia.
  Si el estado del commit sigue incierto, se conserva el archivo y se
  registra la incidencia. El retiro de la foto anterior se intenta después
  de confirmar el cambio. Un fallo de borrado queda en el log.

## Alternativas consideradas

- Mantener R2 y el procesamiento en Business conserva la implementación
  anterior y deja al catálogo a cargo de detalles de almacenamiento.
- Trasladar la asociación y el cursor a Files exigiría sincronizar el estado
  del producto con un segundo módulo. Business ya tiene ese estado y sus
  revisiones en la misma base de datos.
- Confirmar la foto antes de subirla permitiría publicar una referencia
  cuyo objeto todavía no existe.

## Consecuencias

El esquema, las rutas y las claves vigentes se conservan. R2 y PostgreSQL
pueden fallar de forma independiente. Una compensación fallida o una
interrupción de la petición puede dejar un objeto sin referencia. El registro
del catálogo se conserva y la limpieza se intenta dentro de la petición.
