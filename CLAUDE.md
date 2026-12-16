# CLAUDE.md — Sistema de Inventario y Soporte IT (Depósito de Minerales)

## Contexto
Sistema para que el área de Soporte IT de un depósito de minerales recupere el control de su inventario de insumos y equipos: catálogo, kardex, tomas de inventario, solicitudes, préstamos, asignaciones, incidencias (pérdida, hurto, robo, siniestro, daño, faltante), reparaciones y bajas. Es multiempresa (unas 4 empresas, 4 localidades y 200 usuarios) y se despliega on-premise.

Está compuesto por una **API REST .NET 10** y una **SPA Angular 22** (CSR). La API la consumen la web, los terceros (**solo consulta en la V1**) y, en la **V2**, una app móvil.

## Estructura del repositorio
Raíz del repo (aquí se abre Claude Code): `ControlnventarioSupport/`
- `Angular/ControlSupport/` → frontend Angular 22 (ya creado con `ng new`)
- `NetCore/ControlSupport.Api/` → API .NET 10 (+ `NetCore/ControlSupport.UnitTests/`, `NetCore/ControlSupport.IntegrationTests/`, solución `NetCore/ControlSupport.slnx`)
- `docs/`, `openspec/`, `deploy/`
Detalle en `docs/ARQUITECTURA.md` §3.

## Flujo de trabajo: OpenSpec (obligatorio)
Este proyecto se construye con **OpenSpec** (desarrollo guiado por specs). **No se escribe código fuera de un cambio OpenSpec aprobado.**
1. Se toma la **siguiente entrada** de `docs/openspec/BACKLOG_CAMBIOS.md` (en orden y de una en una).
2. `/openspec-propose <change-id>` genera `proposal.md`, las specs delta, `design.md` y `tasks.md` bajo `openspec/changes/<change-id>/`, aplicando el `context` y las `rules` de `openspec/config.yaml`. **Se detiene ahí y espera la revisión humana.**
3. `openspec validate <change-id> --strict` debe pasar.
4. `/openspec-apply-change <change-id>` implementa **solo** las tareas de `tasks.md`.
5. `/openspec-archive-change <change-id>` incorpora las specs a `openspec/specs/`.

Roles de cada carpeta:
- `docs/` = **requisitos de entrada** (qué se quiere construir).
- `openspec/specs/` = **comportamiento ya implementado** (crece con cada archivo).
- `openspec/changes/` = trabajo en curso.

Los nombres de capability salen **solo** de `docs/openspec/CAPACIDADES.md`.

## Documentación (fuente de verdad — leer antes de implementar)
- `docs/openspec/BACKLOG_CAMBIOS.md`: cambios ordenados por fase, con objetivo, capabilities, fuentes, dependencias y alcance excluido
- `docs/openspec/CAPACIDADES.md`: catálogo cerrado de capabilities y en qué cambio se introduce o modifica cada una
- `docs/SRS.md`: requisitos (`RF-*`, `RNF-*`) y supuestos (§17)
- `docs/MODELO_DATOS.md`: tablas, estados, parámetros e **invariantes que deben tener pruebas**
- `docs/ARQUITECTURA.md`: stack, JWT, diseño de la API, SQL injection, configuración
- `docs/GUIA_FRONTEND.md`: **obligatoria para `Angular/ControlSupport/`** (principios de código, tokens de diseño, modo oscuro, i18n, fechas, toasts)
- `docs/DESIGN-airtable.md`: sistema de diseño base (se aplica con las adaptaciones de la guía de frontend)
- `docs/DIAGRAMAS.md`: diagramas de flujo y de estados en Mermaid (solicitudes, préstamos, devoluciones, incidencias, toma de inventario, reparación y baja, ciclo de vida del equipo, JWT, sincronización y jobs). **Las transiciones de estado implementadas deben coincidir con estos diagramas.** Si el diagrama y el SRS difieren, manda el SRS.
- `docs/HISTORIAS_USUARIO.md`: historias con criterios de aceptación (CA)
- `docs/PLAN_FASES.md`: orden de implementación. **Trabajar una fase a la vez.**

Si un requisito es ambiguo o contradictorio, **preguntar antes de suponer**. Si se toma una decisión nueva, registrarla en el documento correspondiente.

