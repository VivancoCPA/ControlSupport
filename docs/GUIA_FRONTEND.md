# Guía de Frontend — v1.0

Esta guía aterriza el sistema de diseño (`docs/DESIGN-airtable.md`) y las convenciones técnicas en la aplicación Angular. **Es obligatoria para todo código de `Angular/ControlSupport/`.**

---

## 1. Principios de código
1. **Simplicidad antes que ingenio.** El código se escribe para que lo lean personas. Una función de 20 líneas explícita es mejor que una de 5 con lógica rebuscada. No se crean abstracciones "por si acaso": se extrae algo compartido recién cuando se repite por **tercera** vez.
2. **Nombres descriptivos siempre:** `getUserFullName()`, no `getUFN()`; `isLoanOverdue`, no `flag`. Lo mismo vale para variables, signals, archivos y claves de i18n.
3. **Composición antes que herencia.** No hay `BaseComponent` ni `BaseService` con lógica heredada. Se reutiliza con:
   * **Funciones de inyección** (el equivalente en Angular de los *hooks* de React): funciones que llaman a `inject()` y devuelven signals o métodos. Ejemplo: `injectPagination()`, `injectCurrentCompany()`, `injectOnlineStatus()`.
   * **Directivas** y `hostDirectives` para comportamiento reutilizable en el template.
   * **Componentes pequeños** compuestos en el template.
4. **"Hooks" antes que HOC:** en Angular, esto significa usar funciones `inject*` con signals en lugar de componentes envoltorio, clases base o decoradores personalizados.
5. **Signals para el estado** (`signal`, `computed`, `linkedSignal`, `resource`/`httpResource`). RxJS solo donde aporta (streams HTTP complejos, *debounce* de búsquedas).
6. **TypeScript estricto:** `strict: true` y sin `any` (la regla de ESLint lo marca como error).
7. **Seguridad:** no usar `innerHTML` con datos del usuario. Nunca guardar tokens en `localStorage`.

```ts
// ✅ Composición con una función de inyección (equivalente a un hook)
export function injectOnlineStatus() {
  const isOnline = signal(navigator.onLine);
  const destroyRef = inject(DestroyRef);
  const updateStatus = () => isOnline.set(navigator.onLine);
  window.addEventListener('online', updateStatus);
  window.addEventListener('offline', updateStatus);
  destroyRef.onDestroy(() => {
    window.removeEventListener('online', updateStatus);
    window.removeEventListener('offline', updateStatus);
  });
  return isOnline.asReadonly();
}

// Uso en un componente
export class DeliveryPageComponent {
  protected readonly isOnline = injectOnlineStatus();
}
```

## 2. Estructura de una feature
```text
features/solicitudes/
├─ solicitudes.routes.ts          # rutas con carga diferida
├─ solicitudes.api.ts             # llamadas HTTP (usa los tipos generados de OpenAPI)
├─ pages/
│  ├─ solicitudes-list.page.ts
│  └─ solicitud-detail.page.ts
└─ components/
   ├─ solicitud-status-badge.component.ts
   └─ solicitud-items-table.component.ts
```
* Las **pages** obtienen datos y coordinan. Los **components** son presentacionales: reciben datos con `input()` y emiten eventos con `output()`.
* Se usa `ChangeDetectionStrategy.OnPush` (o zoneless, el modo por defecto de Angular 22) y el control flow nativo (`@if`, `@for`).

## 3. Sistema de diseño → Tailwind v4 + spartan/ui
### 3.1 Adaptación del estilo Airtable a una aplicación operativa
`DESIGN-airtable.md` describe un sitio de **marketing**. Para una aplicación de inventario se conserva su **identidad** (tinta casi negra, lienzo blanco, bordes finos, tipografía sobria, radios jerárquicos) y se adapta lo siguiente:

