# auditoria Specification

## Purpose

Deja un registro inmutable de quién hizo cada cambio y cada evento de seguridad, cuándo, desde dónde y qué cambió, guardado junto con la operación que lo produjo, y permite al Admin consultarlo desde la API y la web.

## Requirements

### Requirement: Registro automático de los cambios
Toda creación, modificación o eliminación de un dato auditado SHALL registrar la acción (`CREAR`, `ACTUALIZAR` o `ELIMINAR`), el tipo y el id de la entidad, los valores antes y después de los campos cambiados, el usuario, la empresa, la fecha y hora UTC, la IP y el origen, sin que cada operación tenga que pedirlo. Los datos técnicos (sesiones, tokens, idempotencia) no se auditan. (RNF-01; ARQUITECTURA §4.4)

#### Scenario: Modificación de un dato auditado
- **GIVEN** un usuario autenticado con el contexto en la empresa A, que llama desde la IP 10.0.0.5
- **WHEN** modifica el nombre de una sede de la empresa A de "Planta 1" a "Planta Norte"
- **THEN** queda un registro con la acción `ACTUALIZAR`, el tipo y el id de la sede, el nombre antes "Planta 1" y después "Planta Norte", su usuario, la empresa A, la IP 10.0.0.5, el origen `WEB` y la fecha y hora UTC del cambio
- **AND** el registro no incluye los campos que no cambiaron

#### Scenario: Creación de un dato auditado
- **WHEN** un usuario crea un dato auditado
- **THEN** queda un registro con la acción `CREAR`, sin valores antes y con los valores iniciales después

#### Scenario: Cambio sin sesión
- **GIVEN** la creación de la empresa y el Admin iniciales al arrancar la aplicación sin usuarios
- **WHEN** se guardan
- **THEN** quedan registros de auditoría con el origen `SISTEMA`, sin usuario ni IP

#### Scenario: Datos técnicos no auditados
- **WHEN** un usuario renueva su sesión
- **THEN** la rotación del refresh token no genera un registro `ACTUALIZAR`

### Requirement: Campos de creación y última modificación
Todo dato de negocio SHALL completar de forma automática la fecha UTC y el usuario que lo creó, y la fecha UTC y el usuario de su última modificación. Una operación MUST NOT poder alterar la fecha ni el usuario de creación de un dato existente. (RNF-01; MODELO_DATOS convenciones)

#### Scenario: Alta y modificación
- **GIVEN** un dato creado por el usuario U1
- **WHEN** el usuario U2 lo modifica
- **THEN** el dato conserva su fecha de creación y a U1 como creador, y registra la fecha UTC de la modificación y a U2 como último en modificarlo

### Requirement: Auditoría en la misma transacción
El registro de auditoría SHALL guardarse en la misma transacción que el cambio que describe: si la operación falla o se deshace, MUST NOT quedar ningún registro de auditoría de ella; y no puede quedar un cambio confirmado sin su registro. (RNF-01; CLAUDE.md regla 3)

#### Scenario: Operación que falla
- **GIVEN** una operación que modifica un dato auditado y luego falla antes de confirmarse
- **WHEN** se consulta la auditoría
- **THEN** no existe ningún registro de esa operación y el dato no cambió

#### Scenario: Operación confirmada
- **WHEN** una operación modifica dos datos auditados y se confirma
- **THEN** existen los dos registros de auditoría con la misma fecha y hora de la operación

### Requirement: Campos sensibles protegidos en la auditoría
La auditoría SHALL NOT guardar en claro contraseñas, hashes de contraseña ni tokens. Si uno de esos campos cambia, el registro MUST indicar solo que cambió, sin su valor. Los cambios que solo afectan a campos técnicos del inicio de sesión (último acceso, contador de intentos, fin del bloqueo) MUST NOT generar un registro de cambio, porque ya se registran como eventos de seguridad. (RNF-01; ARQUITECTURA §4.1)

#### Scenario: Cambio de contraseña
- **WHEN** un usuario restablece su contraseña
- **THEN** el registro de auditoría indica que la contraseña cambió y no contiene el hash anterior ni el nuevo

#### Scenario: Login correcto sin registro de cambio
- **WHEN** un usuario inicia sesión correctamente
- **THEN** la actualización de su último acceso no genera un registro `ACTUALIZAR`, y solo queda el evento de login exitoso

