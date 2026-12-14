# Design

## Context

- Estado observado del repositorio: `docs/`, `openspec/` (sin specs) y `Angular/ControlSupport/` recién creado con `ng new` (Angular 22.3, builder `@angular/build:application`, Tailwind v4 con `@tailwindcss/postcss`, Prettier con `printWidth: 100` y `singleQuote`, Vitest + jsdom, TypeScript 6.0). En `tsconfig.json` **no** están `strict` ni `strictTemplates`; `app.html` es la plantilla de ejemplo de `ng new`. No existen `NetCore/`, `deploy/`, `.gitignore` raíz ni CI, y el repositorio no tiene remoto.
- Herramientas locales: .NET SDK 10.0.101, Node 26, Docker 28. El desarrollo es en Windows y el CI corre en Linux.
- Motivación y alcance: ver `proposal.md`. Comportamiento exigido: `specs/plataforma-api/spec.md`.
- Restricciones: `CLAUDE.md` (configuración fuera del código, `IClock`, prohibición de `FromSqlRaw`, Vertical Slice sin MediatR ni AutoMapper), `docs/ARQUITECTURA.md` §2–§4.5 y §7, `docs/GUIA_FRONTEND.md` §1, §7 y §9.

## Goals / Non-Goals

**Goals:**
- Dejar las piezas transversales en su forma definitiva, para que los cambios siguientes solo agreguen features: pipeline de errores, versionado, validación, paginación, idempotencia, CORS, rate limiting, opciones validadas, `IClock` y el DbContext con su primera migración.
- Que `dotnet build && dotnet test`, `npm run lint && npm run format:check && npm test` y `docker compose up` funcionen desde un clon limpio.

**Non-Goals:**
- No se crean abstracciones para necesidades futuras que todavía no existen: no hay `Result<T>`, ni `ICurrentUser`, ni interceptor de auditoría, ni global query filter (llegan en F0-3 y F0-4).
- No hay textos visibles en la web y, por lo tanto, todavía no se agrega Transloco (F0-2).

## Decisions

### D1. Estructura del backend
```text
NetCore/
├─ ControlSupport.slnx
├─ global.json                      # SDK 10.0.101, rollForward latestFeature
├─ Directory.Build.props            # net10.0, Nullable, TreatWarningsAsErrors, AnalysisLevel latest-recommended
├─ Directory.Packages.props         # versiones centralizadas (Central Package Management)
├─ .editorconfig                    # reglas de estilo que verifica dotnet format
├─ BannedSymbols.txt                # FromSqlRaw / ExecuteSqlRaw / ExecuteSqlRawAsync
├─ Dockerfile                       # targets: api y migraciones (efbundle)
├─ ControlSupport.Api/
│  ├─ Program.cs
│  ├─ appsettings.json / appsettings.Development.json / appsettings.Example.json
│  ├─ Common/
│  │  ├─ Configuracion/   # clases de opciones y su registro con ValidateOnStart
│  │  ├─ Errores/         # CodigosError, personalización de ProblemDetails, manejador de excepciones
│  │  ├─ Validacion/      # filtro de endpoint que ejecuta FluentValidation
│  │  ├─ Paginacion/      # PaginacionRequest, PaginaResponse<T>, ordenamiento por lista blanca
│  │  ├─ Idempotencia/    # middleware, metadata .ConIdempotencia(), entidad RegistroIdempotencia
│  │  ├─ Tiempo/          # IClock, RelojSistema
│  │  └─ Endpoints/       # IEndpointsAdicionales (ver D8)
│  ├─ Infrastructure/Persistencia/   # ControlSupportDbContext, configuraciones EF, Migrations/
│  └─ Features/Salud/ObtenerSalud/   # Endpoint + Response
├─ ControlSupport.UnitTests/
└─ ControlSupport.IntegrationTests/  # WebApplicationFactory + Testcontainers PostgreSQL 17
```
- `Program.cs` queda legible de arriba abajo: registro de opciones → servicios → pipeline → mapeo explícito de endpoints (`app.MapGroup("/api/v{version:apiVersion}")...`). Para mantenerlo corto se usan métodos de extensión por tema (`AddPlataformaApi`, `UsePlataformaApi`), no un framework de módulos.
- **Central Package Management** para que las tres proyectos usen las mismas versiones. Alternativa descartada: versiones por proyecto (se desincronizan).

