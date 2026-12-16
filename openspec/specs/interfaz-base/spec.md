# interfaz-base Specification

## Purpose

Define el shell común de la aplicación web: layout y navegación responsive, tema claro/oscuro, idioma español/inglés, formato de fechas, avisos (toasts) y presentación de los errores de la API, para que todas las pantallas se comporten igual.

## Requirements

### Requirement: Layout con barra superior y menú lateral
La web SHALL mostrar en todas las pantallas del shell, que solo son accesibles con sesión, una barra superior (nombre de la aplicación, selector de idioma y menú de usuario) y un menú lateral de navegación que resalta la sección activa. En anchos de tableta o mayores el menú lateral MUST estar visible; en anchos de móvil MUST quedar oculto y abrirse como panel desde un botón de la barra superior. (RNF-04)

#### Scenario: Navegación en escritorio
- **GIVEN** un usuario con sesión y una ventana de 1280 px de ancho
- **WHEN** abre la aplicación
- **THEN** ve la barra superior, el menú lateral con la entrada Inicio resaltada y la página de inicio en el área de contenido

#### Scenario: Navegación en móvil
- **GIVEN** un usuario con sesión y una ventana de 375 px de ancho
- **WHEN** abre la aplicación
- **THEN** el menú lateral no ocupa espacio y la barra superior muestra un botón de menú
- **AND** al tocar el botón se abre el panel de navegación, y al elegir una entrada el panel se cierra y se navega a ella

#### Scenario: Ruta desconocida
- **WHEN** el usuario abre una ruta de la web que no existe
- **THEN** la web lo lleva a la página de inicio, o al login si no tiene sesión

### Requirement: Estilo visual por tokens en ambos temas
Toda la interfaz SHALL usar los colores, radios y tipografía del sistema de diseño a través de tokens con un valor para el tema claro y otro para el oscuro, con un contraste mínimo WCAG AA en ambos. Los controles interactivos MUST tener un área táctil mínima de 44×44 px. La tipografía MUST cargarse desde la propia aplicación, sin depender de servicios externos. (RNF-04; GUIA_FRONTEND §3)

#### Scenario: Cambio de tema sin colores fijos
- **WHEN** el usuario cambia entre los temas Claro y Oscuro
- **THEN** el fondo, los textos, los bordes, los botones y los avisos de todas las piezas del shell cambian a los valores del tema elegido, sin elementos que conserven colores del otro tema

#### Scenario: Servidor sin acceso a internet
- **GIVEN** un despliegue sin salida a internet
- **WHEN** el usuario abre la aplicación
- **THEN** el texto se muestra con la tipografía del sistema de diseño

### Requirement: Tema claro u oscuro con seguimiento del sistema
La web SHALL ofrecer en el menú de usuario las opciones de tema Sistema, Claro y Oscuro, con Sistema por defecto. Con Sistema, el tema MUST seguir la preferencia del sistema operativo, también cuando esta cambia con la aplicación abierta. Con Claro u Oscuro, la preferencia del sistema operativo se ignora. (RNF-10; HU-UI-01)

#### Scenario: Primer ingreso con el sistema en modo oscuro
- **GIVEN** un navegador sin preferencia de tema guardada y el sistema operativo en modo oscuro
- **WHEN** el usuario abre la aplicación
- **THEN** la aplicación se muestra en tema oscuro y el selector indica Sistema

#### Scenario: El sistema operativo cambia de modo
- **GIVEN** la preferencia de tema Sistema y la aplicación abierta en tema claro
- **WHEN** el sistema operativo pasa a modo oscuro
- **THEN** la aplicación cambia a tema oscuro sin recargar

#### Scenario: Tema fijado manualmente
- **GIVEN** la preferencia de tema Claro
- **WHEN** el sistema operativo pasa a modo oscuro
- **THEN** la aplicación se mantiene en tema claro

### Requirement: Persistencia del tema sin destello
La elección de tema SHALL persistir en el navegador y aplicarse después de recargar. El tema guardado MUST aplicarse antes de que se pinte la primera pantalla, de modo que nunca se vea el tema incorrecto. Un valor guardado inválido MUST tratarse como Sistema. Con sesión iniciada, la elección también se sincroniza con el perfil del usuario. (RNF-10; HU-UI-01 CA3)

