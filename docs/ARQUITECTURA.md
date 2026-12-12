# Arquitectura de la Solución — v2.1

| Versión | Cambios |
| :--- | :--- |
| 2.0 | Versión inicial: monolito modular, Vertical Slice, PWA. |
| 2.1 | **API-first** para la web, la app móvil y terceros. **JWT Bearer** con refresh token. Frontend con Angular 22 + Vite + Tailwind + spartan/ui (shadcn para Angular). i18n en tiempo de ejecución, modo oscuro, configuración en tiempo de ejecución y reglas contra SQL injection. Se retira Angular Material. |

## 1. Visión general
El backend es una **API REST independiente** (.NET 10), diseñada para varios consumidores: la aplicación web Angular, la app móvil y sistemas de terceros. Por dentro es un **monolito modular** organizado con **Vertical Slice Architecture**. El frontend web es una **SPA con renderizado en el cliente (CSR)** que solo habla con la API.

```text
 [Web Angular 22 (CSR, PWA)]   [App móvil]   [Sistemas de terceros]
            │ JWT Bearer           │ JWT Bearer        │ JWT (client credentials)
            └──────────────┬───────┴───────────────────┘
                           ▼ HTTPS  /api/v1/...
              [Reverse proxy: Nginx o IIS]
                           ▼
        [ASP.NET Core 10 — Minimal APIs, Vertical Slices]
          ├─ Features/*   (casos de uso)
          ├─ Auth         (emisión de JWT y refresh tokens)
          ├─ OpenAPI 3.1 + Scalar (documentación de la API)
          ├─ Jobs (Hangfire): vencimientos, alertas, correos, reportes
          └─ Outbox de correos ──► SMTP corporativo
                           ▼
          [PostgreSQL 17]      [Almacén de archivos en el servidor]
```

## 2. Stack
### 2.1 Backend
| Tema | Elección | Nota |
| :--- | :--- | :--- |
| Plataforma | **.NET 10 (LTS)**, ASP.NET Core Minimal APIs, C# 14 | Soporte hasta noviembre de 2028 |
| ORM | EF Core 10 + Npgsql | Consultas con LINQ (parametrizadas) |
| Autenticación | `Microsoft.AspNetCore.Authentication.JwtBearer` | §4.1 |
| Validación | FluentValidation | |
| Mediator / mapeo | Handlers propios y mapeo manual | MediatR y AutoMapper tienen licencia comercial |
| Documentación de la API | `Microsoft.AspNetCore.OpenApi` (OpenAPI 3.1) + Scalar | Contrato para la web, la app móvil y terceros |
| Versionado | `Asp.Versioning.Http`: prefijo `/api/v1` | |
| Límite de peticiones | Rate limiting nativo de ASP.NET Core | Más estricto en `/auth/*` y para terceros |
| Jobs | Hangfire + Hangfire.PostgreSql | |
| Correo / PDF / Excel / QR | MailKit / QuestPDF o MigraDoc (D-03) / ClosedXML / QRCoder + ZXing.Net | |
| Contraseñas | Argon2id | |
| Logs | Serilog | |
| Pruebas | xUnit, Testcontainers (PostgreSQL), NSubstitute, Shouldly | |
| Calidad | `.editorconfig` + `dotnet format` + analizadores de .NET (`AnalysisLevel=latest-recommended`) | Equivalente a ESLint/Prettier en C# |

