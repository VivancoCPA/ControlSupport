# Design

## Context

- Ver `proposal.md` (Why) para la motivación y `specs/interfaz-base/spec.md` para el comportamiento.
- Estado actual de `Angular/ControlSupport/` (después de F0-1): Angular 22.3 zoneless, `App` con solo `<router-outlet />`, `routes` vacío, `provideHttpClient(withFetch())`, `AppConfigService` cargado con `provideAppInitializer` (usa `fetch`, no `HttpClient`), `styles.css` con solo `@import 'tailwindcss'`, `index.html` con `lang="en"`, ESLint estricto (prefijo `app`), Prettier con el plugin de Tailwind, Vitest + jsdom. No hay spartan, Transloco ni date-fns.
- `public/config/config.json` ya trae `defaultLanguage`, `supportedLanguages`, `dateFormat`, `timeZone` y `toastDurationMs`: este cambio los consume y **no agrega claves**.
- La API ya responde ProblemDetails con `code`, `traceId` y, para `VALIDACION_FALLIDA`, `errors` por campo (`NetCore/ControlSupport.Api/Common/Errores/`). Códigos existentes: `VALIDACION_FALLIDA`, `RECURSO_NO_ENCONTRADO`, `ERROR_INTERNO`, `LIMITE_PETICIONES_EXCEDIDO`, `VERSION_API_NO_SOPORTADA`, `CLAVE_IDEMPOTENCIA_REUTILIZADA`, `OPERACION_EN_PROCESO`.
- `deploy/nginx.conf` no define Content-Security-Policy, así que un script en línea en `index.html` se ejecuta sin cambios en el servidor.

## Goals / Non-Goals

**Goals:**
- Dejar piezas reutilizables y pequeñas (servicios con signals, funciones puras de fecha, un interceptor funcional, componentes helm) que las features de F0-3 en adelante usen sin tocarlas.
- Que toda la lógica no visual (tema, idioma, fechas, lectura de ProblemDetails, interceptor, toasts, paridad de i18n) tenga pruebas unitarias con Vitest.

**Non-Goals:**
- Sin cambios en el backend, en el esquema ni en `config.json`.
- No se introduce Playwright en este cambio: la verificación visual (temas, móvil/escritorio, ausencia de destello) es manual con el navegador y queda registrada en las tareas. Las pruebas E2E entrarán con el primer flujo de negocio que las justifique.
- No se usa el componente Sidebar de spartan (ver Decisión 6).

## Decisions

### 1. Estructura de carpetas
```text
src/app/
├─ core/
│  ├─ config/                      # (existe) AppConfigService
│  ├─ tema/tema.service.ts         # ThemeService: preferencia, tema resuelto, matchMedia, localStorage
│  ├─ idioma/idioma.service.ts     # LanguageService: Transloco + localStorage + <html lang>
│  ├─ idioma/transloco-loader.ts   # carga public/i18n/{lang}.json con HttpClient
│  ├─ avisos/toast.service.ts      # ToastService sobre ngx-sonner
│  └─ errores/
│     ├─ problem-details.ts        # tipo ProblemDetails + leerProblemDetails() + erroresPorCampo()
│     └─ errores-api.interceptor.ts# interceptor funcional + HttpContextToken
├─ shared/
│  ├─ fechas/fechas.ts             # funciones puras: parsear, a valor de API, desde valor de API, formatear
│  ├─ fechas/fecha-local.pipe.ts   # pipe fechaLocal
│  ├─ fechas/date-input.component.ts  # <app-date-input> (ControlValueAccessor + Validator)
│  └─ ui/                          # componentes helm de spartan generados (código propio)
├─ layout/
│  ├─ shell.component.ts           # barra superior + menú lateral + <router-outlet>
│  ├─ barra-superior.component.ts
│  ├─ menu-lateral.component.ts    # presentacional: recibe las entradas, emite al navegar
│  └─ navegacion.ts                # lista de entradas { ruta, claveTexto, icono }
└─ features/inicio/
   ├─ inicio.routes.ts
   └─ pages/inicio.page.ts         # bienvenida
public/i18n/es.json, en.json
scripts/verificar-i18n.mjs
```
Alternativa descartada: poner tema e idioma en `shared/`. Van en `core/` porque son singletons de la aplicación (ARQUITECTURA §3).

