# Historias de Usuario y Criterios de Aceptación — v2.0

Formato: **Como** <rol> **quiero** <acción> **para** <beneficio>. Los criterios de aceptación (CA) están escritos para convertirse en pruebas automatizadas. Las referencias `RF-*` apuntan a `SRS.md`.

---

## Fase 0 — Fundaciones

### HU-SEG-01 Iniciar sesión
Como usuario, quiero ingresar con mi correo y contraseña para acceder según mi rol.
- CA1: Con credenciales válidas, la API devuelve un access token JWT (15 min) y un refresh token (en la web, como cookie HttpOnly). Si el usuario tiene varias empresas o sedes, se le pide elegir el contexto.
- CA4: Un access token vencido se renueva automáticamente con el refresh token. Reutilizar un refresh token ya rotado revoca toda la familia y obliga a iniciar sesión.
- CA5: En la web, el access token nunca se guarda en `localStorage` ni en `sessionStorage`.
- CA2: Tras `INTENTOS_LOGIN_MAX` fallos, la cuenta se bloquea `MINUTOS_BLOQUEO_LOGIN` minutos y el intento queda auditado.
- CA3: El mensaje de error no revela si el correo existe.

### HU-SEG-02 Recuperar contraseña
- CA1: Se envía un token de un solo uso que expira en 60 minutos. En la base de datos solo se guarda su hash.
- CA2: La respuesta es la misma tanto si el correo existe como si no.

### HU-SEG-03 Cambiar de contexto empresa/sede
- CA1: Después del cambio, todas las consultas se filtran por la nueva empresa.

### HU-UI-01 Elegir tema claro u oscuro
Como usuario, quiero que la aplicación siga el tema de mi sistema operativo y poder fijar Claro u Oscuro.
- CA1: En el primer ingreso se aplica el tema del sistema operativo, y si este cambia, la aplicación lo sigue.
- CA2: La elección manual persiste después de recargar la página y en otros dispositivos (se guarda en el perfil).
- CA3: Al cargar la página no hay un destello del tema incorrecto.

### HU-UI-02 Cambiar de idioma
- CA1: El español es el idioma por defecto. Al cambiar a inglés, toda la interfaz se traduce sin recargar, incluidos los mensajes de error de la API.
- CA2: La preferencia de idioma persiste por usuario.

### HU-UI-03 Ingresar fechas
- CA1: Los campos de fecha aceptan y muestran `dd/MM/yyyy`. Una fecha inválida (por ejemplo, 31/02/2027) muestra un error junto al campo.
- CA2: La API recibe ISO 8601. Una fecha y hora ingresada como 11/12/2026 09:00 (Lima) llega como `2026-12-11T14:00:00Z`.

### HU-UI-04 Recibir avisos con toasts
- CA1: Las acciones exitosas y los errores del servidor se muestran como toasts traducidos. Los errores permanecen hasta que el usuario los cierra.

### HU-API-01 Integración de terceros
Como sistema de terceros autorizado, quiero obtener un token con *client credentials* para consultar la información permitida.
- CA1: Solo accede a los endpoints de sus scopes y a su empresa; en otro caso recibe 403.
- CA2: Las peticiones excesivas reciben 429.

### HU-ADM-01 Administrar empresas, localidades y vínculos
- CA1: El RUC es único. Un vínculo no puede apuntar a la misma empresa.
- CA2: Solo el Admin de Sistema puede escribir; la Jefatura y el Analista solo leen.

### HU-ADM-02 Administrar usuarios y roles
- CA1: Un usuario puede tener roles distintos en empresas distintas.

### HU-ADM-03 Administrar colaboradores
Como Analista IT, quiero registrar colaboradores (con o sin cuenta) para entregarles bienes.
- CA1: El documento es único por empresa.
- CA2: Al marcar a un colaborador como `CESADO` cuando tiene préstamos o asignaciones activos, se genera una alerta crítica (RF-SEG-07).

