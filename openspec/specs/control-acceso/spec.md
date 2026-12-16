# control-acceso Specification

## Purpose

Define qué puede hacer cada usuario según sus roles en la empresa de su contexto activo (matriz RBAC) y garantiza que ningún usuario vea ni modifique datos de otra empresa, tanto en la API como en lo que la web le muestra.

## Requirements

### Requirement: Matriz de permisos por rol
La API SHALL autorizar cada operación por un permiso con nombre, otorgado a los roles según la matriz de SRS §3.2 sin el Aprobador Gerencial, más `AUDITORIA_LEER` y `SESIONES_REVOCAR` (solo `ADMIN_SISTEMA`). Las reglas que dependen de los datos (solo las propias, bajo umbral) no forman parte de la matriz y las aplica cada módulo. (SRS §3.2; RF-SEG-04)

#### Scenario: La matriz coincide con el SRS
- **WHEN** se compara la matriz de permisos con SRS §3.2
- **THEN** cada permiso tiene exactamente los roles que indica el SRS, entre ellos `INCIDENCIAS_GESTIONAR` para `ADMIN_SISTEMA`, `JEFATURA_IT` y `ANALISTA_IT`, `AJUSTES_APROBAR` para `ADMIN_SISTEMA` y `JEFATURA_IT`, `BAJAS_PROPONER` para `ADMIN_SISTEMA` y `ANALISTA_IT`, y `CATALOGO_LEER` para los cuatro roles sin el Aprobador Gerencial
- **AND** `AUDITORIA_LEER` y `SESIONES_REVOCAR` solo los tiene `ADMIN_SISTEMA`

#### Scenario: Solo Soporte puede registrar incidencias
- **WHEN** se consulta qué roles tienen `INCIDENCIAS_GESTIONAR`
- **THEN** son solo `ADMIN_SISTEMA`, `JEFATURA_IT` y `ANALISTA_IT`; `SOLICITANTE` no lo tiene

#### Scenario: El Aprobador Gerencial no tiene permisos todavía
- **WHEN** se consultan los permisos del rol `APROBADOR_GERENCIAL`
- **THEN** la lista está vacía

### Requirement: Permisos según los roles del contexto activo
Los permisos de un usuario SHALL ser la unión de los permisos de sus roles en la empresa de su contexto activo; los roles que tenga en otras empresas MUST NOT contar. Un endpoint protegido por un permiso que el usuario no tiene MUST responder 403 con `code` `ACCESO_DENEGADO` sin ejecutar la operación. (SRS §3.2; ARQUITECTURA §4.1)

#### Scenario: Rol con el permiso
- **GIVEN** un usuario con rol `ANALISTA_IT` en su contexto activo
- **WHEN** llama a un endpoint que exige `INCIDENCIAS_GESTIONAR`
- **THEN** la operación se ejecuta

#### Scenario: Rol sin el permiso
- **GIVEN** un usuario con rol `SOLICITANTE` en su contexto activo
- **WHEN** llama a un endpoint que exige `INCIDENCIAS_GESTIONAR`
- **THEN** la API responde 403 con `code` `ACCESO_DENEGADO` y no se registra ningún cambio

#### Scenario: Unión de roles en la misma empresa
- **GIVEN** un usuario con roles `ANALISTA_IT` y `JEFATURA_IT` en la empresa A, con el contexto en A
- **WHEN** llama a un endpoint que exige `AJUSTES_APROBAR`
- **THEN** la operación se ejecuta

#### Scenario: Un rol de otra empresa no cuenta
- **GIVEN** un usuario con rol `ADMIN_SISTEMA` en la empresa A y `SOLICITANTE` en la empresa B, con el contexto activo en B
- **WHEN** llama a un endpoint que exige `AUDITORIA_LEER`
- **THEN** la API responde 403 con `code` `ACCESO_DENEGADO`

#### Scenario: Revocación de sesiones con el permiso nuevo
- **GIVEN** un usuario con rol `JEFATURA_IT`
- **WHEN** intenta revocar todas las sesiones de otro usuario
- **THEN** la API responde 403 con `code` `ACCESO_DENEGADO`

### Requirement: Permisos efectivos informados al cliente
Las respuestas de login, renovación y cambio de contexto, y el perfil, SHALL incluir la lista de permisos efectivos del contexto activo, calculada por la API con la matriz vigente. Al cambiar de contexto, la lista MUST corresponder a los roles de la nueva empresa. (SRS §3.2; GUIA_FRONTEND §8)

#### Scenario: Permisos en el login
- **GIVEN** un usuario con rol `SOLICITANTE` en su única empresa
- **WHEN** inicia sesión
- **THEN** la respuesta incluye los permisos de `SOLICITANTE` (entre ellos `CATALOGO_LEER` y `SOLICITUDES_CREAR`) y no incluye `AUDITORIA_LEER`

#### Scenario: Permisos al cambiar de contexto
- **GIVEN** un usuario con rol `ADMIN_SISTEMA` en la empresa A y `ANALISTA_IT` en la empresa B, con el contexto en A
- **WHEN** cambia el contexto a la empresa B
- **THEN** la respuesta trae los permisos de `ANALISTA_IT` y ya no incluye `AUDITORIA_LEER`

### Requirement: Datos limitados a la empresa del contexto
Toda consulta de datos que pertenecen a una empresa SHALL devolver solo los de la empresa del contexto activo, sin que cada operación tenga que filtrarlos. Sin contexto de empresa (petición anónima o procesos sin sesión) MUST NOT devolverse ningún dato de empresa, salvo en las operaciones que lo declaran de forma explícita. (SRS §2.1; ARQUITECTURA §4.4)

