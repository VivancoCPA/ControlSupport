# plataforma-api Specification

## Purpose

Fija las convenciones transversales que comparten todos los endpoints de la API y su configuración: versionado, contrato documentado, formato de errores, paginación, idempotencia, protección de borde (CORS, límite de peticiones, HTTPS), estado de salud y configuración externa, además de la verificación automática que protege esas reglas en cada integración.

## Requirements

### Requirement: Versionado de la API por URL
Todos los endpoints de la API SHALL publicarse bajo un prefijo de versión en la ruta (`/api/v1/...`). Una petición a una versión que no existe MUST rechazarse con un error ProblemDetails de código `VERSION_API_NO_SOPORTADA`, sin ejecutar ningún endpoint. (RNF-15; ARQUITECTURA §4.2)

#### Scenario: Petición a la versión vigente
- **WHEN** un consumidor envía `GET /api/v1/health`
- **THEN** la API responde con el resultado del endpoint de la versión 1

#### Scenario: Petición a una versión inexistente
- **WHEN** un consumidor envía `GET /api/v9/health`
- **THEN** la API responde 400 con un ProblemDetails cuyo `code` es `VERSION_API_NO_SOPORTADA`

### Requirement: Contrato documentado en OpenAPI 3.1
La API SHALL publicar un documento OpenAPI 3.1 por cada versión, que describe todos sus endpoints, sus esquemas de petición y respuesta y sus respuestas de error, y una interfaz web de referencia navegable sobre ese documento. La publicación de la interfaz MUST poder activarse o desactivarse por configuración. (RNF-15; ARQUITECTURA §2.1, §4.2)

#### Scenario: Descarga del documento de la versión 1
- **WHEN** un consumidor solicita el documento OpenAPI de la versión 1
- **THEN** recibe un documento JSON con `openapi` igual a `3.1.x` que incluye la operación `GET /api/v1/health`

#### Scenario: Interfaz de referencia desactivada
- **GIVEN** la configuración desactiva la interfaz de referencia
- **WHEN** un consumidor intenta abrirla
- **THEN** la API responde 404

### Requirement: Errores en formato ProblemDetails con código estable
Toda respuesta de error (4xx y 5xx) SHALL tener formato ProblemDetails (RFC 9457) con `type`, `title`, `status`, `traceId` y un `code` estable en MAYÚSCULAS_CON_GUION_BAJO que no cambia entre versiones menores, para que cada cliente traduzca el mensaje. Los errores internos MUST NOT exponer trazas de pila ni detalles de la infraestructura. (RNF-15; ARQUITECTURA §4.2)

#### Scenario: Ruta inexistente
- **WHEN** un consumidor envía `GET /api/v1/no-existe`
- **THEN** la API responde 404 con un ProblemDetails cuyo `code` es `RECURSO_NO_ENCONTRADO`

#### Scenario: Error no controlado
- **WHEN** un endpoint lanza un error no previsto
- **THEN** la API responde 500 con un ProblemDetails cuyo `code` es `ERROR_INTERNO` y que incluye `traceId`
- **AND** la respuesta no contiene la traza de pila, el mensaje de la excepción ni la cadena de conexión

### Requirement: Validación de la entrada con errores por campo
La API SHALL validar toda entrada (ruta, query, headers y cuerpo) antes de ejecutar la operación. Una entrada inválida MUST rechazarse con 400 y un ProblemDetails de código `VALIDACION_FALLIDA` cuyo campo `errors` agrupa los mensajes por nombre de campo, para que el cliente los muestre junto a cada campo. (RNF-14; RNF-12; ARQUITECTURA §4.3)

#### Scenario: Cuerpo con campos inválidos
- **WHEN** un consumidor envía a un endpoint con validación un cuerpo con dos campos inválidos
- **THEN** la API responde 400 con `code` `VALIDACION_FALLIDA`
- **AND** `errors` contiene una entrada por cada campo inválido y no se ejecuta la operación

#### Scenario: Cuerpo que no es JSON válido
- **WHEN** un consumidor envía un cuerpo JSON mal formado
- **THEN** la API responde 400 con `code` `VALIDACION_FALLIDA`

### Requirement: Contrato de paginación de listados
Los endpoints de listado SHALL aceptar los parámetros `pagina` (desde 1; por defecto 1), `tamano` (desde 1 hasta el máximo configurado; por defecto el valor configurado, por ejemplo 20) y `orden`, y SHALL responder con `{ items, total, pagina, tamano }`, donde `total` es la cantidad de elementos de todas las páginas. (ARQUITECTURA §4.2)

