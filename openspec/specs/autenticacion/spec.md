# autenticacion Specification

## Purpose

Define cómo los usuarios prueban su identidad ante la API y la web, y cómo se mantiene, renueva, cambia de contexto (empresa y sede) y cierra su sesión, de modo que toda regla posterior (roles, aislamiento por empresa, auditoría) parta de un usuario y un contexto confiables.

## Requirements

### Requirement: Inicio de sesión con correo y contraseña
La API SHALL autenticar a un usuario activo por su correo (sin distinguir mayúsculas) y su contraseña, guardada solo como hash Argon2id. Un login correcto MUST devolver un access token firmado que vence a los minutos configurados (15 por defecto) con el usuario, su correo, la empresa y sede activas, sus roles en esa empresa y un identificador único; y además el nombre del usuario, sus contextos disponibles y si debe elegir uno. (RF-SEG-01; HU-SEG-01 CA1; DIAGRAMAS §11)

#### Scenario: Login correcto con un solo contexto
- **GIVEN** un usuario activo con rol `ANALISTA_IT` en una sola empresa que tiene una sola sede activa
- **WHEN** envía su correo y su contraseña correctos
- **THEN** la API responde 200 con un access token que vence en 15 minutos y contiene la empresa, la sede y el rol `ANALISTA_IT`
- **AND** la respuesta indica que no hace falta elegir contexto

#### Scenario: Correo con otras mayúsculas
- **GIVEN** un usuario registrado con el correo `ana.perez@empresa.pe`
- **WHEN** inicia sesión con `Ana.Perez@Empresa.PE` y su contraseña correcta
- **THEN** la API responde 200

#### Scenario: Datos de login incompletos
- **WHEN** se envía un login sin correo o con un correo sin formato válido
- **THEN** la API responde 400 con `code` `VALIDACION_FALLIDA` y un error en el campo correspondiente

### Requirement: Refresh token en una cookie protegida
El refresh token SHALL ser un valor aleatorio opaco que la API entrega solo en una cookie HttpOnly, Secure y SameSite=Strict restringida a las rutas de autenticación, nunca en el cuerpo de una respuesta. La base de datos MUST guardar solo su hash, y el token vence a los días configurados (7 por defecto). (RF-SEG-01; HU-SEG-01 CA1, CA5; ARQUITECTURA §4.1)

#### Scenario: Cookie de refresh en el login
- **WHEN** un usuario inicia sesión correctamente
- **THEN** la respuesta trae una cookie de refresh HttpOnly, Secure y SameSite=Strict limitada a las rutas de autenticación
- **AND** el cuerpo de la respuesta no contiene el refresh token

#### Scenario: Solo se guarda el hash
- **GIVEN** un usuario que inició sesión y recibió el refresh token R
- **WHEN** se revisan las sesiones guardadas en la base de datos
- **THEN** ningún registro contiene R en texto plano

### Requirement: Mensaje de error que no revela la existencia de la cuenta
Ante cualquier login rechazado (correo inexistente, contraseña incorrecta, cuenta bloqueada o usuario inactivo) la API SHALL responder 401 con el mismo `code` `CREDENCIALES_INVALIDAS` y el mismo mensaje, de modo que la respuesta no permita saber si el correo existe ni en qué estado está la cuenta. El tiempo de respuesta MUST NOT diferir de forma apreciable entre un correo inexistente y una contraseña incorrecta. (HU-SEG-01 CA3; RNF-14)

#### Scenario: Correo inexistente y contraseña incorrecta responden igual
- **WHEN** se intenta ingresar con un correo que no existe y, por otro lado, con un correo existente y una contraseña incorrecta
- **THEN** ambas respuestas son 401 con `code` `CREDENCIALES_INVALIDAS` y el mismo mensaje

#### Scenario: Usuario inactivo
- **GIVEN** un usuario con estado inactivo
- **WHEN** inicia sesión con su contraseña correcta
- **THEN** la API responde 401 con `code` `CREDENCIALES_INVALIDAS` y no entrega tokens