#### Scenario: Listado de la propia empresa
- **GIVEN** sedes registradas en las empresas A y B y un usuario con el contexto activo en A
- **WHEN** consulta un listado de sedes
- **THEN** solo recibe las sedes de la empresa A

#### Scenario: Sin contexto no hay datos de empresa
- **GIVEN** sedes registradas en las empresas A y B
- **WHEN** una operación sin contexto de empresa consulta las sedes sin declarar una excepción
- **THEN** no obtiene ninguna sede

#### Scenario: El login sigue funcionando
- **GIVEN** un usuario con roles en las empresas A y B
- **WHEN** inicia sesión sin contexto previo
- **THEN** la API responde 200 con sus contextos disponibles en ambas empresas

### Requirement: Recurso de otra empresa pedido por su id
Un recurso que pertenece a otra empresa, pedido por su identificador, SHALL responder 404 con `code` `RECURSO_NO_ENCONTRADO`, igual que uno que no existe, para no revelar su existencia. La operación MUST NOT leerlo ni modificarlo. (SRS §2.1; ARQUITECTURA §4.4)

#### Scenario: Consulta de una sede de otra empresa
- **GIVEN** un usuario con el contexto activo en la empresa A y una sede S de la empresa B
- **WHEN** pide la sede S por su id
- **THEN** la API responde 404 con `code` `RECURSO_NO_ENCONTRADO`

#### Scenario: Modificación de un recurso de otra empresa
- **GIVEN** un usuario con el contexto activo en la empresa A y una sede S de la empresa B
- **WHEN** intenta modificar la sede S por su id
- **THEN** la API responde 404 con `code` `RECURSO_NO_ENCONTRADO` y la sede S no cambia

### Requirement: Referencia explícita a otra empresa
Una petición que nombra explícitamente otra empresa, o un registro de otra empresa, en la ruta o en el cuerpo (por ejemplo, la sede de un movimiento) SHALL rechazarse con 403 y `code` `ACCESO_DENEGADO`, sin registrar ningún cambio. Guardar un dato con una empresa distinta de la del contexto MUST rechazarse siempre, aunque la operación no lo haya verificado. (SRS §2.1; ARQUITECTURA §4.4)

#### Scenario: Cuerpo con una sede de otra empresa
- **GIVEN** un usuario con el contexto activo en la empresa A y una sede S de la empresa B
- **WHEN** envía una operación cuyo cuerpo referencia la sede S
- **THEN** la API responde 403 con `code` `ACCESO_DENEGADO` y no se registra ningún cambio

#### Scenario: Ruta con otra empresa
- **GIVEN** un usuario con el contexto activo en la empresa A
- **WHEN** llama a una operación cuya ruta nombra la empresa B
- **THEN** la API responde 403 con `code` `ACCESO_DENEGADO`

#### Scenario: Escritura con otra empresa como última defensa
- **GIVEN** una operación que, por error, intenta guardar un dato de la empresa B con el contexto activo en A
- **WHEN** se confirma la operación
- **THEN** la API responde 403 con `code` `ACCESO_DENEGADO` y no se guarda nada

#### Scenario: Referencia inexistente
- **GIVEN** un usuario con el contexto activo en la empresa A
- **WHEN** envía una operación cuyo cuerpo referencia una sede que no existe
- **THEN** la API responde 404 con `code` `RECURSO_NO_ENCONTRADO`

### Requirement: Rutas de la web protegidas por permiso
La web SHALL permitir entrar a una pantalla protegida solo si el contexto activo tiene el permiso que exige. Sin ese permiso MUST llevar al usuario al inicio y mostrarle un aviso de acceso denegado. Esto no reemplaza la validación de la API. (GUIA_FRONTEND §8; SRS §3.2)

#### Scenario: Usuario con el permiso
- **GIVEN** un usuario con `AUDITORIA_LEER` en su contexto activo
- **WHEN** navega a la pantalla de auditoría
- **THEN** la pantalla se abre

#### Scenario: Usuario sin el permiso
- **GIVEN** un usuario con rol `ANALISTA_IT`
- **WHEN** escribe la dirección de la pantalla de auditoría
- **THEN** la web lo lleva al inicio y muestra un aviso de acceso denegado en su idioma

#### Scenario: Cambio a un contexto sin el permiso
- **GIVEN** un usuario en la pantalla de auditoría con el contexto en una empresa donde es `ADMIN_SISTEMA`
- **WHEN** cambia el contexto a una empresa donde es `SOLICITANTE`
- **THEN** la web lo lleva al inicio

### Requirement: Menú filtrado por permisos
El menú lateral SHALL mostrar solo las entradas cuyo permiso tiene el contexto activo, y MUST actualizarse al cambiar de contexto sin recargar la página. Las entradas que no exigen permiso se muestran siempre a un usuario con sesión. (GUIA_FRONTEND §8; SRS §3.2)

#### Scenario: Admin ve la auditoría
- **GIVEN** un usuario con rol `ADMIN_SISTEMA`
- **WHEN** abre el menú lateral
- **THEN** ve las entradas Inicio y Auditoría

#### Scenario: Solicitante no ve la auditoría
- **GIVEN** un usuario con rol `SOLICITANTE`
- **WHEN** abre el menú lateral
- **THEN** ve la entrada Inicio y no ve Auditoría

#### Scenario: El menú cambia con el contexto
- **GIVEN** un usuario que es `ADMIN_SISTEMA` en la empresa A y `ANALISTA_IT` en la B, con el contexto en A
- **WHEN** cambia el contexto a la empresa B
- **THEN** la entrada Auditoría desaparece del menú