#### Scenario: Recarga con tema oscuro elegido
- **GIVEN** el usuario eligió Oscuro y el sistema operativo está en modo claro
- **WHEN** recarga la página
- **THEN** la aplicación se muestra en tema oscuro
- **AND** en ningún momento de la carga se pinta el fondo del tema claro

#### Scenario: Valor de tema guardado inválido
- **GIVEN** el navegador tiene guardado un valor de tema que no es Sistema, Claro ni Oscuro
- **WHEN** el usuario abre la aplicación
- **THEN** la aplicación aplica el tema del sistema operativo y el selector indica Sistema

### Requirement: Idioma español o inglés con cambio en caliente
La web SHALL mostrarse en español por defecto y permitir cambiar a inglés (y volver) desde la barra superior, traduciendo toda la interfaz sin recargar, incluidos los mensajes de error de la API ya mostrados como avisos nuevos. El idioma inicial MUST tomarse de la configuración en tiempo de ejecución. Los datos de negocio no se traducen. (RNF-09; HU-UI-02)

#### Scenario: Idioma por defecto
- **GIVEN** un navegador sin preferencia de idioma guardada y la configuración con idioma por defecto `es`
- **WHEN** el usuario abre la aplicación
- **THEN** toda la interfaz está en español y el documento declara el idioma `es`

#### Scenario: Cambio a inglés sin recargar
- **GIVEN** la aplicación en español
- **WHEN** el usuario elige English en el selector de idioma
- **THEN** la barra superior, el menú, la página actual y los avisos siguientes se muestran en inglés sin recargar la página
- **AND** el documento declara el idioma `en`

#### Scenario: Error de la API después de cambiar de idioma
- **GIVEN** la aplicación en inglés
- **WHEN** una petición a la API falla con el `code` `RECURSO_NO_ENCONTRADO`
- **THEN** el aviso de error se muestra en inglés

### Requirement: Persistencia del idioma en el navegador
La elección de idioma SHALL persistir en el navegador y aplicarse al recargar. Un valor guardado que no esté entre los idiomas admitidos por la configuración MUST ignorarse y usarse el idioma por defecto. Con sesión iniciada, la elección también se sincroniza con el perfil del usuario. (RNF-09; HU-UI-02 CA2)

#### Scenario: Recarga con inglés elegido
- **GIVEN** el usuario eligió English
- **WHEN** recarga la página
- **THEN** la aplicación se muestra en inglés

#### Scenario: Idioma guardado no admitido
- **GIVEN** el navegador tiene guardado el idioma `fr`
- **WHEN** el usuario abre la aplicación
- **THEN** la aplicación se muestra en el idioma por defecto de la configuración

### Requirement: Textos de la interfaz completos en ambos idiomas
Todo texto visible de la interfaz SHALL provenir de los archivos de traducción, y los archivos de español e inglés MUST tener exactamente el mismo conjunto de claves. La verificación automática de cada integración MUST fallar si a un idioma le falta una clave que el otro tiene. (RNF-09; GUIA_FRONTEND §4)

#### Scenario: Clave faltante en inglés
- **GIVEN** una clave nueva agregada solo al archivo de español
- **WHEN** se ejecuta la verificación automática
- **THEN** la verificación falla e indica la clave y el idioma al que le falta

#### Scenario: Archivos con las mismas claves
- **WHEN** se ejecuta la verificación automática con ambos archivos completos
- **THEN** la verificación de traducciones pasa

### Requirement: Ingreso de fechas en formato dd/MM/yyyy
Los campos de fecha SHALL aceptar y mostrar `dd/MM/yyyy` (y `dd/MM/yyyy HH:mm`, en 24 horas, si llevan hora) en ambos idiomas, escribiendo o eligiendo en un calendario. Una fecha u hora inexistente o incompleta MUST marcar el campo como inválido y mostrar el error junto al campo, sin aviso emergente. (RNF-11; HU-UI-03; D-09)

#### Scenario: Fecha válida escrita
- **WHEN** el usuario escribe `05/03/2027` en un campo de fecha
- **THEN** el campo es válido y muestra `05/03/2027`

