# Design

## Context

Ver `proposal.md` (Why) y las specs `autenticacion`, `interfaz-base` y `plataforma-api` de este cambio.

Estado actual que condiciona el diseño:
- **API** (F0-1): Minimal APIs con Vertical Slice, `PlataformaApi` arma el pipeline (`ForwardedHeaders → ExceptionHandler → HSTS → páginas de estado → Serilog → Routing → CORS → RateLimiter → Idempotencia`). Los errores son ProblemDetails con `code` (`CodigosError.SegunEstado` asigna un código por status a las respuestas sin cuerpo). La configuración se valida al arrancar (`RegistroConfiguracion`). `IClock` ya existe. Hay dos `TODO(F0-3)`: el rate limiting particiona por IP y la idempotencia usa el ámbito `anonimo`.
- **Base de datos:** solo `idempotencia_registro` (migración `Inicial`). Las migraciones corren con el rol `controlsupport_migraciones` y la API con `controlsupport_app` (solo DML).
- **Pruebas de integración:** `ApiFactory` (Testcontainers con PostgreSQL 17, `RelojControlable`, `EndpointsDePrueba` anónimos para los contratos de la plataforma).
- **Web** (F0-2): `provideAppInitializer` carga `config.json` y el idioma; `erroresApiInterceptor` convierte los ProblemDetails en toasts; `ThemeService` y `LanguageService` persisten en `localStorage`; la barra superior tiene un `TODO(F0-3)` para el usuario y "Cerrar sesión".

## Goals / Non-Goals

**Goals:**
- Que toda la API quede protegida por defecto (lista explícita de endpoints anónimos) y que el usuario y su contexto salgan solo del token.
- Que la sesión web sobreviva a recargas sin guardar tokens en el almacenamiento del navegador.
- Dejar listas las piezas que F0-4 reemplaza o extiende: eventos de seguridad (→ `auditoria`), `UsuarioActual` (→ global query filter), roles en el token (→ políticas RBAC).

**Non-Goals:**
- Políticas de autorización por rol más allá de `ADMIN_SISTEMA` en la revocación total (F0-4).
- Persistir eventos en la tabla `auditoria` (F0-4), plantillas de correo y outbox (F1-6), parámetros en la tabla `parametro` (F0-7).
- Cliente móvil (refresh token en el cuerpo) y *client credentials* (V2 / F5-2).

## Decisions

### D1. Estructura del código

```
NetCore/ControlSupport.Api/
  Common/Seguridad/
    HashContrasena.cs          ← Argon2id (hash y verificación, hash señuelo para correos inexistentes)
    TokensOpacos.cs            ← generar 256 bits aleatorios (base64url) y su SHA-256
    EmisorAccessToken.cs       ← arma y firma el JWT (claims de D3)
    UsuarioActual.cs           ← lee sub, empresa_id, location_id y roles del HttpContext (scoped)
    CookieRefresh.cs           ← escribir y borrar la cookie (D4)
    PoliticaContrasena.cs      ← reglas de FluentValidation reutilizables (D8)
    IEventosSeguridad.cs       ← + EventosSeguridadEnLog (D10)
    ConfiguracionAutenticacion.cs ← AddAutenticacionJwt(): JwtBearer, autorización y CORS de credenciales
  Common/Correo/
    IEnviadorCorreo.cs, EnviadorCorreoSmtp.cs, ColaCorreo.cs (Channel + BackgroundService; D9)
  Features/Autenticacion/
    IniciarSesion/  RenovarSesion/  CerrarSesion/  CambiarContexto/
    SolicitarRecuperacion/  RestablecerContrasena/  ObtenerPoliticaContrasena/  RevocarSesionesUsuario/
    Comun/ServicioSesion.cs    ← contextos disponibles, emisión del par de tokens y armado de SesionResponse
  Features/Perfil/
    ObtenerPerfil/  GuardarPreferencias/
  Infrastructure/Persistencia/
    Identidad/ (entidades + IEntityTypeConfiguration)  SemillaInicial.cs (IHostedService)
```

`ServicioSesion` es el único lugar que conoce la regla de "contextos disponibles" y la forma de `SesionResponse`; la usan login, refresh y contexto (tres usos: se extrae, según el principio 1 de `CLAUDE.md`). No hay MediatR ni repositorios: cada handler usa `ControlSupportDbContext` directamente.

