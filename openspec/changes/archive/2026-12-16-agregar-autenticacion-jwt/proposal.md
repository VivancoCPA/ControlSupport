# Proposal

## Why

Después de F0-1 y F0-2, la API y la web funcionan, pero cualquiera puede usarlas: no hay usuarios, ni sesión, ni contexto de empresa. Sin la identidad del usuario no se puede aplicar ninguna regla que venga después: aislamiento por `empresa_id`, roles, auditoría ni "quién hizo qué". Este cambio implementa la entrada **F0-3 `agregar-autenticacion-jwt`** de `docs/openspec/BACKLOG_CAMBIOS.md`: login con contraseña Argon2id, bloqueo por intentos, recuperación de contraseña por correo, access token JWT con refresh token rotativo y detección de reutilización, cierre de sesión, cambio de contexto empresa/sede, pantalla de login con la sesión en memoria y guards en la web, preferencias de tema e idioma en el perfil, y una semilla con una empresa y un usuario Admin para poder ingresar.

Fuentes: **RF-SEG-01** (login con correo y contraseña Argon2id, JWT y refresh rotativo con hash), **RF-SEG-02** (política de contraseña, bloqueo tras N intentos, recuperación con token de un solo uso), **RF-SEG-03** (selección y cambio de contexto empresa/sede), **RF-SEG-09** (logout y revocación de todas las sesiones por el Admin); **HU-SEG-01** (CA1–CA5), **HU-SEG-02** (CA1–CA2), **HU-SEG-03** (CA1); **HU-UI-01** CA2 y **HU-UI-02** CA2 (persistencia de tema e idioma por usuario, que F0-2 dejó pendiente); **RNF-09**, **RNF-10**, **RNF-13**, **RNF-14**; `docs/ARQUITECTURA.md` §4.1; `docs/GUIA_FRONTEND.md` §8; `docs/DIAGRAMAS.md` §11 (autenticación JWT y renovación del token); `docs/MODELO_DATOS.md` §1–§2 y los parámetros `INTENTOS_LOGIN_MAX` / `MINUTOS_BLOQUEO_LOGIN` de §9. También resuelve los `TODO(F0-3)` que dejaron F0-1 y F0-2: rate limiting e idempotencia por usuario, `authInterceptor`, y nombre del usuario, empresa y "Cerrar sesión" en la barra superior.

## What Changes

- **Identidad en la base de datos:** tablas `empresa`, `location`, `usuario`, `usuario_empresa_rol`, `refresh_token`, `token_recuperacion` y `usuario_preferencia`, según `MODELO_DATOS.md`. `empresa` y `location` se crean ahora porque el contexto los necesita; su administración llega en F0-5.
- **Login** (`POST /api/v1/auth/login`): verifica la contraseña Argon2id, entrega un access token JWT (15 min, configurable) con `sub`, `email`, `empresa_id`, `location_id`, `roles` y `jti`, y un refresh token opaco en una cookie HttpOnly. La respuesta incluye los datos del usuario, sus contextos disponibles y si debe elegir uno. El error es siempre el mismo (`CREDENCIALES_INVALIDAS`), para no revelar si el correo existe ni si la cuenta está bloqueada.
- **Bloqueo por intentos:** tras `INTENTOS_LOGIN_MAX` fallos seguidos, la cuenta se bloquea `MINUTOS_BLOQUEO_LOGIN` minutos. Mientras tanto, ni la contraseña correcta permite ingresar.
- **Refresh rotativo** (`POST /api/v1/auth/refresh`): cada uso emite un par nuevo y revoca el anterior. Si se reutiliza un token ya rotado, se revoca toda su familia (detección de robo). Al recargar la página, la web recupera la sesión con este endpoint.
- **Logout** (`POST /api/v1/auth/logout`): revoca el refresh token y borra la cookie. **Revocación total** (`POST /api/v1/auth/usuarios/{id}/revocar-sesiones`): solo para `ADMIN_SISTEMA`; revoca todas las sesiones abiertas de un usuario.
- **Recuperación de contraseña:** `POST /api/v1/auth/recuperar-contrasena` responde siempre igual y, si el correo pertenece a un usuario activo, envía por SMTP un enlace con un token de un solo uso que vence en 60 minutos (solo se guarda su hash). `POST /api/v1/auth/restablecer-contrasena` aplica la política de contraseña, desbloquea la cuenta y cierra todas sus sesiones. `GET /api/v1/auth/politica-contrasena` publica la política vigente para que la web la valide con mensajes traducidos.
- **Cambio de contexto** (`POST /api/v1/auth/contexto`): elige una de las empresas y sedes en las que el usuario tiene rol (la lista llega en la respuesta del login y de la renovación). Emite un nuevo access token, y el contexto elegido se mantiene en las renovaciones siguientes.
- **Perfil** (`GET /api/v1/perfil` y `PUT /api/v1/perfil/preferencias`): datos del usuario y su preferencia de tema e idioma.
- **Toda la API exige autenticación**, salvo `health`, `login`, `refresh`, `logout`, la recuperación, el restablecimiento y la política de contraseña. Un 401 lleva el `code` `NO_AUTENTICADO`; un 403 por rol lleva `ACCESO_DENEGADO`. Los endpoints de `/auth/*` tienen un límite de peticiones más estricto. El límite general y la idempotencia pasan a contarse por usuario autenticado.
- **Semilla:** al arrancar, si no existe ningún usuario y la semilla está habilitada en la configuración, se crean una empresa, una sede y un usuario `ADMIN_SISTEMA` con correo y contraseña tomados de la configuración (nunca del código).
- **Web:** pantallas de login, "Elegir contexto", "Olvidé mi contraseña" y "Restablecer contraseña", fuera del shell. `AuthStore` en memoria (signals). `authInterceptor`, que agrega el Bearer y, ante un 401, hace un único refresh compartido y reintenta. Guards `authGuard` (rutas del shell) y `invitadoGuard` (pantallas públicas). La barra superior muestra el usuario, la empresa y la sede activas, el cambio de contexto si hay más de uno, y "Cerrar sesión". El tema y el idioma se toman del perfil al ingresar y se guardan en él al cambiarlos.

