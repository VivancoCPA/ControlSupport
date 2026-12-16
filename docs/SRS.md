# Especificación de Requerimientos del Sistema (SRS) — v2.0
## Sistema de Gestión de Inventario, Solicitudes, Préstamos e Incidencias de Soporte IT

| Versión | Fecha | Cambios |
| :--- | :--- | :--- |
| 1.0 | 2026-12-10 | Versión inicial (alto nivel). |
| 2.1 | 2026-12-11 | Autenticación con JWT Bearer y refresh token; API abierta a la app móvil y a terceros; i18n (es/en); modo oscuro persistente; fechas `dd/MM/yyyy`; toasts; configuración centralizada; prevención de SQL injection (§3.1, §16). |
| 2.0 | 2026-12-11 | Se agregan Incidencias (§8), Asignaciones y su devolución (§7), Reservas de stock (§5.4), Préstamo de insumos (§6), Reparaciones (§9), Bajas (§10), Toma de Inventario (§11), Etiquetado QR/Código de barras (§12), Actas con firma (§13), Colaboradores sin cuenta (§3.3), Operación sin conexión (§15) y el rol Aprobador Gerencial. Se elimina el reporte de stock valorizado. |

> Convención: los requisitos se identifican como `RF-<MÓDULO>-<NN>` (funcionales) y `RNF-<NN>` (no funcionales). Los supuestos que aún esperan confirmación están marcados con **[SUPUESTO]** y se listan en §17.

---

## 1. Propósito y Alcance
El sistema centraliza y controla el inventario de insumos y equipos del área de Soporte IT en las operaciones de un depósito de minerales (recepción, despachos, determinación de humedades, laboratorio y balanza). Cubre:

* La administración multiempresa, multilocalidad y de empresas vinculadas.
* Un catálogo que distingue insumos (controlados por cantidad) de equipos (serializados).
* El control de stock con kardex inmutable, reservas, puntos de reorden y tomas de inventario físico con conciliación.
* Solicitudes con aprobación condicional, entregas por consumo, asignación o préstamo, y la devolución de préstamos y asignaciones con verificación física.
* **Incidencias** (pérdida, hurto, robo, siniestro, daño, falla, faltante y no devolución), con evidencias, responsabilidad, seguros y recuperación.
* Reparaciones, bajas con acta, etiquetado QR o de código de barras y actas firmadas en PDF.
* Alertas, correos, reportes y operación en campo sin conexión.

**Fuera de alcance (v1):** la valorización contable del inventario, el módulo de compras y proveedores (solo se registra el número de OC como referencia), la integración con ERP, el cobro o descuento al responsable de una incidencia y el SSO corporativo (previsto para una fase posterior).

---

## 2. Arquitectura Organizacional
### 2.1 Aislamiento y visibilidad
* **Empresa (tenant):** es el nivel principal de aislamiento. Cada empresa tiene su propio catálogo, stock, kardex, áreas, centros de costo, colaboradores, solicitudes, préstamos, asignaciones e incidencias.
* **Localidad (*location*):** dentro de una empresa, todas las localidades comparten la visibilidad del catálogo y del stock. Se permiten traslados entre ellas y la trazabilidad se mantiene por ubicación física.
* **Volumen de referencia:** unas 4 empresas, 4 localidades y 200 usuarios. El diseño no debe limitar el crecimiento.

### 2.2 Empresas vinculadas
* Las relaciones de vínculo pueden ser bidireccionales o dirigidas (A → B).
* **RF-ORG-01:** entre empresas vinculadas **solo se prestan equipos serializados**. Los insumos no se prestan ni se transfieren entre empresas.
* **RF-ORG-02:** el equipo prestado sigue perteneciendo al inventario y al kardex de la empresa propietaria. Su estado pasa a `PRESTADO_EMPRESA_VINCULADA` y se registran la empresa y la sede receptoras.
* **RF-ORG-03:** si ocurre una incidencia con un equipo prestado a una empresa vinculada, la incidencia pertenece a la empresa propietaria y la empresa receptora puede verla. **[SUPUESTO S-07]**

---