### Requirement: Bloqueo temporal por intentos fallidos
La API SHALL contar los logins fallidos seguidos de cada usuario y, al llegar a `INTENTOS_LOGIN_MAX` (por ejemplo 5), MUST bloquear la cuenta durante `MINUTOS_BLOQUEO_LOGIN` (por ejemplo 15). Durante el bloqueo ningún login prospera, ni con la contraseña correcta; al vencer, el contador vuelve a cero. Un login correcto también lo reinicia. Cada intento fallido y cada bloqueo MUST registrarse como evento de seguridad con el correo, la IP y la fecha y hora UTC. (RF-SEG-02; HU-SEG-01 CA2)

#### Scenario: Bloqueo al alcanzar el máximo de intentos
- **GIVEN** `INTENTOS_LOGIN_MAX` = 5 y un usuario sin intentos fallidos
- **WHEN** envía 5 veces una contraseña incorrecta
- **THEN** cada respuesta es 401 con `code` `CREDENCIALES_INVALIDAS`
- **AND** la cuenta queda bloqueada durante `MINUTOS_BLOQUEO_LOGIN` minutos y el bloqueo queda registrado como evento de seguridad

#### Scenario: Contraseña correcta durante el bloqueo
- **GIVEN** una cuenta bloqueada hace 5 minutos con `MINUTOS_BLOQUEO_LOGIN` = 15
- **WHEN** el usuario envía su contraseña correcta
- **THEN** la API responde 401 con `code` `CREDENCIALES_INVALIDAS` y no entrega tokens

#### Scenario: Ingreso después de vencido el bloqueo
- **GIVEN** una cuenta bloqueada hace 16 minutos con `MINUTOS_BLOQUEO_LOGIN` = 15
- **WHEN** el usuario envía su contraseña correcta
- **THEN** la API responde 200 y el contador de intentos fallidos vuelve a cero

#### Scenario: Un login correcto reinicia el contador
- **GIVEN** un usuario con 3 intentos fallidos seguidos
- **WHEN** ingresa con su contraseña correcta y luego falla 4 veces más
- **THEN** la cuenta no queda bloqueada

### Requirement: Política de contraseña configurable
Toda contraseña nueva SHALL cumplir la política de la configuración: longitud mínima (por ejemplo 10) y máxima (por ejemplo 128), al menos una mayúscula, una minúscula y un dígito, y no ser igual al correo del usuario. Si no la cumple, MUST rechazarse con 400, `code` `VALIDACION_FALLIDA` y un error en el campo de la contraseña. La política vigente MUST poder consultarse sin autenticación. (RF-SEG-02)

#### Scenario: Contraseña demasiado corta
- **GIVEN** una política con longitud mínima 10
- **WHEN** se intenta establecer la contraseña `Abc12345`
- **THEN** la API responde 400 con `code` `VALIDACION_FALLIDA` y un error en el campo de la nueva contraseña

#### Scenario: Consulta de la política
- **WHEN** se consulta la política de contraseña sin access token
- **THEN** la API responde 200 con la longitud mínima y máxima y las clases de caracteres exigidas

#### Scenario: Contraseña sin dígitos
- **WHEN** se intenta establecer la contraseña `ClaveSinNumeros`
- **THEN** la API responde 400 con `code` `VALIDACION_FALLIDA` y un error en el campo de la nueva contraseña

### Requirement: Selección del contexto empresa y sede al ingresar
Los contextos disponibles de un usuario SHALL ser las sedes activas de las empresas activas en las que tiene al menos un rol. El login MUST emitir el token con un contexto por defecto (la sede por defecto de su rol o, si no la tiene, la primera disponible) e indicar que debe elegir contexto cuando tiene más de uno disponible. Un usuario sin ningún contexto disponible MUST NOT poder ingresar y recibe la respuesta genérica de credenciales inválidas. (RF-SEG-03; HU-SEG-01 CA1)

#### Scenario: Usuario con varias sedes
- **GIVEN** un usuario con rol en una empresa que tiene dos sedes activas
- **WHEN** inicia sesión correctamente
- **THEN** la respuesta lista las dos sedes como contextos disponibles e indica que debe elegir contexto
- **AND** el access token ya contiene la sede por defecto del usuario

#### Scenario: Usuario sin contextos disponibles
- **GIVEN** un usuario activo cuyo único rol pertenece a una empresa inactiva
- **WHEN** inicia sesión con su contraseña correcta
- **THEN** la API responde 401 con `code` `CREDENCIALES_INVALIDAS`