### HU-ADM-04 Configurar parámetros y destinatarios
- CA1: Los cambios quedan auditados con el valor anterior y el nuevo.

---

## Fase 1 — Inventario

### HU-CAT-01 Registrar un ítem de catálogo
- CA1: El código es único por empresa. El tipo `INSUMO` exige unidad de medida.
- CA2: Un ítem inactivo no aparece para los solicitantes.

### HU-CAT-02 Registrar un equipo serializado
- CA1: La serie es única por empresa.
- CA2: Se genera `codigo_etiqueta` automáticamente.

### HU-KAR-01 Registrar un ingreso de stock
- CA1: Genera `ENTRADA_COMPRA` con el saldo anterior y el nuevo, más el número de OC opcional.
- CA2: Si el ingreso cubre una reserva pendiente, la reserva se asigna por prioridad y antigüedad (RF-SOL-02).

### HU-KAR-02 Trasladar entre localidades
- CA1: Genera `TRASLADO_SALIDA` en el origen y, al recibirse, `TRASLADO_ENTRADA` en el destino.
- CA2: No permite trasladar más de lo disponible libre.
- CA3: Con dos traslados concurrentes del mismo saldo, solo uno tiene éxito (prueba de concurrencia).

### HU-KAR-03 Ajustar inventario
- CA1: El Analista ejecuta el ajuste directamente si el ítem no es importante y `|cantidad| <= UMBRAL_AJUSTE_ANALISTA`. En otro caso queda `PENDIENTE` para la Jefatura.
- CA2: El motivo es obligatorio. El kardex no se puede editar ni borrar.

### HU-KAR-04 Alerta de stock mínimo
- CA1: Cuando el disponible libre es menor o igual al stock mínimo, se crea una alerta activa (una sola por ítem y localidad) y se envía un correo a Analistas y Jefatura.
- CA2: La alerta se resuelve sola cuando el stock supera el mínimo.

### HU-ETQ-01 Generar e imprimir etiquetas
- CA1: Se pueden seleccionar varios equipos o insumos y obtener un PDF con QR o Code128 que incluya el código, el nombre y la serie.
- CA2: La salida en ZPL es opcional, según el parámetro de la impresora.

### HU-ETQ-02 Escanear para buscar
- CA1: Escanear con un lector USB o con la cámara abre la ficha del equipo o del insumo.

### HU-TOM-01 Planificar una toma de inventario
Como Jefatura IT, quiero crear una campaña por localidad para obtener una línea base confiable.
- CA1: Al iniciar el conteo, los movimientos de esa localidad se bloquean según `modo_bloqueo`.
- CA2: La campaña puede marcarse como `es_inventario_inicial`.

### HU-TOM-02 Contar (conteo ciego)
- CA1: El contador no ve el saldo esperado.
- CA2: Si escanea un equipo que no existe, puede darlo de alta en ese momento (`ENTRADA_INVENTARIO_INICIAL`).
- CA3: Si escanea dos veces la misma serie, no se cuenta doble.

### HU-TOM-03 Conciliar y aprobar
- CA1: El sistema propone ajustes para los insumos, una incidencia `FALTANTE_INVENTARIO` para cada equipo no encontrado y un traslado para cada equipo hallado en otra localidad.
- CA2: Al aprobarse, se ejecutan las acciones, se genera el acta PDF y se desbloquea la localidad.

---

## Fase 2 — Solicitudes, préstamos y asignaciones

### HU-SOL-01 Crear una solicitud
- CA1: El solicitante crea solicitudes propias. El Analista puede crearlas a nombre de un colaborador.
- CA2: Si el tipo es `PRESTAMO`, la fecha de devolución es obligatoria y debe ser posterior a la fecha requerida.
- CA3: No se permite pedir un insumo a una empresa vinculada (RF-ORG-01).

