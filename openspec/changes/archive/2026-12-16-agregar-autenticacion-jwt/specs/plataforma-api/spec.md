# Spec Delta

## MODIFIED Requirements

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

## ADDED Requirements

### Requirement: Límite estricto en los endpoints de autenticación
Los endpoints de autenticación (login, renovación, cierre de sesión, recuperación y restablecimiento de contraseña) SHALL tener un límite de peticiones propio por dirección IP, más estricto que el general y también configurable, que no consume el límite general. Al superarlo MUST responder 429 con `code` `LIMITE_PETICIONES_EXCEDIDO` y el header `Retry-After`. (RNF-14; ARQUITECTURA §2.1)

#### Scenario: Límite estricto de autenticación
- **GIVEN** un límite de autenticación configurado de M peticiones por ventana, menor que el general
- **WHEN** una IP envía M+1 intentos de login dentro de la ventana
- **THEN** el intento M+1 recibe 429 con `code` `LIMITE_PETICIONES_EXCEDIDO` y el header `Retry-After`
- **AND** las peticiones autenticadas de otros usuarios desde otras IP no se ven afectadas
