# Modelo de Datos — v2.0

Motor: **PostgreSQL 17+**. Convenciones:
- Tablas y columnas en `snake_case`, nombres en español y en singular (`solicitud`, `prestamo_detalle`).
- PK `id uuid` (UUID v7 generado en la aplicación con `Guid.CreateVersion7()`).
- Las fechas son `timestamptz` en UTC. Las fechas sin hora usan `date`.
- Los enums se guardan como `text` con `CHECK` (no como enums nativos de PostgreSQL, porque son más fáciles de migrar).
- Toda tabla de negocio tiene `empresa_id` (salvo `usuario` y las tablas globales), y además `creado_en`, `creado_por`, `actualizado_en`, `actualizado_por` y `version` (concurrencia optimista con `xmin` o un entero).
- No hay borrado físico: se usa `estado = INACTIVO` o `ANULADO`.
- Las tablas inmutables (`kardex_movimiento`, `auditoria`, `acta`) tienen un trigger que impide `UPDATE` y `DELETE`.

---

## 1. Organización
| Tabla | Campos clave | Notas |
| :--- | :--- | :--- |
| `empresa` | ruc (unique), razon_social, nombre_corto, estado | |
| `empresa_vinculo` | empresa_origen_id, empresa_destino_id, bidireccional bool, fecha_inicio, fecha_fin, estado | unique(origen, destino) |
| `location` | empresa_id, codigo, nombre, tipo_sede [PLANTA, ALMACEN, BALANZA, LABORATORIO, OFICINA], direccion, estado | unique(empresa_id, codigo) |
| `area_operativa` | empresa_id, codigo, nombre, estado | |
| `centro_costo` | empresa_id, codigo, descripcion, estado | unique(empresa_id, codigo) |
| `parametro` | empresa_id (null = global), clave, valor, tipo [INT, DECIMAL, TEXT, BOOL], descripcion | ver §9 |

## 2. Identidad
| Tabla | Campos clave | Notas |
| :--- | :--- | :--- |
| `usuario` | email (unique), password_hash, nombre_completo, estado [ACTIVO, INACTIVO], intentos_fallidos, bloqueado_hasta, ultimo_acceso | global. El correo se guarda **normalizado** (sin espacios y en minúsculas) y se busca igual, sin `citext`. `password_hash` en formato PHC de Argon2id |
| `usuario_empresa_rol` | usuario_id, empresa_id, rol [ADMIN_SISTEMA, JEFATURA_IT, ANALISTA_IT, APROBADOR_GERENCIAL, SOLICITANTE], location_default_id | unique(usuario, empresa, rol). FK compuesta `(location_default_id, empresa_id)` → `location (id, empresa_id)`: la sede por defecto es de la misma empresa |
| `token_recuperacion` | usuario_id, token_hash (unique, SHA-256), creado_en, expira_en, usado_en | un pedido nuevo marca como usados los pendientes |
| `refresh_token` | usuario_id, token_hash (unique, SHA-256), familia_id, empresa_id, location_id, expira_en, creado_en, revocado_en, motivo_revocacion [ROTADO, LOGOUT, REUTILIZACION, REVOCACION_ADMIN, RESTABLECIMIENTO], reemplazado_por_id, ip, user_agent, cliente [WEB, MOVIL] | rotación; si se reutiliza un token revocado (pasada la ventana de gracia), se revoca la familia. `empresa_id`/`location_id` = contexto de la sesión, que la renovación conserva |
| `usuario_preferencia` | usuario_id (PK), idioma [es, en] default 'es', tema [SYSTEM, LIGHT, DARK] default 'SYSTEM' | |
| `cliente_api` | empresa_id, client_id (unique), secret_hash, nombre, scopes text[], estado, ultimo_uso | terceros con *client credentials* |
| `colaborador` | empresa_id, documento (DNI o código), nombre_completo, area_id, centro_costo_id, email null, usuario_id null, estado [ACTIVO, CESADO], fecha_cese | unique(empresa_id, documento) |