### 2.2 Frontend web
| Tema | Elección | Nota |
| :--- | :--- | :--- |
| Framework | **Angular 22** + TypeScript (modo `strict`) | Componentes standalone y Signals |
| Build | **Angular CLI con el builder `application`** (esbuild + servidor de desarrollo **Vite**) | Es la forma oficial de usar Vite en Angular. **No** se agrega una configuración de Vite aparte ni Analog. |
| Renderizado | **CSR**, sin SSR ni prerender | |
| Estilos | **Tailwind CSS v4** | Tokens del sistema de diseño Airtable (ver `GUIA_FRONTEND.md`) |
| Componentes UI | **spartan/ui** (`@spartan-ng/brain` + estilos *helm* copiados al repositorio) | Es la adaptación de **shadcn/ui** a Angular; shadcn/ui original solo existe para React. Ver §6. |
| Toasts | Sonner de spartan (`hlm-sonner`, basado en `ngx-sonner`) | |
| i18n | **Transloco** (`@jsverse/transloco`) | Cambio de idioma sin recargar. `@angular/localize` exige una compilación por idioma. |
| Fechas | `date-fns` + locale `es` / `en-US` | Entrada y salida con `dd/MM/yyyy` (§4.6) |
| Modo sin conexión | `@angular/pwa` (service worker) + Dexie (IndexedDB) | |
| Formularios | Reactive Forms tipados (o Signal Forms, si ya están estables en v22) | |
| Escaneo | `@zxing/browser` o la API `BarcodeDetector` | |
| Lint y formato | **ESLint (`angular-eslint`) + Prettier** (`prettier-plugin-tailwindcss` para ordenar clases) | |
| Pruebas | **Vitest** + jsdom (runner por defecto de Angular 22, ya configurado) + Playwright (E2E) | |
| Tipos de la API | `openapi-typescript`: genera los tipos TS desde el OpenAPI del backend | Evita que los contratos se desincronicen |

## 3. Estructura del repositorio
Un solo repositorio git en la raíz `ControlnventarioSupport/`, con dos aplicaciones **independientes** (cada una se compila, prueba y despliega por separado):

```text
ControlnventarioSupport/             # raíz del repo: aquí se abre Claude Code
├─ CLAUDE.md
├─ .gitignore                        # raíz (.NET, secretos, docker); cada app conserva el suyo
├─ docs/                             # SRS, modelo, arquitectura, guía frontend, diagramas, DESIGN-airtable.md
│  └─ openspec/                      # BACKLOG_CAMBIOS.md, CAPACIDADES.md
├─ openspec/                         # config.yaml, specs/, changes/ (OpenSpec)
├─ NetCore/                          # backend .NET 10
│  ├─ ControlSupport.slnx
│  ├─ ControlSupport.Api/
│  │  ├─ Program.cs
│  │  ├─ appsettings.json / appsettings.Development.json / appsettings.Example.json
│  │  ├─ Common/               # Result<T>, errores, paginación, ICurrentUser, IClock, auditoría
│  │  ├─ Domain/               # entidades y reglas que protegen invariantes (ServicioStock...)
│  │  ├─ Infrastructure/       # DbContext, configuraciones EF, migraciones, archivos, correo, PDF
│  │  └─ Features/<Modulo>/<CasoDeUso>/   # Endpoint, Request, Handler, Validator, Response
│  ├─ ControlSupport.UnitTests/
│  └─ ControlSupport.IntegrationTests/
├─ Angular/
│  └─ ControlSupport/                # frontend Angular 22 (ya creado con ng new: Tailwind v4, Prettier, Vitest)
│     ├─ public/config/config.json   # configuración en tiempo de ejecución (§4.5)
│     ├─ public/i18n/es.json, en.json
│     ├─ src/styles.css              # Tailwind + tokens de diseño (claro/oscuro)
│     └─ src/app/
│        ├─ core/        # configuración, auth (interceptor JWT, guards), tema, idioma, toasts, offline
│        ├─ shared/ui/   # componentes spartan/helm propios (copiados al repositorio)
│        ├─ shared/      # utilidades de fecha, escáner, firma, pipes
│        └─ features/<modulo>/   # pages, components, <modulo>.api.ts, <modulo>.routes.ts
└─ deploy/ (docker-compose.yml, nginx.conf, backup/)
```

**Estado actual del frontend** (`ng new`, Angular 22.3): tiene Tailwind v4 vía `@tailwindcss/postcss`, Prettier (`printWidth` 100, `singleQuote`), Vitest + jsdom y TypeScript 6.0. **Falta** activar `"strict": true` en `tsconfig.json` y agregar ESLint, `prettier-plugin-tailwindcss`, spartan/ui, Transloco y `config.json` (cambio F0-1 y F0-2).

