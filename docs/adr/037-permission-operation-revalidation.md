# ADR 037 - Permission operation revalidation

- **Estado** Aceptada por Franklin el 2026-11-29.
- **Requisitos** RD-01, RD-06, RD-12, RF-CA-05, RF-CA-06, RF-GP-01 a RF-GP-07.
- **Decide** Franklin. **Redacta** el agente.

## Contexto

Con ADR 036, AccessControl autoriza la petición según la operación declarada.
Los cinco casos de uso HTTP de Permisos vuelven a validar la sesión antes
de consultar o cambiar sus datos. Para hacerlo recibían el token y dependían
del caso de uso Authenticate. La solicitud en nombre de un usuario desde
Facturación usa otro contrato, definido en ADR 012.

Permisos también dependía de Branch.AllId para guardar solicitudes de alcance
global. AccessControl es dueño del directorio y de la sucursal global.

## Decisión

El filtro guarda en la petición la autorización exitosa con la operación y la
identidad. La credencial queda dentro de AccessControl.Api. Permisos usa
ICurrentOperationAuthorization, de Core.Contracts, para pedir una
segunda validación para su operación exacta. El contrato devuelve la identidad,
el nombre y el alcance necesario para los casos de uso.

AccessControl consulta la sesión y el usuario sin seguimiento en la segunda
validación y usa RoleRequirements para ambas comprobaciones. Una sesión
revocada devuelve 401 y una operación distinta o sin el acceso vigente
devuelve 403. Los casos de uso conservan la regla de autorresolución.

Permisos consulta IBranchDirectory para determinar la sucursal aplicable.
Para un Administrador selecciona la entrada global. Para un Estándar consulta
su sucursal asignada y exige que sea física. El gateway de Facturación aplica
la misma resolución y conserva su entrada pública.

## Alternativas consideradas

- **Revalidación ligada a la petición y directorio existente, elegida.**
  Conserva la segunda lectura y concentra la política y la credencial en
  AccessControl. Consultar el directorio incorpora una lectura de sucursal
  al crear una solicitud.
- **Pasar el token a un contrato.** Conserva la segunda comprobación con
  una migración más pequeña. Los endpoints y los casos de uso siguen
  transportando la credencial.
- **Reutilizar solo el contexto autorizado.** Evita la segunda lectura.
  Una revocación confirmada después del filtro puede quedar fuera de la
  decisión de esa petición.
- **Publicar un identificador fijo de sucursal.** Evita la consulta de
  directorio y convierte ese identificador persistido en un contrato público.

## Consecuencias

Permisos puede compilar contra sus proyectos y Core.Contracts. Se mantiene la
segunda validación con lecturas actuales y se agrega la consulta de sucursal
al crear solicitudes. La segunda lectura observa los cambios confirmados
antes de consultarlos según el aislamiento vigente. La comprobación y el
guardado son pasos separados.

## Aplicación a Documentos

Documentos declara cuatro operaciones con los metadatos del ADR 036 y reutiliza
ICurrentOperationAuthorization para revalidarlas. La grabación de la sucursal
usa el identificador del usuario revalidado, como antes. La regla de propiedad
reside en Documentos y el alcance administrativo permite listar, descargar o
eliminar según los requisitos RF-DOC-02 a RF-DOC-04. El borrado lógico conserva
el registro y el objeto almacenado.

## Aplicación a Facturación

Ocho rutas vuelven a validar su operación mediante ICurrentOperationAuthorization
antes de usar la identidad del solicitante. OperationCaller aporta el
identificador y el nombre del emisor, la sucursal y el alcance administrativo
usado para consultar la factura y su historial de pagos de deuda.