## 3. Catálogo y stock
| Tabla | Campos clave | Notas |
| :--- | :--- | :--- |
| `categoria` | empresa_id, nombre, tipo_item [INSUMO, EQUIPO] | |
| `item_catalogo` | empresa_id, codigo (unique por empresa), nombre, descripcion, tipo [INSUMO, EQUIPO], categoria_id, unidad_medida, marca, modelo, es_importante, estado | |
| `equipo_activo` | empresa_id, item_catalogo_id, numero_serie, codigo_activo null, codigo_etiqueta, location_actual_id, condicion_fisica, estado_disponibilidad, colaborador_actual_id null, empresa_tenedora_id null | unique(empresa_id, numero_serie); estados en SRS §4.1 |
| `stock_location` | item_catalogo_id, location_id, cant_disponible, cant_reservada, cant_prestada, cant_asignada, cant_bloqueada, cant_en_incidencia, cant_en_reparacion, stock_minimo | **solo insumos**; unique(item, location); `CHECK` ≥ 0 en todas las cantidades |
| `v_stock_equipo` (vista) | conteo de `equipo_activo` por item, location y estado | saldos de equipos derivados de su estado (una sola fuente de verdad) |
| `kardex_movimiento` | empresa_id, location_id, item_catalogo_id, equipo_activo_id null, tipo_movimiento, cantidad (signo +/−), saldo_anterior, saldo_nuevo, documento_tipo, documento_id, usuario_id, fecha_hora, observaciones, origen [WEB, OFFLINE_SYNC, JOB] | inmutable; índice (item, location, fecha_hora) |
| `reserva` | empresa_id, solicitud_detalle_id, item_catalogo_id, location_id, cantidad, estado [ACTIVA, CONSUMIDA, LIBERADA, EXPIRADA], expira_en | |
| `ajuste_inventario` | empresa_id, location_id, item, equipo null, cantidad, motivo, estado [PENDIENTE, APROBADO, RECHAZADO, EJECUTADO], solicitado_por, aprobado_por, toma_inventario_id null | |
| `traslado` | empresa_id, location_origen_id, location_destino_id, estado [EN_TRANSITO, RECIBIDO, ANULADO], detalle en `traslado_detalle` | |

## 4. Solicitudes, préstamos y asignaciones
| Tabla | Campos clave |
| :--- | :--- |
| `solicitud` | codigo, empresa_id, location_id, solicitante_usuario_id, beneficiario_colaborador_id, area_id, centro_costo_id, tipo_atencion [CONSUMO, ASIGNACION, PRESTAMO], prioridad, fecha_requerida, fecha_devolucion_estimada, estado, requiere_aprobacion, aprobador_id, fecha_aprobacion, motivo_estado, numero_oc null, justificacion |
| `solicitud_detalle` | solicitud_id, item_catalogo_id, empresa_propietaria_id, cantidad_solicitada, cantidad_reservada, cantidad_atendida, observaciones |
| `solicitud_historial` | solicitud_id, estado_anterior, estado_nuevo, usuario_id, fecha_hora, motivo |
| `prestamo` | codigo, solicitud_id, empresa_propietaria_id, empresa_receptora_id, location_receptora_id, colaborador_responsable_id, area_id, centro_costo_id, fecha_entrega, fecha_vencimiento_actual, estado, acta_entrega_id |
| `prestamo_detalle` | prestamo_id, item_catalogo_id, equipo_activo_id null, cantidad, cant_devuelta_conforme, cant_devuelta_danada, cant_devuelta_incompleta, cant_convertida_consumo, estado_devolucion, fecha_devolucion_real, observaciones_devolucion, acta_devolucion_id |
| `prestamo_prorroga` | prestamo_id, fecha_anterior, fecha_nueva, motivo, usuario_autoriza_id, fecha_registro |
| `asignacion` | codigo, solicitud_id, empresa_id, colaborador_id, area_id, centro_costo_id, fecha_entrega, estado [ACTIVA, DEVUELTA, CERRADA_POR_INCIDENCIA], acta_entrega_id |
| `asignacion_detalle` | asignacion_id, item_catalogo_id, equipo_activo_id null, cantidad, motivo_devolucion [CESE, CAMBIO_AREA, RENOVACION, OTRO] null, estado_devolucion, fecha_devolucion, observaciones, acta_devolucion_id |

