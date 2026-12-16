# Backlog de Cambios OpenSpec — v1.0

Cada entrada es **un cambio OpenSpec**. Se proponen **en orden** y **de uno en uno**: no se propone el siguiente hasta archivar el anterior, salvo que estén marcados como independientes.

## Cómo trabajar con este backlog

### Preparación (una sola vez)
```bash
npm install -g @fission-ai/openspec@latest        # verificado con OpenSpec 2.3.0
cd <repo>                                          # con CLAUDE.md, docs/ y openspec/config.yaml de este paquete ya copiados
openspec init --tools claude --language es --scope project
# init respeta el openspec/config.yaml existente y crea specs/, changes/ y las skills en .claude/skills/
openspec list --json                               # opcional: confirma que la raíz openspec/ existe
```

### Ciclo por cambio (en Claude Code)
1. `/openspec-propose F0-1 configurar-fundaciones-repositorio`. Claude Code lee esta entrada y genera `proposal.md`, las specs delta, `design.md` y `tasks.md`.
2. **Revisión humana** de la propuesta: alcance, escenarios y tareas. Para ajustar, se pide el cambio en lenguaje natural (`openspec-update-change`).
3. `openspec validate <change-id> --strict`
4. `/openspec-apply-change <change-id>`: implementa las tareas.
5. Verificar con lint y pruebas, y luego `/openspec-archive-change <change-id>`. Las specs pasan a `openspec/specs/`, que describen **lo que ya está construido**.

> En Claude Code, las skills de OpenSpec se invocan como `/openspec-propose`, `/openspec-apply-change`, etc. (los nombres exactos aparecen después de `openspec init`). Otras herramientas usan `/opsx:propose`.

### Convenciones
- **Change-id** en kebab-case y en español, con un verbo al inicio. El código `F#-#` es solo una referencia del backlog.
- **Fuentes:** la propuesta debe citarlas. Ante una contradicción, manda `docs/SRS.md`.
- **Fuera de alcance:** la propuesta debe respetarlo. Lo que llega en un cambio posterior **no** se adelanta.

---

## Fase 0 — Fundaciones

### F0-1 `configurar-fundaciones-repositorio`
- **Objetivo:** dejar el esqueleto del monorepo que compila, se prueba y se despliega.
  - **Backend (nuevo, en `NetCore/`):** solución `ControlSupport.slnx` con `ControlSupport.Api`, `ControlSupport.UnitTests` y `ControlSupport.IntegrationTests`. La API expone `/api/v1/health`, OpenAPI + Scalar, ProblemDetails, versionado, CORS y rate limiting, con configuración validada al arrancar en `http://localhost:5043`.
  - **Frontend (ya existe en `Angular/ControlSupport/`, creado con `ng new`, Angular 22.3, Tailwind v4, Prettier y Vitest): NO recrearlo.** Integrarlo así:
    - activar `"strict": true` en `tsconfig.json`;
    - agregar ESLint (`angular-eslint` + `eslint-config-prettier`) y `prettier-plugin-tailwindcss`;
    - agregar los scripts `lint`, `format` y `format:check`;
    - agregar `public/config/config.json` + `AppConfigService` cargado con `provideAppInitializer`.
  - **Raíz:** `.gitignore` raíz (.NET `bin/` y `obj/`, `appsettings.*.local.json`, `.env`), Docker Compose (db, api, web), CI con lint, format y pruebas de ambas apps, y la verificación que prohíbe `FromSqlRaw`.
- **Capabilities:** New `plataforma-api`.
- **Fuentes:** RNF-13, RNF-14, RNF-15; ARQUITECTURA §2, §3, §4.2, §4.3, §4.5, §7; DIAGRAMAS §1.
- **Depende de:** —
- **Fuera de alcance:** autenticación, entidades de negocio y UI más allá de una página en blanco.

### F0-2 `agregar-interfaz-base`
- **Objetivo:** construir el shell web.
  - Layout con top-nav y sidebar.
  - Tokens Airtable en claro y oscuro, tema persistente sin destello.
  - Transloco es/en con selector de idioma.
  - `ToastService`, `<app-date-input>` (`dd/MM/yyyy`) y el pipe `fechaLocal`.
  - Interceptor de errores que convierte ProblemDetails en toasts.
  - Componentes base de spartan.