## 4. Decisiones transversales
### 4.1 Autenticación JWT Bearer
* **Access token:** JWT firmado (HS256 con una clave de al menos 256 bits, o RS256 si los terceros deben validarlo). Dura **15 minutos** (configurable). Claims: `sub`, `email`, `empresa_id` activa, `location_id`, `roles` y `jti`.
* **Refresh token:** valor aleatorio opaco de 256 bits. **En la base de datos solo se guarda su hash.** Dura 7 días, se **rota en cada uso** y, si se reutiliza uno ya rotado, se revoca toda la familia (detección de robo).
  * **Web:** el access token vive **solo en memoria** (un signal) y el refresh token en una **cookie HttpOnly, Secure y SameSite=Strict** restringida a `/api/v1/auth/refresh`. Nunca se usa `localStorage` para los tokens.
  * **App móvil:** recibe el refresh token en el cuerpo de la respuesta y lo guarda en el almacenamiento seguro del sistema operativo (Keychain o Keystore).
* **Terceros:** se registran como `cliente_api` con `client_id`, un secreto guardado como hash y **scopes** (por ejemplo `inventario.lectura`, `incidencias.lectura`). Obtienen un JWT con el flujo *client credentials* (`POST /api/v1/auth/token`) y su acceso se limita a su empresa y sus scopes. **[Pendiente D-07: confirmar quiénes son los terceros]**
* **Cambio de empresa o sede:** `POST /api/v1/auth/contexto` emite un nuevo access token con el contexto elegido.
* **Cierre de sesión:** revoca el refresh token. Opcionalmente, se mantiene una lista de `jti` revocados hasta que expiren.
* **Interceptor del frontend:** agrega el header `Authorization: Bearer`. Ante un 401, hace **un solo** refresh y reintenta; si el refresh falla, cierra la sesión.

### 4.2 Diseño de la API para múltiples consumidores
* Rutas REST en español y en plural: `/api/v1/solicitudes/{id}/aprobar`. Las acciones de estado se exponen como sub-recursos `POST`.
* **Contrato estable:** se generan los DTO a partir de OpenAPI. Un cambio incompatible exige `/api/v2`.
* **Errores:** ProblemDetails (RFC 9457) con un `code` estable (`STOCK_INSUFICIENTE`) para que cada cliente traduzca el mensaje en su idioma.
* **Paginación:** `?pagina=1&tamano=20&orden=fecha_desc`, con la respuesta `{ items, total, pagina, tamano }`.
* **Idempotencia:** los `POST` que mueven stock aceptan el header `Idempotency-Key` (necesario para la app móvil y la sincronización sin conexión).
* **Fechas en la API:** siempre ISO 8601 en UTC (`2026-12-11T14:00:00Z`). El formato `dd/MM/yyyy` es **solo de presentación** en cada cliente.
* **CORS:** lista blanca de orígenes, definida en la configuración.

### 4.3 Seguridad: prevención de SQL injection
1. Todo acceso a datos usa **LINQ de EF Core**, que siempre genera consultas parametrizadas.
2. El SQL manual solo se permite con `FromSql($"...")` o `ExecuteSql($"...")` en su forma interpolada, que EF convierte en parámetros. **Prohibido** usar `FromSqlRaw` o `ExecuteSqlRaw` con concatenación o interpolación de valores del usuario.
3. Los filtros y ordenamientos dinámicos usan una **lista blanca** de columnas (`switch` sobre valores permitidos). Nunca se interpola un nombre de columna recibido.
4. Las búsquedas de texto usan `EF.Functions.ILike(campo, $"%{texto}%")`, que también se parametriza.
5. La base de datos se usa con un **usuario de mínimo privilegio** para la aplicación (sin DDL) y un usuario aparte para las migraciones.
6. Toda entrada se valida con FluentValidation (longitudes, formatos y enums).
7. Hay una revisión automática en CI: un *grep* o analizador que falla el build si aparece `FromSqlRaw` o `ExecuteSqlRaw`.

### 4.4 Otras decisiones (sin cambios desde v2.0)
* **Multiempresa:** `empresa_id` del claim del JWT y global query filter de EF Core.
* **Concurrencia de stock:** `SELECT ... FOR UPDATE` y `CHECK >= 0`. El kardex es inmutable (trigger).
* **Auditoría:** interceptor de `SaveChanges`. **Correo:** patrón outbox. **Archivos:** `IAlmacenArchivos`. **Hora:** UTC con `IClock`.

