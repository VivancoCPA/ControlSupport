# Design

## Context

Motivación en `proposal.md` (Why). Estado actual que condiciona el diseño (observado en el código de F0-3):

- **Autorización:** el grupo `/api/v1` exige sesión (`ProtegerPorDefecto`). La única política por rol es `SoloAdminSistema` (`RequireRole`) en `POST /auth/usuarios/{id}/revocar-sesiones`. El JWT lleva en `roles` **solo los roles de la empresa del contexto activo** (`RoleClaimType = "roles"`, sin mapeo de claims).
- **Contexto:** `UsuarioActual` (scoped) lee `sub`, `empresa_id`, `location_id` y `roles` del token; lanza excepción si no hay petición o falta el claim.
- **Persistencia:** `ControlSupportDbContext` se crea con `AddDbContextFactory(..., ServiceLifetime.Scoped)`; el middleware de idempotencia crea su propio contexto. No hay query filters ni interceptores. Tablas con `empresa_id`: `location`, `usuario_empresa_rol` y `refresh_token`. `Empresa` y `Location` ya tienen `creado_en/por` y `actualizado_en/por`, que hoy quedan nulos.
- **Eventos de seguridad:** `IEventosSeguridad` (singleton `EventosSeguridadEnLog`, Serilog) con `TODO(F0-4)`. Las pruebas lo reemplazan por `EventosSeguridadEnMemoria`. Algunos caminos no llegan a `SaveChanges` (login con correo desconocido o con la cuenta bloqueada: la transacción se descarta) y la revocación masiva usa `ExecuteUpdateAsync`, que no pasa por el `ChangeTracker`.
- **Lecturas entre empresas legítimas:** `ServicioSesion` lee sedes de todas las empresas del usuario (login, renovación, cambio de contexto), sin contexto o con el contexto de otra empresa.
- **Web:** `AuthStore` expone la sesión (`contexto.roles`); `navegacion.ts` tiene `TODO(F0-4)`; el cambio de contexto ocurre en `/contexto` (fuera del shell) y luego navega a `returnUrl`, de modo que los guards `canMatch` vuelven a evaluarse. No existe el componente `table` de spartan en `shared/ui/`.
- **Base de datos:** el rol `controlsupport_app` recibe `SELECT, INSERT, UPDATE, DELETE` en todas las tablas por privilegios por defecto (`deploy/db/init/01-roles.sh`); las migraciones corren con `controlsupport_migraciones` (dueño).

## Goals / Non-Goals

**Goals:**
- Una sola tabla de permisos en el código, legible y comparable con SRS §3.2 por una prueba.
- Aislamiento por empresa que **falla cerrado** y que no depende de que cada handler recuerde filtrar.
- Auditoría que no se puede olvidar (automática) ni desacoplar de su transacción, y que no se puede alterar.
- Que F0-5 en adelante solo tengan que: implementar `IPerteneceEmpresa`, marcar el endpoint con `.RequierePermiso(...)` y guardar con `SaveChangesAsync`.

**Non-Goals:**
- Permisos guardados en base de datos o editables (la matriz es código; cambiarla es un cambio OpenSpec).
- Lista de `jti` revocados o invalidar tokens al cambiar roles (sigue la decisión de F0-3: un token vale hasta 15 minutos).
- Auditoría de lecturas y de respuestas 403.
- Endpoints reales de sedes o empresas: los escenarios de aislamiento se prueban con endpoints de prueba (`IEndpointsAdicionales`) sobre la entidad `Location`, la primera tabla de negocio existente.

## Decisions

### D1. Matriz de permisos como tabla en código y políticas con el mismo nombre