## 3. Seguridad, Identidad y Acceso
### 3.1 Autenticación (v1)
* **RF-SEG-01:** se ingresa con correo corporativo (único) y contraseña, almacenada con hash Argon2id. Un login correcto entrega un **access token JWT** (Bearer, de corta duración) y un **refresh token** (rotativo; en la base de datos solo se guarda su hash).
* **RF-SEG-02:** se aplica una política de contraseña configurable, el bloqueo tras N intentos fallidos y la recuperación mediante un token de un solo uso enviado por correo, con expiración.
* **RF-SEG-03:** si el usuario opera en más de una empresa o sede, selecciona el contexto al ingresar y puede cambiarlo. Cada cambio emite un nuevo access token.
* **RF-SEG-08:** la API la consumen la web, la **app móvil** y **sistemas de terceros**. Los terceros se registran como clientes de API con scopes y se autentican con *client credentials*. **[Pendiente D-07 / D-08]**
* **RF-SEG-09:** cerrar sesión revoca el refresh token. El administrador puede revocar todas las sesiones de un usuario.
* **Fase posterior:** SSO corporativo (Microsoft Entra ID o Google), que complementa a la contraseña.

### 3.2 Matriz de roles (RBAC)

| Funcionalidad | Admin. Sistema | Jefatura IT | Analista IT | Aprobador Gerencial | Usuario Solicitante |
| :--- | :---: | :---: | :---: | :---: | :---: |
| Empresas, localidades y vínculos | Total | Lectura | Lectura | — | — |
| Usuarios, roles, áreas, centros de costo y colaboradores | Total | Lectura (colaboradores: total) | Colaboradores: crear/editar | — | — |
| Parámetros del sistema (plazos, umbrales, destinatarios) | Total | Total | Lectura | — | — |
| Catálogo de insumos y equipos | Total | Total | Total | — | Lectura (activos) |
| Ingresos de stock y traslados | Total | Total | Total | — | — |
| Ajustes de inventario | Total | Aprobar / Ejecutar | Ejecutar bajo umbral; si no, solicitar | — | — |
| Toma de inventario | Total | Planificar / Aprobar | Contar / Conciliar | — | — |
| Etiquetas (generar e imprimir) | Total | Total | Total | — | — |
| Crear solicitudes | Total | Total | Total (propias y "a nombre de") | — | Propias |
| Ver solicitudes | Todas | Empresa | Empresa | — | Propias |
| Aprobar solicitudes críticas o entre empresas | Total | Total | — | — | — |
| Entregar, registrar préstamos y asignaciones | Total | Total | Total | — | — |
| Devoluciones y prórrogas | Total | Total | Total | — | — |
| **Registrar y gestionar incidencias** | Total | Total | Total | Lectura de las que debe aprobar | — |
| **Aprobar cierre de incidencias** | Total | Total | — | Sobre el umbral de monto | — |
| Reparaciones | Total | Total | Total | — | — |
| Bajas (proponer / aprobar) | Total | Aprobar | Proponer | Sobre el umbral de monto | — |
| Reportes y exportación | Todos | Todos | Operativos | Incidencias y bajas | Historial propio |
| Alertas y reportes programados | Total | Total | Lectura | — | — |
| Auditoría (consulta) | Lectura | — | — | — | — |

* **Aprobador Gerencial** (nuevo): perfil de Gerencia o Administración que aprueba el cierre de incidencias y las bajas cuyo monto estimado supera el umbral configurado (`UMBRAL_MONTO_GERENCIA`).
* **Permisos con nombre (F0-4):** cada celda de esta matriz se implementa como un permiso con nombre (`INCIDENCIAS_GESTIONAR`, `AJUSTES_APROBAR`, `AUDITORIA_LEER`…) en `MatrizPermisos` de la API. Los endpoints exigen permisos, no roles; la sesión y `GET /perfil` devuelven los permisos del contexto activo, que la web usa para el menú y las rutas. La auditoría solo es inmutable y de consulta: nadie la edita ni la borra.
* **RF-SEG-04:** solo el equipo de Soporte (Admin, Jefatura IT y Analista IT) puede registrar incidencias.

### 3.3 Colaboradores sin cuenta
* **RF-SEG-05:** el sistema mantiene un maestro de **Colaboradores** (DNI o código de trabajador, nombre, empresa, área, centro de costo, correo opcional y estado). Un colaborador puede o no estar vinculado a un usuario del sistema.
* **RF-SEG-06:** Soporte puede registrar solicitudes, entregas, préstamos y asignaciones **a nombre de** un colaborador sin cuenta. Queda registrado quién lo hizo y para quién.
* **RF-SEG-07:** cuando un colaborador se inactiva (cese) y aún tiene préstamos o asignaciones activos, se genera una alerta crítica.