### 4.5 Configuración centralizada
**Ningún valor de entorno se escribe en el código.**
* **Backend:** `appsettings.json` y `appsettings.{Environment}.json`, más **variables de entorno** para los secretos (`ConnectionStrings__Default`, `Jwt__SigningKey`, `Smtp__Password`). Los secretos no se suben al repositorio; se incluye un `appsettings.Example.json`. Cada sección se enlaza a una clase con `IOptions<T>` validada al arrancar (`ValidateOnStart`).
* **Frontend:** **configuración en tiempo de ejecución** en `public/config/config.json`, cargada antes del arranque con `provideAppInitializer`. Así **la misma compilación** sirve para dev, QA y producción, y en el servidor solo se reemplaza el JSON.

```json
{
  "apiBaseUrl": "http://localhost:5043/api/",
  "apiVersion": "v1",
  "defaultLanguage": "es",
  "supportedLanguages": ["es", "en"],
  "dateFormat": "dd/MM/yyyy",
  "timeZone": "America/Lima",
  "toastDurationMs": 4000,
  "maxUploadSizeMb": 10
}
```
Las piezas del frontend leen estos valores mediante un `AppConfigService` tipado. `environment.ts` se reserva para flags de compilación (por ejemplo, `production`).

### 4.6 Presentación (detalle en `GUIA_FRONTEND.md`)
* **Idiomas:** español por defecto e inglés disponible, con Transloco en tiempo de ejecución. La preferencia se guarda en el perfil del usuario y en `localStorage`.
* **Fechas:** en los inputs se escribe y se muestra `dd/MM/yyyy` (y `dd/MM/yyyy HH:mm` con hora). **[SUPUESTO: también en inglés, porque la operación está en Perú]**
* **Modo oscuro:** sigue al sistema operativo por defecto. El usuario puede elegir Claro, Oscuro o Sistema, y la elección persiste.
* **Mensajes:** todos los avisos al usuario se muestran como toasts (éxito, error, advertencia e información).

## 5. Operación sin conexión (PWA)
Igual que en la v2.0. Se agrega lo siguiente: las operaciones en cola se envían con su `Idempotency-Key`. Si el access token expiró, el interceptor lo renueva antes de sincronizar. Si el refresh token también expiró, se pide iniciar sesión **sin perder la cola local**.

## 6. Nota: shadcn/ui en Angular
shadcn/ui es una librería de **React**, así que no se puede usar directamente en Angular. Su equivalente es **spartan/ui**: sigue la misma filosofía (primitivos accesibles sin estilos y estilos de Tailwind copiados al repositorio, que el equipo controla). Alcanzó la **v1.0 en junio de 2026** y ofrece más de 55 componentes, incluidos Sonner (toasts), Table, Sidebar, Sheet y Date Picker. Riesgo conocido: es relativamente nueva y su CLI de actualización tiene asperezas. Mitigación: los componentes viven en `shared/ui/` como código propio y se actualizan a mano cuando haga falta.

## 7. Despliegue on-premise
Sin cambios: Docker Compose (`web` = Nginx con la SPA y `config.json`; `api`; `db`). El TLS es obligatorio: los refresh tokens viajan en cookies `Secure`, y la PWA y la cámara necesitan HTTPS. En desarrollo local la API corre en `http://localhost:5043`.

## 8. Decisiones pendientes
| ID | Decisión | Recomendación |
| :--- | :--- | :--- |
| D-01 | SO del servidor | Linux con Docker |
| D-03 | Librería PDF | QuestPDF (con licencia) o MigraDoc |
| D-04 | SMTP interno | — |
| D-05 | Impresora de etiquetas | — |
| D-06 | Repositorio y CI | — |
| D-07 | Terceros que consumen la API | ✅ **Decidido:** solo consulta en la V1 (*client credentials* con scopes de lectura). Falta identificar a los terceros concretos. |
| D-08 | App móvil | ✅ **Decidido:** se construye en la **V2**. La tecnología se define al iniciar la V2. En la V1, la API se diseña para soportarla (JWT, OpenAPI, idempotencia) y la PWA cubre el trabajo sin conexión. |
| D-09 | Formato de fecha en inglés | ✅ **Decidido:** `dd/MM/yyyy` en ambos idiomas. |

Diagramas de contexto, autenticación y sincronización: `docs/DIAGRAMAS.md` §1, §11 y §12.