## Stack
- **Backend:** .NET 10 (LTS), ASP.NET Core Minimal APIs, EF Core 10 + Npgsql, autenticación JWT Bearer, FluentValidation, OpenAPI 3.1 + Scalar, Asp.Versioning, Hangfire, MailKit, ClosedXML, QRCoder/ZXing.Net, Serilog
- **Base de datos:** PostgreSQL 17
- **Frontend:** Angular 22 + TypeScript (strict), Angular CLI con el builder `application` (esbuild + Vite), **CSR**, Tailwind CSS v4, **spartan/ui** (shadcn para Angular), Sonner de spartan para toasts, Transloco (es/en), date-fns, `@angular/pwa` + Dexie
- **Calidad:** ESLint (`angular-eslint`) + Prettier en el frontend; `.editorconfig` + `dotnet format` + analizadores en el backend
- **Pruebas:** xUnit + Testcontainers + NSubstitute + Shouldly; en el frontend, Vitest (runner por defecto de Angular 22, ya configurado) + Playwright
- **Despliegue:** Docker Compose (`deploy/`)

## Principios de código (aplican a todo el repositorio)
1. **Simplicidad antes que ingenio.** El código es para que lo lean personas. Preferir código explícito y directo antes que abstracciones prematuras: si una función de 20 líneas es más clara que una de 5 con lógica compleja, usar la de 20. Extraer algo compartido recién cuando se repite por tercera vez.
2. **Nombres descriptivos siempre:** `getUserFullName()`, no `getUFN()`; `ObtenerPrestamosVencidosHandler`, no `PvHandler`.
3. **Composición antes que herencia.** Sin clases base con lógica. En Angular se reutiliza con funciones `inject*()` que devuelven signals (el equivalente de los *hooks*), directivas y `hostDirectives`, nunca con componentes envoltorio (el equivalente de los HOC).
4. **Configuración fuera del código:** nada de URLs, puertos, secretos ni plazos escritos en el código.
   - Backend: `appsettings*.json` y variables de entorno, con `IOptions<T>` + `ValidateOnStart`.
   - Frontend: `public/config/config.json` (en tiempo de ejecución) y `AppConfigService`. La URL de la API en desarrollo es `http://localhost:5043/api/`.
   - Los parámetros de negocio van en la tabla `parametro`.

## Reglas de negocio y de seguridad que nunca se deben romper
1. **Kardex inmutable:** no se hace `UPDATE` ni `DELETE`. Las correcciones se hacen con movimientos inversos.
2. **Ningún saldo puede ser negativo:** `SELECT ... FOR UPDATE` en la transacción y `CHECK >= 0` en la base de datos.
3. Una operación que toca stock, reservas o estados ocupa **una sola transacción**, junto con su auditoría y la inserción en el outbox de correos.
4. **Aislamiento por empresa:** `empresa_id` sale del claim del JWT y se aplica un global query filter.
5. Entre empresas vinculadas **solo se prestan equipos**, nunca insumos.
6. Solo Admin, Jefatura IT y Analista IT pueden **registrar incidencias**.
7. **SQL injection:** solo LINQ de EF Core, o `FromSql($"...")` / `ExecuteSql($"...")` interpolados. **Prohibido** usar `FromSqlRaw` / `ExecuteSqlRaw` con datos del usuario o concatenar SQL. Los ordenamientos y filtros dinámicos usan una lista blanca. El build de CI falla si aparece `FromSqlRaw`.
8. **Tokens:** el access token JWT dura 15 minutos; el refresh token es rotativo y en la base de datos solo se guarda su hash. En la web, el access token vive en memoria y el refresh token en una cookie HttpOnly. **Nunca** se guardan tokens en `localStorage`.
9. **Fechas:** en la API, ISO 8601 en UTC; en la interfaz, `dd/MM/yyyy` (`dd/MM/yyyy HH:mm`) en America/Lima. En el backend se usa `IClock` (nunca `DateTime.Now`).
10. **Ningún texto visible queda fijo en el código:** todo pasa por las claves de Transloco, y `es.json` y `en.json` deben tener las mismas claves.
11. **Mensajes:** los resultados de las acciones se muestran con `ToastService`. La validación se muestra junto al campo. No se usa `alert()` ni `confirm()`.
12. **Colores:** solo tokens (`bg-primary`, `text-muted-foreground`), nunca hexadecimales en los componentes. Todo debe funcionar en los temas claro y oscuro.

