# Proposal

## Why

Después de F0-1 la web es una página en blanco: no tiene layout, tokens de diseño, tema, idioma, toasts ni manejo de errores, y cada pantalla de las fases siguientes necesitaría reinventarlos. Este cambio implementa la entrada **F0-2 `agregar-interfaz-base`** de `docs/openspec/BACKLOG_CAMBIOS.md`: el shell web común (layout con barra superior y menú lateral, tema claro/oscuro sin destello, idioma es/en, fechas `dd/MM/yyyy`, toasts y errores de la API traducidos) sobre el que se montarán el login (F0-3) y todas las features.

Fuentes: **RNF-04** (interfaz responsive con el sistema de diseño Airtable adaptado), **RNF-09** (idiomas), **RNF-10** (tema), **RNF-11** (fechas), **RNF-12** (mensajes con toasts y validación junto al campo), **RNF-13** (configuración en tiempo de ejecución); **HU-UI-01** (CA1 y CA3; la persistencia en el perfil del CA2 queda para F0-3), **HU-UI-02**, **HU-UI-03**, **HU-UI-04**; `docs/GUIA_FRONTEND.md` completa; `docs/DESIGN-airtable.md`; supuesto D-09/S-13 (`dd/MM/yyyy` también en inglés). Esta entrada no tiene flujos ni estados en `docs/DIAGRAMAS.md`.

## What Changes

- **Layout (shell):** barra superior con el nombre de la aplicación, el selector de idioma y un menú de usuario con el selector de tema; menú lateral de navegación que en pantallas angostas se abre como panel deslizable; área de contenido con su ruta. Por ahora el menú solo tiene **Inicio** (una página de bienvenida); cada feature posterior agrega su entrada.
- **Tokens de diseño** de `GUIA_FRONTEND.md` §3.2 en `styles.css` (tema claro y oscuro), tipografía **Inter** servida desde la propia aplicación (sin CDN, porque el despliegue es on-premise), radios y alturas mínimas táctiles.
- **Tema:** opciones Sistema (por defecto), Claro y Oscuro; con Sistema sigue los cambios del sistema operativo en vivo; la elección persiste en el navegador y se aplica **antes** de que arranque la aplicación para que no haya destello.
- **Idioma:** español por defecto e inglés, cambio sin recargar, persistencia en el navegador, atributo `lang` del documento actualizado. Comprobación automática en CI de que `es.json` y `en.json` tienen las mismas claves.
- **Fechas:** componente `<app-date-input>` (texto con máscara `dd/MM/yyyy`, o `dd/MM/yyyy HH:mm` con hora, más un selector de calendario) que valida la fecha, muestra el error junto al campo y entrega el valor ya en el formato de la API (`yyyy-MM-dd` o ISO 8601 UTC convertido desde America/Lima); pipe `fechaLocal` para mostrar fechas de la API.
- **Avisos:** `ToastService` (éxito, error, advertencia, información) con textos por clave de i18n; los errores permanecen hasta que se cierran.
- **Errores de la API:** interceptor que convierte un ProblemDetails en un toast de error traducido a partir de su `code`, con un mensaje genérico para códigos desconocidos y uno de falta de conexión; las peticiones pueden desactivarlo para mostrar los errores junto a los campos.
- **Componentes base de spartan/ui** copiados a `shared/ui/` con los tokens del proyecto: botón, input, label, form field, menú desplegable, popover, calendario, sheet, separador, tooltip, alert dialog y sonner.

## Capabilities

### New Capabilities
- `interfaz-base`: shell web (layout y navegación responsive), tema claro/oscuro persistente sin destello, idioma es/en con cambio en caliente y paridad de claves, entrada y visualización de fechas `dd/MM/yyyy` en America/Lima con envío ISO 8601, toasts y traducción de los errores de la API.

### Modified Capabilities
_Ninguna._ `plataforma-api` ya cubre la carga de `config.json` en la web y el contrato ProblemDetails que este cambio consume; sus requisitos no cambian.

## Fuera de alcance

- **Login, sesión y guards** (`AuthStore`, interceptor JWT, pantalla de login): F0-3. El menú de usuario no muestra todavía nombre ni empresa, ni la opción de cerrar sesión.
- **Persistencia de tema e idioma en el perfil del usuario** (HU-UI-01 CA2 "en otros dispositivos", HU-UI-02 CA2 "por usuario"): F0-3 agrega la sincronización con el perfil. En este cambio la persistencia es solo del navegador (`localStorage`).
- **Menú filtrado por rol** y selector de empresa/sede en la barra superior: F0-3/F0-4.
- **PWA, Dexie e indicador sin conexión:** F4-4.
- **Pantallas de negocio** y sus componentes (tablas paginadas, formularios de features): a partir de F0-5.
- **Validación del tema oscuro por el equipo de diseño:** la paleta derivada de `GUIA_FRONTEND.md` §3.1 se implementa tal cual; su revisión formal queda como TODO.

## Impact

- **Código modificado:** `Angular/ControlSupport/` — `src/index.html` (script del tema y fuente), `src/styles.css`, `src/app/app.config.ts`, `app.ts`/`app.html`, `app.routes.ts`, `package.json`, `angular.json` si hace falta; nuevos `src/app/core/` (tema, idioma, toasts, interceptor de errores), `src/app/shared/` (fecha, pipe, `ui/`), `src/app/layout/`, `src/app/features/inicio/`, `public/i18n/es.json` y `en.json`, script de paridad de i18n.
- **CI:** `.github/workflows/ci.yml` agrega la comprobación de paridad de i18n.
- **APIs:** ninguna nueva; la web solo consume el contrato ProblemDetails existente.
- **Dependencias nuevas (frontend):** `@spartan-ng/brain` (+ `@angular/cdk` y `tw-animate-css`; incluye el sonner de los toasts), `@jsverse/transloco`, `date-fns`, `@date-fns/tz`, `@fontsource-variable/inter`, `@ng-icons/core` + `@ng-icons/lucide` (íconos de spartan), `cn` y `class-variance-authority` (utilidades de clases de helm); `@spartan-ng/cli` como herramienta de desarrollo. Ver design.md, "Ajustes durante la implementación".
- **Documentos:** `docs/ARQUITECTURA.md` §3 (estado actual del frontend), `docs/GUIA_FRONTEND.md` si se fija algún detalle nuevo (por ejemplo el valor del control de fecha).