#### Scenario: Primera página por defecto
- **GIVEN** un listado con 45 elementos y un tamaño por defecto de 20
- **WHEN** un consumidor lo solicita sin parámetros de paginación
- **THEN** recibe 20 elementos en `items`, `total` 45, `pagina` 1 y `tamano` 20

#### Scenario: Última página parcial
- **GIVEN** un listado con 45 elementos
- **WHEN** un consumidor solicita `pagina=3&tamano=20`
- **THEN** recibe 5 elementos en `items` y `total` 45

#### Scenario: Página fuera de rango
- **GIVEN** un listado con 45 elementos
- **WHEN** un consumidor solicita `pagina=10&tamano=20`
- **THEN** recibe `items` vacío y `total` 45

#### Scenario: Parámetros de paginación inválidos
- **WHEN** un consumidor solicita `pagina=0` o un `tamano` mayor que el máximo configurado
- **THEN** la API responde 400 con `code` `VALIDACION_FALLIDA` y un error en el campo correspondiente

### Requirement: Ordenamiento solo por lista blanca
Cada endpoint de listado SHALL declarar los valores de `orden` que admite (por ejemplo `fecha_desc`). Un valor de `orden` que no está en esa lista MUST rechazarse con 400 y `code` `VALIDACION_FALLIDA`; el valor recibido MUST NOT usarse nunca para construir la consulta. (RNF-14; ARQUITECTURA §4.3)

#### Scenario: Orden permitido
- **WHEN** un consumidor solicita un listado con un `orden` que está en la lista del endpoint
- **THEN** recibe los elementos ordenados según ese criterio

#### Scenario: Orden no permitido o malicioso
- **WHEN** un consumidor solicita `orden=nombre;DROP TABLE x`
- **THEN** la API responde 400 con `code` `VALIDACION_FALLIDA` y un error en el campo `orden`
- **AND** los datos quedan intactos

### Requirement: Repetición segura con Idempotency-Key
Los `POST` marcados como idempotentes SHALL aceptar el header `Idempotency-Key` (1 a 100 caracteres imprimibles; se recomienda un UUID). La primera petición exitosa (2xx) con una clave se procesa una sola vez y su respuesta se conserva durante la retención configurada, por ejemplo 24 horas. La clave se evalúa dentro del ámbito de su consumidor (el usuario autenticado o, sin autenticación, un ámbito anónimo común) y de la ruta. (ARQUITECTURA §4.2, §5)

#### Scenario: Reenvío de la misma operación
- **GIVEN** una petición `POST` idempotente con la clave `K` que ya terminó con 201
- **WHEN** el consumidor reenvía la misma petición con la clave `K` y el mismo cuerpo
- **THEN** la API devuelve el mismo código y cuerpo de la primera respuesta, con el header `Idempotent-Replayed: true`
- **AND** la operación no se ejecuta por segunda vez

#### Scenario: Misma clave con otro cuerpo
- **GIVEN** una petición idempotente con la clave `K` que ya terminó
- **WHEN** el consumidor envía la clave `K` con un cuerpo distinto
- **THEN** la API responde 422 con `code` `CLAVE_IDEMPOTENCIA_REUTILIZADA` y no ejecuta la operación

#### Scenario: Misma clave de dos usuarios distintos
- **GIVEN** el usuario A completó una petición idempotente con la clave `K`
- **WHEN** el usuario B envía a la misma ruta una petición con la clave `K`
- **THEN** la API procesa la petición de B como nueva y le devuelve su propia respuesta, sin el header `Idempotent-Replayed`

#### Scenario: Peticiones concurrentes con la misma clave
- **WHEN** dos peticiones con la clave `K` llegan al mismo tiempo
- **THEN** exactamente una se procesa
- **AND** la otra recibe 409 con `code` `OPERACION_EN_PROCESO`, o la respuesta repetida si la primera ya terminó

#### Scenario: Operación fallida que se reintenta
- **GIVEN** una petición idempotente con la clave `K` que terminó con un error (4xx o 5xx)
- **WHEN** el consumidor la reenvía con la clave `K`
- **THEN** la API procesa la petición de nuevo