### 2. Tema sin destello: script en línea + `ThemeService`
- Preferencia `'system' | 'light' | 'dark'` en `localStorage['inv.theme']`. El script en línea en el `<head>` de `index.html` (antes de cualquier CSS/JS de la app) lee la clave, resuelve `system` con `matchMedia('(prefers-color-scheme: dark)')`, y pone o quita la clase `dark` y `style.colorScheme` en `<html>`. Cualquier valor inválido se trata como `system`. Está envuelto en `try/catch` (navegadores con `localStorage` bloqueado).
- `ThemeService` (`providedIn: 'root'`): `preference` (signal), `resolvedTheme` (computed con un signal del `matchMedia`), `setPreference()`. Un `effect` aplica la clase y persiste. Escucha el evento `change` del `MediaQueryList` para seguir al sistema operativo en vivo. Expone `resolvedTheme` para que el toaster use el mismo tema.
- La lógica de resolución se duplica (≈10 líneas) entre el script en línea y el servicio: es aceptable porque el script no puede importar módulos. Ambos usan la misma clave, documentada en `tema.service.ts`.
- Alternativa descartada: resolver el tema solo en Angular con `provideAppInitializer` → el primer pintado ocurre con el HTML sin clase y produce destello (HU-UI-01 CA3).
- **Seguridad:** si más adelante se agrega una CSP, el script se habilita por hash (`'sha256-…'`), no con `'unsafe-inline'`. Se deja comentado en `nginx.conf` como TODO.

### 3. Idioma con Transloco
- `provideTransloco` con `availableLangs` y `defaultLang` leídos de `AppConfigService` (ya cargado porque su initializer corre antes) y un loader HTTP que pide `i18n/{lang}.json` relativo a `document.baseURI`. `reRenderOnLangChange: true`, `prodMode` según `isDevMode()`, `missingHandler` que en desarrollo avisa por consola.
- `LanguageService`: `activeLanguage` (signal), `setLanguage(lang)` → `TranslocoService.setActiveLang`, `localStorage['inv.lang']`, `document.documentElement.lang`. Al iniciar, un `provideAppInitializer` posterior al de la configuración elige el idioma guardado si está en `supportedLanguages`, si no `defaultLanguage`, y **precarga** el JSON (`firstValueFrom(transloco.load(lang))`) para que la primera pantalla no salga con claves.
- `index.html` pasa a `lang="es"` (valor por defecto); el servicio lo corrige al arrancar.
- Un único juego de archivos raíz por ahora (`common`, `layout`, `inicio`, `fechas`, `errors`, `theme`, `language`). Los *scopes* por feature con carga diferida se usarán desde F0-5; no hace falta un scope para el shell.
- **Paridad de claves:** `scripts/verificar-i18n.mjs` (Node puro, sin dependencias) aplana ambos JSON y lista las claves que faltan en cada idioma; sale con código 1 si hay diferencias. Script `npm run i18n:check`, que se agrega como paso del job de frontend en `.github/workflows/ci.yml`. Alternativa descartada: un plugin de ESLint para JSON → más configuración para un chequeo de 30 líneas.
- Las peticiones del loader llevan el `HttpContextToken` de "sin aviso" (Decisión 5): si fallara la carga de traducciones no hay textos con qué avisar; el error se registra en consola.

