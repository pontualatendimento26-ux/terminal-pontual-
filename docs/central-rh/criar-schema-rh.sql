-- Central de RH: cria o usuario do back-end (rh_app) e o schema "rh", separado das tabelas da Central do TI.
-- O rh_app le e escreve SO no schema rh; nao enxerga nada do schema public (Central do TI).
-- Rodar como administrador do Postgres, dentro do banco onde o RH vai ficar:
--   psql -h localhost -U postgres -d <banco> -v senha='<senha do rh_app>' -f criar-schema-rh.sql
-- Pode rodar mais de uma vez (nao apaga nada).

\set ON_ERROR_STOP on

SELECT NOT EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'rh_app') AS criar \gset
\if :criar
  CREATE ROLE rh_app LOGIN NOSUPERUSER NOCREATEDB NOCREATEROLE PASSWORD :'senha';
\else
  ALTER ROLE rh_app PASSWORD :'senha';
\endif

SELECT current_database() AS banco \gset
GRANT CONNECT ON DATABASE :"banco" TO rh_app;

CREATE SCHEMA IF NOT EXISTS rh AUTHORIZATION rh_app;

-- Nada da Central do TI para o rh_app (nem o que for criado depois).
REVOKE ALL ON SCHEMA public FROM rh_app;
REVOKE ALL ON SCHEMA public FROM PUBLIC;
REVOKE ALL ON ALL TABLES IN SCHEMA public FROM rh_app;
REVOKE ALL ON ALL TABLES IN SCHEMA public FROM PUBLIC;

-- As tabelas do RH nascem no schema rh sem precisar escrever "rh." em todo comando.
ALTER ROLE rh_app IN DATABASE :"banco" SET search_path = rh;