## 5. Incidencias
| Tabla | Campos clave |
| :--- | :--- |
| `incidencia` | codigo, empresa_id, location_id, area_id, centro_costo_id, tipo, estado, fecha_ocurrencia, fecha_reporte, reporte_tardio bool, lugar, descripcion_hechos, colaborador_involucrado_id null, empresa_involucrada_id null, prestamo_id null, asignacion_id null, toma_inventario_id null, monto_estimado numeric(14,2), moneda default 'PEN', resultado [RECUPERADO, REPARACION, BAJA, REPOSICION, SIN_AFECTACION] null, reportado_por, aprobado_jefatura_por/en, aprobado_gerencia_por/en, requiere_aprobacion_gerencial bool |
| `incidencia_item` | incidencia_id, item_catalogo_id, equipo_activo_id null, location_id, cantidad, estado_previo_equipo (para revertir) |
| `incidencia_responsabilidad` | incidencia_id, determinacion [SIN_RESPONSABLE, TRABAJADOR, EMPRESA_VINCULADA, TERCERO, POR_DETERMINAR], colaborador_id null, empresa_id_responsable null, tercero_nombre null, monto_atribuido, sustento |
| `incidencia_seguro` | incidencia_id, aseguradora, numero_poliza, numero_siniestro, fecha_reclamo, deducible, monto_indemnizado, estado_reclamo |
| `incidencia_denuncia` | incidencia_id, numero_denuncia, comisaria, fecha_denuncia, adjunto_id |
| `incidencia_historial` | incidencia_id, estado_anterior, estado_nuevo, usuario_id, fecha_hora, comentario |
| `tipo_incidencia_config` | empresa_id, tipo, evidencias_requeridas (jsonb), destinatarios_email (text[]), activo |

## 6. Reparaciones, bajas, tomas de inventario
| Tabla | Campos clave |
| :--- | :--- |
| `reparacion` | codigo, empresa_id, equipo_activo_id, origen [DEVOLUCION, INCIDENCIA, REVISION], origen_id, tipo [INTERNA, EXTERNA], proveedor, en_garantia, costo null, fecha_envio, fecha_retorno_estimada, fecha_retorno_real, diagnostico, estado, resultado |
| `baja` | codigo, empresa_id, origen [INCIDENCIA, REPARACION, OBSOLESCENCIA, TOMA_INVENTARIO], origen_id, motivo, monto_estimado, estado [PROPUESTA, APROBADA_JEFATURA, APROBADA, RECHAZADA, EJECUTADA], disposicion_final [RAEE, DONACION, VENTA, DESTRUCCION, DEVOLUCION_PROVEEDOR, PENDIENTE], fecha_disposicion, acta_id |
| `baja_detalle` | baja_id, item_catalogo_id, equipo_activo_id null, location_id, cantidad |
| `toma_inventario` | codigo, empresa_id, location_id, alcance [TOTAL, PARCIAL], categorias_ids uuid[], modo_bloqueo [BLOQUEO_TOTAL, CORTE_FECHA], fecha_corte, estado, es_inventario_inicial bool, aprobado_por, acta_id |
| `toma_inventario_conteo` | toma_id, item_catalogo_id, equipo_activo_id null, numero_serie_leido null, cantidad_contada, contado_por, fecha_hora, origen [WEB, OFFLINE_SYNC], clave_idempotencia |
| `toma_inventario_diferencia` | toma_id, item_catalogo_id, equipo_activo_id null, cantidad_esperada, cantidad_contada, diferencia, accion_propuesta [AJUSTE, INCIDENCIA, TRASLADO, ALTA, NINGUNA], accion_id null |

## 7. Documentos y archivos
| Tabla | Campos clave |
| :--- | :--- |
| `adjunto` | empresa_id, entidad_tipo, entidad_id, categoria [FOTO, INFORME_RESPONSABLE, DENUNCIA, INFORME_SEG_PATRIMONIAL, COTIZACION, OTRO], nombre_archivo, ruta_almacen, mime, tamano_bytes, sha256, subido_por |
| `acta` | empresa_id, tipo [ENTREGA, DEVOLUCION, BAJA, TOMA_INVENTARIO], entidad_tipo, entidad_id, numero, pdf_adjunto_id, sha256_pdf, generado_en — inmutable |
| `acta_firma` | acta_id, rol_firmante [RECEPTOR, ANALISTA, JEFATURA], colaborador_id null, usuario_id null, nombre_firmante, documento_firmante, imagen_firma_adjunto_id, fecha_hora, dispositivo |