---

## 4. Catálogo y Kardex
### 4.1 Tipos de ítem
1. **Insumos:** se controlan por cantidad (unidad, caja, paquete, metro). Atributos: SKU o código interno, nombre, descripción, categoría, unidad de medida, `es_importante`, stock mínimo por localidad y estado.
2. **Equipos:** se controlan de forma individual por número de serie (único por empresa) y por marca y modelo. Pueden tener un código de activo fijo opcional.
   * **Condición física:** `OPERATIVO`, `EN_REVISION`, `EN_REPARACION`, `INOPERATIVO`.
   * **Disponibilidad:** `DISPONIBLE`, `RESERVADO`, `ASIGNADO`, `PRESTADO`, `PRESTADO_EMPRESA_VINCULADA`, `BLOQUEADO`, `EN_INCIDENCIA`, `EN_REPARACION_EXTERNA`, `DADO_DE_BAJA`.

### 4.2 Contexto operativo
Todo consumo, entrega, préstamo, asignación o incidencia queda vinculado de forma obligatoria a una localidad, un área operativa y un centro de costo.

### 4.3 Kardex
* **RF-KAR-01:** cada movimiento es transaccional e inmutable. No se borra ni se edita; una corrección se hace con un movimiento inverso.
* **RF-KAR-02:** tipos de movimiento:

| Código | Efecto |
| :--- | :--- |
| `ENTRADA_COMPRA` | + disponible (con N.º de OC opcional) |
| `ENTRADA_INVENTARIO_INICIAL` | + disponible (carga inicial o alta durante un conteo) |
| `TRASLADO_SALIDA` / `TRASLADO_ENTRADA` | − origen / + destino (misma empresa) |
| `SALIDA_CONSUMO` | − reservado (insumo consumido) |
| `SALIDA_ASIGNACION` / `ENTRADA_DEVOLUCION_ASIGNACION` | Equipo a `ASIGNADO` / retorno según su estado físico |
| `SALIDA_PRESTAMO` / `ENTRADA_DEVOLUCION_PRESTAMO` | − reservado + prestado / retorno según su estado físico |
| `CONVERSION_PRESTAMO_CONSUMO` | Insumo prestado no devuelto que se regulariza como consumo |
| `AJUSTE_POSITIVO` / `AJUSTE_NEGATIVO` | Corrección por conteo o merma, con motivo y aprobación según umbral |
| `BLOQUEO` / `DESBLOQUEO` | Disponible ↔ bloqueado |
| `INGRESO_INCIDENCIA` | Pasa a `EN_INCIDENCIA` |
| `BAJA` | Salida definitiva |
| `RECUPERACION` | Revierte una baja por incidencia y el bien vuelve como `BLOQUEADO` / `EN_REVISION` |
| `SALIDA_REPARACION` / `ENTRADA_REPARACION` | Envío a un proveedor externo y su retorno |

* **RF-KAR-03 (punto de reorden):** se configura un stock mínimo por ítem y por localidad. Cuando `disponible libre <= stock mínimo`, el sistema genera una alerta.
* **RF-KAR-04 (umbral de ajuste):** el Analista IT ejecuta directamente un ajuste si el ítem no es `es_importante` y la cantidad absoluta no supera `UMBRAL_AJUSTE_ANALISTA`. En cualquier otro caso, el ajuste queda pendiente de aprobación de la Jefatura IT. **[SUPUESTO S-05]**

---

## 5. Solicitudes
### 5.1 Datos
* **Cabecera:** código autogenerado, empresa, localidad de destino, solicitante (usuario) y **beneficiario (colaborador)**, área, centro de costo, tipo de atención (`CONSUMO`, `ASIGNACION` o `PRESTAMO`), prioridad (`BAJA`, `MEDIA`, `ALTA`, `CRITICA`), fecha requerida, fecha y hora estimada de devolución (obligatoria si es préstamo), justificación y adjuntos.
* **Detalle:** ítem, cantidad, descripción y empresa propietaria (en préstamos de equipos entre empresas vinculadas).

