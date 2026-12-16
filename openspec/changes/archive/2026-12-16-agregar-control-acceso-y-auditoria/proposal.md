# Proposal

## Why

Desde F0-3 la API sabe **quién** llama y en qué empresa y sede, pero todavía no decide **qué** puede hacer: solo la revocación de sesiones exige un rol, ninguna consulta se limita a la empresa del contexto y los eventos de seguridad terminan en el log, sin consulta posible desde la aplicación. Antes de construir la organización, los usuarios y el inventario (F0-5 en adelante), hace falta que todo endpoint nuevo nazca con permisos por rol, aislado por empresa y auditado. Este cambio implementa la entrada **F0-4 `agregar-control-acceso-y-auditoria`** de `docs/openspec/BACKLOG_CAMBIOS.md`.

Fuentes: SRS §2.1 (la empresa como nivel de aislamiento), SRS §3.2 (matriz de roles, sin Aprobador Gerencial), RF-SEG-04 (solo Soporte registra incidencias), RNF-01 (auditoría con usuario, fecha UTC e IP u origen), ARQUITECTURA §4.4 (global query filter por `empresa_id` e interceptor de auditoría), MODELO_DATOS §8 (tabla `auditoria` inmutable) y GUIA_FRONTEND §8 (guard por permiso; ocultar en la interfaz no reemplaza la validación del backend). No hay HU específicas para este cambio; los escenarios salen de los requisitos citados.

## What Changes

- **Matriz de permisos** (backend): cada fila de SRS §3.2 se traduce en permisos con nombre (por ejemplo `INCIDENCIAS_GESTIONAR`, `AJUSTES_APROBAR`), cada uno con los roles que lo tienen. Cada permiso es una política de autorización; un usuario tiene la unión de los permisos de sus roles **en la empresa del contexto activo**. Se agrega el permiso `AUDITORIA_LEER` (solo Admin). La política `SoloAdminSistema` de F0-3 pasa a ser el permiso `SESIONES_REVOCAR`. Los endpoints de negocio que aplican cada permiso llegan con sus cambios; aquí queda la matriz, su prueba y su aplicación a los endpoints existentes.
- **Permisos efectivos para el cliente:** la respuesta de sesión (login, renovación, cambio de contexto) y el perfil incluyen la lista de permisos del contexto activo, calculada por la API a partir de la matriz (una sola fuente de verdad).
- **Aislamiento por empresa:** toda consulta de datos de empresa se limita automáticamente a la empresa del contexto activo. Un recurso de otra empresa pedido por id responde **404** `RECURSO_NO_ENCONTRADO` (no revela que existe); una petición que **nombra explícitamente** otra empresa o un registro de otra empresa (en la ruta o en el cuerpo) responde **403** `ACCESO_DENEGADO`. Sin contexto de empresa no se ve ningún dato de empresa (falla cerrado).
- **Auditoría automática:** toda creación, modificación o eliminación de una entidad auditada queda registrada con el usuario, la empresa, la fecha y hora UTC, la IP, el origen y los datos antes y después, **en la misma transacción** que el cambio. Los campos sensibles (hashes de contraseña o de tokens) nunca se guardan en claro. También se completan solos los campos `creado_en/por` y `actualizado_en/por`.
- **Eventos explícitos de auditoría:** los eventos de seguridad de F0-3 (login fallido, bloqueo, reutilización de refresh token, cierre de sesión, revocación de sesiones, restablecimiento de contraseña) dejan de ir solo al log y se guardan en la auditoría, junto con dos nuevos: login exitoso y cambio de contexto. Las operaciones masivas que no pasan por el seguimiento automático registran su evento de forma explícita.
- **Auditoría inmutable:** la base de datos rechaza la modificación o eliminación de registros de auditoría.
- **Consulta de auditoría (API):** listado paginado con filtros (rango de fechas, usuario, acción, tipo y id de entidad) y detalle con los datos antes y después; solo con `AUDITORIA_LEER`. Muestra los registros de la empresa activa y los eventos sin empresa según la regla acordada: los de un usuario conocido, si ese usuario tiene algún rol en la empresa activa; los de un correo desconocido, siempre.
- **Web:** guard de rutas por permiso (`permisoGuard`, en lugar del `roleGuard` previsto en la guía), menú lateral filtrado por permisos y pantalla **Auditoría** (`/auditoria`) para el Admin con filtros, tabla paginada y panel de detalle, en es/en, claro/oscuro, móvil y escritorio.