#### Claves i18n nuevas (es / en)
| Clave | es | en |
| :--- | :--- | :--- |
| `common.appName` | Control de Inventario IT | IT Inventory Control |
| `common.actions.close` | Cerrar | Close |
| `layout.openMenu` / `layout.closeMenu` | Abrir menú / Cerrar menú | Open menu / Close menu |
| `layout.userMenu` | Menú de usuario | User menu |
| `layout.nav.inicio` | Inicio | Home |
| `inicio.title` / `inicio.subtitle` | Bienvenido / Sistema de inventario y soporte IT | Welcome / IT inventory and support system |
| `theme.label`, `theme.system`, `theme.light`, `theme.dark` | Tema, Sistema, Claro, Oscuro | Theme, System, Light, Dark |
| `language.label`, `language.es`, `language.en` | Idioma, Español, English | Language, Español, English |
| `fechas.invalida`, `fechas.abrirCalendario`, `fechas.placeholderFecha`, `fechas.placeholderFechaHora` | Fecha inválida, Abrir calendario, dd/mm/aaaa, dd/mm/aaaa hh:mm | Invalid date, Open calendar, dd/mm/yyyy, dd/mm/yyyy hh:mm |
| `errors.VALIDACION_FALLIDA`, `errors.RECURSO_NO_ENCONTRADO`, `errors.ERROR_INTERNO`, `errors.LIMITE_PETICIONES_EXCEDIDO`, `errors.VERSION_API_NO_SOPORTADA`, `errors.CLAVE_IDEMPOTENCIA_REUTILIZADA`, `errors.OPERACION_EN_PROCESO` | mensajes de los códigos existentes | — |
| `errors.DESCONOCIDO`, `errors.SIN_CONEXION`, `errors.traceId` | Ocurrió un error inesperado, No hay conexión con el servidor, Código de rastreo: {{traceId}} | — |

(Los nombres de idioma se muestran en su propio idioma en ambos archivos.)

### 4. Fechas: funciones puras + `<app-date-input>` + pipe
- `shared/fechas/fechas.ts` (sin Angular, 100 % probable):
  - `parsearFechaIngresada(texto, { conHora, formatoFecha })` → `Date | null` con `date-fns/parse` en modo estricto, `isValid` y verificación de ida y vuelta (`format(parse(x)) === x`) para rechazar `31/02/2027` y entradas incompletas.
  - `aValorApi(fecha, { conHora, zonaHoraria })` → `yyyy-MM-dd`, o el instante UTC formateado como `yyyy-MM-dd'T'HH:mm:ss'Z'` tras interpretar la hora en `zonaHoraria` con `TZDate` de `@date-fns/tz` (11/12/2026 09:00 Lima → `2026-12-11T14:00:00Z`; se evita `toISOString()` porque agrega `.000`).
  - `desdeValorApi(valor, opciones)` → texto `dd/MM/yyyy[ HH:mm]` en `zonaHoraria`; `null`/vacío → `''`.
- **Valor del control = valor de la API** (`'2026-12-11'`, `'2026-12-11T14:00:00Z'` o `null`). Así los formularios envían `form.value` sin conversiones. Alternativa descartada: `Date` como valor → obliga a convertir en cada feature y la fecha sola sufre corrimientos de zona horaria.
- `<app-date-input>`: input de texto con `inputmode="numeric"`, inserción automática de `/`, espacio y `:` al escribir dígitos (sin librería de máscaras), y un botón que abre `hlm-popover` con `hlm-calendar`; al elegir un día conserva la hora escrita (o `00:00`). Implementa `ControlValueAccessor` y `Validator` (`NG_VALIDATORS`) con el error `{ fechaInvalida: true }`, y muestra `fechas.invalida` debajo del campo cuando el control fue tocado. Entradas: `conHora` (boolean, por defecto `false`) e `inputId` para asociar el `label`.
- Pipe `fechaLocal` (puro): `valor | fechaLocal` decide por la forma del valor (10 caracteres = fecha sola, sin conversión de zona; si no, instante convertido a `timeZone`). Formato: `dateFormat` de la configuración, más ` HH:mm` cuando hay hora. Nunca se usa `DatePipe`.
- El formato de hora (`HH:mm`) queda en el código como parte del formato fijo de RNF-11; la configuración solo trae `dateFormat`. Si algún día se necesita configurarlo, se agrega `dateTimeFormat` a `config.json`.

### 5. Errores de la API: interceptor funcional + `HttpContextToken`
- `erroresApiInterceptor` (registrado con `withInterceptors([...])`) hace `catchError`, decide si mostrar el aviso y **vuelve a lanzar** el error para que la pantalla también pueda reaccionar.
- `leerProblemDetails(error: HttpErrorResponse)` devuelve `{ status, code, traceId, errors } | null` validando la forma en tiempo de ejecución (sin `any`). Reglas del mensaje:
  - `status === 0` → `errors.SIN_CONEXION`.
  - `code` con clave existente en el idioma activo (`transloco.translate` + comprobación de que la clave existe) → `errors.<code>`.
  - otro caso → `errors.DESCONOCIDO`.
  - si hay `traceId` y el `status >= 500`, se agrega como descripción con `errors.traceId`.