| Regla del sistema de diseño | Adaptación en la aplicación |
| :--- | :--- |
| Secciones con 96 px de padding | No aplica. Las páginas usan un padding de `lg` (24 px) y las tablas son densas (filas de 40–44 px). |
| Tarjetas de color *signature* a sangre completa | Solo para el **dashboard** (KPIs) y los estados vacíos destacados, no en los formularios. |
| "Sin estados hover" | **Se agrega un hover sutil** (`surface-soft`) en filas de tabla, ítems de menú y botones, porque es necesario para la usabilidad de una aplicación. |
| Botón primario casi negro (uno por vista) | Se respeta: una acción primaria por pantalla y las demás como botón secundario con borde fino. |
| Tipografía Haas (licenciada) | **Inter** (variable, open source), que es el sustituto que indica el propio documento. |
| Sin colores de alerta | Se agregan **advertencia** (mostaza) y **peligro** (coral) derivados de la paleta *signature*, para los estados y las alertas. |
| Solo tema claro | Se define un **tema oscuro** derivado (§3.3). **Debe validarlo el equipo de diseño.** TODO: pendiente de esa validación (la paleta de §3.2 se implementó tal cual en F0-2). |

### 3.2 Tokens (variables CSS con los nombres de shadcn, para que spartan/helm los use directamente)
```css
/* src/styles.css */
@import 'tailwindcss';
@custom-variant dark (&:where(.dark, .dark *));

:root {
  --background: #ffffff;           /* canvas */
  --foreground: #181d26;           /* ink */
  --body: #333840;
  --muted: #f8fafc;                /* surface-soft */
  --muted-foreground: #41454d;
  --card: #ffffff;
  --card-foreground: #181d26;
  --popover: #ffffff;
  --popover-foreground: #181d26;
  --primary: #181d26;
  --primary-foreground: #ffffff;
  --primary-active: #0d1218;
  --secondary: #ffffff;
  --secondary-foreground: #181d26;
  --accent: #f8fafc;
  --accent-foreground: #181d26;
  --border: #dddddd;               /* hairline */
  --input: #dddddd;
  --ring: #458fff;                 /* info-border */
  --link: #1b61c9;
  --info: #254fad;
  --success: #006400;
  --success-border: #39bf45;
  --warning: #d9a441;              /* signature-mustard */
  --destructive: #aa2d00;          /* signature-coral */
  --destructive-foreground: #ffffff;
  --surface-strong: #e0e2e6;
  --radius-sm: 6px;  --radius-md: 10px;  --radius-lg: 12px;
}

.dark {
  --background: #12161d;
  --foreground: #f1f3f5;
  --body: #d4d7dd;
  --muted: #181d26;
  --muted-foreground: #a3a8b1;
  --card: #181d26;
  --card-foreground: #f1f3f5;
  --popover: #1d1f25;
  --popover-foreground: #f1f3f5;
  --primary: #f1f3f5;              /* el botón primario se invierte: claro sobre fondo oscuro */
  --primary-foreground: #181d26;
  --primary-active: #e0e2e6;
  --secondary: #1d1f25;
  --secondary-foreground: #f1f3f5;
  --accent: #232833;
  --accent-foreground: #f1f3f5;
  --border: #2e3440;
  --input: #3a414f;
  --ring: #458fff;
  --link: #6ea8ff;
  --info: #7aa2f7;
  --success: #4cc95a;
  --success-border: #39bf45;
  --warning: #f4d35e;
  --destructive: #ff7a50;
  --destructive-foreground: #12161d;
  --surface-strong: #262b35;
}

@theme inline {
  --color-background: var(--background);
  --color-foreground: var(--foreground);
  --color-primary: var(--primary);
  --color-primary-foreground: var(--primary-foreground);
  --color-muted: var(--muted);
  --color-muted-foreground: var(--muted-foreground);
  --color-border: var(--border);
  --color-ring: var(--ring);
  --color-link: var(--link);
  --color-success: var(--success);
  --color-warning: var(--warning);
  --color-destructive: var(--destructive);
  /* …resto de los tokens con el mismo patrón */
  --font-sans: 'Inter', -apple-system, 'Segoe UI', Roboto, sans-serif;
}
```
* **Prohibido** escribir colores en hexadecimal dentro de los componentes: siempre se usan los tokens (`bg-primary`, `text-muted-foreground`, `border-border`).
* Tipografía: cuerpo de 14 px y peso 400; títulos de 20–24 px y peso 400–500. **Nunca 700.**
* Radios: inputs `rounded-sm` (6 px), tarjetas `rounded-md` (10 px), botones y tarjetas grandes `rounded-lg` (12 px).
* Inputs de 44 px de alto; botones con un área táctil mínima de 44×44 (para tablets en campo).
* Contraste: WCAG AA como mínimo en ambos temas. Debe verificarse en el tema oscuro.