- **Capabilities:** New `interfaz-base`.
- **Fuentes:** RNF-04, RNF-09..13; HU-UI-01..04 (en la HU-UI-01, la persistencia en el perfil queda para F0-3); GUIA_FRONTEND completa; DESIGN-airtable.md.
- **Depende de:** F0-1.
- **Fuera de alcance:** login y persistencia de preferencias en el servidor. En este cambio la persistencia es solo `localStorage`; F0-3 agrega la sincronización con el perfil.

### F0-3 `agregar-autenticacion-jwt`
- **Objetivo:** login con Argon2id; bloqueo por intentos; recuperación de contraseña por correo (sin plantilla final: un envío SMTP simple); access token JWT y refresh rotativo con detección de reutilización; logout; cambio de contexto empresa/sede. Del lado web: pantalla de login, `AuthStore` en memoria, interceptor con un único refresh y guards. Incluye la preferencia de tema e idioma en el perfil (`usuario_preferencia`) y una **semilla** con una empresa y un usuario Admin para poder ingresar.
- **Capabilities:** New `autenticacion`; Modified `interfaz-base` (sincronización de preferencias con el perfil).
- **Fuentes:** RF-SEG-01..03, RF-SEG-09; HU-SEG-01..03; ARQUITECTURA §4.1; GUIA_FRONTEND §8; DIAGRAMAS §11; MODELO_DATOS §2.
- **Depende de:** F0-2.
- **Fuera de alcance:** RBAC detallado, administración de usuarios, SSO y *client credentials*.

### F0-4 `agregar-control-acceso-y-auditoria`
- **Objetivo:** políticas por rol con la matriz de SRS §3.2 (sin Aprobador Gerencial); global query filter por `empresa_id`; respuestas 403 y 404 para recursos de otra empresa; auditoría automática (interceptor) más eventos explícitos; vista de auditoría para el Admin.
- **Capabilities:** New `control-acceso`, New `auditoria`.
- **Fuentes:** SRS §2.1, §3.2; RNF-01; ARQUITECTURA §4.4.
- **Depende de:** F0-3.
- **Fuera de alcance:** el rol Aprobador Gerencial (llega en F3-2).

### F0-5 `agregar-gestion-organizacion`
- **Objetivo:** CRUD (con inactivación, sin borrado físico) de empresas, locations, vínculos entre empresas, áreas operativas y centros de costo.
- **Capabilities:** New `organizacion`.
- **Fuentes:** SRS §2, §4.2; HU-ADM-01; MODELO_DATOS §1.
- **Depende de:** F0-4.

### F0-6 `agregar-usuarios-y-colaboradores`
- **Objetivo:** administración de usuarios y de roles por empresa, y maestro de colaboradores (con o sin cuenta). Al marcar un cese con bienes a cargo, se **registra el hecho**; la alerta se conecta en F1-6 y la verificación real de bienes, en F2-4.
  - **Contraseña inicial obligatoria de cambiar** (brecha detectada al probar F0-3): todo usuario creado por un Admin, y el Admin de la semilla, queda marcado con `debe_cambiar_contrasena`. Después de iniciar sesión, la web lo lleva a una pantalla de cambio de contraseña y la API rechaza los demás endpoints protegidos (con un `code` estable) hasta que la cambie. El cambio revoca las demás sesiones.
- **Capabilities:** New `usuarios-colaboradores`; Modified `autenticacion` (contraseña inicial obligatoria de cambiar).
- **Fuentes:** RF-SEG-05..07; HU-ADM-02, HU-ADM-03; MODELO_DATOS §2; revisión de F0-3 (2026-12-16).
- **Depende de:** F0-5.

### F0-7 `agregar-parametros-sistema`
- **Objetivo:** tabla `parametro` con sus valores iniciales (MODELO_DATOS §9), pantalla de edición auditada y configuración de destinatarios por evento.
- **Capabilities:** New `parametros`.
- **Fuentes:** HU-ADM-04; MODELO_DATOS §9.
- **Depende de:** F0-4 (puede hacerse en paralelo con F0-5 y F0-6).

---

## Fase 1 — Inventario (recuperar el control)

### F1-1 `agregar-catalogo-items`
- **Objetivo:** ítems de tipo insumo o equipo, categorías, `es_importante`, stock mínimo por location y visibilidad para el solicitante (solo los activos).
- **Capabilities:** New `catalogo`. **Fuentes:** SRS §4.1; HU-CAT-01. **Depende de:** F0-7.