### HU-SOL-02 Evaluar la aprobación
- CA1: Sin ítems importantes y dentro de la misma empresa, la solicitud pasa a `APROBADA`.
- CA2: Con un ítem importante o un préstamo entre empresas, pasa a `PENDIENTE_APROBACION` y se notifica a la Jefatura correspondiente.

### HU-SOL-03 Aprobar o rechazar
- CA1: El rechazo exige motivo. La aprobación crea las reservas.

### HU-SOL-04 Reservar stock
- CA1: Al aprobar, se reserva el mínimo entre lo solicitado y lo disponible libre. El resto queda pendiente.
- CA2: Si la solicitud se anula o se rechaza, se libera la reserva. Si pasan `DIAS_EXPIRACION_RESERVA` días, la reserva expira.

### HU-SOL-05 Entregar
- CA1: Para los equipos se exige escanear o seleccionar la serie, que debe estar `DISPONIBLE` o `RESERVADO` para esta solicitud.
- CA2: Según el tipo, se genera el movimiento de consumo, asignación o préstamo. Una entrega total pasa la solicitud a `ATENDIDA`; una entrega parcial, a `ATENDIDA_PARCIAL`.
- CA3: Las entregas de préstamos, de asignaciones y de consumos con ítems importantes generan un acta con firma.

### HU-ACT-01 Firmar un acta
- CA1: El receptor y el analista firman en pantalla. El PDF se guarda con su SHA-256 y no se puede regenerar ni modificar.

### HU-PRE-01 Prorrogar un préstamo
- CA1: La nueva fecha debe ser posterior a la actual. Se guarda el historial y, si el préstamo estaba `VENCIDO`, vuelve a `ACTIVO`.

### HU-PRE-02 Vencimiento automático
- CA1: Un job cada 15 minutos pasa los préstamos a `POR_VENCER` o `VENCIDO` y crea o actualiza las alertas.
- CA2: Mientras un préstamo esté vencido, se envía un recordatorio cada `FRECUENCIA_RECORDATORIO_VENCIDO_HORAS`.

### HU-PRE-03 Registrar la devolución de un préstamo
- CA1: Cada serie o cantidad recibe un estado `CONFORME`, `DANADO` o `INCOMPLETO`. Si el estado no es conforme, las observaciones y al menos una foto son obligatorias.
- CA2: Lo conforme vuelve a `DISPONIBLE`; lo demás queda `BLOQUEADO` y se notifica a la Jefatura.

### HU-PRE-04 Regularizar insumos no devueltos
- CA1: La cantidad faltante puede convertirse en consumo (con motivo) o derivarse a una incidencia.

### HU-PRE-05 Préstamo entre empresas
- CA1: Requiere la aprobación de la Jefatura de la empresa propietaria.
- CA2: El equipo queda como `PRESTADO_EMPRESA_VINCULADA` en el kardex del propietario.
- CA3: Si sigue vencido más de `DIAS_ESCALAMIENTO_NO_DEVOLUCION` días, se sugiere abrir una incidencia.

### HU-ASG-01 Devolver una asignación
- CA1: Se registra el motivo (cese, cambio de área, renovación u otro) y se hace la misma verificación física que en los préstamos, con su acta.

### HU-ASG-02 Consultar la hoja de cargo de un colaborador
- CA1: Muestra los préstamos y asignaciones activos, y se puede exportar a PDF.

### HU-ALE-01 Bandeja de alertas
- CA1: Muestra un contador en la barra superior y permite filtrar por tipo y severidad.
- CA2: Las alertas críticas no pueden descartarse manualmente.

---

## Fase 3 — Incidencias, reparaciones y bajas