### D2. Esquema y migración `Identidad`

Según `MODELO_DATOS.md` §1–§2, con estas precisiones (se registran en el documento, tarea 5.2):

| Tabla | Columnas | Restricciones |
| :--- | :--- | :--- |
| `empresa` | id, ruc, razon_social, nombre_corto, estado, creado_en, creado_por, actualizado_en, actualizado_por | `UNIQUE (ruc)`; `CHECK estado IN ('ACTIVO','INACTIVO')` |
| `location` | id, empresa_id, codigo, nombre, tipo_sede, direccion, estado + auditoría | `UNIQUE (empresa_id, codigo)`; `UNIQUE (id, empresa_id)` (destino de FK compuesta); `CHECK tipo_sede IN ('PLANTA','ALMACEN','BALANZA','LABORATORIO','OFICINA')`; `CHECK estado` |
| `usuario` | id, email, password_hash, nombre_completo, estado, intentos_fallidos, bloqueado_hasta, ultimo_acceso + auditoría | `UNIQUE (email)`; `CHECK (email = lower(email))`; `CHECK (intentos_fallidos >= 0)`; `CHECK estado IN ('ACTIVO','INACTIVO')` |
| `usuario_empresa_rol` | id, usuario_id, empresa_id, rol, location_default_id | `UNIQUE (usuario_id, empresa_id, rol)`; `CHECK rol IN (5 roles)`; FK `(location_default_id, empresa_id) → location (id, empresa_id)`: la sede por defecto pertenece a la misma empresa |
| `refresh_token` | id, usuario_id, token_hash, familia_id, empresa_id, location_id, expira_en, creado_en, revocado_en, motivo_revocacion, reemplazado_por_id, ip, user_agent, cliente | `UNIQUE (token_hash)`; índices en `(usuario_id)` y `(familia_id)`; `CHECK cliente IN ('WEB','MOVIL')`; `CHECK motivo_revocacion IN ('ROTADO','LOGOUT','REUTILIZACION','REVOCACION_ADMIN','RESTABLECIMIENTO')` |
| `token_recuperacion` | id, usuario_id, token_hash, creado_en, expira_en, usado_en | `UNIQUE (token_hash)`; índice en `(usuario_id)` |
| `usuario_preferencia` | usuario_id (PK, FK), idioma, tema | `CHECK idioma IN ('es','en')`; `CHECK tema IN ('SYSTEM','LIGHT','DARK')`; defaults `'es'` y `'SYSTEM'` |

- **Correo sin `citext`:** se guarda normalizado (`Trim().ToLowerInvariant()`) con `UNIQUE` y un `CHECK` que exige minúsculas. *Alternativa descartada:* `citext` necesita `CREATE EXTENSION`, que el rol de migraciones no tiene garantizado; además, la normalización en la aplicación da el mismo resultado observable.
- **Contexto en `refresh_token`** (`empresa_id`, `location_id`, columnas nuevas respecto de `MODELO_DATOS.md`): la sesión recuerda el contexto elegido para que la renovación emita el token con el mismo contexto (spec "El contexto elegido sobrevive a la renovación"). *Alternativa descartada:* leer el contexto del access token vencido en el refresh; obliga a aceptar tokens vencidos, y el refresh no recibe el access token.
- **`motivo_revocacion`** (columna nueva): distingue la rotación normal de las revocaciones, lo que necesita la ventana de gracia (D5) y facilita F0-4.
- La migración también crea los índices. Ninguna tabla nueva es inmutable, así que no lleva trigger. Los campos `creado_por`/`actualizado_por` quedan nulos hasta F0-4 (interceptor de auditoría).
- `version` (concurrencia optimista): no se agrega todavía, porque ningún endpoint de este cambio edita `empresa`, `location` ni `usuario` de forma concurrente. Las escrituras sensibles usan bloqueo de fila (D5, D6). Llega con los CRUD (F0-5/F0-6).

### D3. Access token (JWT)