### 5.2 Reglas de aprobación
* **Flujo directo:** si ningún ítem es `es_importante` y todo pertenece a la misma empresa, la solicitud pasa de `REGISTRADA` a `APROBADA`.
* **Requiere a la Jefatura IT** si se cumple al menos una de estas condiciones: (1) algún ítem es `es_importante`; (2) es un préstamo de un equipo de una empresa vinculada. En ese caso aprueba la Jefatura de la empresa propietaria.

### 5.3 Estados
`BORRADOR → REGISTRADA → (PENDIENTE_APROBACION → APROBADA | RECHAZADA) | APROBADA → EN_ATENCION → ATENDIDA_PARCIAL → ATENDIDA`. La solicitud puede pasar a `ANULADA` (con motivo) desde `BORRADOR`, `REGISTRADA`, `PENDIENTE_APROBACION` o `APROBADA`. Al entrar en `EN_ATENCION` se puede registrar el número de OC si se está esperando una compra.

### 5.4 Reservas de stock (nuevo)
* **RF-SOL-01:** al pasar a `APROBADA`, el sistema **reserva** la cantidad disponible en la localidad de destino, o en la que defina Soporte. La reserva no es un movimiento de kardex: mueve la cantidad de *disponible libre* a *reservado*.
* **RF-SOL-02:** si el stock no alcanza, se reserva lo que haya y el resto queda pendiente. Cuando entra stock nuevo, las reservas pendientes se atienden por prioridad y luego por antigüedad. **[SUPUESTO S-06]**
* **RF-SOL-03:** en los equipos, la reserva es por cantidad del modelo. La serie concreta se elige al entregar.
* **RF-SOL-04:** la reserva se libera si la solicitud se anula o se rechaza, o si vence sin atenderse (`DIAS_EXPIRACION_RESERVA`, configurable).

---

## 6. Préstamos (equipos e insumos)
* **RF-PRE-01:** todo préstamo nace de una solicitud de tipo `PRESTAMO` en el momento de la entrega, y su fecha y hora de devolución son obligatorias.
* **RF-PRE-02:** se pueden **prestar insumos** (cables, adaptadores, etc.) dentro de la misma empresa. Se controlan por cantidad.
* **RF-PRE-03:** estados: `ACTIVO`, `POR_VENCER` (ventana configurable), `VENCIDO`, `DEVUELTO_CONFORME`, `DEVUELTO_CON_OBSERVACIONES` y `CERRADO_POR_INCIDENCIA`.
* **RF-PRE-04 (prórroga):** el Analista o la Jefatura registra la nueva fecha y el motivo, y queda el historial de prórrogas.
* **RF-PRE-05 (vencido):** el préstamo pasa a `VENCIDO` automáticamente. Se mantiene una alerta persistente con recordatorios por correo hasta que se devuelva, se prorrogue o se cierre por una incidencia.
* **RF-PRE-06 (devolución):** para cada serie (o cantidad, en insumos) se registra su estado: `CONFORME`, `DANADO` o `INCOMPLETO`. Las observaciones y la evidencia son obligatorias si el estado no es `CONFORME`. Lo conforme vuelve a disponible; lo dañado o incompleto queda `BLOQUEADO` y se notifica a la Jefatura.
* **RF-PRE-07 (insumos no devueltos):** si falta una cantidad de un insumo prestado, Soporte la regulariza como **consumo** (`CONVERSION_PRESTAMO_CONSUMO`, con motivo) o abre una **incidencia**.
* **RF-PRE-08 (no devolución entre empresas):** si un préstamo a una empresa vinculada sigue vencido después de `DIAS_ESCALAMIENTO_NO_DEVOLUCION`, se sugiere abrir una incidencia de tipo `NO_DEVOLUCION_EMPRESA_VINCULADA`.

---

## 7. Asignaciones (nuevo)
* **RF-ASG-01:** una solicitud de tipo `ASIGNACION` entrega un equipo, o un insumo duradero, de manera **permanente** a un colaborador, sin fecha de vencimiento.
* **RF-ASG-02 (devolución de asignación):** se activa por cese, cambio de área, renovación del equipo o decisión de Soporte. Sigue la misma verificación física que la devolución de un préstamo (§6, RF-PRE-06) y genera un acta.
* **RF-ASG-03:** se puede consultar en cualquier momento qué tiene asignado cada colaborador. Esta vista sirve como "hoja de cargo" para RR. HH. al momento del cese.

---

## 8. Incidencias (nuevo)
### 8.1 Tipos

