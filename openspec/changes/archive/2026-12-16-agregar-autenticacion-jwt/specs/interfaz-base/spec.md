# Spec Delta

## MODIFIED Requirements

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

## ADDED Requirements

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