`Common/Seguridad/Permisos.cs`: constantes `Permisos.*` (texto en `SNAKE_CASE`, parte del contrato porque viajan al cliente) y `MatrizPermisos.RolesPorPermiso`, un diccionario `permiso → roles` escrito fila por fila con un comentario que cita la fila de SRS §3.2. `ConfiguracionAutenticacion` registra una política por permiso con `RequireRole(roles)`; como el token solo trae los roles del contexto activo, "un rol de otra empresa no cuenta" sale gratis. Los endpoints usan `.RequierePermiso(Permisos.X)` (una línea sobre `RequireAuthorization(nombre)`). `MatrizPermisos.PermisosDe(roles)` calcula la unión para las respuestas.

Permisos iniciales (A = `ADMIN_SISTEMA`, J = `JEFATURA_IT`, An = `ANALISTA_IT`, S = `SOLICITANTE`; el Aprobador Gerencial no tiene ninguno hasta F3-2):

| Fila SRS §3.2 | Permiso | Roles |
| :--- | :--- | :--- |
| Empresas, localidades y vínculos | `ORGANIZACION_GESTIONAR` / `ORGANIZACION_LEER` | A / A, J, An |
| Usuarios, roles, áreas, centros de costo | `USUARIOS_GESTIONAR` / `USUARIOS_LEER` | A / A, J |
| Colaboradores | `COLABORADORES_EDITAR` / `COLABORADORES_INACTIVAR` | A, J, An / A, J |
| Parámetros | `PARAMETROS_GESTIONAR` / `PARAMETROS_LEER` | A, J / A, J, An |
| Catálogo | `CATALOGO_GESTIONAR` / `CATALOGO_LEER` | A, J, An / A, J, An, S |
| Ingresos y traslados | `STOCK_MOVER` | A, J, An |
| Ajustes | `AJUSTES_EJECUTAR` / `AJUSTES_APROBAR` | A, J, An / A, J |
| Toma de inventario | `TOMA_PLANIFICAR_APROBAR` / `TOMA_CONTAR_CONCILIAR` | A, J / A, An |
| Etiquetas | `ETIQUETAS_GESTIONAR` | A, J, An |
| Crear solicitudes | `SOLICITUDES_CREAR` / `SOLICITUDES_CREAR_A_NOMBRE_DE` | A, J, An, S / A, J, An |
| Ver solicitudes de la empresa | `SOLICITUDES_VER_EMPRESA` | A, J, An (S ve las propias: regla de F2-1) |
| Aprobar solicitudes críticas o entre empresas | `SOLICITUDES_APROBAR` | A, J |
| Entregar, préstamos y asignaciones | `ENTREGAS_REGISTRAR` | A, J, An |
| Devoluciones y prórrogas | `DEVOLUCIONES_REGISTRAR` | A, J, An |
| Registrar y gestionar incidencias | `INCIDENCIAS_GESTIONAR` | A, J, An (RF-SEG-04) |
| Aprobar cierre de incidencias | `INCIDENCIAS_APROBAR_CIERRE` | A, J |
| Reparaciones | `REPARACIONES_GESTIONAR` | A, J, An |
| Bajas | `BAJAS_PROPONER` / `BAJAS_APROBAR` | A, An / A, J |
| Reportes | `REPORTES_TODOS` / `REPORTES_OPERATIVOS` / `REPORTES_HISTORIAL_PROPIO` | A, J / A, J, An / A, J, An, S |
| Alertas y reportes programados | `ALERTAS_GESTIONAR` / `ALERTAS_LEER` | A, J / A, J, An |
| (nuevo) Auditoría | `AUDITORIA_LEER` | A |
| (F0-3) Revocar sesiones | `SESIONES_REVOCAR` | A |

Notas: "Total" del Admin se traduce en todos los permisos de la fila. En toma de inventario la Jefatura no cuenta, tal como dice el SRS. "Ver solicitudes: Todas" del Admin se interpreta dentro de su empresa (el aislamiento de SRS §2.1 manda).

*Alternativas:* (a) chequear roles en cada handler — dispersa la matriz y no se puede comparar con el SRS; (b) permisos en base de datos — flexibilidad que nadie pidió, más pantallas y más riesgo; (c) un `IAuthorizationHandler` con requisitos propios — más código para el mismo resultado que `RequireRole`.