### Requirement: Cambio de contexto empresa y sede
Un usuario autenticado SHALL poder consultar sus contextos disponibles y elegir uno. Elegir un contexto MUST emitir un nuevo access token con la empresa, la sede y los roles de esa empresa, y el contexto elegido MUST mantenerse en las renovaciones siguientes de esa sesión. Elegir una empresa o sede que no está entre sus contextos disponibles MUST rechazarse con 403 y `code` `CONTEXTO_NO_PERMITIDO`, sin cambiar el contexto. (RF-SEG-03; HU-SEG-03 CA1)

#### Scenario: Cambio a otra empresa
- **GIVEN** un usuario con rol `JEFATURA_IT` en la empresa A y `ANALISTA_IT` en la empresa B, con el contexto activo en A
- **WHEN** elige una sede de la empresa B
- **THEN** la API devuelve un nuevo access token con la empresa B, esa sede y solo el rol `ANALISTA_IT`

#### Scenario: El contexto elegido sobrevive a la renovación
- **GIVEN** un usuario que cambió su contexto a la empresa B
- **WHEN** su access token vence y la sesión se renueva
- **THEN** el nuevo access token sigue teniendo la empresa B y la sede elegida

#### Scenario: Empresa no asignada
- **GIVEN** un usuario sin rol en la empresa C
- **WHEN** intenta elegir una sede de la empresa C
- **THEN** la API responde 403 con `code` `CONTEXTO_NO_PERMITIDO` y su contexto no cambia

#### Scenario: Sede de otra empresa
- **GIVEN** un usuario con rol solo en la empresa A
- **WHEN** intenta elegir la empresa A junto con una sede que pertenece a la empresa B
- **THEN** la API responde 403 con `code` `CONTEXTO_NO_PERMITIDO`

### Requirement: Renovación rotativa de la sesión
La API SHALL renovar la sesión a partir del refresh token de la cookie: si es válido, MUST emitir un nuevo access token y un nuevo refresh token (en una cookie nueva) y revocar el anterior, que queda enlazado al nuevo. Una renovación sin cookie, con un token desconocido, vencido o revocado, o de un usuario que ya no está activo o no tiene contextos MUST responder 401 con `code` `SESION_INVALIDA` y borrar la cookie. (RF-SEG-01; HU-SEG-01 CA4; ARQUITECTURA §4.1; DIAGRAMAS §11)

#### Scenario: Renovación correcta
- **GIVEN** una sesión con un refresh token válido
- **WHEN** se pide la renovación
- **THEN** la API responde 200 con un nuevo access token y una nueva cookie de refresh
- **AND** el refresh token anterior queda revocado

#### Scenario: Renovación sin cookie
- **WHEN** se pide la renovación sin la cookie de refresh
- **THEN** la API responde 401 con `code` `SESION_INVALIDA`

#### Scenario: Refresh token vencido
- **GIVEN** un refresh token emitido hace 8 días con una duración de 7 días
- **WHEN** se pide la renovación con él
- **THEN** la API responde 401 con `code` `SESION_INVALIDA` y la respuesta borra la cookie

#### Scenario: Usuario inactivado con sesión abierta
- **GIVEN** un usuario con una sesión válida que luego es inactivado
- **WHEN** se pide la renovación con su refresh token
- **THEN** la API responde 401 con `code` `SESION_INVALIDA`

### Requirement: Detección de reutilización del refresh token
Si se presenta un refresh token ya rotado o revocado, la API SHALL tratarlo como posible robo: MUST revocar toda su familia (la cadena nacida del mismo login), responder 401 con `code` `SESION_INVALIDA` y registrar el evento de seguridad. Solo un token rotado hace menos de la ventana de gracia configurada (por ejemplo 10 s) se rechaza sin revocar la familia, para tolerar pestañas que renuevan a la vez. Las demás familias del usuario no se afectan. (HU-SEG-01 CA4; DIAGRAMAS §11)

#### Scenario: Reutilización de un token ya rotado
- **GIVEN** una sesión cuyo refresh token R1 se rotó hace más de la ventana de gracia y produjo R2
- **WHEN** alguien presenta R1 de nuevo
- **THEN** la API responde 401 con `code` `SESION_INVALIDA`
- **AND** R2 también queda revocado, de modo que una renovación posterior con R2 responde 401 con `code` `SESION_INVALIDA`

