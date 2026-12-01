-- Central de RH · Usuários e sessões do painel e do portal (pedido do Erick, cartão #64, 01/12/2026).
-- Rodar como administrador do Postgres, depois do 001:
--   psql -h localhost -U postgres -d <banco> -f 004_usuarios_e_sessoes.sql
-- Depois, rodar de novo o 002_permissoes.sql (é ele que dá as permissões destas tabelas).
-- Pode rodar mais de uma vez.
--
-- Três tipos de usuário na Central de RH:
--   ti        superadministrador da Central do TI. NÃO tem linha em rh.usuarios nem senha aqui: a senha é conferida
--             na Central do TI (POST /api/v1/rh/auth/verify). Só aparece em rh.sessoes.
--   rh        cadastrado por um usuário TI.
--   candidato criado a partir do dossiê da candidata; só alcança o próprio teste.
-- O serviço gera os id e as datas (por isso não há valor padrão).

\set ON_ERROR_STOP on
SET ROLE rh_dono;
SET search_path = rh;

SELECT NOT EXISTS (SELECT 1 FROM rh.migracoes WHERE numero = 4) AS aplicar \gset
\if :aplicar
BEGIN;

CREATE TABLE rh.usuarios (
    id           uuid        PRIMARY KEY,
    tipo         text        NOT NULL CHECK (tipo IN ('rh', 'candidato')),
    login        text        NOT NULL UNIQUE,
    nome         text        NOT NULL,
    senha_hash   text        NOT NULL,              -- só o resumo; a senha aparece uma vez, na criação
    candidata_id uuid        REFERENCES rh.candidatas (id),
    ativo        boolean     NOT NULL,
    criado_por   text        NOT NULL,
    criado_em    timestamptz NOT NULL,
    CHECK ((tipo = 'candidato') = (candidata_id IS NOT NULL))
);
-- Uma candidata tem no máximo um usuário.
CREATE UNIQUE INDEX usuarios_uma_por_candidata ON rh.usuarios (candidata_id) WHERE candidata_id IS NOT NULL;

CREATE TABLE rh.sessoes (
    token_hash   text        PRIMARY KEY,           -- resumo do token; o token em si não é guardado
    usuario_id   uuid        REFERENCES rh.usuarios (id), -- nulo na sessão de TI
    tipo         text        NOT NULL CHECK (tipo IN ('ti', 'rh', 'candidato')),
    nome         text        NOT NULL,
    login        text        NOT NULL,
    candidata_id uuid        REFERENCES rh.candidatas (id),
    expira_em    timestamptz NOT NULL,
    criada_em    timestamptz NOT NULL
);
CREATE INDEX sessoes_expira_em ON rh.sessoes (expira_em);

INSERT INTO rh.migracoes (numero, nome) VALUES (4, 'usuarios e sessoes');
COMMIT;
\endif
RESET ROLE;