### D2. Errores: ProblemDetails con `code`
- `AddProblemDetails(o => o.CustomizeProblemDetails = ...)` agrega `traceId` y, si el `code` no viene definido, lo asigna según el status: 400 → `VALIDACION_FALLIDA`, 404 → `RECURSO_NO_ENCONTRADO`, 429 → `LIMITE_PETICIONES_EXCEDIDO`, 500 → `ERROR_INTERNO`.
- `UseExceptionHandler()` con un `IExceptionHandler` propio: `BadHttpRequestException` (JSON mal formado, binding) → 400 `VALIDACION_FALLIDA`; cualquier otra → 500 `ERROR_INTERNO`, se registra completa en el log y **no** se envía el detalle.
- `UseStatusCodePages()` para que los 404 de rutas inexistentes también salgan como ProblemDetails.
- Los códigos viven como constantes en `Common/Errores/CodigosError.cs`: `VALIDACION_FALLIDA`, `RECURSO_NO_ENCONTRADO`, `ERROR_INTERNO`, `LIMITE_PETICIONES_EXCEDIDO`, `VERSION_API_NO_SOPORTADA`, `CLAVE_IDEMPOTENCIA_REUTILIZADA`, `OPERACION_EN_PROCESO`.

### D3. Versionado
- `Asp.Versioning.Http` con lector por segmento de URL; `ApiVersionSet` con la versión 1.0; `UnsupportedApiVersionStatusCode = 400`. El ProblemDetails que genera la librería pasa por `CustomizeProblemDetails`, que le asigna `VERSION_API_NO_SOPORTADA` cuando el `type` corresponde a una versión no soportada. Si en .NET 10 la librería no emite un ProblemDetails para el segmento inexistente, se cubre con la prueba de integración y se ajusta en el manejador de status codes.

### D4. OpenAPI y Scalar
- `Microsoft.AspNetCore.OpenApi` (`AddOpenApi("v1")`, documento en `/openapi/v1.json`) integrado con el API Explorer de Asp.Versioning. Scalar en `/scalar`, activado por `Documentacion:HabilitarInterfaz` (true en Development; en producción lo decide el despliegue). El documento JSON se publica siempre, porque es el contrato de la app móvil y de los terceros.
- El health check se implementa como **endpoint de Minimal API** (`Features/Salud/ObtenerSalud`) que llama a `HealthCheckService`, no con `MapHealthChecks`, para que aparezca en OpenAPI con un esquema tipado (`{ estado, dependencias: { baseDatos } }`). Exento de rate limiting.

### D5. Validación
- FluentValidation con un filtro de endpoint genérico (`.ConValidacion<TRequest>()`) que ejecuta el validador registrado y devuelve `ValidationProblem` (400, `VALIDACION_FALLIDA`, `errors` por campo). Alternativa descartada: la validación integrada de .NET 10 (`AddValidation`, con DataAnnotations), porque el stack fijó FluentValidation y las reglas de negocio posteriores (dependientes de la base de datos) son más claras en un validador.

### D6. Paginación y ordenamiento por lista blanca
- `PaginacionRequest(int? Pagina, int? Tamano, string? Orden)` enlazado con `[AsParameters]`, y `PaginaResponse<T>(IReadOnlyList<T> Items, int Total, int Pagina, int Tamano)`.
- Cada endpoint de listado declara su lista blanca como `IReadOnlyDictionary<string, Func<IQueryable<T>, IOrderedQueryable<T>>>`; un método de extensión `PaginarAsync(query, request, ordenamientos, opciones)` aplica el orden elegido (o el primero por defecto), `Skip/Take` y `CountAsync`. El texto de `orden` solo se usa como clave del diccionario, nunca dentro de la consulta.
- Opciones `Paginacion:TamanoPorDefecto` (20) y `Paginacion:TamanoMaximo` (100), validadas al arrancar.

### D7. Idempotencia
Se implementa con un **middleware** que se activa solo en los endpoints con la metadata `.ConIdempotencia()`. Un filtro de endpoint no sirve: no tiene el cuerpo original para calcular el hash ni la respuesta ya serializada para conservarla.

