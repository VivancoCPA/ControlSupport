# Catálogo de Capacidades (OpenSpec) — v1.0

Este catálogo fija los **nombres de capability** que se usan en `openspec/specs/<capability>/spec.md` y en los deltas de cada cambio. La organización es **plana** (sin subcarpetas de dominio) y los nombres van en kebab-case y en español.

**Reglas**
- Una capability describe un **comportamiento duradero** del sistema, no el trabajo de un cambio.
- La primera vez que un cambio introduce una capability, va como **New Capability** (`## ADDED Requirements`). Los cambios posteriores que alteren sus requisitos la declaran como **Modified Capability** (`## MODIFIED`, `## ADDED` o `## REMOVED Requirements` sobre la misma ruta).
- Si hace falta una capability que no está aquí, el cambio la propone y **actualiza este catálogo** en el mismo cambio.

| Capability | Responsabilidad | Fuentes | Se introduce en | La modifican después |
| :--- | :--- | :--- | :--- | :--- |
| `plataforma-api` | Convenciones de la API: versionado `/api/v1`, OpenAPI, ProblemDetails con `code`, paginación, `Idempotency-Key`, CORS, rate limiting, health check, configuración externa | RNF-13, RNF-14, RNF-15; ARQUITECTURA §4.2, §4.5 | F0-1 | — |
| `interfaz-base` | Shell web: layout, tema claro/oscuro persistente, idioma es/en, formato de fecha `dd/MM/yyyy`, toasts, configuración en tiempo de ejecución | RNF-04, RNF-09..13; HU-UI-01..04; GUIA_FRONTEND | F0-2 | F0-3, F4-4 |
| `autenticacion` | Login, bloqueo por intentos, recuperación de contraseña, JWT + refresh rotativo, logout, cambio de contexto empresa/sede | RF-SEG-01..03, RF-SEG-09; HU-SEG-01..03; DIAGRAMAS §11 | F0-3 | F0-6, F5-2 |
| `control-acceso` | Matriz RBAC por rol y empresa, aislamiento entre empresas, excepción de lectura entre vinculadas | SRS §2.1, §3.2; RF-SEG-04 | F0-4 | F2-7 (lectura entre vinculadas), F3-2 (Aprobador Gerencial) |
| `auditoria` | Registro inmutable de quién, cuándo, desde dónde y qué cambió | RNF-01 | F0-4 | — |
| `organizacion` | Empresas, locations, vínculos entre empresas, áreas operativas, centros de costo | SRS §2, §4.2; HU-ADM-01 | F0-5 | — |
| `usuarios-colaboradores` | Usuarios y roles por empresa; colaboradores con o sin cuenta; cese con bienes a cargo | RF-SEG-05..07; HU-ADM-02, HU-ADM-03 | F0-6 | — |
| `parametros` | Parámetros configurables por empresa y destinatarios por evento | HU-ADM-04; MODELO_DATOS §9 | F0-7 | — |
| `catalogo` | Ítems (insumo o equipo), categorías, `es_importante`, stock mínimo por location | SRS §4.1; HU-CAT-01 | F1-1 | — |
| `equipos` | Activos serializados: serie única, condición física, disponibilidad, location y tenedor actual | SRS §4.1; HU-CAT-02; DIAGRAMAS §10 | F1-2 | F2-4, F2-5, F3-1, F3-3, F3-4 |
| `kardex` | Movimientos inmutables, saldos por ítem y location, ingresos de stock | RF-KAR-01, RF-KAR-02; HU-KAR-01 | F1-3 | F2-2, F3-2 |
| `traslados` | Traslados entre locations de la misma empresa (envío y recepción) | HU-KAR-02 | F1-4 | — |
| `ajustes-inventario` | Ajustes +/- con motivo y aprobación según umbral | RF-KAR-04; HU-KAR-03 | F1-5 | — |
| `alertas` | Bandeja de alertas: creación, deduplicación, resolución automática y severidad | RF-KAR-03; SRS §14.1; HU-KAR-04, HU-ALE-01 | F1-6 | F2-5, F2-8, F3-1, F3-3 |
| `etiquetado` | Generación e impresión de etiquetas QR/Code128; búsqueda por escaneo | RF-ETQ-01..03; HU-ETQ-01, HU-ETQ-02 | F1-7 | — |
| `toma-inventario` | Campañas de conteo ciego, alta en conteo, conciliación, aprobación y acta | RF-TOM-01..06; HU-TOM-01..03; DIAGRAMAS §8 | F1-8 | F2-3, F3-1 |
| `solicitudes` | Solicitudes, reglas de aprobación y máquina de estados | SRS §5.1..5.3; HU-SOL-01..03; DIAGRAMAS §2, §3 | F2-1 | F2-7 |
| `reservas-stock` | Reserva al aprobar, reserva parcial, asignación por prioridad y antigüedad, expiración | RF-SOL-01..04; HU-SOL-04 | F2-2 | — |
| `actas-firma` | Actas PDF inmutables con firma en pantalla y hash | RF-ACT-01..03; HU-ACT-01 | F2-3 | — |
| `entregas` | Entrega de lo reservado por consumo, asignación o préstamo; entrega parcial | HU-SOL-05; DIAGRAMAS §2 | F2-4 | F2-5 |
| `asignaciones` | Asignación permanente a colaboradores y hoja de cargo | SRS §7; HU-ASG-02 | F2-4 | F2-6, F3-1 |
| `prestamos` | Préstamos de equipos e insumos, vencimiento, prórroga y alertas de vencido | SRS §6; HU-PRE-01, HU-PRE-02; DIAGRAMAS §4, §13 | F2-5 | F2-6, F2-7, F3-1 |
| `devoluciones` | Verificación física de devoluciones de préstamos y asignaciones; regularización de insumos | RF-PRE-06, RF-PRE-07, RF-ASG-02; HU-PRE-03, HU-PRE-04, HU-ASG-01; DIAGRAMAS §5 | F2-6 | F3-1 |
| `notificaciones-correo` | Correos por evento, recordatorios recurrentes, plantillas es/en y reintentos | SRS §14.2 | F2-8 | F3-1 |
| `incidencias` | Registro, evidencias, plazo de reporte, investigación, resolución, cierre, responsabilidad, seguros y recuperación | SRS §8; HU-INC-01..06; DIAGRAMAS §6, §7 | F3-1 | F3-2 |
| `reparaciones` | Órdenes de reparación interna o externa y alerta de retorno vencido | SRS §9; HU-REP-01; DIAGRAMAS §9 | F3-3 | — |
| `bajas` | Propuesta y aprobación de bajas, acta y disposición final | SRS §10; HU-BAJ-01; DIAGRAMAS §9 | F3-4 | — |
| `reportes` | Reportes con filtros estándar, exportación XLSX/CSV/PDF y envío programado | SRS §14.3; HU-RPT-01..10 | F4-1 | F4-2, F4-3 |
| `operacion-sin-conexion` | Caché de consulta, cola de operaciones, sincronización idempotente y bandeja de conflictos | SRS §15; HU-OFF-01..04; DIAGRAMAS §12 | F4-4 | — |
| `api-terceros` | Clientes de API con *client credentials*, scopes de solo lectura y rate limiting | RF-SEG-08; HU-API-01 | F5-1 | — |
