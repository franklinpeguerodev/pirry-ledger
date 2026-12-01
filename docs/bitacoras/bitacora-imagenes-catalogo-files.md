# Bitácora de imágenes del catálogo en Files

## 2026-12-01 — Preparación, almacenamiento y auditoría

- **Solicitud.** Franklin aprobó que Files prepare y almacene las imágenes
  mediante un solo contrato. Business conserva la foto del catálogo y la
  sincronización. Si falla la subida se devuelve el error antes de escribir
  en PostgreSQL. Si PostgreSQL revierte, se intenta retirar la subida nueva
  en la misma petición.
- **Implementación.** El ADR 039 revisa el ADR 015. Files detecta el formato,
  limpia los metadatos, calcula la versión y firma las descargas. Business
  confirma la revisión y el evento en la misma transacción PostgreSQL.
- **Regresiones.** El agente ejecutó los casos con fallos deliberados en la
  escritura del evento, el cálculo del hash, el prefijo de la clave, el
  tratamiento del borrado fallido y el grafo de referencias. Cada prueba
  detectó el cambio y se restauró el código.
- **Corrección.** La prueba en Compose detectó que Audit exige objetos JSON
  en ambos estados. Se corrigió el caso de una foto ausente en el alta o en
  el retiro y se añadió una aserción que falló antes del arreglo.
- **Verificación local.** `dotnet test pirry-ledger.slnx --configuration Release`
  aprobó 866 pruebas sin fallos ni omisiones. Compilaron el Host y
  Files.Infrastructure por separado. NuGet emitió NU1900 al consultar su
  índice de vulnerabilidades.
- **Aceptación en el Codespace.** El agente ejecutó
  `docker compose up --build -d` con el código de `develop` en `1dc4926` y
  repitió el arranque con `4fe502d` sobre los mismos volúmenes, usando
  PostgreSQL y SeaweedFS como servicio de prueba compatible con S3. Se
  verificaron los bytes de la descarga firmada, el cursor anterior, el
  reemplazo, la desactivación, la reactivación y los tres eventos. Un
  rechazo forzado de Auditoría revirtió el cambio de PostgreSQL y retiró
  únicamente la nueva subida. Al detener S3, la API devolvió `503` y
  conservó la revisión y los eventos.
- **Concurrencia.** Dos reemplazos simultáneos confirmaron revisiones
  consecutivas. Cada evento registró la versión anterior correcta. El cursor
  recibió la baja y la versión vigente, y en el bucket solo quedó esta última.
- **Revisión de Franklin.** Franklin aprobó el diseño y el orden de las
  operaciones entre R2 y PostgreSQL. La revisión final del diff y los
  resultados le corresponde a Franklin.

## 2026-12-01 — Revisión de referencias

Franklin pidió revisar el README, la documentación y el código tras el
traslado. El agente corrigió referencias vigentes a la configuración de R2,
las dependencias entre módulos, la auditoría y los comandos de prueba.
Las correcciones en el código fueron comentarios. Los comandos de pruebas
de imágenes del README aprobaron 69 pruebas de Business y 25 de Files.
