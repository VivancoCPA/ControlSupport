# Diagramas de Flujo y Estados — v1.0

Los diagramas están en **Mermaid**, que GitHub, GitLab, Azure DevOps y VS Code (con extensión) muestran directamente. Complementan a `SRS.md`: **si un diagrama y el SRS no coinciden, manda el SRS** y hay que corregir el diagrama.

**Índice**
1. Arquitectura de contexto
2. Flujo de una solicitud (aprobación, reserva y entrega)
3. Estados de la solicitud
4. Estados del préstamo
5. Devolución con verificación física (préstamos y asignaciones)
6. Flujo de una incidencia
7. Estados de la incidencia
8. Toma de inventario (incluida la carga inicial)
9. Reparación y baja
10. Ciclo de vida de un equipo
11. Autenticación JWT y renovación del token
12. Sincronización sin conexión
13. Job de vencimientos y alertas

---

## 1. Arquitectura de contexto
```mermaid
flowchart LR
    WEB["Web Angular 22<br/>CSR + PWA"]
    MOV["App móvil<br/>(V2)"]
    TER["Terceros<br/>(solo consulta en V1)"]
    PROXY["Nginx / IIS<br/>HTTPS"]
    API["API .NET 10<br/>/api/v1"]
    JOBS["Jobs Hangfire"]
    DB[("PostgreSQL 17")]
    FS[("Archivos<br/>adjuntos y actas")]
    SMTP["SMTP corporativo"]

    WEB -->|JWT Bearer| PROXY
    MOV -.->|JWT Bearer| PROXY
    TER -->|JWT client credentials| PROXY
    PROXY --> API
    API --> DB
    API --> FS
    JOBS --> DB
    JOBS -->|outbox de correos| SMTP
```

## 2. Flujo de una solicitud
```mermaid
flowchart TD
    A([Solicitante o Analista crea la solicitud]) --> B{"¿Préstamo?"}
    B -- Sí --> B1["Exigir fecha y hora de devolución"]
    B -- No --> C
    B1 --> C["Enviar: estado REGISTRADA"]
    C --> D{"¿Algún ítem Importante<br/>o préstamo de empresa vinculada?"}
    D -- No --> F["APROBADA"]
    D -- Sí --> E["PENDIENTE_APROBACION<br/>notificar a la Jefatura IT"]
    E --> E1{"¿Decisión de la Jefatura?"}
    E1 -- Rechaza --> R(["RECHAZADA<br/>con motivo"])
    E1 -- Aprueba --> F
    F --> G["Reservar stock disponible"]
    G --> H{"¿Stock suficiente?"}
    H -- Sí --> I["Reserva completa"]
    H -- No --> J["Reserva parcial<br/>EN_ATENCION / En compra con N.º OC"]
    J --> J1["Al ingresar stock, asignar<br/>por prioridad y antigüedad"]
    J1 --> I
    I --> K["Analista entrega<br/>escanea las series de los equipos"]
    K --> L{"Tipo de atención"}
    L -- Consumo --> M["Kardex SALIDA_CONSUMO"]
    L -- Asignación --> N["Kardex SALIDA_ASIGNACION<br/>crear Asignación"]
    L -- Préstamo --> O["Kardex SALIDA_PRESTAMO<br/>crear Préstamo ACTIVO"]
    N --> P["Acta de entrega con firma"]
    O --> P
    M --> Q{"¿Ítem importante?"}
    Q -- Sí --> P
    Q -- No --> S
    P --> S{"¿Se entregó todo?"}
    S -- Sí --> T(["ATENDIDA"])
    S -- No --> U(["ATENDIDA_PARCIAL"])
```