- Tokens de contexto: `GESTIONAR_VALIDACION_EN_PANTALLA` (boolean, por defecto `false`): si es `true` y el `code` es `VALIDACION_FALLIDA`, no hay aviso; la pantalla obtiene los mensajes con `erroresPorCampo(error)`. `SIN_AVISO_DE_ERROR` (boolean): no muestra ningún aviso (lo usa el loader de i18n). Alternativa descartada: una lista de URLs excluidas en el interceptor → acopla el interceptor a cada feature.
- El 401 no tiene tratamiento especial todavía: en F0-3 el `authInterceptor` se registra **antes** que este y resuelve el refresh.

### 6. Layout propio con piezas de spartan
- `ShellComponent` con un grid: barra superior fija (alto 56 px), menú lateral de 240 px visible desde `md` (768 px) y contenido con padding `lg` (24 px). En móvil el menú se muestra dentro de `hlm-sheet` (lado izquierdo) abierto por un botón de la barra; se cierra al navegar (`routerLinkActive` + `output` del menú).
- `MenuLateralComponent` es presentacional: `input()` con las entradas de `navegacion.ts`, `routerLink` + `routerLinkActive` (fondo `bg-accent` en la activa, hover `bg-muted`). Se reutiliza igual en el escritorio y en el sheet.
- Barra superior: nombre de la app, selector de idioma (`hlm-dropdown-menu` con Español/English) y menú de usuario (ícono, `hlm-dropdown-menu` con un grupo de radio Sistema/Claro/Oscuro). En F0-3 se agregan ahí el nombre del usuario, la empresa y "Cerrar sesión".
- Alternativa descartada: el componente Sidebar de spartan → trae riel colapsable, estado en cookie y variantes que no se necesitan; un layout de ~60 líneas con `hlm-sheet` es más fácil de leer (principio 1).
- Rutas: `''` → `ShellComponent` con hijos `{ path: '', pathMatch: 'full', redirectTo: 'inicio' }` y `{ path: 'inicio', loadChildren: inicio.routes }`; `'**'` → `redirectTo: ''`.

### 7. spartan/ui, tokens y tipografía
- Se instala `@spartan-ng/brain` (+ `@angular/cdk`) y se generan con `@spartan-ng/cli` los componentes helm en `src/app/shared/ui/` (configurado en `components.json`): button, input, label, form-field, dropdown-menu, popover, calendar, sheet, separator, tooltip, alert-dialog, sonner, icon. Íconos con `@ng-icons/core` + `@ng-icons/lucide` (lo que usa spartan v1). Las dependencias auxiliares (`clsx`, `tailwind-merge`, `class-variance-authority`, `ngx-sonner`) son las que pida el generador.
- `styles.css`: tokens de `GUIA_FRONTEND.md` §3.2 completos (claro y `.dark`), el bloque `@theme inline` con **todos** los tokens (incluidos `card`, `popover`, `secondary`, `accent`, `input`, `info`, `success-border`, `surface-strong`, `body`, `destructive-foreground` y los radios `--radius-sm/md/lg`), el preset CSS de helm y `@import '@fontsource-variable/inter'`. Se ajustan los componentes generados para inputs de 44 px y botones con área táctil de 44×44.
- Los componentes helm quedan fuera de ESLint solo si el generador produce código que viola reglas del proyecto (por ejemplo selectores `hlm`): se agrega una excepción acotada a `src/app/shared/ui/**` para la regla de prefijo, no se desactiva el lint completo.
- Tipografía Inter variable empaquetada con `@fontsource-variable/inter` (sin Google Fonts: on-premise). Pesos 400/500; nunca 700.

### 8. Toasts
- `<hlm-toaster>` una sola vez en `App`, con `[theme]` enlazado a `ThemeService.resolvedTheme()`, posición `top-right` y `closeButton`.
- `ToastService` (`success`, `error`, `warning`, `info`) recibe `claveI18n` y parámetros opcionales, traduce con `TranslocoService.translate` en el momento y llama a `toast.*` de ngx-sonner. Duración `toastDurationMs` de la configuración; en `error`, `duration: Infinity`. Opcionalmente `descripcion` (otra clave) para el `traceId`.
- Las confirmaciones destructivas usarán `hlm-alert-dialog` (se genera ahora, lo usan las features). Nunca `alert()`/`confirm()`.