| Código | Descripción | Evidencia obligatoria adicional |
| :--- | :--- | :--- |
| `PERDIDA` | Extravío sin indicios de delito | — |
| `HURTO` | Sustracción sin violencia | Denuncia policial |
| `ROBO` | Sustracción con violencia o amenaza | Denuncia policial |
| `SINIESTRO` | Incendio, inundación, sismo, colapso o accidente vehicular | Informe de Seguridad Patrimonial |
| `DANO_MAL_USO` | Daño por uso indebido | — |
| `DANO_ACCIDENTAL` | Daño operativo no intencional | — |
| `DANO_AMBIENTAL` | Polvo mineral, humedad, corrosión o reactivos de laboratorio | — |
| `FALLA_TECNICA` | Desgaste o falla sin responsable | — |
| `FALTANTE_INVENTARIO` | Diferencia detectada en una toma de inventario | Acta de conciliación (se adjunta automáticamente) |
| `NO_DEVOLUCION_EMPRESA_VINCULADA` | Préstamo entre empresas no devuelto | — |

* **RF-INC-01:** una incidencia afecta uno o más ítems. Los equipos se identifican por serie y los insumos por cantidad y localidad.
* **RF-INC-02:** solo el equipo de Soporte puede registrarla (RF-SEG-04).
* **RF-INC-03 (evidencia base):** siempre se exigen fotos (del bien o del lugar) y el informe del responsable o del colaborador involucrado.
* **RF-INC-04 (evidencia por tipo):** la evidencia adicional de la tabla puede faltar al momento de registrar la incidencia, pero **es obligatoria para resolverla**. Si sigue faltando después de `DIAS_ALERTA_EVIDENCIA_PENDIENTE`, se genera una alerta. **[SUPUESTO S-08]** La denuncia policial incluye su número, la comisaría, la fecha y el archivo.

### 8.2 Datos
Código autogenerado, tipo, empresa, localidad, área, centro de costo, **fecha y hora de ocurrencia**, fecha y hora de reporte, lugar, descripción de los hechos, colaborador o empresa involucrados, préstamo o asignación de origen (si aplica), **monto estimado de afectación** (se ingresa manualmente, porque no hay valorización), ítems afectados y adjuntos.

### 8.3 Plazo de reporte
* **RF-INC-05:** si `fecha_reporte − fecha_ocurrencia > PLAZO_REPORTE_INCIDENCIA_HORAS` (por defecto **72 h**, configurable), la incidencia se marca como **reporte tardío**, se alerta a la Jefatura IT y el indicador aparece en los reportes.

### 8.4 Flujo de estados

```text
[REPORTADA] ──> [EN_INVESTIGACION] ──> [RESUELTA] ──> [PENDIENTE_APROBACION_CIERRE] ──> [CERRADA]
     │                                                         │ (rechazo: vuelve a EN_INVESTIGACION)
     └──(registrada por error, con motivo)──> [ANULADA]
```

* **RF-INC-06 (efecto en stock al reportar):** los ítems afectados pasan a `EN_INCIDENCIA` (movimiento `INGRESO_INCIDENCIA`) y salen del stock disponible. Si el bien estaba prestado o asignado, ese préstamo o asignación se cierra como `CERRADO_POR_INCIDENCIA`.
* **RF-INC-07 (resolución):** se elige uno de estos resultados:
  * `RECUPERADO`: el bien vuelve como `BLOQUEADO` / `EN_REVISION` hasta su liberación técnica.
  * `REPARACION`: se abre una orden de reparación (§9).
  * `BAJA`: se genera una propuesta de baja (§10).
  * `REPOSICION`: se registra la reposición (con su ingreso o una referencia a la OC) y se da de baja el bien original.
  * `SIN_AFECTACION`: por ejemplo, un faltante que resultó ser un error de registro.
* **RF-INC-08 (aprobación del cierre):** la Jefatura IT aprueba el cierre. Si `monto_estimado > UMBRAL_MONTO_GERENCIA`, se requiere además la aprobación del **Aprobador Gerencial**.

### 8.5 Responsabilidad (solo registro)
* **RF-INC-09:** se registran la determinación (`SIN_RESPONSABLE`, `TRABAJADOR`, `EMPRESA_VINCULADA`, `TERCERO` o `POR_DETERMINAR`), el responsable, el **monto atribuido** y el sustento. El sistema **no procesa cobros ni descuentos**.