## 3. Estados de la solicitud
```mermaid
stateDiagram-v2
    [*] --> Borrador
    Borrador --> Registrada: Enviar
    Registrada --> PendienteAprobacion: Requiere aprobación
    Registrada --> Aprobada: Flujo directo
    PendienteAprobacion --> Aprobada: Jefatura aprueba
    PendienteAprobacion --> Rechazada: Jefatura rechaza
    Aprobada --> EnAtencion: Soporte prepara / compra
    EnAtencion --> AtendidaParcial: Entrega parcial
    EnAtencion --> Atendida: Entrega total
    AtendidaParcial --> Atendida: Entrega del saldo
    Borrador --> Anulada
    Registrada --> Anulada
    PendienteAprobacion --> Anulada
    Aprobada --> Anulada: Libera reservas
    Rechazada --> [*]
    Anulada --> [*]
    Atendida --> [*]

    state "Pendiente de aprobación" as PendienteAprobacion
    state "En atención / En compra" as EnAtencion
    state "Atendida parcialmente" as AtendidaParcial
```

## 4. Estados del préstamo
```mermaid
stateDiagram-v2
    [*] --> Activo: Entrega
    Activo --> PorVencer: Job, dentro de la ventana configurable
    PorVencer --> Vencido: Job, se superó la fecha límite
    Activo --> Vencido: Job
    PorVencer --> Activo: Prórroga
    Vencido --> Activo: Prórroga
    Activo --> DevueltoConforme: Todo conforme
    PorVencer --> DevueltoConforme
    Vencido --> DevueltoConforme
    Activo --> DevueltoObs: Dañado o incompleto
    PorVencer --> DevueltoObs
    Vencido --> DevueltoObs
    Activo --> CerradoIncidencia: Se registra incidencia
    PorVencer --> CerradoIncidencia
    Vencido --> CerradoIncidencia: Incluye no devolución inter-empresa
    DevueltoConforme --> [*]
    DevueltoObs --> [*]
    CerradoIncidencia --> [*]

    state "Por vencer" as PorVencer
    state "Devuelto conforme" as DevueltoConforme
    state "Devuelto con observaciones" as DevueltoObs
    state "Cerrado por incidencia" as CerradoIncidencia
    note right of Vencido
        Alerta crítica persistente y
        recordatorios por correo
        hasta devolución, prórroga o incidencia
    end note
```

## 5. Devolución con verificación física
Aplica tanto a la devolución de préstamos como a la de asignaciones (por cese, cambio de área o renovación).

```mermaid
flowchart TD
    A([Analista recibe los bienes]) --> B["Escanear serie o<br/>indicar cantidad del insumo"]
    B --> C{"Estado físico"}
    C -- Conforme --> D["Kardex ENTRADA_DEVOLUCION<br/>vuelve a DISPONIBLE"]
    C -- Dañado --> E["Observaciones y fotos obligatorias"]
    C -- Incompleto --> E
    E --> F["Pasa a BLOQUEADO<br/>notificar a la Jefatura IT"]
    F --> F1{"Evaluación de la Jefatura"}
    F1 -- Reparable --> REP["Orden de reparación"]
    F1 -- Irreparable --> BAJ["Propuesta de baja"]
    F1 -- Liberar --> D
    C -- "Insumo faltante" --> G{"¿Cómo regularizar?"}
    G -- Consumo --> H["Kardex CONVERSION_PRESTAMO_CONSUMO<br/>con motivo"]
    G -- Incidencia --> I["Abrir incidencia"]
    D --> J["Acta de devolución con firma"]
    F --> J
    H --> J
    J --> K{"¿Quedan ítems pendientes?"}
    K -- No --> L(["Cerrar préstamo o asignación<br/>resolver alertas"])
    K -- Sí --> M(["Mantener abierto"])
```