### Requirement: Eventos de seguridad en la auditoría
Los eventos `LOGIN_EXITOSO`, `LOGIN_FALLIDO`, `CUENTA_BLOQUEADA`, `REUTILIZACION_REFRESH_TOKEN`, `SESION_CERRADA`, `SESIONES_REVOCADAS`, `CONTRASENA_RESTABLECIDA` y `CONTEXTO_CAMBIADO` SHALL guardarse en la auditoría con el usuario afectado (si se conoce), el correo usado, quién actuó, la IP, el navegador o cliente, la fecha y hora UTC y, si hay contexto, la empresa. (RNF-01; RF-SEG-02; RF-SEG-09; HU-SEG-01 CA2)

#### Scenario: Login fallido con un correo desconocido
- **WHEN** alguien intenta iniciar sesión con un correo que no existe desde la IP 10.0.0.9
- **THEN** queda un registro `LOGIN_FALLIDO` sin usuario ni empresa, con ese correo, la IP 10.0.0.9 y la fecha y hora UTC

#### Scenario: Bloqueo por intentos
- **GIVEN** un usuario al que le falta un intento para llegar a `INTENTOS_LOGIN_MAX` (por ejemplo 5)
- **WHEN** falla otra vez
- **THEN** quedan un registro `LOGIN_FALLIDO` y un registro `CUENTA_BLOQUEADA` con su usuario

#### Scenario: Revocación por el Admin
- **GIVEN** un Admin con el contexto en la empresa A
- **WHEN** revoca todas las sesiones del usuario U
- **THEN** queda un registro `SESIONES_REVOCADAS` con U como afectado, el Admin como actor y la empresa A

#### Scenario: Cambio de contexto
- **WHEN** un usuario cambia su contexto de la empresa A a la empresa B
- **THEN** queda un registro `CONTEXTO_CAMBIADO` con la empresa B y, como datos antes y después, la empresa y sede anterior y la nueva

### Requirement: Eventos explícitos de las operaciones masivas
Una operación que cambia muchos datos de una vez, sin cargarlos uno por uno, SHALL registrar un evento de auditoría explícito con lo que cambió y su alcance, en la misma transacción. (RNF-01)

#### Scenario: Revocación masiva de sesiones
- **GIVEN** un usuario con tres sesiones abiertas
- **WHEN** el Admin revoca todas sus sesiones
- **THEN** queda un solo registro `SESIONES_REVOCADAS` que indica que se revocaron tres sesiones

### Requirement: Auditoría inmutable
Un registro de auditoría SHALL NOT poder modificarse ni eliminarse una vez guardado, ni siquiera por la aplicación con sus propias credenciales de base de datos. La API MUST NOT ofrecer ninguna operación para cambiarlo o borrarlo. (RNF-01; MODELO_DATOS convenciones)

#### Scenario: Intento de modificar un registro
- **WHEN** la aplicación, con su usuario de base de datos, intenta modificar o eliminar un registro de auditoría
- **THEN** la base de datos rechaza la operación y el registro no cambia

#### Scenario: Sin operaciones de escritura en la API
- **WHEN** se revisa el contrato de la API
- **THEN** la auditoría solo ofrece operaciones de consulta

### Requirement: Consulta de la auditoría
Un usuario con `AUDITORIA_LEER` SHALL poder listar la auditoría paginada, ordenada por fecha (más reciente primero por defecto), y filtrar por rango de fechas UTC, usuario (nombre o correo), acción, tipo de entidad e id de entidad; y consultar el detalle de un registro con sus datos antes y después. Sin el permiso MUST recibir 403 con `code` `ACCESO_DENEGADO`. (RNF-01; SRS §3.2)

#### Scenario: Listado filtrado
- **GIVEN** registros de auditoría de los días 10, 11 y 12 de diciembre de 2026 en la empresa A
- **WHEN** un Admin con el contexto en A lista con `desde` 2026-12-11T05:00:00Z y `hasta` 2026-12-12T05:00:00Z
- **THEN** recibe solo los registros del 11 de diciembre en hora de Lima, con `items`, `total`, `pagina` y `tamano`