### 3.3 Modo oscuro
* Hay tres opciones: `system` (por defecto), `light` y `dark`.
* `ThemeService` guarda la preferencia en un signal. La persiste en `localStorage` (clave `inv.theme`) y en el perfil del usuario mediante la API, para que lo siga entre dispositivos. Si el valor es `system`, escucha `matchMedia('(prefers-color-scheme: dark)')`.
* La clase `dark` se aplica en `<html>`.
* Para **evitar el destello** del tema equivocado, un script en línea de `index.html` lee `localStorage` y aplica la clase **antes** de que arranque Angular.
* El selector de tema está en el menú del usuario.

## 4. Internacionalización (Transloco)
* Idiomas: `es` (por defecto) y `en`. Los archivos están en `public/i18n/{lang}.json`, con un *scope* por feature y carga diferida.
* **No se escribe texto visible en los templates ni en el TypeScript.** Todo pasa por claves:
  * `solicitudes.list.title`, `common.actions.save`
  * Enums: `enums.estadoSolicitud.APROBADA`
  * Errores de la API: `errors.STOCK_INSUFICIENTE` (a partir del `code` del ProblemDetails)
* La preferencia de idioma se guarda en el perfil del usuario y en `localStorage` (`inv.lang`).
* ESLint (o un script en CI) verifica que `es.json` y `en.json` tengan las mismas claves.
* Los datos de negocio (nombres de ítems, áreas) **no se traducen**.

## 5. Fechas
* **Entrada y visualización:** `dd/MM/yyyy`, y `dd/MM/yyyy HH:mm` (formato de 24 h) para fecha y hora, en **ambos idiomas** (supuesto D-09).
* Componente compartido `<app-date-input>`: un input de texto con máscara `dd/MM/yyyy` más el selector de fecha de spartan. Se valida con `date-fns/parse` y se integra con `ControlValueAccessor`.
* **Envío a la API:**
  * Fecha sola: `yyyy-MM-dd`.
  * Fecha y hora: ISO 8601 en UTC, convertida desde `America/Lima` con `@date-fns/tz`.
* Para mostrar fechas se usa el pipe `fechaLocal`, **nunca** el `DatePipe` sin formato explícito.
* Los formatos se leen de `config.json` (`dateFormat`, `timeZone`).
* **Valor del control de `<app-date-input>`:** es directamente el valor de la API (`yyyy-MM-dd`, o el instante UTC `yyyy-MM-ddTHH:mm:ssZ` si lleva `conHora`), o `null`. El formulario envía `form.value` sin conversiones. Una fecha inexistente o incompleta deja el error `{ fechaInvalida: true }`.
* La hora se escribe siempre como `HH:mm` (24 h); `config.json` solo define el formato de la fecha (`dateFormat`).
* Los nombres de meses y días del calendario salen de `Intl` en el idioma activo; la semana empieza el lunes.