## 6. Flujo de una incidencia
```mermaid
flowchart TD
    A([Analista, Jefatura o Admin registra la incidencia]) --> B["Tipo, fecha de ocurrencia, ítems,<br/>fotos e informe del responsable"]
    B --> C{"¿Reporte - ocurrencia > 72 h?<br/>(parámetro)"}
    C -- Sí --> C1["Marcar reporte_tardio<br/>alertar a la Jefatura"]
    C -- No --> D
    C1 --> D["Ítems a EN_INCIDENCIA<br/>Kardex INGRESO_INCIDENCIA"]
    D --> D1{"¿Estaba prestado o asignado?"}
    D1 -- Sí --> D2["Cerrar como CERRADO_POR_INCIDENCIA"]
    D1 -- No --> E
    D2 --> E["Notificar a los destinatarios<br/>configurados para el tipo"]
    E --> F["EN_INVESTIGACION"]
    F --> G{"¿Hurto o robo?"}
    G -- Sí --> G1["Denuncia policial obligatoria para resolver"]
    G -- No --> H{"¿Siniestro?"}
    H -- Sí --> H1["Informe de Seguridad Patrimonial<br/>obligatorio para resolver"]
    H -- No --> I
    G1 --> I["Registrar responsabilidad y monto atribuido<br/>datos del seguro (opcional)"]
    H1 --> I
    I --> J{"Resultado"}
    J -- Recuperado --> J1["Bien a BLOQUEADO / EN_REVISION"]
    J -- Reparación --> J2["Crear orden de reparación"]
    J -- Baja --> J3["Crear propuesta de baja"]
    J -- Reposición --> J4["Referenciar ingreso u OC<br/>y dar de baja el original"]
    J -- "Sin afectación" --> J5["Revertir al estado previo"]
    J1 & J2 & J3 & J4 & J5 --> K["RESUELTA: pendiente de aprobación de cierre"]
    K --> L{"Jefatura IT aprueba"}
    L -- Rechaza --> F
    L -- Aprueba --> M{"¿Monto estimado ><br/>UMBRAL_MONTO_GERENCIA?"}
    M -- No --> Z(["CERRADA"])
    M -- Sí --> N{"Aprobador Gerencial"}
    N -- Aprueba --> Z
    N -- Rechaza --> F
```

## 7. Estados de la incidencia
```mermaid
stateDiagram-v2
    [*] --> Reportada
    Reportada --> EnInvestigacion: Inicia investigación
    Reportada --> Anulada: Registrada por error
    EnInvestigacion --> Resuelta: Evidencias completas y resultado elegido
    Resuelta --> PendienteCierre: Solicitar cierre
    PendienteCierre --> Cerrada: Jefatura aprueba y, si supera el umbral, Gerencia
    PendienteCierre --> EnInvestigacion: Rechazo con comentario
    Cerrada --> EnInvestigacion: Bien recuperado después (anotación o reapertura)
    Cerrada --> [*]
    Anulada --> [*]

    state "En investigación" as EnInvestigacion
    state "Pendiente de aprobación de cierre" as PendienteCierre
```

## 8. Toma de inventario
```mermaid
flowchart TD
    A([Jefatura planifica la campaña]) --> B["Location, alcance total o parcial,<br/>modo de bloqueo, ¿inventario inicial?"]
    B --> C["EN_CONTEO<br/>bloquear movimientos de la location"]
    C --> D["Contador escanea o busca el ítem<br/>(conteo ciego, también sin conexión)"]
    D --> E{"¿El equipo existe en el sistema?"}
    E -- No --> E1["Alta en el momento<br/>Kardex ENTRADA_INVENTARIO_INICIAL"]
    E -- Sí --> F{"¿Serie ya contada?"}
    F -- Sí --> D
    F -- No --> G["Registrar conteo"]
    E1 --> G
    G --> H{"¿Terminó el conteo?"}
    H -- No --> D
    H -- Sí --> I["EN_CONCILIACION<br/>comparar contado vs. esperado"]
    I --> J{"Tipo de diferencia"}
    J -- "Insumo +/-" --> J1["Proponer ajuste"]
    J -- "Equipo no encontrado" --> J2["Proponer incidencia FALTANTE_INVENTARIO"]
    J -- "Equipo en otra location" --> J3["Proponer traslado"]
    J -- "Sin diferencia" --> J4["Ninguna acción"]
    J1 & J2 & J3 & J4 --> K["PENDIENTE_APROBACION"]
    K --> L{"Jefatura aprueba"}
    L -- Observa --> I
    L -- Aprueba --> M["Ejecutar ajustes, incidencias y traslados<br/>generar el acta PDF"]
    M --> N(["CERRADA<br/>desbloquear la location"])
```