#### Scenario: Otra sesión del mismo usuario sigue activa
- **GIVEN** un usuario con una sesión en dos navegadores y la familia del primero revocada por reutilización
- **WHEN** el segundo navegador pide una renovación
- **THEN** la API responde 200

#### Scenario: Dos renovaciones simultáneas con el mismo token
- **WHEN** llegan al mismo tiempo dos renovaciones con el mismo refresh token válido
- **THEN** como mucho una obtiene un token nuevo, y la otra recibe 401 con `code` `SESION_INVALIDA`
- **AND** el token nuevo de la primera sigue sirviendo para renovar

### Requirement: Cierre de sesión
El cierre de sesión SHALL revocar el refresh token de la cookie y responder con la cookie borrada. MUST responder con éxito aunque la cookie falte o ya esté revocada, para que el cliente siempre pueda cerrar la sesión. El access token ya emitido sigue siendo válido hasta su vencimiento. (RF-SEG-09)

#### Scenario: Logout con sesión válida
- **GIVEN** una sesión con un refresh token válido
- **WHEN** el usuario cierra sesión
- **THEN** la API responde 204 y borra la cookie
- **AND** una renovación posterior con ese refresh token responde 401 con `code` `SESION_INVALIDA`

#### Scenario: Logout sin cookie
- **WHEN** se pide cerrar sesión sin cookie de refresh
- **THEN** la API responde 204

### Requirement: Revocación de todas las sesiones de un usuario
Un usuario con rol `ADMIN_SISTEMA` en su contexto activo SHALL poder revocar todas las sesiones abiertas (todos los refresh tokens vigentes) de cualquier usuario. Quien no tenga ese rol MUST recibir 403 con `code` `ACCESO_DENEGADO`; un usuario inexistente MUST responder 404 con `code` `RECURSO_NO_ENCONTRADO`. La revocación MUST quedar registrada como evento de seguridad con quién la hizo. (RF-SEG-09)

#### Scenario: Admin revoca las sesiones de un usuario
- **GIVEN** un usuario con sesiones abiertas en dos navegadores
- **WHEN** un `ADMIN_SISTEMA` revoca todas sus sesiones
- **THEN** la API responde 204
- **AND** las renovaciones de ambos navegadores responden 401 con `code` `SESION_INVALIDA`

#### Scenario: Usuario sin rol de administración
- **GIVEN** un usuario autenticado con rol `JEFATURA_IT`
- **WHEN** intenta revocar las sesiones de otro usuario
- **THEN** la API responde 403 con `code` `ACCESO_DENEGADO` y las sesiones siguen vigentes

#### Scenario: Usuario inexistente
- **WHEN** un `ADMIN_SISTEMA` intenta revocar las sesiones de un identificador que no existe
- **THEN** la API responde 404 con `code` `RECURSO_NO_ENCONTRADO`

### Requirement: Solicitud de recuperación de contraseña
La API SHALL responder siempre 202 con el mismo cuerpo a un pedido de recuperación, exista o no el correo. Si el correo es de un usuario activo, MUST generar un token aleatorio de un solo uso que vence a los 60 minutos, guardar solo su hash, invalidar sus tokens de recuperación anteriores no usados y enviarle un correo con un enlace a la pantalla de restablecimiento de la web. Un fallo al enviar el correo MUST NOT cambiar la respuesta. (RF-SEG-02; HU-SEG-02 CA1, CA2)

#### Scenario: Correo existente
- **GIVEN** un usuario activo con el correo `ana.perez@empresa.pe`
- **WHEN** se pide la recuperación para ese correo
- **THEN** la API responde 202
- **AND** se envía a ese correo un enlace de restablecimiento que vence en 60 minutos, y el token no se guarda en texto plano

#### Scenario: Correo inexistente
- **WHEN** se pide la recuperación para un correo que no existe
- **THEN** la API responde 202 con el mismo cuerpo que para un correo existente y no envía ningún correo

#### Scenario: Pedido repetido
- **GIVEN** un usuario que pidió la recuperación y recibió el token T1
- **WHEN** pide la recuperación otra vez y recibe T2
- **THEN** T1 ya no sirve para restablecer la contraseña y T2 sí