#### Scenario: Filtro por acción
- **WHEN** un Admin lista con la acción `LOGIN_FALLIDO`
- **THEN** recibe solo los registros de esa acción

#### Scenario: Detalle de un registro
- **WHEN** un Admin pide el detalle de un registro `ACTUALIZAR`
- **THEN** recibe los valores antes y después de cada campo cambiado, el usuario, la IP, el origen y la fecha y hora UTC

#### Scenario: Usuario sin permiso
- **GIVEN** un usuario con rol `JEFATURA_IT`
- **WHEN** lista la auditoría
- **THEN** la API responde 403 con `code` `ACCESO_DENEGADO`

#### Scenario: Filtro inválido
- **WHEN** un Admin lista con una acción que no existe, un orden fuera de la lista permitida o `desde` posterior a `hasta`
- **THEN** la API responde 400 con `code` `VALIDACION_FALLIDA` y el error en el campo correspondiente

### Requirement: Visibilidad de la auditoría por empresa
La consulta SHALL mostrar los registros de la empresa del contexto activo y, de los registros sin empresa, los de un usuario que tiene algún rol en esa empresa y los que no tienen usuario conocido. Los registros de otras empresas MUST NOT aparecer, y su detalle MUST responder 404 con `code` `RECURSO_NO_ENCONTRADO`. (SRS §2.1; RNF-01)

#### Scenario: Registros de otra empresa
- **GIVEN** un registro de la empresa B y un Admin con el contexto en la empresa A
- **WHEN** el Admin lista la auditoría o pide el detalle de ese registro
- **THEN** el registro no aparece en el listado y el detalle responde 404 con `code` `RECURSO_NO_ENCONTRADO`

#### Scenario: Evento sin empresa de un usuario de la empresa
- **GIVEN** un `LOGIN_FALLIDO` sin empresa del usuario U, que tiene rol en la empresa A
- **WHEN** un Admin con el contexto en A lista la auditoría
- **THEN** el registro aparece

#### Scenario: Evento sin empresa de un usuario ajeno
- **GIVEN** un `LOGIN_FALLIDO` sin empresa del usuario V, que solo tiene rol en la empresa B
- **WHEN** un Admin con el contexto en A lista la auditoría
- **THEN** el registro no aparece

#### Scenario: Evento de un correo desconocido
- **GIVEN** un `LOGIN_FALLIDO` de un correo que no corresponde a ningún usuario
- **WHEN** un Admin de cualquier empresa lista la auditoría
- **THEN** el registro aparece

### Requirement: Pantalla de auditoría en la web
La web SHALL ofrecer al usuario con `AUDITORIA_LEER` una pantalla con los filtros de la consulta (fechas en `dd/MM/yyyy`), una tabla paginada con la fecha y hora en `dd/MM/yyyy HH:mm` de Lima, el usuario, la acción traducida, la entidad, la IP y el origen, y un panel de detalle con los valores antes y después. Debe verse bien en es y en, en ambos temas, y en móvil y escritorio. (RNF-01; RNF-09..13; GUIA_FRONTEND)

#### Scenario: Consulta con filtro de fechas
- **GIVEN** un Admin en la pantalla de auditoría
- **WHEN** ingresa desde 11/12/2026 hasta 11/12/2026 y aplica los filtros
- **THEN** la web consulta el día completo del 11 de diciembre en hora de Lima y muestra los resultados con su fecha y hora en `dd/MM/yyyy HH:mm`

#### Scenario: Detalle de un cambio
- **WHEN** el Admin abre un registro `ACTUALIZAR`
- **THEN** ve, por cada campo cambiado, el valor anterior y el nuevo, y los campos sensibles aparecen solo como "cambiado"

#### Scenario: Sin resultados
- **WHEN** los filtros no devuelven registros
- **THEN** la tabla muestra un mensaje de lista vacía traducido

#### Scenario: Acción en inglés
- **GIVEN** la interfaz en inglés
- **WHEN** el Admin ve un registro `LOGIN_FALLIDO`
- **THEN** la acción se muestra con su texto en inglés y la fecha sigue en `dd/MM/yyyy HH:mm`

#### Scenario: Error al consultar
- **WHEN** la consulta falla
- **THEN** la web muestra un aviso de error con un toast y conserva los filtros ingresados