#### Scenario: Clave inválida
- **WHEN** un consumidor envía un `Idempotency-Key` vacío o de más de 100 caracteres
- **THEN** la API responde 400 con `code` `VALIDACION_FALLIDA` y un error en el campo `Idempotency-Key`

#### Scenario: Petición sin clave
- **WHEN** un consumidor envía un `POST` idempotente sin el header `Idempotency-Key`
- **THEN** la API procesa la petición normalmente y no conserva su respuesta

#### Scenario: Clave vencida
- **GIVEN** una clave `K` cuya retención ya venció
- **WHEN** el consumidor envía una petición con la clave `K`
- **THEN** la API la procesa como una petición nueva

### Requirement: CORS con lista blanca de orígenes
La API SHALL permitir peticiones de navegador con credenciales solo desde los orígenes que figuran en la configuración. Un origen que no está en la lista MUST NOT recibir los headers de CORS que autorizan la respuesta. (RNF-14; ARQUITECTURA §4.2)

#### Scenario: Origen permitido
- **GIVEN** la lista blanca contiene `http://localhost:4200`
- **WHEN** el navegador envía una petición preflight desde `http://localhost:4200`
- **THEN** la respuesta incluye `Access-Control-Allow-Origin: http://localhost:4200` y `Access-Control-Allow-Credentials: true`

#### Scenario: Origen no permitido
- **WHEN** el navegador envía una petición desde `http://sitio-malicioso.test`
- **THEN** la respuesta no incluye `Access-Control-Allow-Origin`

### Requirement: Límite de peticiones por consumidor
La API SHALL limitar la cantidad de peticiones por consumidor en una ventana de tiempo, con el límite y la ventana definidos en configuración. El consumidor es el usuario autenticado y, para las peticiones sin autenticación, la dirección IP. Al superarlo MUST responder 429 con `code` `LIMITE_PETICIONES_EXCEDIDO` y el header `Retry-After`. El endpoint de salud queda exento. (RNF-14; ARQUITECTURA §2.1)

#### Scenario: Consumidor dentro del límite
- **GIVEN** un límite configurado de N peticiones por ventana
- **WHEN** un consumidor envía N peticiones dentro de la ventana
- **THEN** todas se procesan normalmente

#### Scenario: Consumidor que supera el límite
- **GIVEN** un límite configurado de N peticiones por ventana
- **WHEN** un consumidor envía la petición N+1 dentro de la ventana
- **THEN** la API responde 429 con `code` `LIMITE_PETICIONES_EXCEDIDO` y el header `Retry-After`

#### Scenario: Otro consumidor no se ve afectado
- **GIVEN** un consumidor A que superó el límite
- **WHEN** un consumidor B con otra IP envía una petición
- **THEN** la petición de B se procesa normalmente

#### Scenario: Usuarios distintos detrás de la misma IP
- **GIVEN** dos usuarios autenticados que llegan desde la misma IP y el usuario A superó el límite general
- **WHEN** el usuario B envía una petición autenticada
- **THEN** la petición de B se procesa normalmente

### Requirement: Transporte seguro fuera de desarrollo
Fuera del entorno de desarrollo, la API SHALL exigir HTTPS: responde con el header `Strict-Transport-Security` y reconoce el esquema original que informa el reverse proxy de confianza configurado. En desarrollo local MUST poder atender por HTTP en `http://localhost:5043`. (RNF-14; ARQUITECTURA §7)

#### Scenario: Respuesta en producción
- **GIVEN** la API corre en un entorno distinto de Development detrás del reverse proxy configurado
- **WHEN** llega una petición que el proxy recibió por HTTPS
- **THEN** la respuesta incluye el header `Strict-Transport-Security`

#### Scenario: Desarrollo local
- **GIVEN** la API corre en Development
- **WHEN** un consumidor envía `GET http://localhost:5043/api/v1/health`
- **THEN** la API responde sin redirigir a HTTPS

### Requirement: Estado de salud de la API
La API SHALL exponer `GET /api/v1/health`, sin autenticación, que informa el estado general y el de la base de datos. Responde 200 si todo está disponible y 503 si alguna dependencia no lo está, sin revelar cadenas de conexión ni detalles internos. (ARQUITECTURA §7; DIAGRAMAS §1)