## 9. Reparación y baja
```mermaid
flowchart TD
    subgraph Reparacion["Reparación"]
        R0([Origen: devolución dañada, incidencia o revisión]) --> R1{"¿Interna o externa?"}
        R1 -- Externa --> R2["Kardex SALIDA_REPARACION<br/>ENVIADA_PROVEEDOR"]
        R1 -- Interna --> R3["EN_DIAGNOSTICO"]
        R2 --> R3
        R3 --> R4{"Resultado"}
        R4 -- Reparada --> R5["Kardex ENTRADA_REPARACION<br/>equipo a DISPONIBLE"]
        R4 -- Irreparable --> B0
        R2 -.->|"Fecha de retorno superada"| RA["Alerta"]
    end

    subgraph Baja["Baja"]
        B0([Analista propone la baja]) --> B1{"Jefatura IT"}
        B1 -- Rechaza --> BX(["RECHAZADA"])
        B1 -- Aprueba --> B2{"¿Monto > umbral?"}
        B2 -- Sí --> B3{"Aprobador Gerencial"}
        B3 -- Rechaza --> BX
        B3 -- Aprueba --> B4
        B2 -- No --> B4["Acta de baja PDF con firma<br/>Kardex BAJA"]
        B4 --> B5["Registrar disposición final:<br/>RAEE, donación, venta, destrucción, devolución al proveedor"]
        B5 --> B6(["EJECUTADA"])
    end
```

## 10. Ciclo de vida de un equipo (disponibilidad)
```mermaid
stateDiagram-v2
    [*] --> Disponible: Ingreso o alta en conteo
    Disponible --> Reservado: Solicitud aprobada
    Reservado --> Disponible: Anulación o expiración de reserva
    Reservado --> Asignado: Entrega por asignación
    Reservado --> Prestado: Entrega por préstamo interno
    Reservado --> PrestadoVinc: Entrega a empresa vinculada
    Asignado --> Disponible: Devolución conforme
    Prestado --> Disponible: Devolución conforme
    PrestadoVinc --> Disponible: Devolución conforme
    Asignado --> Bloqueado: Devolución dañada o incompleta
    Prestado --> Bloqueado: Devolución dañada o incompleta
    PrestadoVinc --> Bloqueado: Devolución dañada o incompleta
    Disponible --> Bloqueado: Bloqueo manual
    Bloqueado --> Disponible: Liberación técnica
    Bloqueado --> EnReparacion: Envío a proveedor
    EnReparacion --> Disponible: Reparado
    Disponible --> EnIncidencia: Incidencia
    Asignado --> EnIncidencia: Incidencia
    Prestado --> EnIncidencia: Incidencia
    PrestadoVinc --> EnIncidencia: Incidencia
    EnIncidencia --> Bloqueado: Recuperado
    EnIncidencia --> EnReparacion: Resultado reparación
    EnIncidencia --> Disponible: Sin afectación
    EnIncidencia --> DadoDeBaja: Baja o reposición
    EnReparacion --> DadoDeBaja: Irreparable
    Bloqueado --> DadoDeBaja: Baja aprobada
    DadoDeBaja --> Bloqueado: RECUPERACION
    DadoDeBaja --> [*]

    state "Prestado a empresa vinculada" as PrestadoVinc
    state "En reparación externa" as EnReparacion
    state "En incidencia" as EnIncidencia
    state "Dado de baja" as DadoDeBaja
```