### D2. Permisos en las respuestas de sesión y perfil

`ContextoSesion` gana `Permisos: IReadOnlyList<string>` (en `contexto` y en cada elemento de `contextos`) y `PerfilResponse` gana `Permisos` del contexto activo. Se calculan con `MatrizPermisos.PermisosDe(roles)` en cada respuesta; **no** se agregan al JWT (lo mantiene chico y un cambio de matriz se ve en la siguiente renovación). Es un cambio compatible del contrato (campo nuevo).

*Alternativa:* duplicar la matriz rol → permiso en el frontend. Se descarta: dos fuentes de verdad que se desincronizan.

### D3. Contexto de empresa y global query filter que falla cerrado

`Common/Seguridad/ContextoEmpresa.cs` (scoped): `Guid? EmpresaId` leído del claim `empresa_id` si la petición está autenticada (null si no) y `bool EsSistema`, que solo activa `EjecutarComoSistema()` (semilla y, más adelante, jobs). `ControlSupportDbContext` lo recibe por constructor (la fábrica scoped de EF lo inyecta) y expone `EmpresaIdActual` y `EsSistema` como propiedades, que es la forma que EF Core parametriza por instancia.

En `OnModelCreating`, toda entidad que implementa `IPerteneceEmpresa { Guid EmpresaId }` recibe el filtro **con nombre** (EF Core 10) `FiltrosConsulta.Empresa`: `EsSistema || entidad.EmpresaId == EmpresaIdActual`. Con `EmpresaIdActual = null` la comparación nunca es verdadera: sin contexto no se ve nada.

- Implementan `IPerteneceEmpresa` en este cambio: `Location`. **No** lo implementan `UsuarioEmpresaRol` ni `RefreshToken`: son tablas de identidad que por naturaleza cruzan empresas (un usuario tiene roles y sesiones en varias) y solo se consultan por `usuario_id`. `Empresa` es el propio tenant; su visibilidad la define F0-5. `Auditoria` tampoco: su regla de visibilidad es propia (D9).
- Excepciones explícitas: `ServicioSesion` y la semilla usan `.IgnoreQueryFilters([FiltrosConsulta.Empresa])` en las lecturas de sedes, con un comentario que dice por qué. Es la única forma de saltarse el filtro y se puede buscar con `grep`.

*Alternativas:* filtrar en cada handler (se olvida); Row Level Security de PostgreSQL (más robusto, pero exige `SET` de variables de sesión por conexión con el pool y complica las migraciones; se puede sumar después sin cambiar el contrato).

### D4. 404 por id y 403 explícito

- **Por id (404):** sale solo del filtro: el handler busca con el `DbSet` normal y, si no aparece, responde `RECURSO_NO_ENCONTRADO`. No hace falta código adicional.
- **Explícito (403):** dos ayudas en `Common/Seguridad/AccesoEmpresa.cs`, pensadas para que las usen F0-5 y siguientes:
  - `contexto.EsEmpresaActiva(empresaId)` para una empresa que aparece en la ruta o el cuerpo.
  - `await baseDatos.ResolverReferenciaAsync(baseDatos.Locations, id)` → `Propia | OtraEmpresa | NoExiste`, que consulta con `IgnoreQueryFilters` **solo** `EmpresaId` del id recibido. El handler traduce `OtraEmpresa` a 403 `ACCESO_DENEGADO` y `NoExiste` a 404.
- **Última defensa:** el interceptor de `SaveChanges` (D5) revisa cada entidad `IPerteneceEmpresa` agregada o modificada: si hay contexto de usuario y su `EmpresaId` no es la del contexto (o se intenta cambiar `EmpresaId`), lanza `AccesoOtraEmpresaException`, que `ManejadorExcepciones` convierte en 403 `ACCESO_DENEGADO`. Sin contexto y fuera del modo sistema también se rechaza. Como ocurre antes de escribir, la transacción no confirma nada.