```mermaid
sequenceDiagram
    participant C as Consumidor
    participant M as Middleware de idempotencia
    participant DB as PostgreSQL
    participant H as Endpoint
    C->>M: POST (Idempotency-Key K)
    M->>DB: INSERT registro (ámbito, método, ruta, K, hash) EN_PROCESO
    alt clave nueva o vencida
        M->>H: ejecutar
        H-->>M: respuesta
        alt 2xx
            M->>DB: UPDATE COMPLETADA con status, content-type y cuerpo
        else error
            M->>DB: DELETE registro (se puede reintentar)
        end
        M-->>C: respuesta
    else violación de unique
        M->>DB: leer registro existente
        alt EN_PROCESO
            M-->>C: 409 OPERACION_EN_PROCESO
        else COMPLETADA y hash distinto
            M-->>C: 422 CLAVE_IDEMPOTENCIA_REUTILIZADA
        else COMPLETADA y mismo hash
            M-->>C: respuesta guardada + Idempotent-Replayed: true
        end
    end
```
- **Tabla `idempotencia_registro`** (global, sin `empresa_id`: el aislamiento lo da `ambito`):
  `id uuid` (UUID v7), `ambito text` (`"anonimo"` hasta F0-3; luego `usuario:<sub>` o `cliente:<client_id>`), `metodo text`, `ruta text`, `clave varchar(100)`, `hash_peticion char(64)` (SHA-256 del cuerpo), `estado text CHECK IN ('EN_PROCESO','COMPLETADA')`, `codigo_estado int null`, `tipo_contenido text null`, `cuerpo_respuesta bytea null`, `creado_en timestamptz`, `expira_en timestamptz`. `UNIQUE (ambito, metodo, ruta, clave)` e índice sobre `expira_en`.
- La concurrencia la resuelve el índice único: el segundo `INSERT` falla con `23505` y el middleware lee el registro. Una clave vencida se borra (`ExecuteDeleteAsync` con `expira_en < ahora`) antes de insertar. No se usa SQL manual.
- Retención `Idempotencia:RetencionHoras` (24) en `appsettings`: es un plazo **técnico**, no un parámetro de negocio de la tabla `parametro`. La limpieza masiva de registros vencidos queda para cuando exista Hangfire; mientras tanto se limpian bajo demanda.
- La clave sin header es opcional en V1 (la web no la necesita; la sincronización sin conexión de F4-4 sí la enviará). Validación del header: 1–100 caracteres ASCII imprimibles.
- **Transacción:** el registro se guarda en su propia transacción, separada de la operación de negocio. Ver Riesgos.

### D8. Endpoints de prueba para los contratos
La paginación y la idempotencia se prueban con endpoints que solo existen en `ControlSupport.IntegrationTests`. `Program.cs` mapea, además de las features, las implementaciones de `IEndpointsAdicionales` registradas en DI (`void Mapear(RouteGroupBuilder v1)`). En producción no se registra ninguna; las pruebas registran una con `ConfigureTestServices`. Alternativas descartadas: un entorno `Testing` que mapee endpoints dentro del código de producción (deja código de prueba en el binario), o un `IStartupFilter` (se ejecuta antes del routing y rompe el orden del pipeline).

### D9. CORS, rate limiting y HTTPS
- **CORS:** política única con `Cors:OrigenesPermitidos` (`http://localhost:4200` en Development), `AllowCredentials`, y métodos y headers acotados (incluye `Idempotency-Key`). La validación al arrancar rechaza una lista vacía fuera de Development.
- **Rate limiting:** `AddRateLimiter` con un limitador global de ventana fija particionado por `RemoteIpAddress` (después de `UseForwardedHeaders`); `RateLimiting:General:LimitePeticiones` (por ejemplo 300) y `RateLimiting:General:VentanaSegundos` (60). `OnRejected` escribe el ProblemDetails 429 y `Retry-After`. Las políticas más estrictas para `/auth/*` y para terceros se agregan en F0-3 y F5-1.
- **HTTPS:** el TLS termina en el reverse proxy (`ARQUITECTURA §7`). La API usa `UseForwardedHeaders` con `ProxyConfiable:Redes` (CIDR de la red de Docker) y `UseHsts()` fuera de Development. No se usa `UseHttpsRedirection` en el contenedor, porque el proxy ya redirige.