### 8.6 Seguros (opcional)
* **RF-INC-10:** se pueden registrar la aseguradora, la póliza, el N.º de siniestro, la fecha de reclamo, el deducible, el monto indemnizado y el estado del reclamo (`NO_APLICA`, `EN_TRAMITE`, `INDEMNIZADO` o `RECHAZADO`).

### 8.7 Recuperación posterior
* **RF-INC-11:** si un bien dado de baja por una incidencia aparece después, se **reactiva el mismo registro** con el movimiento `RECUPERACION`. Ingresa como `BLOQUEADO` / `EN_REVISION` y queda vinculado a la incidencia original, que se reabre o recibe una anotación.

### 8.8 Notificaciones externas
* **RF-INC-12:** cada tipo de incidencia tiene una **lista de destinatarios configurable** (por ejemplo, Seguridad Patrimonial para hurto, robo y siniestro; Administración cuando se supera el umbral de monto). **[SUPUESTO S-01]**

---

## 9. Reparaciones (nuevo, submódulo simple)
* **RF-REP-01:** una orden de reparación registra el equipo, el origen (devolución dañada, incidencia o revisión), el tipo (`INTERNA` o `EXTERNA`), el proveedor (texto), si aplica la garantía, el costo (opcional, solo informativo), la fecha de envío, la fecha estimada y la fecha real de retorno, el diagnóstico y el resultado.
* **RF-REP-02:** estados: `ABIERTA`, `ENVIADA_PROVEEDOR`, `EN_DIAGNOSTICO`, `REPARADA`, `IRREPARABLE` y `CERRADA`. Si el resultado es `REPARADA`, el equipo se libera a disponible. Si es `IRREPARABLE`, se propone una baja.
* **RF-REP-03:** si se supera la fecha estimada de retorno, se genera una alerta.

## 10. Bajas (nuevo)
* **RF-BAJ-01:** un Analista propone la baja; la Jefatura IT la aprueba, junto con el Aprobador Gerencial si se supera el umbral de monto. **[SUPUESTO S-02]**
* **RF-BAJ-02:** al aprobarse, se genera un **acta de baja** en PDF con firma y se registra el movimiento `BAJA`.
* **RF-BAJ-03:** se registra la disposición final (`RAEE`, `DONACION`, `VENTA`, `DESTRUCCION`, `DEVOLUCION_PROVEEDOR` o `PENDIENTE`) junto con su fecha y documento. **[SUPUESTO S-02]**

## 11. Toma de Inventario (nuevo — recupera el control)
* **RF-TOM-01:** una campaña se define por localidad (total o parcial por categoría) y pasa por los estados `PLANIFICADA`, `EN_CONTEO`, `EN_CONCILIACION`, `PENDIENTE_APROBACION`, `CERRADA` y `ANULADA`.
* **RF-TOM-02 (conteo ciego):** el contador escanea el QR o el código de barras, o busca el ítem, e ingresa la cantidad. El sistema **no muestra** el saldo esperado.
* **RF-TOM-03:** durante el conteo, los movimientos de la localidad se **bloquean** (parametrizable: bloqueo total o corte por fecha y hora).
* **RF-TOM-04 (alta en conteo):** un equipo físico que no existe en el sistema se da de alta durante el conteo con el movimiento `ENTRADA_INVENTARIO_INICIAL`. Así se hace la **carga inicial**: la primera campaña de cada localidad funciona como inventario inicial.
* **RF-TOM-05 (conciliación):** el sistema compara lo contado con lo esperado. Las diferencias de insumos generan propuestas de ajuste. Un equipo no encontrado genera una **incidencia `FALTANTE_INVENTARIO`** propuesta. Un equipo encontrado en otra localidad genera un traslado propuesto.
* **RF-TOM-06:** la Jefatura IT aprueba la conciliación y se emite el acta de toma de inventario en PDF.

## 12. Etiquetado (nuevo)
* **RF-ETQ-01:** el sistema genera etiquetas con **QR o código de barras** (Code128) para cada equipo (código interno y serie) y para cada insumo (SKU, para la ubicación en estantería).
* **RF-ETQ-02:** las etiquetas se imprimen en lote, en PDF con formato de hoja de etiquetas, o en **ZPL** para impresoras térmicas. **[SUPUESTO S-04]**
* **RF-ETQ-03:** se puede escanear en entregas, devoluciones, traslados y conteos, con lector USB (que actúa como teclado) o con la cámara del móvil o la tablet.