- HS256 con `Jwt:ClaveFirma` (al menos 32 bytes, validado al arrancar; solo desde variable de entorno o `appsettings.*.local.json`). `Jwt:Emisor`, `Jwt:Audiencia`, `Jwt:MinutosAccessToken` (15) y `Jwt:DiasRefreshToken` (7) se leen de la configuración. *Alternativa:* RS256, que solo hace falta si terceros validan el token (F5-2); cambiar el algoritmo no afecta al contrato.
- Claims: `sub` (usuario_id), `email`, `empresa_id`, `location_id`, `roles` (uno por rol en la empresa activa), `jti`, `iat`, `exp`. `MapInboundClaims = false`, `NameClaimType = "sub"` y `RoleClaimType = "roles"`, para que los nombres del token sean los mismos en el servidor.
- `ClockSkew = 0` (un solo servidor): el escenario "Token vencido" a los 16 minutos es exacto. `EmisorAccessToken` usa `IClock`, así que las pruebas emiten tokens en el pasado con `RelojControlable`.
- **Protección por defecto:** el grupo `/api/v1` lleva `RequireAuthorization()` (`ProtegerPorDefecto`). *Alternativa descartada durante la implementación:* `FallbackPolicy`, que también se aplica a las rutas inexistentes y las convertía en 401 en lugar de 404. Son anónimos solo `health`, `openapi`/`scalar` y los endpoints públicos de `/auth` (`.AllowAnonymous()`). El documento OpenAPI declara el esquema `Bearer` con un *document transformer* y lo aplica a los endpoints que no son anónimos.
- **401/403 como ProblemDetails:** JwtBearer y la autorización responden sin cuerpo; `UsePaginasDeEstadoConProblemas` ya les pone un ProblemDetails, y `CodigosError.SegunEstado` agrega `401 → NO_AUTENTICADO` y `403 → ACCESO_DENEGADO`. Se evita así un manejador propio en `JwtBearerEvents`.

### D4. Refresh token y cookie

- Valor: 32 bytes aleatorios (`RandomNumberGenerator`) en base64url. En la base se guarda el SHA-256 en hexadecimal: un hash rápido es suficiente, porque el valor tiene 256 bits de entropía y no se puede adivinar por fuerza bruta.
- Cookie `cs_refresh`: `HttpOnly`, `Secure`, `SameSite=Strict`, `Path=/api/v1/auth` y `Expires` igual a la expiración del token. **Desviación de ARQUITECTURA §4.1**, que la restringe a `/api/v1/auth/refresh`: el logout y el cambio de contexto también necesitan la cookie (para revocar la sesión y para guardar el contexto en ella). El path sigue limitado a `/auth`. Se actualiza el documento (tarea 5.1).
- En desarrollo, la web (`localhost:4200`) y la API (`localhost:5043`) son el mismo *site*, así que `SameSite=Strict` funciona, y los navegadores aceptan `Secure` en `http://localhost`. En Compose, Nginx sirve ambos desde el mismo origen. La web envía `withCredentials: true` solo a `/auth/*`. CORS ya tiene `AllowCredentials()` con lista blanca.
- **CSRF:** `SameSite=Strict` y CORS con lista blanca impiden que otro sitio dispare `refresh`, `logout` o `contexto` con la cookie, y el resto de la API usa el header `Authorization`, que el navegador no agrega por sí solo.

### D5. Rotación, reutilización y concurrencia

Flujo de `POST /auth/refresh` en **una transacción**:
1. `FromSql($"SELECT * FROM refresh_token WHERE token_hash = {hash} FOR UPDATE")` (interpolado, así que queda parametrizado). Si no existe → 401.
2. Si está revocado:
   - con `motivo_revocacion = 'ROTADO'` y rotado hace menos de `Autenticacion:SegundosGraciaRotacion` (10) → 401 **sin** revocar la familia (dos pestañas que renuevan a la vez);
   - en cualquier otro caso → `UPDATE ... SET revocado_en, motivo_revocacion = 'REUTILIZACION' WHERE familia_id = ... AND revocado_en IS NULL`, evento `ReutilizacionRefreshToken` y 401.
3. Si está vencido, el usuario está inactivo o no tiene contextos → 401.
4. Si es válido → crea el token nuevo (misma familia y mismo contexto; si ese contexto ya no está disponible, toma el contexto por defecto), marca el anterior con `ROTADO` y `reemplazado_por_id`, y responde `SesionResponse` con la cookie nueva.