## Capabilities

### New Capabilities
- `control-acceso`: matriz RBAC por rol y empresa (sin Aprobador Gerencial), permisos efectivos del contexto, aislamiento entre empresas con 404/403, y control de acceso en la web (guard y menú por permiso).
- `auditoria`: registro inmutable y transaccional de quién, cuándo, desde dónde y qué cambió (automático y por eventos explícitos), y su consulta por el Admin en la API y en la web.

### Modified Capabilities
- Ninguna. La lista `permisos` se agrega a las respuestas de sesión y de perfil de forma compatible (campo nuevo); su comportamiento se especifica en `control-acceso`. Los requisitos de `autenticacion` que piden "registrar el evento de seguridad" siguen igual; `auditoria` define dónde y cómo queda registrado.

## Fuera de alcance

- **Rol Aprobador Gerencial:** en este cambio no tiene ningún permiso (solo los endpoints que exigen únicamente sesión, como el perfil). Sus permisos y la lectura de incidencias por aprobar llegan en **F3-2**.
- **Lectura entre empresas vinculadas** (excepción de visibilidad de RF-ORG-03): **F2-7**.
- Las reglas finas que dependen de los datos de cada módulo y no del rol: "solo las propias" del Solicitante, "solo ítems activos", ajuste del Analista bajo `UMBRAL_AJUSTE_ANALISTA`, etc. Se implementan en el cambio de cada módulo, sobre los permisos definidos aquí.
- Administración de usuarios y roles (F0-6) y CRUD de empresas y sedes (F0-5); en particular, qué empresas ve un Admin en el mantenimiento de empresas lo define F0-5.
- Exportación de la auditoría, política de retención o archivado, y auditoría de las lecturas o de los intentos denegados (403).
- Orígenes `MOVIL`, `SINCRONIZACION` y `API_TERCERO` en la auditoría: los agregan la V2, F4-4 y F5-1. Aquí solo existen `WEB` y `SISTEMA`.
- Outbox de correos y Hangfire (F1-6 / F2-8).

## Impact

- **Base de datos:** migración nueva con la tabla `auditoria` (MODELO_DATOS §8), su trigger de inmutabilidad, `REVOKE UPDATE, DELETE, TRUNCATE` para el rol `controlsupport_app` e índices para los filtros.
- **API:** `Common/Seguridad` (matriz de permisos, políticas, contexto de empresa), `Common/Auditoria` (interceptor de `SaveChanges`, eventos), `ControlSupportDbContext` (global query filter por empresa), `Features/Auditoria/` (listado y detalle), handlers de `Features/Autenticacion/` (persistir eventos en su transacción, `IgnoreQueryFilters` explícito donde se leen sedes de otras empresas) y `SesionResponse`/`PerfilResponse` (campo `permisos`). Endpoints nuevos: `GET /api/v1/auditoria` y `GET /api/v1/auditoria/{id}`.
- **Web:** `core/auth` (permisos en `AuthStore`, `permisoGuard`), `layout/navegacion.ts` (entradas con permiso), `features/auditoria/`, componente `table` de spartan en `shared/ui/`, claves i18n nuevas, `api-types.ts` regenerado.
- **Pruebas:** integración con PostgreSQL real para la matriz aplicada, el aislamiento (404/403, falla cerrado), la auditoría transaccional (rollback sin registro), la inmutabilidad y la consulta con la regla de eventos sin empresa; unitarias para la matriz; Vitest para guard, menú y pantalla.
- **Documentación:** SRS §3.2 (fila "Auditoría"), MODELO_DATOS §8 (valores de `accion` y `origen`), ARQUITECTURA §4.4, GUIA_FRONTEND §8 (`permisoGuard`).