### HU-INC-01 Registrar una incidencia
Como Analista IT, quiero registrar una pérdida, hurto, robo, siniestro u otra incidencia para mantener la trazabilidad del bien.
- CA1: Solo Admin, Jefatura IT y Analista IT pueden registrarla.
- CA2: Exige el tipo, la fecha de ocurrencia, la descripción, al menos un ítem, las fotos y el informe del responsable.
- CA3: Los ítems pasan a `EN_INCIDENCIA` (kardex `INGRESO_INCIDENCIA`). Si estaban prestados o asignados, ese registro pasa a `CERRADO_POR_INCIDENCIA`.
- CA4: Si `fecha_reporte − fecha_ocurrencia > PLAZO_REPORTE_INCIDENCIA_HORAS`, se marca `reporte_tardio` y se alerta a la Jefatura.
- CA5: Se envía un correo a los destinatarios configurados para ese tipo.

### HU-INC-02 Completar evidencias por tipo
- CA1: En `HURTO` y `ROBO` no se puede resolver sin una denuncia (número, comisaría, fecha y archivo). En `SINIESTRO`, no sin el informe de Seguridad Patrimonial.
- CA2: Si la evidencia sigue pendiente después de `DIAS_ALERTA_EVIDENCIA_PENDIENTE` días, se genera una alerta.

### HU-INC-03 Registrar la responsabilidad y el seguro
- CA1: Se registran la determinación, el responsable y el monto atribuido. No se genera ningún cobro.
- CA2: Los datos del seguro son opcionales y editables hasta el cierre.

### HU-INC-04 Resolver una incidencia
- CA1: `RECUPERADO` devuelve el bien como `BLOQUEADO` / `EN_REVISION`. `REPARACION` crea una orden de reparación. `BAJA` crea una propuesta de baja. `REPOSICION` exige referenciar el ingreso o la OC de reposición.

### HU-INC-05 Aprobar el cierre
- CA1: La Jefatura IT aprueba. Si `monto_estimado > UMBRAL_MONTO_GERENCIA`, el cierre pasa además por el Aprobador Gerencial.
- CA2: Si el cierre se rechaza, la incidencia vuelve a `EN_INVESTIGACION` con un comentario obligatorio.

### HU-INC-06 Recuperar un bien dado de baja
- CA1: Se reactiva el mismo `equipo_activo` con el movimiento `RECUPERACION`, vinculado a la incidencia original.

### HU-REP-01 Gestionar una reparación
- CA1: El envío externo genera `SALIDA_REPARACION` y el retorno, `ENTRADA_REPARACION`.
- CA2: Si se pasa la fecha estimada de retorno, se genera una alerta. Si el resultado es `IRREPARABLE`, se propone una baja.

### HU-BAJ-01 Proponer y aprobar una baja
- CA1: El Analista propone y la Jefatura aprueba (más el Aprobador Gerencial si se supera el umbral). Al aprobarse, se genera el acta PDF y el movimiento `BAJA`.
- CA2: Se registra la disposición final con su fecha y documento.

---

## Fase 4 — Reportes y modo sin conexión

### HU-RPT-01..10 Reportes
- CA1: Cada reporte de SRS §14.3 tiene los filtros estándar y se exporta a XLSX, CSV y PDF.
- CA2: Los reportes programados se envían a la hora configurada (America/Lima).

### HU-OFF-01 Consultar sin conexión
- CA1: Sin red, escanear un código muestra la ficha desde el caché, con la fecha de su última sincronización.

### HU-OFF-02 Contar y registrar devoluciones sin conexión
- CA1: Las operaciones se guardan en la cola local, incluidas las fotos y firmas, y sobreviven al cierre del navegador.

### HU-OFF-03 Sincronizar
- CA1: Al reconectar, la cola se envía en orden. Reenviar la misma clave de idempotencia no duplica la operación.
- CA2: Los conflictos aparecen en la bandeja, con el detalle de qué cambió.

### HU-OFF-04 Bloquear las operaciones que requieren conexión
- CA1: Sin red, los botones de entrega, aprobación y ajuste están deshabilitados y muestran el motivo.