## 8. Transversales
| Tabla | Campos clave |
| :--- | :--- |
| `alerta` | empresa_id, location_id, tipo_alerta, severidad [INFO, ADVERTENCIA, CRITICA], referencia_tipo, referencia_id, mensaje, estado [ACTIVA, RESUELTA], fecha_creacion, fecha_resolucion, ultimo_recordatorio_en — unique parcial (tipo, referencia_id) WHERE estado = 'ACTIVA' |
| `notificacion_email` | destinatarios, asunto, plantilla, payload jsonb, estado [PENDIENTE, ENVIADO, FALLIDO], intentos, enviado_en (outbox) |
| `reporte_programado` | empresa_id, tipo_reporte, filtros jsonb, formato, frecuencia, destinatarios, proxima_ejecucion, activo |
| `auditoria` | empresa_id null, usuario_id null, accion [CREAR, ACTUALIZAR, ELIMINAR, LOGIN_EXITOSO, LOGIN_FALLIDO, CUENTA_BLOQUEADA, REUTILIZACION_REFRESH_TOKEN, SESION_CERRADA, SESIONES_REVOCADAS, CONTRASENA_RESTABLECIDA, CONTEXTO_CAMBIADO], entidad_tipo (nombre de la tabla, o `usuario` en los eventos de seguridad), entidad_id null, datos_antes jsonb, datos_despues jsonb (solo los campos cambiados; los sensibles como `"***"`), ip, origen [WEB, SISTEMA], fecha_hora — inmutable: trigger `impedir_modificacion()` en `UPDATE`, `DELETE` y `TRUNCATE`, y `REVOKE UPDATE, DELETE, TRUNCATE` al rol de la aplicación. Índices (empresa_id, fecha_hora desc), (usuario_id, fecha_hora desc), (entidad_tipo, entidad_id) y (accion). Se crea en F0-4 (migración `Auditoria`). El `CHECK` de `origen` se amplía cuando aparezcan otros orígenes: sincronización sin conexión (F4-4), app móvil (V2) y API de terceros (F5-1); el de `accion`, con las acciones de negocio de cada cambio |
| `operacion_offline` | clave_idempotencia (unique), usuario_id, tipo_operacion, payload jsonb, recibido_en, estado [APLICADA, CONFLICTO, RECHAZADA, RESUELTA], detalle_conflicto |
| `idempotencia_registro` | ambito (consumidor: `anonimo` hasta F0-3, luego usuario o cliente de API), metodo, ruta, clave varchar(100), hash_peticion char(64) (SHA-256 del cuerpo), estado [EN_PROCESO, COMPLETADA], codigo_estado null, tipo_contenido null, cuerpo_respuesta bytea null, creado_en, expira_en — unique (ambito, metodo, ruta, clave); índice en expira_en. Tabla técnica global (sin `empresa_id` ni campos de auditoría); se crea en F0-1 (migración `Inicial`) |
| `secuencia_codigo` | empresa_id, prefijo (SOL, PRE, ASG, INC, REP, BAJ, TOM, ACT), anio, ultimo_numero — formato `SOL-2026-000123` |

## 9. Parámetros iniciales
| Clave | Valor inicial |
| :--- | :--- |
| `PLAZO_REPORTE_INCIDENCIA_HORAS` | 72 |
| `UMBRAL_MONTO_GERENCIA` | por definir (PEN) |
| `UMBRAL_AJUSTE_ANALISTA` | 5 (unidades) |
| `VENTANA_POR_VENCER_HORAS` | 24 |
| `FRECUENCIA_RECORDATORIO_VENCIDO_HORAS` | 24 |
| `DIAS_EXPIRACION_RESERVA` | 7 |
| `DIAS_ESCALAMIENTO_NO_DEVOLUCION` | 7 |
| `DIAS_ALERTA_EVIDENCIA_PENDIENTE` | 5 |
| `MAX_TAMANO_ADJUNTO_MB` | 10 |
| `INTENTOS_LOGIN_MAX` / `MINUTOS_BLOQUEO_LOGIN` | 5 / 15 (hasta F0-7 se leen de `Autenticacion:IntentosLoginMax` y `Autenticacion:MinutosBloqueoLogin` en la configuración; TODO(F0-7): leerlos de `parametro`) |

## 10. Invariantes que deben tener pruebas automatizadas
1. Ninguna cantidad de `stock_location` puede quedar negativa (`CHECK` en la base y validación en el dominio).
2. `cant_reservada` de `stock_location` = suma de las `reserva` ACTIVA de ese ítem y localidad.
3. El saldo de `stock_location` = el `saldo_nuevo` del último movimiento de kardex de ese ítem y localidad.
4. Un `equipo_activo` tiene como máximo un préstamo o una asignación activos.
5. Un equipo `DADO_DE_BAJA` solo puede tener, como movimiento siguiente, una `RECUPERACION`.
6. No se presta ni se transfiere un `INSUMO` entre empresas distintas.