### D5. Interceptor de auditoría sobre `SaveChanges`

`Common/Auditoria/InterceptorAuditoria.cs` (`SaveChangesInterceptor`, scoped, agregado en `AddPersistencia` con `opciones.AddInterceptors(...)`). En `SavingChangesAsync`:

1. Recorre `ChangeTracker.Entries()` en estado `Added`, `Modified` o `Deleted`, salvo los tipos de `ReglasAuditoria.EntidadesNoAuditadas` (`RegistroIdempotencia`, `RefreshToken`, `TokenRecuperacion`, `Auditoria`).
2. Aplica D4 (empresa) y completa `IConCamposAuditoria` (`CreadoEn/Por` al agregar —y los marca como no modificables—, `ActualizadoEn/Por` al modificar) con `IClock` y el usuario actual.
3. Por cada entrada arma un `Auditoria` con `accion` `CREAR`/`ACTUALIZAR`/`ELIMINAR`, `entidad_tipo` = nombre de la tabla, `entidad_id` = PK, y `datos_antes`/`datos_despues` en `jsonb` con **solo las columnas cambiadas** (todas en `CREAR`/`ELIMINAR`), por nombre de columna. Omite los campos de `ReglasAuditoria.CamposIgnorados` (`creado_*`, `actualizado_*`, `version`, `ultimo_acceso`, `intentos_fallidos`, `bloqueado_hasta`) y reemplaza los de `ReglasAuditoria.CamposSensibles` (`password_hash`, cualquier `*_hash`, `secret_hash`) por el marcador `"***"`. Si tras omitir no queda ningún campo cambiado, no registra nada (por ejemplo, el login correcto que solo actualiza `ultimo_acceso`).
4. Agrega esas filas al mismo contexto, de modo que el `SaveChanges` en curso las inserta **en la misma transacción** (la implícita de EF o la explícita del handler). Si la operación falla, nada se confirma.

Los valores de `Added` con PK generada se conocen porque los IDs son UUID v7 asignados en la aplicación.

*Alternativas:* triggers de PostgreSQL (no conocen al usuario ni la IP sin variables de sesión); auditoría manual en cada handler (se olvida); EF "temporal tables" (no existe en Npgsql).

### D6. Eventos explícitos: `IEventosSeguridad` pasa a la tabla

Se elimina `EventosSeguridadEnLog` y se registra, **scoped**, `EventosSeguridadEnAuditoria(ControlSupportDbContext)`: `Registrar(evento)` solo agrega una fila `Auditoria` con `accion` = el tipo en `SNAKE_CASE`, `entidad_tipo = "usuario"` y `entidad_id` = usuario afectado (si se conoce), y en `datos_despues` el correo, el actor, el user agent y los datos propios del evento (por ejemplo `sesiones_revocadas`). La fila se guarda con el `SaveChanges` del handler, en su transacción. Se agrega `TipoEventoSeguridad.LoginExitoso` y `ContextoCambiado`, y un parámetro opcional `EmpresaId` y `Datos`.

Cambios en los handlers de `Features/Autenticacion/` para que el evento llegue a confirmarse:
- `IniciarSesion`: los caminos "correo desconocido" y "cuenta bloqueada" ahora hacen `SaveChangesAsync` + `CommitAsync` antes de responder 401; el login correcto registra `LoginExitoso` con la empresa del contexto.
- `RevocarSesionesUsuario`: transacción explícita que envuelve el `ExecuteUpdateAsync` (devuelve la cantidad) y el `SaveChangesAsync` del evento con `sesiones_revocadas = n` y la empresa del actor. Es el patrón para toda operación masiva (requisito "Eventos explícitos de las operaciones masivas").
- `CambiarContexto`: registra `ContextoCambiado` con antes/después (empresa y sede).
- `RenovarSesion`, `CerrarSesion`, `RestablecerContrasena`: verificar que el evento quede antes del `SaveChanges` existente; la empresa es la de la sesión (`refresh_token.empresa_id`) cuando existe.