#### Scenario: Fecha inexistente
- **WHEN** el usuario escribe `31/02/2027` en un campo de fecha
- **THEN** el campo queda inválido y debajo se muestra el mensaje de fecha inválida en el idioma activo

#### Scenario: Fecha incompleta
- **WHEN** el usuario escribe `05/03` y sale del campo
- **THEN** el campo queda inválido y debajo se muestra el mensaje de fecha inválida

#### Scenario: Fecha elegida en el calendario
- **WHEN** el usuario elige el 5 de marzo de 2027 en el calendario del campo
- **THEN** el campo muestra `05/03/2027`

#### Scenario: Mismo formato en inglés
- **GIVEN** la aplicación en inglés
- **WHEN** el usuario escribe `05/03/2027`
- **THEN** el campo lo interpreta como 5 de marzo de 2027

### Requirement: Envío de fechas a la API en ISO 8601
Un campo de fecha sin hora SHALL entregar a la API la fecha como `yyyy-MM-dd`. Un campo de fecha y hora SHALL interpretar lo ingresado en la zona horaria de la configuración (America/Lima) y entregarlo como ISO 8601 en UTC. (RNF-11; HU-UI-03)

#### Scenario: Fecha y hora de Lima a UTC
- **GIVEN** la zona horaria configurada America/Lima
- **WHEN** el usuario ingresa `11/12/2026 09:00` en un campo de fecha y hora
- **THEN** el valor que se envía a la API es `2026-12-11T14:00:00Z`

#### Scenario: Fecha sola
- **WHEN** el usuario ingresa `11/12/2026` en un campo de fecha
- **THEN** el valor que se envía a la API es `2026-12-11`

#### Scenario: Valor recibido de la API en un campo editable
- **GIVEN** un campo de fecha y hora cuyo valor inicial es `2026-12-11T14:00:00Z`
- **WHEN** se muestra el formulario
- **THEN** el campo muestra `11/12/2026 09:00`

### Requirement: Visualización de fechas en hora de Lima
Las fechas que llegan de la API SHALL mostrarse como `dd/MM/yyyy`, o `dd/MM/yyyy HH:mm` si incluyen hora, convertidas a la zona horaria de la configuración, en ambos idiomas. Una fecha ausente MUST mostrarse vacía. (RNF-11)

#### Scenario: Instante UTC mostrado en Lima
- **WHEN** la interfaz muestra el instante `2026-12-12T03:30:00Z` con hora
- **THEN** se ve `11/12/2026 22:30`

#### Scenario: Fecha sin valor
- **WHEN** la interfaz muestra una fecha nula
- **THEN** el espacio de la fecha queda vacío, sin errores

### Requirement: Avisos de resultado con toasts
El resultado de una acción SHALL comunicarse con un aviso (toast) de tipo éxito, error, advertencia o información, con el texto traducido al idioma activo. Los avisos de éxito, advertencia e información MUST cerrarse solos después de la duración configurada (por ejemplo 4000 ms); los de error MUST permanecer hasta que el usuario los cierre. La aplicación MUST NOT usar los diálogos nativos del navegador. (RNF-12; HU-UI-04)

#### Scenario: Acción exitosa
- **WHEN** una acción termina bien y se muestra su aviso de éxito
- **THEN** el aviso aparece traducido y desaparece solo después de la duración configurada

#### Scenario: Error persistente
- **WHEN** se muestra un aviso de error
- **THEN** sigue visible después de la duración configurada hasta que el usuario lo cierra

### Requirement: Errores de la API traducidos como avisos
Cuando una petición a la API falla, la web SHALL mostrar un aviso de error con el mensaje traducido que corresponde al `code` del ProblemDetails. Un `code` sin traducción, una respuesta sin `code` o una respuesta que no es ProblemDetails MUST mostrar un mensaje genérico; un fallo sin respuesta del servidor MUST mostrar el mensaje de falta de conexión. (RNF-12; HU-UI-02; HU-UI-04)

#### Scenario: Código conocido
- **WHEN** una petición falla con 429 y `code` `LIMITE_PETICIONES_EXCEDIDO`
- **THEN** se muestra un aviso de error con el mensaje traducido de límite de peticiones

#### Scenario: Código desconocido
- **WHEN** una petición falla con un `code` que no tiene traducción
- **THEN** se muestra el aviso de error genérico, sin mostrar el `code` crudo como mensaje