### F1-2 `agregar-equipos-serializados`
- **Objetivo:** alta y edición de equipos con serie única por empresa, `codigo_etiqueta` automático, condición física y disponibilidad (solo los estados que este cambio usa: `DISPONIBLE`, `BLOQUEADO` y `DADO_DE_BAJA` manual), y ficha del equipo.
- **Capabilities:** New `equipos`. **Fuentes:** SRS §4.1; HU-CAT-02; DIAGRAMAS §10. **Depende de:** F1-1.
- **Fuera de alcance:** los estados de reserva, préstamo, asignación, incidencia y reparación (los agregan F2-4, F2-5, F3-1 y F3-3).

### F1-3 `agregar-kardex-e-ingresos`
- **Objetivo:** construir el kardex inmutable (con un trigger en la base de datos) y los saldos de `stock_location` con `CHECK >= 0`.
  - `ServicioStock` como **único** punto de entrada para mover stock.
  - Ingresos por compra (con N.º de OC) y por inventario inicial.
  - Consulta del kardex y del stock en pantalla.
- **Capabilities:** New `kardex`. **Fuentes:** RF-KAR-01, RF-KAR-02; HU-KAR-01 (CA2 queda fuera); MODELO_DATOS §3, §10. **Depende de:** F1-2.
- **Fuera de alcance:** la asignación de reservas pendientes al ingresar stock (llega en F2-2).

### F1-4 `agregar-traslados-entre-locations`
- **Capabilities:** New `traslados`. **Fuentes:** HU-KAR-02 (incluye la prueba de concurrencia). **Depende de:** F1-3.

### F1-5 `agregar-ajustes-inventario`
- **Capabilities:** New `ajustes-inventario`. **Fuentes:** RF-KAR-04; HU-KAR-03; parámetro `UMBRAL_AJUSTE_ANALISTA`. **Depende de:** F1-3.

### F1-6 `agregar-alertas-stock-minimo`
- **Objetivo:** bandeja de alertas (contador, filtros, deduplicación y autoresolución) con dos tipos iniciales: **stock mínimo** y **colaborador cesado con bienes**. El correo de stock mínimo se envía con un mecanismo simple; F2-8 lo migra al outbox.
- **Capabilities:** New `alertas`. **Fuentes:** RF-KAR-03; SRS §14.1; HU-KAR-04, HU-ALE-01; RF-SEG-07. **Depende de:** F1-3, F0-6.

### F1-7 `agregar-etiquetado-qr`
- **Capabilities:** New `etiquetado`. **Fuentes:** RF-ETQ-01..03; HU-ETQ-01, HU-ETQ-02. **Depende de:** F1-2. **Pendiente:** impresora y formato ZPL (D-05): entregar siempre el PDF y dejar el ZPL detrás de un parámetro.

### F1-8 `agregar-toma-inventario`
- **Objetivo:** campañas con conteo ciego, alta en conteo (que sirve como carga inicial), conciliación y aprobación. Al aprobar se ejecutan los **ajustes y traslados** y se genera un acta en PDF simple (sin firma: la firma llega en F2-3).
- **Capabilities:** New `toma-inventario`. **Fuentes:** RF-TOM-01..06; HU-TOM-01..03; DIAGRAMAS §8. **Depende de:** F1-4, F1-5, F1-7.
- **Fuera de alcance:** crear la incidencia `FALTANTE_INVENTARIO`. En este cambio, el equipo faltante queda como diferencia con `accion_propuesta = INCIDENCIA` y estado **pendiente**; F3-1 la convierte en incidencia. Tampoco incluye el conteo sin conexión (F4-4).

---

## Fase 2 — Solicitudes, préstamos y asignaciones

### F2-1 `agregar-solicitudes-y-aprobaciones`
- **Objetivo:** solicitudes propias o a nombre de un colaborador, reglas de aprobación de la Jefatura y máquina de estados hasta `APROBADA`, `RECHAZADA` o `ANULADA`, más el estado `EN_ATENCION` con el N.º de OC.
- **Capabilities:** New `solicitudes`. **Fuentes:** SRS §5.1..5.3; HU-SOL-01..03; DIAGRAMAS §2, §3. **Depende de:** F1-6.
- **Fuera de alcance:** las solicitudes entre empresas (F2-7), las reservas (F2-2) y las entregas (F2-4).