El `FOR UPDATE` serializa las renovaciones simultáneas del mismo token: la segunda espera, ve el token ya rotado dentro de la ventana de gracia y recibe 401, mientras la primera conserva su token nuevo (spec "Dos renovaciones simultáneas"). *Alternativa descartada:* revocar la familia siempre que haya reutilización (lo estricto de ARQUITECTURA §4.1). Cerraría la sesión de cualquier usuario con dos pestañas que recargan a la vez. El riesgo es un atacante que use el token robado dentro de los 10 s siguientes a la rotación legítima; aun así, no obtiene un token nuevo.

`DIAGRAMAS.md` §11 sigue vigente. Se agrega la nota de la ventana de gracia (tarea 5.1):

```mermaid
sequenceDiagram
    participant W as Web
    participant A as API
    participant D as PostgreSQL
    W->>A: POST /api/v1/auth/refresh (cookie)
    A->>D: SELECT ... FOR UPDATE por token_hash
    alt Vigente
        A->>D: Insertar nuevo (misma familia y contexto), anterior = ROTADO
        A-->>W: 200 SesionResponse + nueva cookie
    else Rotado hace menos de la gracia
        A-->>W: 401 SESION_INVALIDA (familia intacta)
    else Reutilizado, revocado o vencido
        A->>D: Revocar familia (REUTILIZACION) si corresponde
        A-->>W: 401 SESION_INVALIDA + borrar cookie
    end
```

### D6. Login, bloqueo y mensaje genérico

- Se busca al usuario por el correo normalizado con `FOR UPDATE` dentro de una transacción, para que los intentos simultáneos no pierdan incrementos del contador.
- Si no existe, se verifica la contraseña contra un **hash señuelo** (calculado una vez al arrancar) y se responde 401: el tiempo de respuesta es similar al de una contraseña incorrecta (spec "Mensaje de error que no revela…").
- Orden: si `bloqueado_hasta > ahora` → 401, sin verificar la contraseña ni incrementar el contador. Si el bloqueo ya venció → contador en 0 y `bloqueado_hasta = null`. Luego se verifica la contraseña. Si falla, `intentos_fallidos + 1` y, si llega a `Autenticacion:IntentosLoginMax`, `bloqueado_hasta = ahora + MinutosBloqueoLogin` y evento `CuentaBloqueada`. Si es correcta pero el usuario está inactivo o no tiene contextos → 401 (sin contar el intento). Si todo está bien → contador en 0, `ultimo_acceso`, familia nueva y `SesionResponse`.
- Todos los rechazos usan el mismo `Problemas` con `CREDENCIALES_INVALIDAS` y el mismo `detail`.
- **Argon2id** con `Isopoh.Cryptography.Argon2` (versión 2.0.0, que guarda el hash en formato PHC con sus parámetros, lo que permite subir el costo más adelante sin migrar datos). Parámetros según OWASP: m = 19 MiB, t = 2, p = 1. *Alternativa:* `Konscious.Security.Cryptography.Argon2`, que solo da los bytes del hash y obliga a armar el formato a mano.

### D7. Contextos disponibles y cambio de contexto

- `ServicioSesion.ObtenerContextosAsync(usuarioId)`: roles del usuario en empresas `ACTIVO`, unidos con las sedes `ACTIVO` de esas empresas, ordenados por `nombre_corto` de la empresa y `codigo` de la sede. Cada contexto lleva `empresaId`, `empresaNombre`, `locationId`, `locationNombre` y los `roles` del usuario en esa empresa.
- Contexto por defecto: la `location_default_id` de alguno de los roles del usuario (el primero según el orden anterior); si no hay, el primer contexto.
- `requiereSeleccionContexto` vale `true` solo en la respuesta del **login** cuando hay más de un contexto; en el refresh y en el cambio de contexto vale `false`, porque la sesión ya tiene uno.
- `POST /auth/contexto` (autenticado): valida que el par `(empresaId, locationId)` esté en los contextos disponibles (si no, 403 `CONTEXTO_NO_PERMITIDO`), actualiza `empresa_id`/`location_id` del refresh token de la cookie si existe y emite un access token nuevo.
- **Aislamiento por empresa:** este cambio solo pone `empresa_id` en el token y lo expone en `UsuarioActual.EmpresaId`. El global query filter es de F0-4. Ninguna tabla de este cambio se consulta por empresa desde un endpoint, salvo la validación del contexto, que filtra por los roles del propio usuario.

### D8. Política de contraseña

