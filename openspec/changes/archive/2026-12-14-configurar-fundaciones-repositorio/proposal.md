# Proposal

## Why

El repositorio solo tiene la documentación y un frontend recién creado con `ng new`: todavía no hay backend, despliegue ni integración continua, y ningún cambio funcional del backlog se puede construir ni verificar sin esa base. Este cambio implementa la entrada **F0-1 `configurar-fundaciones-repositorio`** de `docs/openspec/BACKLOG_CAMBIOS.md`, que deja un monorepo que compila, se prueba y se despliega, y fija las convenciones transversales de la API que usarán la web, los terceros y la app móvil de la V2.

Fuentes: **RNF-13** (configuración fuera del código), **RNF-14** (seguridad de la API: SQL parametrizado, validación, rate limiting, CORS con lista blanca, HTTPS), **RNF-15** (OpenAPI 3.1 versionada con ProblemDetails y códigos estables); `docs/ARQUITECTURA.md` §2, §3, §4.2, §4.3, §4.5 y §7; `docs/DIAGRAMAS.md` §1 (arquitectura de contexto). Esta entrada no tiene historias de usuario (HU) asociadas.

## What Changes

- **Backend nuevo en `NetCore/`:** solución `ControlSupport.slnx` con `ControlSupport.Api`, `ControlSupport.UnitTests` y `ControlSupport.IntegrationTests`. La API arranca en `http://localhost:5043` y expone:
  - `GET /api/v1/health`, con el estado de la API y de la base de datos;
  - el documento OpenAPI 3.1 de la v1 y la interfaz de Scalar;
  - errores en formato ProblemDetails con un `code` estable (validación, recurso no encontrado, error interno, límite de peticiones, versión no soportada);
  - versionado por URL (`/api/v1`), CORS con lista blanca de orígenes, rate limiting y HSTS fuera de Development;
  - configuración enlazada a opciones tipadas y validada al arrancar: si falta un valor obligatorio, la API no arranca;
  - **contrato de paginación** (`pagina`, `tamano`, `orden` con lista blanca; respuesta `{ items, total, pagina, tamano }`) y **contrato de `Idempotency-Key`** para los `POST` que se marquen como idempotentes, con su tabla de registro y su primera migración. Por decisión del usuario, en este cambio se implementan solo como contrato: ningún endpoint de negocio los usa todavía y se prueban con endpoints que existen únicamente en las pruebas de integración.
  - Calidad: `.editorconfig`, analizadores de .NET con las advertencias tratadas como errores, y un analizador de APIs prohibidas que hace fallar la compilación si aparece `FromSqlRaw` o `ExecuteSqlRaw`.
- **Frontend existente en `Angular/ControlSupport/` (no se recrea):** `"strict": true` en `tsconfig.json`; ESLint (`angular-eslint` + `eslint-config-prettier`) y `prettier-plugin-tailwindcss`; scripts `lint`, `format`, `format:check` y `api:types`; `public/config/config.json` y un `AppConfigService` tipado que se carga antes del arranque. La página de ejemplo de `ng new` se reemplaza por una página en blanco.
- **Raíz del repositorio:** `.gitignore` raíz (`bin/`, `obj/`, `appsettings.*.local.json`, `.env`); `deploy/` con Docker Compose (servicios `db`, `migraciones`, `api` y `web`), `nginx.conf` y `.env.example`; un workflow de GitHub Actions que corre build, formato, lint y pruebas de ambas aplicaciones.
- **Documentación:** se registra la decisión D-06 (GitHub Actions, con TODO hasta confirmar el repositorio remoto), la tabla de idempotencia en `MODELO_DATOS.md` y los comandos verificados en `CLAUDE.md`.

## Capabilities

### New Capabilities
- `plataforma-api`: convenciones transversales de la API y de la configuración: versionado `/api/v1`, documento OpenAPI, ProblemDetails con `code`, paginación, `Idempotency-Key`, CORS, rate limiting, HTTPS, health check, configuración externa validada al arrancar (backend) y en tiempo de ejecución (web), y la verificación automática de calidad que impide integrar SQL crudo.

### Modified Capabilities
_Ninguna_: `openspec/specs/` está vacío.

## Fuera de alcance

- **Autenticación y autorización** (login, JWT, refresh token, guards, políticas por rol): F0-3 y F0-4. Mientras tanto, todos los endpoints de este cambio son anónimos, y el ámbito de una `Idempotency-Key` es el consumidor anónimo hasta que exista identidad.
- **Entidades de negocio** (empresas, usuarios, catálogo, stock, etc.) y cualquier endpoint de negocio: F0-5 en adelante. El único esquema que se crea es la tabla de registro de idempotencia.
- **Interfaz** más allá de una página en blanco: layout, tokens de diseño, tema claro/oscuro, Transloco, toasts, spartan/ui y el interceptor de errores llegan en F0-2.
- **Auditoría, global query filter por empresa, outbox de correos y Hangfire**: F0-4 y F2-8.
- **Sincronización sin conexión** (que consumirá la idempotencia): F4-4.
- **Clientes de API de terceros** con *client credentials* y su rate limiting específico: F5-1.
- **TLS real en el servidor:** el certificado y el SO dependen de S-09/D-01; Compose queda preparado para el reverse proxy, pero el certificado se marca como TODO.

## Impact

- **Código nuevo:** `NetCore/` completo, `deploy/`, `.github/workflows/ci.yml`, `.gitignore` raíz.
- **Código modificado:** `Angular/ControlSupport/` (`tsconfig.json`, `package.json`, configuración de ESLint y Prettier, `app.config.ts`, `app.html`, `app.spec.ts`, `public/config/`, `src/app/core/config/`).
- **APIs nuevas:** `GET /api/v1/health`, `GET /openapi/v1.json`, `/scalar`.
- **Base de datos:** primera migración (`Inicial`) con la tabla de registro de idempotencia; un rol de mínimo privilegio para la aplicación y otro para las migraciones.
- **Dependencias nuevas (backend):** Npgsql EF Core, Asp.Versioning, Scalar, FluentValidation, Serilog, analizador de APIs prohibidas, xUnit, Testcontainers, NSubstitute, Shouldly. **(frontend):** angular-eslint, eslint-config-prettier, prettier-plugin-tailwindcss, openapi-typescript.
- **Documentos:** `docs/ARQUITECTURA.md` §8 (D-06), `docs/MODELO_DATOS.md`, `CLAUDE.md` (comandos).