## 11. Autenticación JWT y renovación del token
```mermaid
sequenceDiagram
    autonumber
    actor U as Usuario
    participant W as Web Angular
    participant A as API .NET
    participant D as PostgreSQL

    U->>W: Correo y contraseña
    W->>A: POST /api/v1/auth/login
    A->>D: Verificar hash Argon2id e intentos
    alt Credenciales válidas
        A->>D: Guardar hash del refresh token (familia nueva)
        A-->>W: 200 access token (15 min) + cookie HttpOnly refresh
        W->>W: Guardar access token solo en memoria
    else Inválidas
        A->>D: Incrementar intentos (bloqueo tras N)
        A-->>W: 401 mensaje genérico
        W-->>U: Toast de error
    end

    W->>A: GET /api/v1/... con Authorization Bearer
    A-->>W: 401 token expirado
    W->>A: POST /api/v1/auth/refresh (cookie)
    A->>D: Bloquear la fila (FOR UPDATE) y validar el hash
    alt Token válido
        A->>D: Rotar: token nuevo con la misma familia y el mismo contexto, el anterior ROTADO
        A-->>W: Nuevo access token + nueva cookie
        W->>A: Reintentar la petición original
        A-->>W: 200
    else Rotado hace menos de la ventana de gracia (otra pestaña)
        A-->>W: 401 sin revocar la familia ni borrar la cookie
    else Token reutilizado o vencido
        A->>D: Revocar toda la familia (reutilización)
        A-->>W: 401 y cookie borrada
        W-->>U: Aviso de sesión vencida y login con returnUrl
    end
```

Notas:
- Varias peticiones con 401 a la vez comparten **una sola** renovación; cada una se reintenta una vez.
- La **ventana de gracia** (`Autenticacion:SegundosGraciaRotacion`, 10 s) evita cerrar la sesión cuando dos pestañas renuevan con el mismo token casi al mismo tiempo.
- El refresh token guarda la empresa y la sede: después de `POST /api/v1/auth/contexto`, la renovación **conserva el contexto elegido**. Si ese contexto ya no está disponible, se usa el de por defecto.

## 12. Sincronización sin conexión
```mermaid
sequenceDiagram
    autonumber
    actor T as Analista en campo
    participant P as PWA (IndexedDB)
    participant A as API .NET
    participant D as PostgreSQL

    Note over T,P: Sin conexión
    T->>P: Registrar conteo, devolución o borrador de incidencia
    P->>P: Guardar en la cola con Idempotency-Key, fotos y firma
    Note over P: Entregas, aprobaciones y ajustes deshabilitados

    Note over T,P: Se recupera la conexión
    loop Cada operación en orden
        P->>A: POST /api/v1/sync/operaciones (Idempotency-Key)
        A->>D: ¿La clave ya fue procesada?
        alt Ya procesada
            A-->>P: Resultado anterior (sin duplicar)
        else Nueva y válida
            A->>D: Aplicar en transacción + kardex + auditoría (origen OFFLINE_SYNC)
            A-->>P: APLICADA
        else Conflicto
            A->>D: Guardar operación en estado CONFLICTO
            A-->>P: CONFLICTO con detalle
        end
    end
    P-->>T: Toast de resumen y bandeja de conflictos
```

## 13. Job de vencimientos y alertas (cada 15 minutos)
```mermaid
flowchart TD
    A([Hangfire, cada 15 min]) --> B["Préstamos activos"]
    B --> B1{"¿Faltan menos que la ventana?"}
    B1 -- Sí --> B2["POR_VENCER + alerta + correo previo"]
    B --> B3{"¿Superó la fecha límite?"}
    B3 -- Sí --> B4["VENCIDO + alerta crítica"]
    B4 --> B5{"¿Pasó la frecuencia de recordatorio?"}
    B5 -- Sí --> B6["Encolar recordatorio por correo"]
    B4 --> B7{"¿Préstamo inter-empresa y<br/>más días que el escalamiento?"}
    B7 -- Sí --> B8["Sugerir incidencia NO_DEVOLUCION"]
    A --> C["Reservas: expirar las vencidas y liberar stock"]
    A --> D["Incidencias: alertar evidencia pendiente"]
    A --> E["Reparaciones: alertar retorno vencido"]
    A --> F["Stock: alertar ítems bajo el mínimo"]
    A --> G["Outbox: enviar correos pendientes con reintentos"]
```