- Se configura en `Autenticacion:PoliticaContrasena` (`LongitudMinima` 10, `LongitudMaxima` 128, `RequiereMayuscula`, `RequiereMinuscula`, `RequiereDigito`), validada al arrancar.
- `PoliticaContrasena.Aplicar(IRuleBuilder<T,string>)` agrega una regla por condición, con su mensaje. La usan `RestablecerContrasenaValidator` y la validación de la semilla. La regla "distinta del correo" la valida el handler, porque necesita al usuario, y responde con el mismo formato de `VALIDACION_FALLIDA` en `nuevaContrasena`.
- `GET /auth/politica-contrasena` (anónimo) devuelve la política. La web la consulta en "Restablecer contraseña" y valida en el cliente con mensajes traducidos. La validación del servidor sigue siendo la que manda, y sus mensajes se muestran junto al campo si el cliente no detectó el problema.

### D9. Recuperación de contraseña y correo

- `POST /auth/recuperar-contrasena` siempre responde **202 sin cuerpo**. Si el usuario existe y está activo, en una transacción marca como usados (`usado_en = ahora`) sus tokens pendientes, inserta el nuevo (`expira_en = ahora + Autenticacion:MinutosTokenRecuperacion`, 60) y, **después del commit**, encola el correo.
- **Cola en memoria** (`Channel<CorreoPendiente>` + `BackgroundService` que envía con MailKit). Así el tiempo de respuesta no depende de si se envía un correo, y no revela si la cuenta existe. Si el envío falla, se registra en el log y el usuario puede pedir otro enlace. *Alternativa descartada por ahora:* el outbox `notificacion_email`, que llega con las plantillas (F1-6). Si el proceso se cae, se pierde el correo pendiente; es un riesgo aceptado para un enlace que el usuario puede volver a pedir.
- El enlace es `{Web:UrlBase}/restablecer-contrasena?token=<valor>`. Opciones nuevas: `Smtp` (`Host`, `Puerto`, `Usuario`, `Contrasena`, `Seguridad` [`Ninguna`, `StartTls`, `SslTls`], `Remitente`) y `Web:UrlBase`. Si `Smtp:Host` está vacío, el envío se omite y se registra una advertencia (`TODO(D-04)`, SMTP interno sin definir). La API arranca igual.
- `POST /auth/restablecer-contrasena`: en una transacción, `FOR UPDATE` del token por hash; si está vigente y sin usar, lo marca como usado, guarda el hash nuevo, pone el contador en 0 y `bloqueado_hasta = null`, y revoca todos los refresh token vigentes con `RESTABLECIMIENTO`.
- La web quita el token de la barra de direcciones (`history.replaceState`) apenas lo lee, para que no quede en el historial.

### D10. Eventos de seguridad (en lugar de auditoría hasta F0-4)

`IEventosSeguridad.Registrar(EventoSeguridad)`, con los tipos `LoginFallido`, `CuentaBloqueada`, `ReutilizacionRefreshToken`, `SesionCerrada`, `SesionesRevocadas` y `ContrasenaRestablecida`. Cada evento lleva el usuario (si se conoce), el correo, el actor, la IP, el user agent y la fecha UTC de `IClock`. La implementación `EventosSeguridadEnLog` escribe un log estructurado de Serilog (`TODO(F0-4)`: reemplazarla por la inserción en `auditoria` dentro de la misma transacción). Las pruebas sustituyen la implementación por una que guarda los eventos en memoria y comprueban qué se registró. La interfaz se justifica porque F0-4 cambia la implementación y las pruebas necesitan observarla.

### D11. Rate limiting e idempotencia por usuario

- **Pipeline nuevo:** `… Routing → CORS → Authentication → RateLimiter → Authorization → Idempotencia`. Con la autenticación antes del limitador, este ya conoce al usuario. La autorización va antes de la idempotencia para que una petición rechazada no reserve una clave.
- **Limitador global:** la partición es `usuario:{sub}` si hay usuario autenticado y `ip:{ip}` si no. Los endpoints con la política `autenticacion` quedan fuera del limitador global (`RateLimitPartition.GetNoLimiter` cuando el endpoint tiene esa política) y usan su propia ventana fija por IP (`RateLimiting:Autenticacion:LimitePeticiones` 10, `VentanaSegundos` 60). Se aplica al grupo `/auth` con `.RequireRateLimiting("autenticacion")`, salvo a `contexto` y a `usuarios/{id}/revocar-sesiones`, que son autenticados y cuentan en el límite general.
- **Idempotencia:** el ámbito es `usuario:{sub}` cuando hay usuario autenticado y `anonimo` si no. Las claves anteriores al cambio quedan con `anonimo` y vencen solas (24 h).