## 6. Toasts
* `ToastService` (sobre `hlm-sonner`) expone `success`, `error`, `warning` e `info`. El texto llega como una clave de i18n.
* **Cuándo usar toasts:** para el resultado de una acción (guardado, aprobado, error del servidor, sincronización completada o con conflictos).
* **Cuándo no usarlos:** para los errores de validación de un campo, que se muestran **debajo del campo**. Tampoco se usan `alert()` ni `confirm()`: las confirmaciones destructivas usan el `AlertDialog` de spartan.
* El interceptor de errores convierte un ProblemDetails en un toast `error` con `errors.<code>`. Si el error no se reconoce, muestra un mensaje genérico.
* Duración: `toastDurationMs` de la configuración. Los errores permanecen hasta que el usuario los cierra.
* Si el `code` no tiene traducción, o la respuesta no es un ProblemDetails, se muestra `errors.DESCONOCIDO`; si no hubo respuesta del servidor, `errors.SIN_CONEXION`. En los errores 5xx se agrega el `traceId` (`errors.traceId`) para que el usuario pueda reportarlo.
* Tokens de `HttpContext` (`core/errores/contexto-errores.ts`):
  * `GESTIONAR_VALIDACION_EN_PANTALLA`: la pantalla muestra junto a cada campo los errores de `VALIDACION_FALLIDA` (los obtiene con `getFieldErrors(error)`), y el interceptor no muestra el toast para ese código. Los demás códigos siguen mostrando toast.
  * `SIN_AVISO_DE_ERROR`: la petición no muestra ningún toast (por ejemplo, la carga de las traducciones).

## 7. Configuración
Toda variable de entorno o comportamiento proviene de `public/config/config.json` (ver `ARQUITECTURA.md` §4.5) mediante `AppConfigService`. **Prohibido** escribir URLs, puertos o plazos en el código.

```ts
// core/config/app-config.service.ts (esquema)
export interface AppConfig {
  apiBaseUrl: string;
  apiVersion: string;
  defaultLanguage: 'es' | 'en';
  supportedLanguages: ('es' | 'en')[];
  dateFormat: string;
  timeZone: string;
  toastDurationMs: number;
  maxUploadSizeMb: number;
}
```

## 8. Autenticación en el cliente
* El access token se guarda **solo en memoria** (`AuthStore` en `core/auth/`, con signals). Al arrancar, el initializer llama a `restoreSession()` (un `/auth/refresh` con la cookie HttpOnly, sin avisos) y, si hay sesión, aplica las preferencias del perfil. Así los guards deciden con el estado ya resuelto.
* Orden de interceptores: `withInterceptors([erroresApiInterceptor, authInterceptor])`. El de errores es el **externo**: ve el resultado final después del reintento e **ignora los 401**. `authInterceptor` agrega `Authorization: Bearer` solo a las URL de la API. Ante un 401, hace **una sola** renovación compartida por todas las peticiones (`AuthStore.refresh()`) y reintenta cada una **una vez**. Si la renovación falla, `AuthStore` limpia la sesión, muestra `auth.sessionExpired` y navega a `/login?returnUrl=…`. Las peticiones de `/auth/*` llevan `SIN_RENOVACION_DE_SESION` y no se renuevan.
* Guards (`canMatch`): `authGuard` (shell y `/contexto`) e `invitadoGuard` (`/login`, `/recuperar-contrasena`, `/restablecer-contrasena`). La URL de retorno pasa por `safeReturnUrl()`: solo rutas internas que empiezan con `/` y no con `//`. Desde F0-4 no hay `roleGuard`: las rutas se protegen con `permisoGuard(PERMISOS.X)` (`canMatch`), que sin el permiso muestra el toast `acceso.denegado` y lleva al inicio, y el menú lateral oculta las entradas con `permiso` que el contexto activo no tiene (`AuthStore.hasPermission`, reactivo al cambio de contexto). Los permisos vienen en la sesión (`contexto.permisos`); la matriz de roles vive solo en la API y la web declara en `core/auth/permisos.ts` solo los códigos que usa. Ocultar un botón en la interfaz **no** reemplaza la validación del backend.
* Tema e idioma se cambian con `PreferenciasUsuarioService`: guarda en `localStorage` y, con sesión, también en el perfil (`PUT /perfil/preferencias`).
* En las pruebas, `provideTestSession()` (`core/auth/auth.testing.ts`) arranca con una sesión ya restaurada sin HTTP.

## 9. Lint y formato
* `angular-eslint` (recomendado + plantillas + accesibilidad), `@typescript-eslint/strict`, `no-explicit-any` como error y `eslint-config-prettier`.
* Prettier con `printWidth: 100`, `singleQuote: true` y `prettier-plugin-tailwindcss`.
* Scripts: `npm run lint`, `npm run format`, `npm run format:check`. CI falla si hay errores.