## 13. Actas y firma (nuevo)
* **RF-ACT-01:** el sistema genera un acta en PDF para la **entrega** (préstamo, asignación o consumo de ítems importantes), la **devolución**, la **baja** y la **toma de inventario**.
* **RF-ACT-02:** las actas llevan una **firma digital simple**, trazada en pantalla (tablet o móvil) por el receptor y el analista. Se guardan la imagen de la firma, la fecha y hora, el usuario y el hash SHA-256 del PDF. El acta firmada es inmutable.
* **RF-ACT-03:** un colaborador sin cuenta también puede firmar en el dispositivo del analista.

---

## 14. Alertas, Notificaciones y Reportes
### 14.1 Bandeja de alertas
Stock bajo el mínimo · préstamos por vencer y vencidos · solicitudes pendientes de aprobación · equipos bloqueados · **incidencias abiertas, reportes tardíos y evidencia pendiente** · **cierres pendientes de aprobación gerencial** · **reparaciones con retorno vencido** · **colaboradores cesados con bienes a su cargo** · **reservas por expirar** · **operaciones sin conexión con conflicto**.

### 14.2 Correos (plantillas HTML con enlace directo)
Se envían ante los cambios de estado de solicitudes, préstamos e incidencias, las aprobaciones pendientes, los vencimientos (con recordatorios recurrentes), el stock mínimo y los destinatarios externos por tipo de incidencia.

### 14.3 Reportes
Todos se filtran por empresa, localidad, área, centro de costo, categoría o ítem, usuario o colaborador y rango de fechas. Se exportan a XLSX, CSV y PDF, y se pueden enviar programados (diario, semanal o mensual).

1. **Stock actual físico:** disponible, reservado, prestado, asignado, bloqueado, en incidencia y en reparación. *(Se elimina la versión valorizada.)*
2. Reposición (bajo stock mínimo).
3. Kardex detallado.
4. Solicitudes y SLA.
5. Préstamos activos y vencidos.
6. Consumo por área y colaborador.
7. **Bienes por colaborador** (hoja de cargo).
8. **Incidencias:** por tipo, estado, localidad, responsable, reportes tardíos, montos estimados y atribuidos, y seguros.
9. **Reparaciones y bajas.**
10. **Resultados de tomas de inventario:** exactitud y diferencias.

---

## 15. Operación sin conexión (nuevo)
* **RF-OFF-01:** la aplicación web funciona como **PWA**. En las zonas sin conectividad permite **[SUPUESTO S-03]**:
  * consultar la ficha de un equipo o insumo escaneando su código (con caché local de la localidad);
  * **registrar conteos** de una toma de inventario;
  * registrar **devoluciones** (estado físico, fotos y firma);
  * crear **borradores de incidencia** con fotos.
* **RF-OFF-02:** las **entregas, aprobaciones y ajustes requieren conexión**, porque dependen de reservas y saldos que el servidor debe validar.
* **RF-OFF-03:** las operaciones hechas sin conexión se guardan en una cola local y se sincronizan al recuperar la conexión, con una clave de idempotencia. El servidor valida cada una; si hay un conflicto (por ejemplo, el equipo cambió de estado mientras tanto), la operación va a una bandeja de conflictos para que Soporte la resuelva.

---