### D12. Semilla inicial

`SemillaInicial : IHostedService` se ejecuta en `StartAsync`. Si `Semilla:Habilitada` es `true` y `usuario` está vacía, crea en una transacción la empresa (`Semilla:Empresa:{Ruc, RazonSocial, NombreCorto}`), la sede (`Semilla:Sede:{Codigo, Nombre, TipoSede}`), el usuario (`Semilla:Admin:{Email, NombreCompleto, Contrasena}`), su rol `ADMIN_SISTEMA` con esa sede por defecto y su `usuario_preferencia`. Las opciones se validan con `ValidateOnStart` solo si la semilla está habilitada (correo válido; contraseña según la política). El `UNIQUE (email)` impide duplicados si dos instancias arrancan a la vez. En Compose, la semilla está habilitada y sus datos salen de `deploy/.env`; en las pruebas está deshabilitada por defecto.

### D13. Endpoints

| Método y ruta | Auth | Request | Respuesta | Errores |
| :--- | :--- | :--- | :--- | :--- |
| `POST /api/v1/auth/login` | anónimo, límite `autenticacion` | `{ email, contrasena }` | 200 `SesionResponse` + cookie | 400 `VALIDACION_FALLIDA`, 401 `CREDENCIALES_INVALIDAS`, 429 |
| `POST /api/v1/auth/refresh` | anónimo (cookie), límite `autenticacion` | — | 200 `SesionResponse` + cookie | 401 `SESION_INVALIDA` (borra la cookie), 429 |
| `POST /api/v1/auth/logout` | anónimo (cookie), límite `autenticacion` | — | 204 + borra la cookie | 429 |
| `POST /api/v1/auth/contexto` | autenticado | `{ empresaId, locationId }` | 200 `SesionResponse` | 400, 401 `NO_AUTENTICADO`, 403 `CONTEXTO_NO_PERMITIDO` |
| `POST /api/v1/auth/recuperar-contrasena` | anónimo, límite `autenticacion` | `{ email }` | 202 | 400, 429 |
| `POST /api/v1/auth/restablecer-contrasena` | anónimo, límite `autenticacion` | `{ token, nuevaContrasena }` | 204 | 400 `VALIDACION_FALLIDA` / `TOKEN_RECUPERACION_INVALIDO`, 429 |
| `GET /api/v1/auth/politica-contrasena` | anónimo | — | 200 `{ longitudMinima, longitudMaxima, requiereMayuscula, requiereMinuscula, requiereDigito }` | — |
| `POST /api/v1/auth/usuarios/{id}/revocar-sesiones` | rol `ADMIN_SISTEMA` | — | 204 | 401, 403 `ACCESO_DENEGADO`, 404 `RECURSO_NO_ENCONTRADO` |
| `GET /api/v1/perfil` | autenticado | — | 200 `{ id, nombreCompleto, email, contexto, preferencias }` | 401 |
| `PUT /api/v1/perfil/preferencias` | autenticado | `{ tema: SYSTEM\|LIGHT\|DARK, idioma: es\|en }` | 204 | 400, 401 |

`SesionResponse` = `{ accessToken, expiraEn (ISO 8601 UTC), usuario: { id, nombreCompleto, email }, contexto: { empresaId, empresaNombre, locationId, locationNombre, roles[] }, contextos: [mismo formato], requiereSeleccionContexto, preferencias: { tema, idioma } }`.

Los códigos nuevos en `CodigosError` son `NO_AUTENTICADO`, `ACCESO_DENEGADO`, `CREDENCIALES_INVALIDAS`, `SESION_INVALIDA`, `CONTEXTO_NO_PERMITIDO` y `TOKEN_RECUPERACION_INVALIDO`. Ningún endpoint de este cambio mueve stock, así que ninguno usa `Idempotency-Key`. **SQL injection:** todo el acceso es LINQ, salvo los `FOR UPDATE`, que usan `FromSql` interpolado; no hay ordenamientos dinámicos.

**Permisos por rol:** solo `revocar-sesiones` exige `ADMIN_SISTEMA` (política `SoloAdminSistema` con `RequireRole`). El resto solo pide estar autenticado. La matriz completa llega en F0-4.

