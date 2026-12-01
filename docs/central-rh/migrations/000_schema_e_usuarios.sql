-- Central de RH · P1 · Schema "rh" e os usuários dele, separados da Central do TI.
--
-- Três papéis:
--   rh_dono      dono do schema e das tabelas. NÃO entra no banco (sem login): só as migrations usam.
--   rh_app       o serviço do Erick (API, painel, portal, simulador). Entra com senha.
--   rh_avaliador os avaliadores e o motor de persona do Paulo. Entra com senha.
-- Nenhum dos três enxerga o schema public (Central do TI), e a credencial da operação não enxerga o rh.
--
-- Rodar como administrador do Postgres, dentro do banco onde o RH vai ficar:
--   psql -h localhost -U postgres -d <banco> -v senha_app='<senha>' -v senha_avaliador='<senha>' -f 000_schema_e_usuarios.sql
-- Depois: 001_tabelas.sql e 002_permissoes.sql, do mesmo jeito (como administrador).
-- Pode rodar mais de uma vez (não apaga nada).

\set ON_ERROR_STOP on

SELECT NOT EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'rh_dono') AS criar \gset
\if :criar
  CREATE ROLE rh_dono NOLOGIN NOSUPERUSER NOCREATEDB NOCREATEROLE;
\endif

SELECT NOT EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'rh_app') AS criar \gset
\if :criar
  CREATE ROLE rh_app LOGIN NOSUPERUSER NOCREATEDB NOCREATEROLE PASSWORD :'senha_app';
\else
  ALTER ROLE rh_app PASSWORD :'senha_app';
\endif

SELECT NOT EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'rh_avaliador') AS criar \gset
\if :criar
  CREATE ROLE rh_avaliador LOGIN NOSUPERUSER NOCREATEDB NOCREATEROLE PASSWORD :'senha_avaliador';
\else
  ALTER ROLE rh_avaliador PASSWORD :'senha_avaliador';
\endif

SELECT current_database() AS banco \gset
GRANT CONNECT ON DATABASE :"banco" TO rh_app, rh_avaliador;

CREATE SCHEMA IF NOT EXISTS rh;
ALTER SCHEMA rh OWNER TO rh_dono;

-- Banco criado antes de existir o rh_dono: o que já está no schema rh passa para ele.
DO $$
DECLARE item record;
BEGIN
  FOR item IN SELECT c.relname, c.relkind FROM pg_class c JOIN pg_namespace n ON n.oid = c.relnamespace
              WHERE n.nspname = 'rh' AND c.relkind IN ('r', 'p') AND pg_get_userbyid(c.relowner) <> 'rh_dono'
  LOOP
    EXECUTE format('ALTER TABLE rh.%I OWNER TO rh_dono', item.relname);
  END LOOP;
END $$;

-- Entrar no schema, e só. O que cada um pode fazer em cada tabela está em 002_permissoes.sql.
REVOKE ALL ON SCHEMA rh FROM PUBLIC;
GRANT USAGE ON SCHEMA rh TO rh_app, rh_avaliador;

-- Nada da Central do TI para os usuários do RH (nem o que for criado depois).
REVOKE ALL ON SCHEMA public FROM PUBLIC;
REVOKE ALL ON SCHEMA public FROM rh_dono, rh_app, rh_avaliador;
REVOKE ALL ON ALL TABLES IN SCHEMA public FROM PUBLIC;
REVOKE ALL ON ALL TABLES IN SCHEMA public FROM rh_dono, rh_app, rh_avaliador;

-- As tabelas do RH são achadas sem escrever "rh." em todo comando.
ALTER ROLE rh_app IN DATABASE :"banco" SET search_path = rh;
ALTER ROLE rh_avaliador IN DATABASE :"banco" SET search_path = rh;