### Requirement: Restablecimiento de contraseña con el token
La API SHALL restablecer la contraseña a partir de un token de recuperación vigente y no usado y de una nueva contraseña que cumpla la política. Al hacerlo MUST marcar el token como usado, guardar el nuevo hash, desbloquear la cuenta, reiniciar el contador de intentos y revocar todas las sesiones abiertas del usuario. Un token desconocido, vencido o ya usado MUST rechazarse con 400 y `code` `TOKEN_RECUPERACION_INVALIDO`, sin cambiar nada. (RF-SEG-02; HU-SEG-02 CA1)

#### Scenario: Restablecimiento correcto
- **GIVEN** un token de recuperación emitido hace 10 minutos y una cuenta bloqueada con una sesión abierta
- **WHEN** se restablece la contraseña con ese token y una contraseña que cumple la política
- **THEN** la API responde 204
- **AND** el usuario puede ingresar con la contraseña nueva y no con la anterior
- **AND** la sesión que tenía abierta ya no puede renovarse

#### Scenario: Token usado dos veces
- **GIVEN** un token de recuperación que ya se usó
- **WHEN** se intenta restablecer la contraseña con él otra vez
- **THEN** la API responde 400 con `code` `TOKEN_RECUPERACION_INVALIDO`

#### Scenario: Token vencido
- **GIVEN** un token de recuperación emitido hace 61 minutos
- **WHEN** se intenta restablecer la contraseña con él
- **THEN** la API responde 400 con `code` `TOKEN_RECUPERACION_INVALIDO` y la contraseña no cambia

#### Scenario: Nueva contraseña fuera de la política
- **GIVEN** un token de recuperación vigente
- **WHEN** se envía una contraseña nueva que no cumple la política
- **THEN** la API responde 400 con `code` `VALIDACION_FALLIDA` con un error en el campo de la nueva contraseña
- **AND** el token sigue vigente

### Requirement: API protegida por autenticación
Todo endpoint de la API SHALL exigir un access token válido, salvo el estado de salud, el login, la renovación, el cierre de sesión, la recuperación, el restablecimiento y la política de contraseña. Sin token, o con uno mal firmado, vencido o de otro emisor, MUST responder 401 con `code` `NO_AUTENTICADO`. Sin el rol que el endpoint exige, MUST responder 403 con `code` `ACCESO_DENEGADO`. El documento OpenAPI MUST declarar el esquema Bearer. (RNF-14; RNF-15; ARQUITECTURA §4.1)

#### Scenario: Petición sin token
- **WHEN** se llama a un endpoint protegido sin el header `Authorization`
- **THEN** la API responde 401 con `code` `NO_AUTENTICADO`

#### Scenario: Token vencido
- **GIVEN** un access token emitido hace 16 minutos con una duración de 15
- **WHEN** se usa para llamar a un endpoint protegido
- **THEN** la API responde 401 con `code` `NO_AUTENTICADO`

#### Scenario: Token alterado
- **WHEN** se llama a un endpoint protegido con un access token cuya empresa se modificó después de firmarlo
- **THEN** la API responde 401 con `code` `NO_AUTENTICADO`

#### Scenario: Endpoints públicos
- **WHEN** se llama sin token al estado de salud o al login
- **THEN** la API los procesa normalmente

### Requirement: Perfil y preferencias del usuario
Un usuario autenticado SHALL poder consultar su perfil (nombre, correo, contexto activo, roles en ese contexto y preferencias) y guardar su preferencia de tema (Sistema, Claro u Oscuro) y de idioma (`es` o `en`). Un usuario que nunca guardó preferencias MUST recibir Sistema y `es`. Un valor fuera de esos conjuntos MUST rechazarse con 400 y `code` `VALIDACION_FALLIDA` en el campo correspondiente. Cada usuario solo lee y escribe su propio perfil. (RNF-09; RNF-10; HU-UI-01 CA2; HU-UI-02 CA2)

#### Scenario: Preferencias por defecto
- **GIVEN** un usuario que nunca guardó preferencias
- **WHEN** consulta su perfil
- **THEN** la respuesta trae el tema Sistema y el idioma `es`

#### Scenario: Guardar preferencias
- **WHEN** un usuario guarda el tema Oscuro y el idioma `en`
- **THEN** la API responde 204 y su perfil devuelve Oscuro y `en`, también desde otra sesión