### D14. Frontend

```
src/app/core/auth/
  auth.api.ts            ← login, refresh, logout, cambiarContexto (withCredentials en /auth/*)
  auth.store.ts          ← signals: session, isAuthenticated, user, activeContext, contexts, hasManyContexts
                            login(), restoreSession(), refresh() (una sola promesa en curso), logout(), changeContext()
  auth.interceptor.ts    ← Bearer + 401 → refresh compartido + un reintento
  auth.guards.ts         ← authGuard (canMatch), invitadoGuard (canMatch)
src/app/core/preferencias/preferencias-usuario.service.ts
                         ← setTheme / setLanguage (local + PUT si hay sesión), applyProfile(preferencias)
src/app/features/autenticacion/
  autenticacion.routes.ts, autenticacion.api.ts (recuperar, restablecer, política)
  pages/login.page.ts, pages/elegir-contexto.page.ts,
  pages/recuperar-contrasena.page.ts, pages/restablecer-contrasena.page.ts
  components/auth-layout.component.ts   ← tarjeta centrada con el nombre de la app y el selector de idioma
```

- **Rutas:** `/login`, `/recuperar-contrasena` y `/restablecer-contrasena` con `invitadoGuard`; `/contexto` con `authGuard` (fuera del shell); el shell `''` con `authGuard` y `canMatch`. La ruta `**` lleva a `''`, y `authGuard` manda al login si no hay sesión. La URL de retorno viaja en `?returnUrl=` y solo se aceptan rutas internas que empiezan con `/` (no `//`), para evitar redirecciones abiertas.
- **Arranque:** después de cargar `config.json` y el idioma, el initializer llama a `authStore.restoreSession()` (refresh con `SIN_AVISO_DE_ERROR`; si falla, queda sin sesión) y, si hay sesión, `applyProfile`. Los guards deciden ya con el estado resuelto, sin parpadeos.
- **Orden de interceptores:** `withInterceptors([erroresApiInterceptor, authInterceptor])`. El de errores es el **externo**, así que ve el resultado final después del reintento. Además, ignora los 401 (los maneja `authInterceptor`), con lo que un token vencido y renovado no muestra ningún toast. Si el refresh falla, `authInterceptor` limpia el store, muestra `auth.sessionExpired` y navega a `/login?returnUrl=…`. Las peticiones a `/auth/*` no se reintentan.
- **Refresh único:** `AuthStore.refresh()` guarda la promesa en curso y la devuelve a todos los que la piden mientras no termina.
- **Token solo en memoria:** el store usa `signal`. Ningún código toca `localStorage` salvo las preferencias. Una prueba de Vitest verifica que después del login no hay ninguna clave con el token en `localStorage` ni en `sessionStorage`.
- **Preferencias:** la barra superior y la pantalla de login llaman a `PreferenciasUsuarioService`, que delega en `ThemeService`/`LanguageService` (siguen guardando en local) y, si hay sesión, envía `PUT /perfil/preferencias` con ambos valores (`system↔SYSTEM`, `light↔LIGHT`, `dark↔DARK`). Si falla, el `erroresApiInterceptor` muestra el toast y la elección local se mantiene. Se quitan los `TODO(F0-3)` de los servicios de tema e idioma.
- **Barra superior:** el menú de usuario muestra nombre, `empresa · sede`, tema, "Cambiar contexto" (si `hasManyContexts`) y "Cerrar sesión". "Cerrar sesión" llama a `logout()`: el POST se hace con `SIN_AVISO_DE_ERROR`, y luego se limpia el store y se navega a `/login`, haya respondido la API o no.
- **Formularios:** formularios reactivos tipados con `hlm-field` y los errores junto al campo. La pantalla de login usa `GESTIONAR_VALIDACION_EN_PANTALLA` para los 400. Las otras pantallas usan los mensajes del cliente (correo requerido y con formato; política traducida; confirmación igual).
- **Tipos:** `npm run api:types` regenera `api-types.ts`, y `auth.api.ts` usa esos tipos.