## Capabilities

### New Capabilities
- `autenticacion`: login con correo y contraseña, bloqueo por intentos, recuperación y restablecimiento de contraseña, access token y refresh rotativo con detección de reutilización, logout y revocación de sesiones, cambio de contexto empresa/sede, exigencia de autenticación en la API, semilla inicial y la sesión en la web (login, renovación transparente y rutas protegidas).

### Modified Capabilities
- `interfaz-base`: la barra superior muestra el usuario y su contexto, con "Cambiar contexto" y "Cerrar sesión", y el shell solo es accesible con sesión. La persistencia del tema y del idioma pasa a sincronizarse con el perfil del usuario (HU-UI-01 CA2, HU-UI-02 CA2), además del navegador.
- `plataforma-api`: el límite general de peticiones y el ámbito de las claves de idempotencia pasan a ser por usuario autenticado (por IP solo para las peticiones anónimas), y se agrega un límite más estricto para `/auth/*`.

## Fuera de alcance

- **RBAC detallado** (matriz de SRS §3.2), **global query filter por `empresa_id`**, respuestas 404 para recursos de otra empresa, **auditoría** en tabla y su vista: F0-4. En este cambio, los logins fallidos, los bloqueos, los logouts, las revocaciones y las reutilizaciones de refresh token se registran como eventos estructurados en el log (Serilog), con `TODO(F0-4)` para pasarlos a `auditoria`. El único control por rol es el de la revocación total (`ADMIN_SISTEMA`).
- **Administración de usuarios, roles y colaboradores** (alta, edición, inactivación y el botón de revocar sesiones): F0-6. **Empresas y sedes** (CRUD): F0-5.
- **Tabla `parametro`**: F0-7. Hasta entonces, `INTENTOS_LOGIN_MAX` (5), `MINUTOS_BLOQUEO_LOGIN` (15), la política de contraseña y las duraciones de los tokens se leen de la configuración, con `TODO(F0-7)` para los dos parámetros de negocio.
- **Plantillas HTML de correo y outbox** (`notificacion_email`): F1-6. El correo de recuperación es un envío SMTP simple de texto.
- **Cambio de contraseña con la sesión iniciada** (sin correo): no está en el backlog ni en las HU; se propondrá aparte si se necesita.
- **SSO** (Entra ID / Google), **client credentials** para terceros (`cliente_api`, `POST /auth/token`): posteriores (F5-2 para terceros).
- **Refresh token en el cuerpo para la app móvil** (`cliente = MOVIL`): V2. En la V1 solo existe el cliente web con cookie.
- **Lista de `jti` revocados:** no se implementa. Un access token sigue siendo válido hasta que vence (15 min como máximo) después del logout.
- **Menú filtrado por rol:** F0-4.

## Impact

- **Backend (`NetCore/ControlSupport.Api/`):** nuevas `Features/Autenticacion/*` (login, refresh, logout, contexto, recuperación, restablecimiento, revocación) y `Features/Perfil/*`; `Common/Seguridad/` (hash Argon2id, emisión de JWT, usuario actual); entidades y configuraciones EF, y la migración `Identidad`; semilla al arrancar; nuevas opciones validadas (`Jwt`, `Autenticacion`, `Smtp`, `Web`, `Semilla`); cambios en `PlataformaApi` (autenticación, autorización, rate limiting por usuario y `/auth/*`) y en `MiddlewareIdempotencia` (ámbito por usuario); nuevos códigos de error.
- **Dependencias nuevas:** `Microsoft.AspNetCore.Authentication.JwtBearer`, una librería Argon2id y `MailKit`.
- **Frontend (`Angular/ControlSupport/`):** nueva feature `features/autenticacion/` (páginas, `autenticacion.api.ts`, `autenticacion.routes.ts`), `core/auth/` (`AuthStore`, `authInterceptor`, guards), cambios en `app.config.ts`, `app.routes.ts`, `layout/barra-superior.component.ts`, `core/tema/tema.service.ts`, `core/idioma/idioma.service.ts`, `es.json`/`en.json` y `api-types.ts` regenerado.
- **Despliegue:** `deploy/docker-compose.yml` y `.env.example` con `Jwt__SigningKey`, SMTP, URL de la web y variables de la semilla; servicio de correo de desarrollo (Mailpit) para probar la recuperación en local.
- **Documentación:** `docs/MODELO_DATOS.md` (columnas de contexto en `refresh_token`), `docs/ARQUITECTURA.md` §4.1 (ruta de la cookie, sin lista de `jti`, parámetros en configuración hasta F0-7) y `CLAUDE.md` (variables nuevas y semilla).