### D10. Configuración del backend
- Secciones enlazadas con `AddOptions<T>().BindConfiguration(...).ValidateDataAnnotations().Validate(...).ValidateOnStart()`: `ConnectionStrings` (`Default` obligatoria), `Cors`, `RateLimiting`, `Paginacion`, `Idempotencia`, `Documentacion`, `ProxyConfiable`.
- Orden de fuentes: `appsettings.json` → `appsettings.{Env}.json` → `appsettings.{Env}.local.json` (opcional e ignorado por git, para las contraseñas del contenedor local) → variables de entorno (`ConnectionStrings__Default`). `appsettings.Example.json` documenta todas las claves.
- `launchSettings.json` fija `http://localhost:5043` (perfil `http`).
- **Serilog** con salida a consola (JSON compacto fuera de Development) leída de la sección `Serilog` y `UseSerilogRequestLogging()`.
- **`IClock`** (`UtcNow : DateTimeOffset`) con su implementación `RelojSistema`; se usa en la idempotencia para `creado_en` y `expira_en`.

### D11. Base de datos y migraciones
- `ControlSupportDbContext` con Npgsql y `EFCore.NamingConventions` (`UseSnakeCaseNamingConvention`). Primera migración: `Inicial` (solo `idempotencia_registro`).
- **Dos roles** (`ARQUITECTURA §4.3`, punto 5), creados por `deploy/db/init/01-roles.sh` con contraseñas que vienen de variables de entorno: `controlsupport_migraciones` (dueño del esquema; ejecuta DDL) y `controlsupport_app` (solo `SELECT/INSERT/UPDATE/DELETE` mediante `ALTER DEFAULT PRIVILEGES`). La API usa `controlsupport_app`.
- Las migraciones se aplican con un **bundle de EF** (`dotnet ef migrations bundle`) en el servicio `migraciones` de Compose, con la cadena del rol de migraciones. En desarrollo: `dotnet ef database update --connection "<cadena de migraciones>"`. Alternativa descartada: migrar al arrancar la API, porque exige que la API tenga permisos de DDL.

### D12. Prohibición de SQL crudo
`Microsoft.CodeAnalysis.BannedApiAnalyzers` con `BannedSymbols.txt` (las sobrecargas de `RelationalQueryableExtensions.FromSqlRaw` y de `RelationalDatabaseFacadeExtensions.ExecuteSqlRaw`/`ExecuteSqlRawAsync`) y `RS0030` como error. Falla la compilación local, en el IDE y en el CI. Alternativa descartada: un `grep` en el CI, porque solo falla en el servidor, no detecta llamadas con alias o `using static` y se puede saltar sin querer. Las migraciones generadas por EF no usan esos métodos.

### D13. Frontend
- `tsconfig.json`: `"strict": true` y `angularCompilerOptions.strictTemplates: true`.
- ESLint con `ng add angular-eslint` (configuración plana `eslint.config.js`): `angular-eslint` recomendado + plantillas + accesibilidad, `typescript-eslint` `strict`, `@typescript-eslint/no-explicit-any: error` y `eslint-config-prettier` al final.
- Prettier: se agrega `prettier-plugin-tailwindcss` con `tailwindStylesheet: "./src/styles.css"` (lo exige Tailwind v4) y un `.prettierignore` (`dist`, `.angular`, `coverage`, `src/app/core/api/api-types.ts`).
- Scripts: `lint` (`ng lint`), `format` (`prettier --write .`), `format:check` (`prettier --check .`), `test` se mantiene (`ng test`; en CI con `--watch=false`), `api:types` (`openapi-typescript http://localhost:5043/openapi/v1.json -o src/app/core/api/api-types.ts`; la URL es de una herramienta de desarrollo, no de la aplicación).
- `public/config/config.json` con el esquema de `ARQUITECTURA §4.5`. `core/config/app-config.service.ts`: `AppConfigService` con `load(): Promise<void>` (usa `fetch` y no `HttpClient`, para no pasar por los interceptores de F0-2/F0-3), valida que estén todas las claves obligatorias y expone la configuración como signal de solo lectura y como getter tipado que falla si se lee antes de cargar. Se registra con `provideAppInitializer(() => inject(AppConfigService).load())`, más `provideHttpClient(withFetch())`.
- `app.html` queda solo con `<router-outlet />`; se borra la plantilla de ejemplo y `app.spec.ts` prueba que el componente se crea.
- **Claves i18n nuevas:** ninguna (no hay texto visible). **Pantallas y rutas:** ninguna nueva. **Permisos por rol:** no aplica; los endpoints de este cambio son anónimos.