#### Scenario: Idioma no admitido
- **WHEN** un usuario intenta guardar el idioma `fr`
- **THEN** la API responde 400 con `code` `VALIDACION_FALLIDA` y un error en el campo del idioma

### Requirement: Semilla inicial para el primer ingreso
Al arrancar, si la semilla está habilitada y no existe ningún usuario, la API SHALL crear una empresa, una sede y un usuario `ADMIN_SISTEMA` en esa empresa, con el correo, la contraseña y los datos de la empresa tomados de la configuración. Si ya existe algún usuario, MUST NOT crear ni modificar nada. Con la semilla habilitada, la falta del correo o una contraseña fuera de la política MUST impedir el arranque con un error que nombre la clave. (Backlog F0-3; RNF-13)

#### Scenario: Primer arranque con semilla
- **GIVEN** una base de datos sin usuarios y la semilla habilitada con un correo y una contraseña válidos
- **WHEN** la API arranca
- **THEN** existe una empresa con una sede y un usuario `ADMIN_SISTEMA` que puede iniciar sesión con esos datos

#### Scenario: Arranque con usuarios existentes
- **GIVEN** una base de datos que ya tiene usuarios
- **WHEN** la API arranca con la semilla habilitada
- **THEN** no se crea ni se modifica ninguna empresa, sede ni usuario

#### Scenario: Semilla sin contraseña configurada
- **GIVEN** la semilla habilitada sin contraseña en la configuración
- **WHEN** la API arranca
- **THEN** no termina de arrancar y el error nombra la clave de la contraseña de la semilla

### Requirement: Pantalla de inicio de sesión en la web
La web SHALL ofrecer, fuera del shell, una pantalla de login con correo, contraseña, selector de idioma y enlace a "Olvidé mi contraseña". Un campo vacío o inválido MUST mostrar su error junto al campo sin llamar a la API, y un login rechazado, un aviso genérico. Un login correcto MUST llevar a "Elegir contexto" si hace falta o, si no, a la ruta pedida. El access token MUST vivir solo en memoria. (HU-SEG-01 CA1, CA3, CA5; GUIA_FRONTEND §8)

#### Scenario: Ingreso correcto
- **GIVEN** un usuario con un solo contexto que intentó abrir `/inicio` sin sesión
- **WHEN** ingresa su correo y su contraseña correctos
- **THEN** la web lo lleva a `/inicio` dentro del shell

#### Scenario: Credenciales rechazadas
- **WHEN** el usuario ingresa una contraseña incorrecta
- **THEN** la web muestra un aviso de error traducido que no indica si el correo existe y permanece en la pantalla de login

#### Scenario: Campos vacíos
- **WHEN** el usuario envía el formulario sin correo
- **THEN** el error aparece junto al campo de correo y no se llama a la API

#### Scenario: El token no se guarda en el almacenamiento del navegador
- **GIVEN** un usuario que inició sesión
- **WHEN** se revisan `localStorage` y `sessionStorage` del sitio
- **THEN** no contienen el access token ni el refresh token

### Requirement: Elección y cambio de contexto en la web
Cuando el login lo pide, la web SHALL mostrar la pantalla "Elegir contexto" con las empresas y sedes disponibles antes de entrar al shell. Desde la barra superior, un usuario con más de un contexto MUST poder volver a esa pantalla para cambiarlo. Al elegir, la web MUST usar el nuevo access token, mostrar el contexto activo en la barra superior y confirmar el cambio con un aviso. (RF-SEG-03; HU-SEG-01 CA1; HU-SEG-03)

#### Scenario: Elección al ingresar
- **GIVEN** un usuario con dos sedes disponibles
- **WHEN** inicia sesión
- **THEN** la web muestra "Elegir contexto" con las dos sedes agrupadas por empresa
- **AND** al elegir una, entra al shell y la barra superior muestra esa empresa y esa sede

#### Scenario: Cambio desde la barra superior
- **GIVEN** un usuario con dos contextos y el primero activo
- **WHEN** elige "Cambiar contexto" en el menú de usuario y selecciona el segundo
- **THEN** la barra superior muestra el nuevo contexto y aparece un aviso de éxito

#### Scenario: Un solo contexto
- **GIVEN** un usuario con un solo contexto disponible
- **WHEN** abre el menú de usuario
- **THEN** no aparece la opción "Cambiar contexto"