Empresa de cada evento: `LoginFallido`, `CuentaBloqueada` y `ContrasenaRestablecida` → sin empresa (no hay contexto); el resto → la empresa de la sesión o del actor.

### D7. Origen, IP y usuario de cada registro

`Common/Auditoria/OrigenAuditoria.cs`: un servicio scoped que resuelve `usuario_id` (claim `sub` o null), `ip` (`Connection.RemoteIpAddress`, ya corregida por los forwarded headers de confianza configurados en F0-1) y `origen`: `SISTEMA` si `ContextoEmpresa.EsSistema` o no hay `HttpContext`, `WEB` en cualquier otra petición HTTP. El `CHECK` de `origen` admite por ahora `WEB` y `SISTEMA`; F4-4, V2 y F5-1 lo amplían (`SINCRONIZACION`, `MOVIL`, `API_TERCERO`). `fecha_hora` = `IClock.UtcNow`, la misma para todas las filas de un `SaveChanges`.

### D8. Tabla `auditoria` inmutable (migración `Auditoria`)

Según MODELO_DATOS §8:

| Columna | Tipo | Notas |
| :--- | :--- | :--- |
| `id` | uuid PK | UUID v7 |
| `empresa_id` | uuid null | FK a `empresa`; null en eventos sin contexto |
| `usuario_id` | uuid null | FK a `usuario`; null si es anónimo o sistema |
| `accion` | text | `CHECK` en `CREAR, ACTUALIZAR, ELIMINAR, LOGIN_EXITOSO, LOGIN_FALLIDO, CUENTA_BLOQUEADA, REUTILIZACION_REFRESH_TOKEN, SESION_CERRADA, SESIONES_REVOCADAS, CONTRASENA_RESTABLECIDA, CONTEXTO_CAMBIADO` |
| `entidad_tipo` | varchar(100) | nombre de tabla |
| `entidad_id` | uuid null | |
| `datos_antes`, `datos_despues` | jsonb null | |
| `ip` | varchar(45) null | |
| `origen` | text | `CHECK` en `WEB, SISTEMA` |
| `fecha_hora` | timestamptz | |

- Índices: `(empresa_id, fecha_hora DESC)`, `(usuario_id, fecha_hora DESC)`, `(entidad_tipo, entidad_id)`, `(accion)`.
- Función `impedir_modificacion()` + trigger `BEFORE UPDATE OR DELETE` que lanza excepción, y trigger `BEFORE TRUNCATE` equivalente (la misma función servirá para `kardex_movimiento` y `acta`). Además `REVOKE UPDATE, DELETE, TRUNCATE ON auditoria FROM controlsupport_app` en la migración (que corre con el dueño). Doble barrera: privilegio y trigger.
- `Down`: elimina trigger, función y tabla.

### D9. Consulta de la auditoría (`Features/Auditoria/`)

**Endpoints** (permiso `AUDITORIA_LEER`, tag `Auditoria`):

| Método y ruta | Request | Response | Errores |
| :--- | :--- | :--- | :--- |
| `GET /api/v1/auditoria` | query: `pagina`, `tamano`, `orden` (`fecha_desc` por defecto, `fecha_asc`), `desde`, `hasta` (ISO 8601 UTC; `desde` inclusivo, `hasta` exclusivo), `usuario` (texto en nombre o correo), `accion`, `entidadTipo`, `entidadId` | `PaginaResponse<AuditoriaItem>`: `id`, `fechaHora`, `usuarioId`, `usuarioNombre`, `usuarioEmail` (o el correo del evento si no hay usuario), `accion`, `entidadTipo`, `entidadId`, `ip`, `origen` | 400 `VALIDACION_FALLIDA` (acción fuera del `CHECK`, orden fuera de la lista blanca, `desde > hasta`, textos > 100), 401, 403 `ACCESO_DENEGADO` |
| `GET /api/v1/auditoria/{id}` | — | `AuditoriaDetalle`: lo anterior + `datosAntes`, `datosDespues` (objetos JSON), `empresaId` | 401, 403, 404 `RECURSO_NO_ENCONTRADO` |