### D14. Despliegue (`deploy/`)
- `docker-compose.yml` con `db` (postgres:17, volumen, healthcheck `pg_isready`, scripts de `deploy/db/init/`), `migraciones` (bundle, `restart: "no"`), `api` (`depends_on` db sano y migraciones `service_completed_successfully`; healthcheck contra `/api/v1/health`) y `web` (Nginx con la SPA compilada).
- `Angular/ControlSupport/Dockerfile` multi-stage (node → nginx). `deploy/nginx.conf`: fallback de la SPA a `index.html`, `config.json` con `Cache-Control: no-store` y proxy de `/api/` a `api:8080`. `deploy/web/config.json` con `apiBaseUrl: "/api/"`, montado sobre el de la imagen.
- `deploy/.env.example` con puertos y contraseñas; `.env` está ignorado. El TLS del proxy queda como `TODO(S-09)`.

### D15. CI (GitHub Actions)
`.github/workflows/ci.yml` en push y pull request, con dos jobs en `ubuntu-latest`:
- **backend** (`working-directory: NetCore`): `setup-dotnet` desde `global.json` → `dotnet restore` → `dotnet build --no-restore` (incluye el analizador de SQL crudo) → `dotnet format --verify-no-changes --no-restore` → `dotnet test --no-build` (Testcontainers usa el Docker del runner).
- **frontend** (`working-directory: Angular/ControlSupport`): `setup-node` con caché de npm → `npm ci` → `npm run lint` → `npm run format:check` → `npm test -- --watch=false` → `npm run build`.
Los pasos son los mismos comandos que se corren en local, así se pueden llevar a otra plataforma si D-06 cambia. Decisión registrada en `ARQUITECTURA.md` §8 como `D-06: GitHub Actions — TODO: confirmar el repositorio remoto`.

### Aislamiento, auditoría, stock e inyección SQL
- **Transacción y bloqueo de stock:** no aplica (no se mueve stock).
- **Aislamiento por `empresa_id`:** no aplica todavía; la única tabla es técnica y se aísla por `ambito`. El global query filter llega en F0-4.
- **Auditoría:** no aplica (no hay acciones de usuario); llega en F0-4.
- **SQL injection:** solo LINQ; `BannedApiAnalyzers` (D12); `orden` por lista blanca (D6); usuario de base de datos de mínimo privilegio (D11).
- **Idempotencia:** D7.

## Risks / Trade-offs

- [El registro de idempotencia va en una transacción distinta de la operación] → si el proceso cae después de confirmar la operación y antes de marcar el registro como `COMPLETADA`, la clave queda `EN_PROCESO` hasta vencer y los reintentos reciben 409: **no** se duplica la operación (se falla del lado seguro). En F1-3, el primer `POST` que mueve stock evaluará guardar el registro dentro de la transacción de `ServicioStock`.
- [Ámbito `anonimo` compartido mientras no hay autenticación] → dos consumidores anónimos con la misma clave colisionan. No hay endpoints idempotentes reales hasta F1-3, que ya tendrá identidad (F0-3).
- [Rate limiting por IP detrás de un proxy] → todas las peticiones parecerían venir del proxy si `ProxyConfiable` está mal configurado. Mitigación: prueba de integración con `X-Forwarded-For` y documentación en `appsettings.Example.json`.
- [Comportamiento de Asp.Versioning y de la integración con OpenAPI en .NET 10] → si hay diferencias con lo esperado, las pruebas de integración de versión no soportada y del documento OpenAPI las detectan antes de cerrar el cambio.
- [Testcontainers en Windows exige Docker Desktop en marcha] → documentado en la sección de comandos de `CLAUDE.md`.
- [`strict` y `strictTemplates` sobre código existente] → el código es solo el de `ng new`, así que el impacto es mínimo.

## Migration Plan

Proyecto nuevo: no hay datos que migrar. Orden de despliegue: `db` → `migraciones` (bundle `Inicial`) → `api` → `web`. Para revertir se elimina el stack de Compose; la migración `Inicial` tiene un `Down` que borra la tabla.

## Open Questions

- Repositorio remoto definitivo (D-06): si no es GitHub, solo cambia el archivo de workflow, no los comandos.
- Certificado TLS y SO del servidor (S-09, D-01): afecta solo la configuración del proxy en `deploy/`.
