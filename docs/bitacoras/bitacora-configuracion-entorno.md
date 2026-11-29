# Bitácora de configuración del backend

## 29 de noviembre de 2026 — Alcance y reglas vigentes

- **Solicitud de Franklin.** Centralizar la configuración operativa en `.env`. Ejecutar cada entrega en su propio PR, con aprobación de Franklin antes de pasar a la siguiente.
- **Entrega del agente.** Registró el alcance de la iteración, el orden de los ocho PR y los criterios de aceptación. El README identifica qué configuración consume cada proceso y recoge las reglas vigentes de acceso, cola y reportes.
- **Evidencia del agente.** GitHub confirmó que el PR 133 de Billing está integrado en `develop` en `7c69696`. `git diff --check origin/develop...HEAD` terminó sin errores. `Test-Path -LiteralPath` confirmó los cuatro destinos enlazados desde el nuevo bloque del README y `rg` encontró las ocho ramas previstas en el plan. Las comprobaciones fueron documentales.
- **Revisión de Franklin.** Pendiente en el PR. Los comandos anteriores los ejecutó el agente.

## 29 de noviembre de 2026 — Despliegue y documentos

- **Solicitud de Franklin.** Continuar después de integrar el PR 134. Verificar Docker en el Codespace y usar ajustes explícitos para el puerto publicado y el límite documental. Autorizó enmendar los ADR 017 y 020.
- **Entrega del agente.** Compose recibe el puerto publicado y el endpoint documental. El Host exige el límite en bytes y usa mensajes de arranque en español. El formulario admite el mayor de los límites de documentos e imágenes y cada ruta aplica su propio tope. La plantilla y el README explican qué debe indicar cada despliegue.
- **Regresión.** La prueba `LasOpcionesDeSubidaRechazanUnLimiteDeCeroBytes` falló en la base porque el constructor aceptó cero. Con el cambio pasó. `dotnet test pirry-ledger.slnx --configuration Release` pasó 832 pruebas. `dotnet build Src/Host/PirryLedger.Host --configuration Release --no-restore` terminó sin errores. NuGet emitió advertencias NU1900 al consultar datos de vulnerabilidades. La ejecución directa del Host comprobó cinco mensajes de arranque sin nombres de claves.
- **Aceptación en Codespaces.** Sobre un clon del develop integrado con el cambio aplicado, `docker compose config --quiet` validó la configuración. El primer `docker compose up --build` falló por una capa ausente de la caché compartida. Con un constructor y volúmenes aislados, la composición inició. La API respondió en los puertos 8090 y 18090. Un alias alternativo de SeaweedFS aceptó 131072 bytes con 201 y el byte adicional recibió 413. Al omitir el endpoint, la API siguió disponible y la subida respondió 503. Siete arranques con límites ausentes, vacíos o inválidos devolvieron un mensaje controlado. El agente ejecutó las comprobaciones.
- **Diagnóstico de Compose.** Al omitir el puerto publicado, `docker compose config --quiet` devuelve código uno y muestra «Indica el puerto publicado de la aplicación» junto al nombre que Docker incluye en su diagnóstico técnico. Se comprobó que los contenedores y volúmenes de la prueba quedaron retirados.
- **Revisión de Franklin.** Pendiente en el PR. La fase siguiente es la configuración del primer administrador y empieza tras la aprobación de Franklin y la integración de este PR.
- **Aclaración solicitada por Franklin.** El comentario de Compose y el README identifican los nombres `AWS_*` como parte de la configuración S3 local de SeaweedFS. El agente contrastó el mapeo con la documentación de SeaweedFS y comprobó el diff.