### F2-2 `agregar-reservas-stock`
- **Capabilities:** New `reservas-stock`; Modified `kardex` (al ingresar stock se asignan las reservas pendientes por prioridad y antigüedad, que es el CA2 de HU-KAR-01). **Fuentes:** RF-SOL-01..04; HU-SOL-04. **Depende de:** F2-1.

### F2-3 `agregar-actas-con-firma`
- **Objetivo:** servicio de actas en PDF con firma en canvas (receptor y analista), hash SHA-256 e inmutabilidad. Incluye volver a emitir con firma el acta de toma de inventario.
- **Capabilities:** New `actas-firma`; Modified `toma-inventario`. **Fuentes:** RF-ACT-01..03; HU-ACT-01. **Depende de:** F1-8. **Pendiente:** librería PDF (D-03).

### F2-4 `agregar-entregas-y-asignaciones`
- **Objetivo:** entrega de lo reservado por **consumo** y por **asignación** (con escaneo de serie), entrega parcial, acta de entrega y hoja de cargo del colaborador. Activa la verificación real de "colaborador cesado con bienes".
- **Capabilities:** New `entregas`, New `asignaciones`; Modified `equipos` (estados `RESERVADO` y `ASIGNADO`). **Fuentes:** HU-SOL-05 (consumo y asignación), HU-ASG-02; SRS §7; DIAGRAMAS §2. **Depende de:** F2-2, F2-3.
- **Fuera de alcance:** préstamos (F2-5) y devoluciones (F2-6).

### F2-5 `agregar-prestamos`
- **Objetivo:** entregas por préstamo (de equipos e insumos) dentro de la misma empresa, estados del préstamo, job de vencimiento cada 15 minutos (`POR_VENCER` y `VENCIDO`), prórrogas con historial y alertas de por vencer y vencido.
- **Capabilities:** New `prestamos`; Modified `entregas`, `equipos` (estado `PRESTADO`), `alertas`. **Fuentes:** SRS §6 (RF-PRE-01..05); HU-PRE-01, HU-PRE-02; DIAGRAMAS §4, §13. **Depende de:** F2-4.
- **Fuera de alcance:** recordatorios por correo (F2-8) y préstamos entre empresas (F2-7).

### F2-6 `agregar-devoluciones`
- **Objetivo:** verificación física (conforme, dañado o incompleto) con evidencia obligatoria cuando no es conforme, bloqueo del bien y aviso a la Jefatura, regularización de insumos como consumo y acta de devolución. Aplica a **préstamos y asignaciones**.
- **Capabilities:** New `devoluciones`; Modified `prestamos`, `asignaciones`. **Fuentes:** RF-PRE-06, RF-PRE-07; RF-ASG-02; HU-PRE-03, HU-PRE-04, HU-ASG-01; DIAGRAMAS §5. **Depende de:** F2-5.
- **Fuera de alcance:** derivar a una incidencia. La opción queda visible pero deshabilitada hasta F3-1.

### F2-7 `agregar-prestamos-inter-empresa`
- **Objetivo:** pedir el préstamo de un equipo a una empresa vinculada (solo equipos), con aprobación de la Jefatura propietaria, estado `PRESTADO_EMPRESA_VINCULADA`, kardex en la empresa propietaria, visibilidad para ambas y sugerencia de incidencia por no devolución.
- **Capabilities:** Modified `solicitudes`, `prestamos`, `control-acceso` (lectura entre vinculadas). **Fuentes:** RF-ORG-01, RF-ORG-02; HU-PRE-05; SRS §5.2. **Depende de:** F2-6.

### F2-8 `agregar-notificaciones-correo`
- **Objetivo:** outbox de correos con reintentos, plantillas HTML en es/en con enlace directo, eventos de SRS §14.2 y recordatorios recurrentes de préstamos vencidos. Migra el correo de stock mínimo de F1-6.
- **Capabilities:** New `notificaciones-correo`; Modified `alertas`. **Fuentes:** SRS §14.2; RNF-03. **Depende de:** F2-7. **Pendiente:** SMTP (D-04).

---

## Fase 3 — Incidencias, reparaciones y bajas

### F3-1 `agregar-incidencias`
- **Objetivo:**
  - Registro por el equipo de Soporte, con los 10 tipos y sus ítems afectados.
  - Evidencias base y evidencias por tipo (obligatorias para resolver), plazo de reporte con `reporte_tardio`, estado `EN_INCIDENCIA` y cierre de los préstamos o asignaciones afectados.
  - Notificación a los destinatarios configurados y estados hasta `EN_INVESTIGACION` / `ANULADA`.
  - Conversión de los faltantes pendientes de las tomas de inventario y habilitación de la derivación desde las devoluciones.