### Requirement: Renovación transparente de la sesión en la web
La web SHALL agregar el access token a cada petición a la API. Ante un 401, MUST pedir una sola renovación, compartida por todas las peticiones que fallen a la vez, y reintentar cada petición una vez con el token nuevo. Si la renovación falla, MUST cerrar la sesión local, avisar que la sesión expiró y llevar al login conservando la ruta actual. Las peticiones de autenticación no se reintentan. (HU-SEG-01 CA4; ARQUITECTURA §4.1; GUIA_FRONTEND §8; DIAGRAMAS §11)

#### Scenario: Token vencido renovado sin que el usuario lo note
- **GIVEN** una sesión con el access token vencido y el refresh token válido
- **WHEN** la pantalla hace tres peticiones a la vez y las tres reciben 401
- **THEN** la web hace una sola renovación y reintenta las tres peticiones, que terminan con éxito
- **AND** el usuario no ve ningún aviso de error

#### Scenario: Renovación rechazada
- **GIVEN** una sesión cuyo refresh token fue revocado
- **WHEN** una petición recibe 401 y la renovación responde 401
- **THEN** la web muestra el aviso de sesión expirada y lleva al login con la ruta actual para volver

### Requirement: Rutas protegidas y recuperación de la sesión al recargar
Las pantallas del shell SHALL requerir sesión; sin ella, la web MUST llevar al login conservando la ruta pedida. Al cargar la página, MUST intentar recuperar la sesión con la cookie de refresh antes de decidir, sin avisos de error si no la hay. Con sesión, las pantallas públicas MUST llevar al inicio. "Cerrar sesión" MUST revocar la sesión en la API, borrar la sesión local y llevar al login, aunque la API no responda. (HU-SEG-01 CA4, CA5; GUIA_FRONTEND §8; RF-SEG-09)

#### Scenario: Recarga con sesión vigente
- **GIVEN** un usuario con sesión abierta en `/inicio`
- **WHEN** recarga la página
- **THEN** sigue en `/inicio` sin volver a ingresar sus credenciales

#### Scenario: Acceso sin sesión
- **GIVEN** un navegador sin sesión
- **WHEN** abre `/inicio`
- **THEN** la web lo lleva al login sin mostrar avisos de error, y después de ingresar vuelve a `/inicio`

#### Scenario: Login con sesión activa
- **GIVEN** un usuario con sesión
- **WHEN** abre la pantalla de login
- **THEN** la web lo lleva al inicio

#### Scenario: Cerrar sesión
- **GIVEN** un usuario con sesión
- **WHEN** elige "Cerrar sesión" en el menú de usuario
- **THEN** la web lo lleva al login y, al recargar, no recupera la sesión

### Requirement: Recuperación y restablecimiento de contraseña en la web
La web SHALL ofrecer "Olvidé mi contraseña", que pide el correo y siempre muestra la misma confirmación, y "Restablecer contraseña", que toma el token del enlace, pide la nueva contraseña dos veces y muestra junto al campo los errores de política y de confirmación. Un restablecimiento correcto MUST llevar al login con un aviso de éxito; un token inválido MUST mostrar un aviso traducido con la opción de pedir un enlace nuevo. (RF-SEG-02; HU-SEG-02; RNF-12)

#### Scenario: Pedido de recuperación
- **WHEN** el usuario envía su correo en "Olvidé mi contraseña"
- **THEN** la web muestra el mensaje "si el correo está registrado, recibirás un enlace", tanto si el correo existe como si no

#### Scenario: Confirmación distinta
- **WHEN** en "Restablecer contraseña" la confirmación no coincide con la nueva contraseña
- **THEN** el error aparece junto al campo de confirmación y no se llama a la API

#### Scenario: Restablecimiento correcto
- **GIVEN** un enlace de restablecimiento vigente
- **WHEN** el usuario ingresa una nueva contraseña válida dos veces
- **THEN** la web lo lleva al login con un aviso de éxito

#### Scenario: Enlace vencido
- **GIVEN** un enlace de restablecimiento vencido
- **WHEN** el usuario envía una nueva contraseña
- **THEN** la web muestra el aviso traducido de enlace inválido o vencido y ofrece ir a "Olvidé mi contraseña"