## 16. Requerimientos No Funcionales
* **RNF-01 Auditoría:** toda creación, cambio de estado, aprobación, ajuste, prórroga o firma registra el usuario, la fecha y hora en UTC (se muestra en America/Lima) y la IP u origen (incluido "sincronización sin conexión").
* **RNF-02 Integridad:** las operaciones que afectan stock, kardex, reservas o estados se ejecutan en transacciones ACID, con bloqueo de fila sobre los saldos. Nunca puede haber saldos negativos.
* **RNF-03 Jobs:** cada 15 minutos se evalúan vencimientos, expiración de reservas, reportes tardíos y evidencia pendiente; además se ejecutan los recordatorios y los reportes programados.
* **RNF-04 Usabilidad:** interfaz web responsive (escritorio, tablet y móvil) con renderizado en el cliente (CSR) y el sistema de diseño de estilo Airtable (`docs/DESIGN-airtable.md`, adaptado según `docs/GUIA_FRONTEND.md`).
* **RNF-09 Idiomas:** español por defecto e inglés disponible, con cambio de idioma sin recargar (i18n). La preferencia persiste por usuario.
* **RNF-10 Tema:** modo claro y oscuro. Por defecto sigue al sistema operativo; si el usuario elige otro, la elección persiste.
* **RNF-11 Fechas:** se ingresan y muestran en formato `dd/MM/yyyy` (`dd/MM/yyyy HH:mm` con hora) y la zona horaria es America/Lima. La API intercambia fechas en ISO 8601 (UTC).
* **RNF-12 Mensajes:** los resultados de las acciones se comunican con toasts. Los errores de validación se muestran junto al campo.
* **RNF-13 Configuración:** ningún valor de entorno (URL de la API, cadenas de conexión, plazos técnicos) se escribe en el código. Viven en archivos de configuración o variables de entorno, y la web lee su configuración en tiempo de ejecución.
* **RNF-14 Seguridad de la API:** se previene SQL injection con consultas parametrizadas (sin SQL concatenado); se valida toda entrada; se aplican rate limiting, CORS con lista blanca y HTTPS obligatorio; y se cubren los riesgos de OWASP API Top 10.
* **RNF-15 API documentada:** OpenAPI 3.1 versionada (`/api/v1`), con errores en formato ProblemDetails y códigos estables, para la app móvil y los terceros.
* **RNF-05 Despliegue:** en un **servidor propio de la empresa (on-premise)**. **[SUPUESTO S-09]**
* **RNF-06 Respaldo:** backup diario de la base de datos y de los adjuntos, con una retención configurable.
* **RNF-07 Adjuntos:** límite de tamaño configurable (sugerido: 10 MB por archivo); las imágenes se comprimen en el cliente.
* **RNF-08 Rendimiento:** con unos 200 usuarios, las pantallas de consulta deben responder en menos de 2 s (p95).

---

## 17. Supuestos y decisiones pendientes
| ID | Tema | Supuesto adoptado (se aplica si no se indica otra cosa) |
| :--- | :--- | :--- |
| S-01 | Notificación externa de incidencias (pregunta 11) | Lista de destinatarios configurable por tipo de incidencia y por umbral de monto. |
| S-02 | Bajas (pregunta 18) | Acta PDF y aprobación de la Jefatura IT (más el Aprobador Gerencial sobre el umbral). La disposición final se registra con opciones. |
| S-03 | Alcance sin conexión | Consulta, conteos, devoluciones y borradores de incidencia funcionan sin conexión. Las entregas, aprobaciones y ajustes solo funcionan con conexión. |
| S-04 | Impresora de etiquetas | Salida en PDF siempre y en ZPL si hay impresoras térmicas Zebra. Falta confirmar el modelo y el tamaño de la etiqueta. |
| S-05 | Umbral de ajuste del Analista | Se mide en unidades (no en dinero, porque no hay valorización). Valor inicial: 5 unidades. Los ítems `es_importante` siempre requieren a la Jefatura. |
| S-06 | Stock insuficiente al aprobar | Reserva parcial; el resto se atiende por prioridad y antigüedad cuando entra stock. |
| S-07 | Incidencia con un equipo prestado entre empresas | Pertenece a la empresa propietaria y la receptora puede verla. |
| S-08 | Evidencia por tipo | Obligatoria para resolver, no para reportar. |
| S-09 | Servidor on-premise | Linux con Docker Compose (alternativa: Windows Server con IIS). Falta confirmar el sistema operativo, el servidor SMTP interno y el certificado TLS. |
| S-10 | Valor de `UMBRAL_MONTO_GERENCIA` | Parámetro configurable en PEN. Falta definir su valor inicial. |
| S-11 | Terceros que consumen la API (D-07) | ✅ **Confirmado (2026-12-11):** en la V1, los terceros solo tienen acceso de **consulta** (scopes de lectura). |
| S-12 | App móvil (D-08) | ✅ **Confirmado (2026-12-11):** la app móvil es parte de la **V2**. En la V1, la API queda preparada y la PWA cubre el trabajo sin conexión. |
| S-13 | Fechas en inglés (D-09) | ✅ **Confirmado (2026-12-11):** `dd/MM/yyyy` en ambos idiomas. |

> Los diagramas de flujo y de estados de los procesos están en `docs/DIAGRAMAS.md`.
