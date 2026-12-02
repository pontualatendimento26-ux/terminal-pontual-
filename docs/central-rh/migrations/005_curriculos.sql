-- Central de RH · Currículo da candidata e o perfil montado pelo Agente RH (pedido do dono, 01/12/2026).
-- Rodar como administrador do Postgres, depois do 001 e do 003:
--   psql -h localhost -U postgres -d <banco> -f 005_curriculos.sql
-- Depois, rodar de novo o 002_permissoes.sql (é ele que dá as permissões desta tabela).
-- Pode rodar mais de uma vez.
--
-- Fluxo (revisto em 02/12/2026): o RH sobe o currículo na Central de RH, que manda o arquivo para a Central Neural
-- (POST /api/v1/rh/curriculos/ler). A Central Neural tira o texto, a IA copia os dados de cadastro e tudo volta na
-- resposta; quem grava aqui é a Central de RH (rh_app). O arquivo original não é guardado em lugar nenhum.
--
-- EXCEÇÃO ESCRITA ÀS TRAVAS P3/P4 (decisão do dono em 01/12/2026): esta tabela guarda O QUE ESTÁ NO CURRÍCULO,
-- inclusive dado pessoal que a candidata escreveu (idade, contato, endereço...). Só a FOTO não é guardada:
-- o pontual-tools devolve apenas o texto e o arquivo original não é salvo.
-- Por isso texto e perfil NÃO recebem os CHECKs p3_/p4_. A guarda de NOMES de coluna continua valendo:
-- não existe coluna própria para atributo pessoal; o que o currículo traz fica dentro do texto e do perfil.
-- Continua valendo a regra de que a NOTA não usa atributo pessoal (os avaliadores não leem esta tabela).

\set ON_ERROR_STOP on
SET ROLE rh_dono;
SET search_path = rh;

SELECT NOT EXISTS (SELECT 1 FROM rh.migracoes WHERE numero = 5) AS aplicar \gset
\if :aplicar
BEGIN;

CREATE TABLE rh.curriculos (
    id            uuid        PRIMARY KEY DEFAULT gen_random_uuid(),
    candidata_id  uuid        NOT NULL REFERENCES rh.candidatas (id),
    arquivo_nome  text        NOT NULL DEFAULT '',
    arquivo_tipo  text        NOT NULL DEFAULT '',       -- pdf, docx, imagem, txt (o que o pontual-tools reconheceu)
    paginas       integer,
    ocr_usado     boolean     NOT NULL DEFAULT false,
    aviso_leitura text,                                  -- "note" do pontual-tools (ex.: OCR pode ter erro em nomes)
    texto         text        NOT NULL,                  -- tudo o que estava escrito no currículo
    perfil        jsonb       NOT NULL DEFAULT '{}'::jsonb, -- perfil montado pelo Agente RH
    modelo_ia     text        NOT NULL DEFAULT '',       -- qual modelo montou o perfil (auditoria)
    enviado_por   text        NOT NULL DEFAULT '',       -- login de quem subiu na Central de RH
    criado_em     timestamptz NOT NULL DEFAULT now(),
    ficticio      boolean     NOT NULL DEFAULT false
);
CREATE INDEX curriculos_candidata ON rh.curriculos (candidata_id, criado_em DESC);

INSERT INTO rh.migracoes (numero, nome) VALUES (5, 'curriculos e perfil do Agente RH');
COMMIT;
\endif
RESET ROLE;
