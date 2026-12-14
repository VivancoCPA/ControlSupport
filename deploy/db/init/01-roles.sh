#!/bin/bash
# Crea los roles de base de datos de la aplicación (ARQUITECTURA §4.3, punto 5; design D11).
# - controlsupport_migraciones: dueño del esquema public; ejecuta las migraciones (DDL).
# - controlsupport_app: usuario de la API; solo SELECT/INSERT/UPDATE/DELETE, sin DDL.
# PostgreSQL lo ejecuta una sola vez, al inicializar un volumen vacío (/docker-entrypoint-initdb.d).
set -euo pipefail

: "${CONTROLSUPPORT_MIGRACIONES_PASSWORD:?Falta la variable CONTROLSUPPORT_MIGRACIONES_PASSWORD}"
: "${CONTROLSUPPORT_APP_PASSWORD:?Falta la variable CONTROLSUPPORT_APP_PASSWORD}"

psql -v ON_ERROR_STOP=1 \
  --username "$POSTGRES_USER" \
  --dbname "$POSTGRES_DB" \
  --set migraciones_password="$CONTROLSUPPORT_MIGRACIONES_PASSWORD" \
  --set app_password="$CONTROLSUPPORT_APP_PASSWORD" <<'EOSQL'
CREATE ROLE controlsupport_migraciones LOGIN PASSWORD :'migraciones_password';
CREATE ROLE controlsupport_app LOGIN PASSWORD :'app_password';

GRANT CONNECT ON DATABASE :"DBNAME" TO controlsupport_migraciones, controlsupport_app;

ALTER SCHEMA public OWNER TO controlsupport_migraciones;
REVOKE CREATE ON SCHEMA public FROM PUBLIC;
GRANT USAGE ON SCHEMA public TO controlsupport_app;

ALTER DEFAULT PRIVILEGES FOR ROLE controlsupport_migraciones IN SCHEMA public
  GRANT SELECT, INSERT, UPDATE, DELETE ON TABLES TO controlsupport_app;
ALTER DEFAULT PRIVILEGES FOR ROLE controlsupport_migraciones IN SCHEMA public
  GRANT USAGE, SELECT ON SEQUENCES TO controlsupport_app;
EOSQL