**Claves i18n nuevas** (en `es.json` y `en.json`): `auth.login.{title,email,password,submit,forgotPassword}`, `auth.context.{title,description,submit,changed}`, `auth.forgot.{title,description,submit,sent,backToLogin}`, `auth.reset.{title,newPassword,confirmPassword,submit,success,invalidLink,requestNew}`, `auth.validation.{emailRequired,emailInvalid,passwordRequired,minLength,maxLength,uppercase,lowercase,digit,mismatch}`, `auth.sessionExpired`, `layout.{changeContext,logout}` y `errors.{NO_AUTENTICADO,ACCESO_DENEGADO,CREDENCIALES_INVALIDAS,SESION_INVALIDA,CONTEXTO_NO_PERMITIDO,TOKEN_RECUPERACION_INVALIDO}`.

### D15. Configuración y despliegue

- `appsettings.json` lleva los valores no secretos por defecto (`Jwt:Emisor`/`Audiencia`/minutos/días, `Autenticacion:*`, `RateLimiting:Autenticacion`, `Semilla:Habilitada=false`). `appsettings.Example.json` documenta `Jwt:ClaveFirma`, `Smtp`, `Web:UrlBase` y `Semilla`.
- Compose: la `api` recibe `Jwt__ClaveFirma`, `Smtp__*`, `Web__UrlBase` y `Semilla__*` desde `deploy/.env` (con `:?` en los obligatorios). Se agrega el servicio `correo` (Mailpit) con el perfil `dev`, que recibe el SMTP en `1025` y muestra los correos en `http://localhost:8025`, para probar la recuperación sin un servidor real.
- **Parámetros de negocio usados:** `INTENTOS_LOGIN_MAX` → `Autenticacion:IntentosLoginMax` (5) y `MINUTOS_BLOQUEO_LOGIN` → `Autenticacion:MinutosBloqueoLogin` (15), con `TODO(F0-7)` para leerlos de `parametro`.

## Risks / Trade-offs

- [Cookie `Secure` en un servidor sin TLS (S-09 pendiente)] → el navegador no guarda la cookie en `http://` fuera de `localhost` y la sesión no sobrevive a una recarga. Mitigación: ARQUITECTURA §7 ya exige TLS. `deploy/.env.example` y `CLAUDE.md` lo advierten. No se agrega un "modo inseguro".
- [Access token válido hasta 15 min después del logout o de una revocación] → se acepta, como dice ARQUITECTURA §4.1 ("opcionalmente" lista de `jti`). Mitigación: duración corta y configurable.
- [Ventana de gracia de 10 s en la reutilización] → un atacante con el token robado tiene esa ventana, pero no obtiene tokens nuevos (recibe 401). Mitigación: configurable, y 0 la desactiva.
- [Correo de recuperación en una cola en memoria] → se pierde si la API se reinicia antes de enviarlo. Mitigación: el usuario puede volver a pedirlo; el outbox llega en F1-6.
- [Argon2id con 19 MiB por verificación] → muchos logins simultáneos consumen memoria. Mitigación: el límite estricto de `/auth/*` por IP; con unos 200 usuarios el pico es bajo.
- [Las pruebas existentes de plataforma usan endpoints anónimos] → con la política por defecto, `EndpointsDePrueba` pasaría a exigir token. Mitigación: los endpoints de prueba de contratos se marcan `.AllowAnonymous()`, y se agregan endpoints de prueba protegidos para los escenarios por usuario (idempotencia y rate limiting).
- [Eventos de seguridad solo en el log] → no son consultables desde la aplicación hasta F0-4. Es la decisión acordada para este cambio.

## Migration Plan

1. Migración `Identidad` (aditiva; no toca `idempotencia_registro`). El rollback es `dotnet ef database update Inicial` con el rol de migraciones.
2. Antes de desplegar, definir en `deploy/.env` `JWT_CLAVE_FIRMA` (32 bytes o más, por ejemplo `openssl rand -base64 48`), los datos de la semilla, `WEB_URL_BASE` y el SMTP. La API no arranca sin la clave.
3. Primer arranque con `Semilla__Habilitada=true`: crea el Admin. Luego se puede dejar habilitada, porque no hace nada si ya hay usuarios.
4. La web y la API se despliegan juntas. Una web anterior contra la API nueva recibiría 401 en todo, porque ya no hay endpoints anónimos de negocio.

## Open Questions

- Servidor SMTP interno y remitente (D-04): se configuran al desplegar, sin cambiar el código.
- Datos reales de la empresa y la sede de la semilla: se definen en `deploy/.env`.