- **Capabilities:** New `incidencias`; Modified `equipos`, `prestamos`, `asignaciones`, `toma-inventario`, `devoluciones`, `alertas`, `notificaciones-correo`. **Fuentes:** SRS §8.1..8.3, RF-INC-06, RF-INC-12; HU-INC-01, HU-INC-02; DIAGRAMAS §6, §7. **Depende de:** F2-8.
- **Fuera de alcance:** resolución, cierre, responsabilidad, seguros y recuperación (F3-2).

### F3-2 `agregar-resolucion-incidencias`
- **Objetivo:** resultados (recuperado, reparación, baja, reposición o sin afectación), solicitud de cierre, aprobación de la Jefatura y, sobre `UMBRAL_MONTO_GERENCIA`, del **Aprobador Gerencial** (rol nuevo). Además: responsabilidad con monto atribuido (sin cobro), datos del seguro y recuperación posterior con el movimiento `RECUPERACION`.
- **Capabilities:** Modified `incidencias`, `control-acceso` (rol Aprobador Gerencial), `kardex` (`RECUPERACION`). **Fuentes:** RF-INC-07..11; HU-INC-03..06; DIAGRAMAS §6, §7.
- **Depende de:** F3-1.
- **Nota:** los resultados "reparación" y "baja" crean registros que F3-3 y F3-4 completan. Mientras tanto quedan en estado inicial.

### F3-3 `agregar-reparaciones`
- **Capabilities:** New `reparaciones`; Modified `equipos` (`EN_REPARACION_EXTERNA`), `alertas` (retorno vencido). **Fuentes:** SRS §9; HU-REP-01; DIAGRAMAS §9. **Depende de:** F3-2.

### F3-4 `agregar-bajas`
- **Capabilities:** New `bajas`; Modified `equipos`. **Fuentes:** SRS §10; HU-BAJ-01; DIAGRAMAS §9. **Depende de:** F3-2 (puede hacerse en paralelo con F3-3).

---

## Fase 4 — Reportes y operación en campo

### F4-1 `agregar-reportes-operativos`
- **Objetivo:** los reportes 1 a 6 de SRS §14.3 con filtros estándar y exportación a XLSX, CSV y PDF.
- **Capabilities:** New `reportes`. **Fuentes:** SRS §14.3; HU-RPT. **Depende de:** F3-4.

### F4-2 `agregar-reportes-gestion`
- **Objetivo:** los reportes 7 a 10: bienes por colaborador, incidencias, reparaciones y bajas, y tomas de inventario.
- **Capabilities:** Modified `reportes`. **Depende de:** F4-1.

### F4-3 `agregar-reportes-programados`
- **Capabilities:** Modified `reportes`. **Fuentes:** SRS §14.3 (envío programado); HU-RPT CA2. **Depende de:** F4-2.

### F4-4 `agregar-operacion-sin-conexion`
- **Objetivo:** PWA con caché de consulta por location, cola local con `Idempotency-Key` (conteos, devoluciones y borradores de incidencia), endpoint de sincronización, bandeja de conflictos e indicador de conexión, con las operaciones que requieren red deshabilitadas.
- **Capabilities:** New `operacion-sin-conexion`; Modified `interfaz-base`. **Fuentes:** SRS §15; HU-OFF-01..04; ARQUITECTURA §5; DIAGRAMAS §12. **Depende de:** F3-1.
- **Nota:** si las locations sin conectividad necesitan la primera toma de inventario sin conexión, adelantar una versión reducida (solo conteos) justo después de F1-8.

---

## Fase 5 — Integraciones

### F5-1 `agregar-api-terceros-lectura`
- **Capabilities:** New `api-terceros`. **Fuentes:** RF-SEG-08; HU-API-01; ARQUITECTURA §4.1. **Depende de:** F4-1. **Nota:** solo consulta (decisión D-07).

### F5-2 `agregar-sso-corporativo`
- **Capabilities:** Modified `autenticacion`. **Fuentes:** SRS §3.1 (fase posterior). **Depende de:** F0-3. **Nota:** confirmar el proveedor (Entra ID o Google) antes de proponer.

---

## V2 (no proponer en la V1)
- **App móvil** sobre la misma API.
- **Escritura de terceros** a través de la API.