#### Scenario: Servidor inaccesible
- **WHEN** una petición no obtiene respuesta porque la API no está disponible
- **THEN** se muestra el aviso de error de falta de conexión

#### Scenario: Error interno con identificador de rastreo
- **WHEN** una petición falla con 500, `code` `ERROR_INTERNO` y un `traceId`
- **THEN** el aviso muestra el mensaje traducido de error interno junto con el `traceId` para reportarlo

### Requirement: Errores de validación junto a los campos
Una pantalla con formulario SHALL poder indicar que gestiona ella misma los errores de una petición; en ese caso, una respuesta `VALIDACION_FALLIDA` MUST NOT generar el aviso global y sus mensajes por campo quedan disponibles para mostrarse junto a cada campo. Las peticiones que no lo indiquen siguen mostrando el aviso de error. (RNF-12; HU-UI-04)

#### Scenario: Formulario que gestiona la validación
- **GIVEN** una petición marcada para gestionar sus propios errores
- **WHEN** la API responde 400 con `code` `VALIDACION_FALLIDA` y errores en dos campos
- **THEN** no aparece un aviso de error y la pantalla recibe los dos errores para mostrarlos bajo sus campos

#### Scenario: Petición sin gestión propia
- **WHEN** una petición no marcada recibe `VALIDACION_FALLIDA`
- **THEN** se muestra el aviso de error traducido de validación

### Requirement: Menú de usuario con la sesión
El menú de usuario de la barra superior SHALL mostrar el nombre del usuario y su empresa y sede activas, el selector de tema, la opción "Cambiar contexto" solo cuando el usuario tiene más de un contexto disponible, y la opción "Cerrar sesión". (RF-SEG-03; RF-SEG-09; HU-SEG-03)

#### Scenario: Menú con la sesión activa
- **GIVEN** un usuario con sesión en la empresa "Depósito Norte" y la sede "Balanza"
- **WHEN** abre el menú de usuario
- **THEN** ve su nombre, "Depósito Norte · Balanza", el selector de tema y la opción "Cerrar sesión"

#### Scenario: Usuario con varios contextos
- **GIVEN** un usuario con dos sedes disponibles
- **WHEN** abre el menú de usuario
- **THEN** ve también la opción "Cambiar contexto"

### Requirement: Sincronización de tema e idioma con el perfil
Con sesión iniciada, cada cambio de tema o de idioma SHALL guardarse también en el perfil del usuario. Al iniciar o recuperar la sesión, el tema y el idioma del perfil MUST aplicarse sin recargar y reemplazar a los del navegador (el idioma solo si está admitido por la configuración). Sin sesión, la elección se guarda solo en el navegador. Si guardar en el perfil falla, la elección se mantiene en el navegador y aparece un aviso de error. (RNF-09; RNF-10; HU-UI-01 CA2; HU-UI-02 CA2)

#### Scenario: El tema sigue al usuario en otro dispositivo
- **GIVEN** un usuario que eligió Oscuro con la sesión iniciada en un navegador
- **WHEN** inicia sesión en otro navegador que tenía guardado Claro
- **THEN** la aplicación pasa a tema oscuro, el selector indica Oscuro y ese navegador guarda Oscuro

#### Scenario: El idioma sigue al usuario
- **GIVEN** un usuario cuyo perfil tiene el idioma `en`
- **WHEN** inicia sesión en un navegador que tenía guardado `es`
- **THEN** la aplicación pasa a inglés sin recargar

#### Scenario: Cambio con sesión
- **GIVEN** un usuario con sesión en español
- **WHEN** elige English en el selector de idioma
- **THEN** la interfaz pasa a inglés y su perfil queda con el idioma `en`

#### Scenario: Cambio sin sesión
- **GIVEN** un navegador sin sesión en la pantalla de login
- **WHEN** el usuario cambia el idioma
- **THEN** la elección se guarda solo en el navegador, sin llamar a la API

#### Scenario: Falla al guardar en el perfil
- **GIVEN** un usuario con sesión y la API sin conexión
- **WHEN** elige el tema Oscuro
- **THEN** la aplicación pasa a tema oscuro, el navegador lo guarda y aparece un aviso de error de conexión
