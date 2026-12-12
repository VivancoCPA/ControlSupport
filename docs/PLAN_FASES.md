# Plan de Fases — v2.0

> **Ejecución con OpenSpec:** cada fase está dividida en cambios concretos en `docs/openspec/BACKLOG_CAMBIOS.md` (F0-1 … F5-2). Este documento da la visión por fase; el backlog es lo que se propone en Claude Code.

El orden prioriza **recuperar el control del inventario** antes que el flujo de solicitudes: sin una línea base confiable (toma de inventario más etiquetado), el resto del sistema trabajaría sobre datos incorrectos.

| Fase | Objetivo | Alcance | Historias |
| :--- | :--- | :--- | :--- |
| **0. Fundaciones** | Esqueleto que se despliega | Repositorio, CI (lint, format, pruebas, prohibición de `FromSqlRaw`), Docker Compose, base de datos y migraciones, **API v1 con OpenAPI**, **JWT + refresh token**, contexto empresa/sede, RBAC, auditoría, parámetros, administración de empresas, localidades, vínculos, áreas, centros de costo, usuarios y colaboradores. **Frontend:** Angular 22 + Tailwind v4 + spartan/ui, tokens Airtable claro/oscuro, `config.json` en tiempo de ejecución, Transloco es/en, `ToastService`, `<app-date-input>`, layout (top-nav + sidebar), login | HU-ADM-*, HU-SEG-*, HU-UI-* |
| **1. Inventario (MVP-A)** | Saber qué hay y dónde | Catálogo, equipos, kardex, ingresos, traslados, ajustes con umbral, **etiquetado QR/código de barras**, **toma de inventario** (incluida la carga inicial), alerta de stock mínimo, consultas de stock y kardex en pantalla | HU-CAT-*, HU-KAR-*, HU-ETQ-*, HU-TOM-* |
| **2. Solicitudes y préstamos (MVP-B)** | Controlar las salidas | Solicitudes, aprobaciones, **reservas**, entregas (consumo, asignación y préstamo), **actas con firma**, préstamos de equipos e insumos, préstamos entre empresas, prórrogas, devoluciones, devolución de asignaciones, bandeja de alertas, jobs de vencimiento y correos | HU-SOL-*, HU-PRE-*, HU-ASG-*, HU-ACT-*, HU-ALE-* |
| **3. Incidencias** | Gestionar pérdidas, robos y siniestros | Incidencias completas (evidencias, plazo, responsabilidad, seguros, recuperación, notificaciones externas), reparaciones, bajas con acta, rol Aprobador Gerencial | HU-INC-*, HU-REP-*, HU-BAJ-* |
| **4. Reportes y campo** | Gestión y operación sin conexión | Los 10 reportes con exportación XLSX/CSV/PDF, reportes programados, **PWA sin conexión** (caché, cola de salida, sincronización, bandeja de conflictos) | HU-RPT-*, HU-OFF-* |
| **5. SSO e integraciones** | Ingreso con cuenta corporativa y acceso de terceros | OpenID Connect con Entra ID o Google; clientes de API para terceros, **solo consulta** (*client credentials* con scopes de lectura) | HU-SEG-SSO, HU-API-01 |

### V2 (fuera del alcance de la V1)
- **App móvil:** consume la misma API `/api/v1` (o `/v2` si hay cambios incompatibles). La tecnología se define al iniciar la V2. Debe cubrir al menos lo que hoy hace la PWA sin conexión: consulta por escaneo, conteos, devoluciones y borradores de incidencia.
- **Escritura de terceros:** se evalúa en la V2 si algún sistema externo necesita registrar datos.

**Nota sobre el modo sin conexión:** si las localidades sin conectividad necesitan hacer la primera toma de inventario sin conexión, conviene adelantar HU-OFF-01 a HU-OFF-03 (solo conteos) a la Fase 1.

## Criterio de "terminado" de cada fase
- Todas las historias de la fase cumplen sus criterios de aceptación.
- Hay pruebas de integración (con PostgreSQL real) para cada flujo que mueve stock, y las invariantes del modelo de datos (§10) pasan.
- Las migraciones se aplican desde cero y sobre la fase anterior.
- El despliegue funciona en QA con `docker compose up`.
- La documentación de `docs/` está actualizada si algo cambió.