#### Scenario: Todo disponible
- **GIVEN** la base de datos está accesible
- **WHEN** un consumidor envía `GET /api/v1/health`
- **THEN** la API responde 200 con el estado general `Healthy` y el de la base de datos `Healthy`

#### Scenario: Base de datos no disponible
- **GIVEN** la base de datos no está accesible
- **WHEN** un consumidor envía `GET /api/v1/health`
- **THEN** la API responde 503 con el estado de la base de datos `Unhealthy`
- **AND** la respuesta no contiene la cadena de conexión

### Requirement: Configuración externa validada al arrancar
Ningún valor de entorno (URLs, puertos, cadenas de conexión, orígenes, límites, plazos técnicos) SHALL escribirse en el código de la API: viven en archivos de configuración por entorno y en variables de entorno, y los secretos nunca se versionan. La API MUST validar su configuración al arrancar y negarse a iniciar si falta un valor obligatorio o es inválido. (RNF-13; ARQUITECTURA §4.5)

#### Scenario: Valor obligatorio ausente
- **GIVEN** la configuración no define la cadena de conexión a la base de datos
- **WHEN** se inicia la API
- **THEN** la API no arranca y registra un error que nombra la clave faltante

#### Scenario: Valor inválido
- **GIVEN** la configuración define una lista vacía de orígenes permitidos fuera de Development
- **WHEN** se inicia la API
- **THEN** la API no arranca y registra un error que nombra la clave inválida

#### Scenario: Valor sobrescrito por variable de entorno
- **GIVEN** un archivo de configuración con un valor y una variable de entorno con otro para la misma clave
- **WHEN** se inicia la API
- **THEN** la API usa el valor de la variable de entorno

### Requirement: Configuración de la web en tiempo de ejecución
La web SHALL leer su configuración (URL base y versión de la API, idiomas, formato de fecha, zona horaria, duración de los avisos y tamaño máximo de archivo) desde un archivo servido junto a la aplicación, cargado antes de mostrar la primera pantalla, de modo que la misma compilación sirva para todos los entornos. (RNF-13; ARQUITECTURA §4.5)

#### Scenario: Cambio de entorno sin recompilar
- **GIVEN** una compilación de la web desplegada con un archivo de configuración cuya URL de la API es `https://inventario.example/api/`
- **WHEN** se reemplaza solo ese archivo por otro con una URL distinta y se recarga la página
- **THEN** la web usa la nueva URL sin haberse recompilado

#### Scenario: Configuración no disponible
- **WHEN** el archivo de configuración no se puede descargar o le falta un valor obligatorio
- **THEN** la web no termina de arrancar y registra el error en la consola del navegador

### Requirement: Verificación automática de calidad en cada integración
Cada integración al repositorio SHALL ejecutar de forma automática la compilación, la verificación de formato, el lint y las pruebas del backend y de la web, y MUST fallar si alguno falla. La compilación MUST fallar si el código usa SQL crudo armado como texto (sin parametrizar). (RNF-14; ARQUITECTURA §4.3)

#### Scenario: Código con SQL crudo
- **WHEN** se integra un cambio que ejecuta SQL crudo construido como texto
- **THEN** la compilación del backend falla y señala la línea

#### Scenario: Prueba o lint fallido
- **WHEN** se integra un cambio con una prueba que falla, un error de lint o un archivo sin formatear
- **THEN** la verificación automática termina en error

#### Scenario: Cambio correcto
- **WHEN** se integra un cambio que compila, está formateado y pasa el lint y las pruebas
- **THEN** la verificación automática termina sin errores

### Requirement: Límite estricto en los endpoints de autenticación
Los endpoints de autenticación (login, renovación, cierre de sesión, recuperación y restablecimiento de contraseña) SHALL tener un límite de peticiones propio por dirección IP, más estricto que el general y también configurable, que no consume el límite general. Al superarlo MUST responder 429 con `code` `LIMITE_PETICIONES_EXCEDIDO` y el header `Retry-After`. (RNF-14; ARQUITECTURA §2.1)

#### Scenario: Límite estricto de autenticación
- **GIVEN** un límite de autenticación configurado de M peticiones por ventana, menor que el general
- **WHEN** una IP envía M+1 intentos de login dentro de la ventana
- **THEN** el intento M+1 recibe 429 con `code` `LIMITE_PETICIONES_EXCEDIDO` y el header `Retry-After`
- **AND** las peticiones autenticadas de otros usuarios desde otras IP no se ven afectadas