## Convenciones
- Lenguaje de dominio en **español** (entidades, tablas, rutas de la API: `/api/v1/solicitudes/{id}/aprobar`). Lo técnico del framework, en inglés.
- Base de datos en `snake_case`; C# en `PascalCase`; TypeScript en `camelCase`; archivos de Angular en `kebab-case`.
- Backend con Vertical Slice: `Features/<Modulo>/<CasoDeUso>/` (Endpoint, Request, Handler, Validator, Response). Sin MediatR, sin AutoMapper y sin repositorios genéricos.
- API: OpenAPI 3.1 + ProblemDetails con un `code` estable; paginación `{ items, total, pagina, tamano }`; `Idempotency-Key` en los POST que mueven stock.
- Frontend: los tipos de la API se generan con `openapi-typescript`; una carpeta por feature con `pages/`, `components/`, `<feature>.api.ts` y `<feature>.routes.ts`.
- IDs: UUID v7. Códigos legibles: `SOL-2026-000123`.

## Comandos
Verificados en F0-1. Requisitos: .NET SDK 10.0.1xx (`NetCore/global.json`), Node 24+ y Docker. **En Windows, Docker Desktop debe estar en marcha**: lo usan Testcontainers (pruebas de integración) y Compose.

```bash
# Una sola vez: variables de Compose (contraseñas de PostgreSQL y de los roles, JWT_CLAVE_FIRMA, WEB_URL_BASE,
# SMTP_* y SEMILLA_* del Admin inicial). deploy/.env está ignorado por git.
cp deploy/.env.example deploy/.env                         # y cambiar las contraseñas y JWT_CLAVE_FIRMA; si el puerto 5432 está ocupado, cambiar DB_PUERTO

# PostgreSQL local (crea los roles controlsupport_migraciones y controlsupport_app al iniciar un volumen vacío)
docker compose -f deploy/docker-compose.yml --env-file deploy/.env up -d db
# Con Mailpit (perfil dev): la API en Development envía a localhost:1025 y los correos se ven en http://localhost:8025
docker compose -f deploy/docker-compose.yml --env-file deploy/.env --profile dev up -d db correo

cd NetCore                                                  # desde la raíz del repo
dotnet build && dotnet test                                # dotnet test usa Microsoft.Testing.Platform (global.json)
dotnet format --verify-no-changes
dotnet ef migrations add <Nombre> -p ControlSupport.Api -o Infrastructure/Persistencia/Migrations
dotnet ef database update -p ControlSupport.Api --connection "Host=localhost;Port=<DB_PUERTO>;Database=controlsupport;Username=controlsupport_migraciones;Password=<MIGRACIONES_DB_PASSWORD>"
dotnet run --project ControlSupport.Api                     # http://localhost:5043 — Scalar en /scalar
# La cadena de conexión local va en ControlSupport.Api/appsettings.Development.local.json (ignorado por git;
# plantilla en appsettings.Example.json) con el rol controlsupport_app, o en la variable ConnectionStrings__Default.
# Ese archivo también lleva Jwt:ClaveFirma (obligatoria, 32+ bytes: openssl rand -base64 48) y, para crear el
# Admin en una base sin usuarios, la sección Semilla (Habilitada=true, Empresa, Sede y Admin).

cd Angular/ControlSupport                                   # desde la raíz del repo
npm ci
npm start                                                   # ng serve (Vite) en http://localhost:4200
npm run lint && npm run format:check && npm test -- --watch=false
npm run format                                              # aplica Prettier (ordena las clases de Tailwind)
npm run i18n:check                                          # es.json y en.json deben tener las mismas claves (también en CI)
npm run api:types                                           # con la API corriendo: regenera src/app/core/api/api-types.ts

# Stack completo (db → migraciones → api → web), como en el servidor; con --profile dev agrega Mailpit (correo)
# El primer arranque crea el Admin con SEMILLA_* de deploy/.env. La cookie de sesión es Secure: fuera de localhost hace falta HTTPS.
docker compose -f deploy/docker-compose.yml --env-file deploy/.env --profile dev up -d --build   # web en http://localhost:<WEB_PUERTO> (8080)
docker compose -f deploy/docker-compose.yml down            # agregar -v borra también los datos
```
El CI (`.github/workflows/ci.yml`) ejecuta los mismos comandos de build, formato, lint y pruebas.

## Definición de terminado (por historia)
- Se cumplen los criterios de aceptación de `docs/HISTORIAS_USUARIO.md`.
- Hay pruebas de integración para todo flujo que mueve stock o cambia estados, y siguen pasando las invariantes de `MODELO_DATOS.md` §10.
- Las pantallas se ven bien en los temas claro y oscuro, en español e inglés, y en móvil y escritorio.
- Lint, formato y pruebas del backend y del frontend terminan sin errores.
- Las acciones relevantes quedan auditadas.

## Decisiones pendientes (no bloquear; usar la recomendación y marcar TODO)
Ver `docs/ARQUITECTURA.md` §8 y `docs/SRS.md` §17.