**Visibilidad** (regla acordada): `empresa_id == contexto` **o** (`empresa_id IS NULL` **y** (`usuario_id IS NULL` **o** existe `usuario_empresa_rol` de ese usuario en la empresa del contexto)). Se escribe en LINQ como una subconsulta `Any(...)` sobre `UsuarioEmpresaRoles`; el detalle aplica la misma condición más el id, así otro registro responde 404.

**SQL injection:** solo LINQ; `usuario` con `EF.Functions.ILike(..., $"%{texto}%")` (se escapan `%` y `_`); orden por `Ordenamientos<T>` (lista blanca de F0-1); `accion` validada contra la lista de valores del `CHECK`. Lectura con `AsNoTracking`.

### D10. Web: permisos, guard, menú y pantalla

- **`AuthStore`:** `permissions = computed(() => new Set(session()?.contexto.permisos ?? []))` y `hasPermission(p)`. Tipo `Permiso` generado desde OpenAPI no es posible (es `string[]`), así que `core/auth/permisos.ts` declara las constantes que usa la web (`PERMISOS.AUDITORIA_LEER`), sin roles: la matriz sigue solo en la API.
- **`permisoGuard(permiso)`** (`canMatch`, en `auth.guards.ts`): si falta el permiso muestra el toast `acceso.denegado` y devuelve `UrlTree` a `/inicio`. Como el cambio de contexto pasa por `/contexto` y vuelve a `returnUrl`, el guard se reevalúa al volver (escenario "Cambio a un contexto sin el permiso"). Reemplaza al `roleGuard` previsto en GUIA_FRONTEND §8.
- **Menú:** `NavigationEntry` gana `permiso?: string`; `MenuLateralComponent` muestra `entries` filtradas con un `computed` sobre `AuthStore.permissions` (reactivo al cambio de contexto). Nueva entrada `{ route: '/auditoria', labelKey: 'layout.nav.auditoria', icon: 'lucideScrollText', permiso: PERMISOS.AUDITORIA_LEER }`.
- **Ruta:** `{ path: 'auditoria', canMatch: [permisoGuard(PERMISOS.AUDITORIA_LEER)], loadChildren: AUDITORIA_ROUTES }`.
- **Feature `features/auditoria/`:** `auditoria.api.ts` (tipos de `api-types.ts`), `auditoria.routes.ts`, `pages/auditoria.page.ts` (filtros + tabla + paginación, estado con signals) y `components/auditoria-detalle.component.ts` (en un `hlm-sheet`: tabla de campo / antes / después; `"***"` se muestra como `auditoria.detalle.sensible`). Filtros: dos `<app-date-input>` (`dd/MM/yyyy`) convertidos a `desde` = 00:00 de Lima del primer día y `hasta` = 00:00 de Lima del día siguiente al último, en ISO UTC con las utilidades de `shared/fechas`; select de acción con las 11 acciones traducidas; texto de usuario; texto de tipo de entidad. Tabla con el pipe `fechaLocal` (`dd/MM/yyyy HH:mm`); en móvil, scroll horizontal dentro de un contenedor (la tabla no se rompe). Errores: los muestra el interceptor de ProblemDetails como toast; los filtros quedan en el estado de la página.
- **spartan:** se genera el componente `table` con `@spartan-ng/cli` en `shared/ui/` (código propio, como en F0-2).
- **i18n (es/en, mismas claves):** `layout.nav.auditoria`; `acceso.denegado`; `auditoria.titulo`, `auditoria.filtros.{desde,hasta,usuario,accion,entidadTipo,aplicar,limpiar,todas}`, `auditoria.columnas.{fecha,usuario,accion,entidad,ip,origen}`, `auditoria.acciones.<ACCION>` (11), `auditoria.origenes.{WEB,SISTEMA}`, `auditoria.vacio`, `auditoria.detalle.{titulo,campo,antes,despues,sensible,sinUsuario}`, `auditoria.paginacion.{anterior,siguiente,resumen}`.