### Cobertura de temas transversales
- **Endpoints / esquema / migraciones / parámetros de la tabla `parametro` / permisos por rol:** no aplica; el cambio es solo de frontend y sin sesión.
- **Transacción, stock, aislamiento por `empresa_id`, auditoría, SQL injection e idempotencia:** no aplica; no hay operaciones de negocio.
- **Seguridad en el cliente:** sin `innerHTML`; `localStorage` guarda solo `inv.theme` e `inv.lang` (nunca tokens); los mensajes de error mostrados son traducciones de `code`, nunca el `detail` crudo del servidor.

```mermaid
flowchart LR
  A[index.html: script de tema] --> B[provideAppInitializer: config.json]
  B --> C[provideAppInitializer: idioma guardado o por defecto + precarga i18n]
  C --> D[Shell renderizado]
  D -->|HttpClient| E[erroresApiInterceptor]
  E -->|ProblemDetails| F{¿VALIDACION_FALLIDA y gestionada en pantalla?}
  F -- sí --> G[Pantalla muestra errores por campo]
  F -- no --> H[ToastService.error errors.code]
```

## Risks / Trade-offs

- [spartan/ui v1 es reciente y su CLI tiene asperezas con Angular 22] → los componentes viven como código propio en `shared/ui/`; si el generador falla con un componente, se copia a mano desde el repositorio de spartan y se anota la versión de origen.
- [Paleta del tema oscuro no validada por diseño] → se implementa la de la guía, se verifica contraste AA con las herramientas del navegador y se deja TODO en `GUIA_FRONTEND.md` §3.1.
- [Lógica de resolución del tema duplicada entre el script en línea y `ThemeService`] → pocas líneas, misma clave, y una prueba unitaria del servicio cubre los valores inválidos que el script también debe tolerar.
- [Sin pruebas E2E, el "sin destello" se verifica a mano] → tarea explícita con recarga y CPU/red ralentizadas en el navegador.
- [La persistencia solo en `localStorage` no sigue al usuario entre dispositivos] → aceptado por el backlog; F0-3 sincroniza con el perfil.

## Migration Plan

Despliegue normal de la web (`docker compose ... up -d --build web`). No hay datos ni cambios de API. Rollback: volver a la imagen anterior de `web`. Las claves `inv.theme` e `inv.lang` que queden en los navegadores son inofensivas para la versión anterior.

## Open Questions

- Texto definitivo del nombre de la aplicación (`common.appName`): se usa "Control de Inventario IT" / "IT Inventory Control" hasta que el negocio lo confirme.

## Ajustes durante la implementación

- **Toasts:** spartan v1 trae su propio sonner en `@spartan-ng/brain/sonner` (función `toast`); no hace falta `ngx-sonner`. `ToastService` lo recibe a través del token `SONNER_TOAST` para poder reemplazarlo en las pruebas.
- **Utilidades de clases:** el generador de helm usa `cn` (de shadcn, reemplaza a `clsx` + `tailwind-merge`); no se instalan `clsx`, `tailwind-merge` ni `luxon`. `form-field` ahora se llama `field`, no existe un helm `icon` (se usa `NgIcon` directamente) y `calendar` agrega `select` como dependencia.
- **Lint de `shared/ui/`:** además del prefijo (`hlm`/`brn`), se desactiva `@angular-eslint/no-input-rename` solo en esa carpeta, porque los componentes de spartan usan alias de inputs.
- **Textos del calendario:** el calendario de spartan trae nombres de meses y etiquetas en inglés. `crearCalendarioI18n` (en `shared/fechas/`) los arma con `Intl` en el idioma activo y con las claves `fechas.mesAnterior` y `fechas.mesSiguiente`; la semana empieza el lunes.
- **Budget del bundle inicial:** el shell necesita CDK (overlay, menú, diálogo) y spartan brain en todas las pantallas; el bundle inicial queda en ~600 kB sin comprimir (~150 kB transferidos). Se sube el umbral de *advertencia* de `angular.json` de 500 kB a 700 kB; el de error (1 MB) no cambia. Cargar el shell en diferido no reduciría lo que descarga el usuario.