### Permisos por rol de los endpoints de este cambio

| Endpoint | Permiso |
| :--- | :--- |
| `GET /api/v1/auditoria`, `GET /api/v1/auditoria/{id}` | `AUDITORIA_LEER` (A) |
| `POST /api/v1/auth/usuarios/{id}/revocar-sesiones` | `SESIONES_REVOCAR` (A), antes `SoloAdminSistema` |
| Resto de `/auth/*` y `/perfil` | sin cambios (anónimo o solo sesión) |

### Temas transversales

- **Transacción:** auditoría y cambio en la misma transacción (D5, D6). No hay stock ni reservas en este cambio.
- **Aislamiento por `empresa_id`:** D3, D4 y D9.
- **SQL injection:** solo LINQ y `FromSql` interpolado (sin cambios en el login); el trigger y el `REVOKE` van en la migración como SQL fijo sin datos del usuario.
- **Idempotencia:** no aplica (no hay `POST` que mueva stock). El contexto propio del middleware de idempotencia también recibe el interceptor, pero sus entidades están excluidas.
- **Parámetros usados:** ninguno nuevo; `INTENTOS_LOGIN_MAX` sigue en la configuración hasta F0-7.

## Risks / Trade-offs

- [Un handler futuro usa `ExecuteUpdate`/`ExecuteDelete` y su cambio no queda auditado] → regla escrita en ARQUITECTURA §4.4 y en el comentario del interceptor: toda operación masiva registra un evento explícito en la misma transacción; el patrón de `RevocarSesionesUsuario` es la referencia.
- [Olvidar `IPerteneceEmpresa` en una entidad nueva con `empresa_id`] → prueba de integración que recorre el modelo de EF y falla si una entidad con propiedad `EmpresaId` no implementa la interfaz y no está en la lista de excepciones de identidad.
- [`IgnoreQueryFilters` usado de más] → solo con el filtro con nombre y un comentario; revisión con `grep IgnoreQueryFilters` en code review.
- [La tabla `auditoria` crece sin límite] → índices por empresa y fecha; la retención o archivado queda fuera de alcance y se registra como TODO en ARQUITECTURA §8.
- [Un permiso quitado a un rol sigue vigente hasta 15 minutos en tokens ya emitidos] → no: la política se evalúa con los roles del token contra la matriz desplegada; lo que tarda hasta 15 minutos es un **cambio de roles** del usuario (F0-6), igual que en F0-3.
- [Login fallido con correo desconocido ahora escribe en la base] → ya está limitado por la política de rate limiting de autenticación de F0-3.
- [Las pruebas de F0-3 dependen de `EventosSeguridadEnMemoria`] → se migran a leer la tabla `auditoria` con una ayuda de pruebas; se pierde un doble de prueba y se gana probar lo real.

## Migration Plan

1. Migración `Auditoria` (tabla, índices, función y triggers, `REVOKE`). `dotnet ef database update` con el rol de migraciones; en Compose la corre el servicio de migraciones como hasta ahora.
2. Desplegar la API: el `roleGuard`/política `SoloAdminSistema` se reemplaza en el mismo despliegue; los tokens ya emitidos siguen sirviendo (mismos claims).
3. Desplegar la web (necesita `permisos` en la sesión; la API nueva va primero).
4. **Rollback:** revertir la API y la web a la versión anterior; la migración `Down` elimina la tabla (se pierde la auditoría registrada, aceptable en esta fase sin datos productivos).
