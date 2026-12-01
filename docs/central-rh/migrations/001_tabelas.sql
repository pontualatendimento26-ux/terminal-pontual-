-- Central de RH · P1 · Tabelas do schema rh (versão 1; desenho aprovado pelo Paulo em 28/11/2026).
-- Rodar como administrador do Postgres, depois do 000_schema_e_usuarios.sql (as tabelas nascem do rh_dono):
--   psql -h localhost -U postgres -d <banco> -f 001_tabelas.sql
-- Depois: 002_permissoes.sql.
-- Pode rodar mais de uma vez: se a migration já foi aplicada, não faz nada.
--
-- Regras que este desenho cumpre:
--   1. Decisão humana: rh.decisoes exige motivo quando a decisão contraria a sugestão.
--   2. Nenhuma coluna para atributo pessoal (idade, gênero, estado civil, origem, aparência, sotaque).
--   3. Nenhuma coluna para nome, documento, contrato ou telefone de CLIENTE.
--   4. Auditável: toda nota (rh.avaliacoes, rh.notas_finais, rh.decisoes) aponta para a versão da persona.
--   5. Dado de teste: coluna "ficticio" nas tabelas que recebem seed.

\set ON_ERROR_STOP on
SET ROLE rh_dono;
SET search_path = rh;

CREATE TABLE IF NOT EXISTS rh.migracoes (
    numero      integer     PRIMARY KEY,
    nome        text        NOT NULL,
    aplicada_em timestamptz NOT NULL DEFAULT now()
);

SELECT NOT EXISTS (SELECT 1 FROM rh.migracoes WHERE numero = 1) AS aplicar \gset
\if :aplicar
BEGIN;

-- ============ PERSONA "ATENDENTE IDEAL" (Paulo: P6, P7) ============

CREATE TABLE rh.persona_versoes (
    id              uuid        PRIMARY KEY DEFAULT gen_random_uuid(),
    numero          integer     NOT NULL UNIQUE,              -- 1, 2, 3...
    criada_em       timestamptz NOT NULL DEFAULT now(),
    base_inicio     date,                                     -- período dos atendimentos usados
    base_fim        date,
    base_descricao  text        NOT NULL DEFAULT '',          -- quais atendimentos entraram
    manual_versao   text        NOT NULL DEFAULT '',          -- versão do manual de comportamento considerada
    diff_anterior   jsonb       NOT NULL DEFAULT '{}'::jsonb, -- o que mudou em relação à versão anterior
    divergencias    jsonb       NOT NULL DEFAULT '[]'::jsonb, -- manual pede e não aparece nos que fecharam
    candidatas_novas jsonb      NOT NULL DEFAULT '[]'::jsonb, -- aparece nos que fecharam e o manual não menciona
    vigente         boolean     NOT NULL DEFAULT false,
    ficticio        boolean     NOT NULL DEFAULT false
);
-- Só uma versão vigente por vez.
CREATE UNIQUE INDEX persona_versoes_uma_vigente ON rh.persona_versoes (vigente) WHERE vigente;

CREATE TABLE rh.persona_competencias (
    id                uuid         PRIMARY KEY DEFAULT gen_random_uuid(),
    persona_versao_id uuid         NOT NULL REFERENCES rh.persona_versoes (id),
    codigo            text         NOT NULL,                  -- estável entre versões, ex.: "conducao"
    nome              text         NOT NULL,
    descricao         text         NOT NULL DEFAULT '',
    peso              numeric(5,2) NOT NULL CHECK (peso >= 0 AND peso <= 100),
    ancoras           jsonb        NOT NULL DEFAULT '{}'::jsonb, -- {"1": "...", "2": "...", ... "5": "..."}
    evidencias        jsonb        NOT NULL DEFAULT '[]'::jsonb, -- trechos anônimos que sustentam a competência
    ordem             integer      NOT NULL DEFAULT 0,
    UNIQUE (persona_versao_id, codigo)
);

-- ============ VAGA E CANDIDATA (Erick: E4) ============

CREATE TABLE rh.vagas (
    id                uuid        PRIMARY KEY DEFAULT gen_random_uuid(),
    titulo            text        NOT NULL,
    persona_versao_id uuid        NOT NULL REFERENCES rh.persona_versoes (id), -- mesmas perguntas para todas da vaga
    faixa_dificuldade smallint    NOT NULL DEFAULT 2 CHECK (faixa_dificuldade BETWEEN 1 AND 3), -- 1 fácil, 2 média, 3 difícil
    aberta            boolean     NOT NULL DEFAULT true,
    criada_em         timestamptz NOT NULL DEFAULT now(),
    ficticio          boolean     NOT NULL DEFAULT false
);

CREATE TABLE rh.candidatas (
    id          uuid        PRIMARY KEY DEFAULT gen_random_uuid(),
    vaga_id     uuid        NOT NULL REFERENCES rh.vagas (id),
    nome        text        NOT NULL,
    contato     text        NOT NULL DEFAULT '',  -- como o RH envia o link do teste (e-mail ou WhatsApp DA CANDIDATA)
    etapa       text        NOT NULL DEFAULT 'cadastrada'
                CHECK (etapa IN ('cadastrada', 'fase1', 'fase2', 'fase3', 'avaliada', 'decidida')),
    etapa_desde timestamptz NOT NULL DEFAULT now(), -- para o aviso de mais de 3 dias parada
    criada_em   timestamptz NOT NULL DEFAULT now(),
    ficticio    boolean     NOT NULL DEFAULT false
);
CREATE INDEX candidatas_vaga_etapa ON rh.candidatas (vaga_id, etapa);

-- ============ FASE 1: ENTREVISTA (Erick: E3, E4 · Paulo avalia: P8) ============

CREATE TABLE rh.entrevistas (
    id                uuid        PRIMARY KEY DEFAULT gen_random_uuid(),
    candidata_id      uuid        NOT NULL REFERENCES rh.candidatas (id),
    persona_versao_id uuid        NOT NULL REFERENCES rh.persona_versoes (id), -- o roteiro registra a versão usada
    entrevistador     text        NOT NULL,
    realizada_em      timestamptz,
    concluida         boolean     NOT NULL DEFAULT false,
    criada_em         timestamptz NOT NULL DEFAULT now()
);

CREATE TABLE rh.entrevista_respostas (
    id             uuid     PRIMARY KEY DEFAULT gen_random_uuid(),
    entrevista_id  uuid     NOT NULL REFERENCES rh.entrevistas (id),
    competencia_id uuid     NOT NULL REFERENCES rh.persona_competencias (id),
    pergunta       text     NOT NULL DEFAULT '',  -- a pergunta como estava na ficha
    nota           smallint NOT NULL CHECK (nota BETWEEN 1 AND 5),
    evidencia      text     NOT NULL CHECK (length(btrim(evidencia)) > 0), -- evidência escrita é obrigatória
    UNIQUE (entrevista_id, competencia_id)
);

-- ============ FASE 2: TESTE SITUACIONAL (Erick: E5, E6 · Paulo avalia: P9) ============

CREATE TABLE rh.questoes (
    id                   uuid         PRIMARY KEY DEFAULT gen_random_uuid(),
    competencia_codigo   text         NOT NULL,   -- o código da competência (vale entre versões da persona)
    tipo                 text         NOT NULL CHECK (tipo IN ('multipla_escolha', 'escrita')),
    enunciado            text         NOT NULL,
    alternativas         jsonb,                   -- [{"id": "a", "texto": "..."}], só na múltipla escolha
    gabarito             text,                    -- id da alternativa certa, só na múltipla escolha
    peso                 numeric(5,2) NOT NULL DEFAULT 1 CHECK (peso > 0),
    ativa                boolean      NOT NULL DEFAULT true,
    aposentada_em        timestamptz,
    motivo_aposentadoria text         NOT NULL DEFAULT '',
    criada_em            timestamptz  NOT NULL DEFAULT now(),
    ficticio             boolean      NOT NULL DEFAULT false,
    CHECK ((tipo = 'multipla_escolha') = (alternativas IS NOT NULL AND gabarito IS NOT NULL))
);

CREATE TABLE rh.testes_situacionais (
    id                  uuid        PRIMARY KEY DEFAULT gen_random_uuid(),
    candidata_id        uuid        NOT NULL REFERENCES rh.candidatas (id),
    persona_versao_id   uuid        NOT NULL REFERENCES rh.persona_versoes (id),
    link_hash           text        NOT NULL UNIQUE, -- hash do código do link; o código em si não é guardado
    consentimento_em    timestamptz,                 -- aceite do aviso de etapa avaliada por IA
    consentimento_texto text        NOT NULL DEFAULT '', -- o aviso exatamente como ela viu
    iniciado_em         timestamptz,
    concluido_em        timestamptz,
    criado_em           timestamptz NOT NULL DEFAULT now(),
    CHECK (iniciado_em IS NULL OR consentimento_em IS NOT NULL) -- não começa sem aceitar
);

CREATE TABLE rh.teste_respostas (
    id            uuid        PRIMARY KEY DEFAULT gen_random_uuid(),
    teste_id      uuid        NOT NULL REFERENCES rh.testes_situacionais (id),
    questao_id    uuid        NOT NULL REFERENCES rh.questoes (id),
    resposta      text        NOT NULL DEFAULT '',  -- id da alternativa ou o texto escrito
    respondida_em timestamptz NOT NULL DEFAULT now(),
    UNIQUE (teste_id, questao_id)                   -- salvamento parcial: uma linha por questão
);

-- ============ FASE 3: SIMULAÇÃO (Paulo gera: P11 · Erick valida e simula: E7, E8 · Paulo avalia: P10) ============

CREATE TABLE rh.personas_cliente (
    id                uuid        PRIMARY KEY DEFAULT gen_random_uuid(),
    codigo            text        NOT NULL UNIQUE,   -- ex.: "PC-01"
    cenario           text        NOT NULL DEFAULT '', -- ex.: desconfiado, apressado, margem comprometida
    perfil            jsonb       NOT NULL DEFAULT '{}'::jsonb, -- do cliente SINTÉTICO: faixa etária, tipo de benefício, situação de margem, produto (a regra 2 vale para candidata e atendente, não para o cliente inventado)
    temperamento      text        NOT NULL DEFAULT '',
    objecao_tipica    text        NOT NULL DEFAULT '',
    texto             text        NOT NULL DEFAULT '', -- a descrição que a operação revisa e edita
    faixa_dificuldade smallint    CHECK (faixa_dificuldade BETWEEN 1 AND 3),
    situacao          text        NOT NULL DEFAULT 'proposta' CHECK (situacao IN ('proposta', 'aprovada', 'rejeitada')),
    aprovada_por      text,
    aprovada_em       timestamptz,
    gerada_em         timestamptz NOT NULL DEFAULT now(),
    sintetica         boolean     NOT NULL DEFAULT true CHECK (sintetica), -- nunca um caso real
    -- Só entra em sorteio aprovada, e aprovada exige faixa, quem aprovou e quando.
    CHECK (situacao <> 'aprovada' OR (faixa_dificuldade IS NOT NULL AND aprovada_por IS NOT NULL AND aprovada_em IS NOT NULL))
);

CREATE TABLE rh.simulacoes (
    id                 uuid        PRIMARY KEY DEFAULT gen_random_uuid(),
    candidata_id       uuid        NOT NULL REFERENCES rh.candidatas (id),
    persona_cliente_id uuid        NOT NULL REFERENCES rh.personas_cliente (id),
    persona_versao_id  uuid        NOT NULL REFERENCES rh.persona_versoes (id),
    faixa_dificuldade  smallint    NOT NULL CHECK (faixa_dificuldade BETWEEN 1 AND 3), -- a faixa da persona na hora do sorteio
    transcricao        jsonb       NOT NULL DEFAULT '[]'::jsonb, -- [{"autor": "cliente"|"candidata", "texto": "...", "em": "..."}]
    iniciada_em        timestamptz NOT NULL DEFAULT now(),
    concluida_em       timestamptz
);

-- ============ NOTAS (Paulo: P8, P9, P10 · Erick calcula a final: E9) ============

CREATE TABLE rh.avaliacoes (
    id                uuid         PRIMARY KEY DEFAULT gen_random_uuid(),
    candidata_id      uuid         NOT NULL REFERENCES rh.candidatas (id),
    fase              smallint     NOT NULL CHECK (fase BETWEEN 1 AND 3),
    nota              numeric(5,2) NOT NULL CHECK (nota >= 0 AND nota <= 100),
    detalhe           jsonb        NOT NULL DEFAULT '[]'::jsonb, -- por competência (ou dimensão, na fase 3): nota e justificativa
    persona_versao_id uuid         NOT NULL REFERENCES rh.persona_versoes (id),
    origem_tipo       text         NOT NULL CHECK (origem_tipo IN ('entrevista', 'teste_situacional', 'simulacao')),
    origem_id         uuid         NOT NULL,   -- a ficha, o teste ou a simulação que gerou a nota
    avaliador         text         NOT NULL,   -- qual avaliador e versão dele produziu a nota
    criada_em         timestamptz  NOT NULL DEFAULT now(),
    CHECK ((fase = 1 AND origem_tipo = 'entrevista') OR (fase = 2 AND origem_tipo = 'teste_situacional') OR (fase = 3 AND origem_tipo = 'simulacao'))
);
CREATE INDEX avaliacoes_candidata_fase ON rh.avaliacoes (candidata_id, fase, criada_em);

CREATE TABLE rh.notas_finais (
    id                 uuid         PRIMARY KEY DEFAULT gen_random_uuid(),
    candidata_id       uuid         NOT NULL REFERENCES rh.candidatas (id),
    nota               numeric(5,2) NOT NULL CHECK (nota >= 0 AND nota <= 100),
    faixa              text         NOT NULL CHECK (faixa IN ('aderente', 'aderente_com_plano', 'fora_do_perfil')),
    pesos              jsonb        NOT NULL,   -- os pesos e cortes usados NESTE cálculo (eles mudam com o tempo)
    avaliacao_fase1_id uuid         NOT NULL REFERENCES rh.avaliacoes (id), -- sem as três, não há nota final
    avaliacao_fase2_id uuid         NOT NULL REFERENCES rh.avaliacoes (id),
    avaliacao_fase3_id uuid         NOT NULL REFERENCES rh.avaliacoes (id),
    persona_versao_id  uuid         NOT NULL REFERENCES rh.persona_versoes (id),
    justificativa      jsonb        NOT NULL DEFAULT '[]'::jsonb, -- por competência
    calculada_em       timestamptz  NOT NULL DEFAULT now()
);

-- ============ DECISÃO HUMANA (Erick: E10 · Paulo lê na recalibração: P12) ============

CREATE TABLE rh.decisoes (
    id                uuid        PRIMARY KEY DEFAULT gen_random_uuid(),
    candidata_id      uuid        NOT NULL REFERENCES rh.candidatas (id),
    nota_final_id     uuid        NOT NULL REFERENCES rh.notas_finais (id), -- a nota e a faixa sugerida
    persona_versao_id uuid        NOT NULL REFERENCES rh.persona_versoes (id),
    decisao           text        NOT NULL CHECK (decisao IN ('contratar', 'nao_contratar')),
    contra_sugestao   boolean     NOT NULL,
    motivo            text        NOT NULL DEFAULT '',
    decidido_por      text        NOT NULL,
    decidido_em       timestamptz NOT NULL DEFAULT now(),
    CHECK (NOT contra_sugestao OR length(btrim(motivo)) > 0) -- contra a sugestão, o motivo é obrigatório
);

-- ============ EQUIPE ATUAL (Erick: E11, onda 6) ============

CREATE TABLE rh.questionario_equipe (
    id               uuid        PRIMARY KEY DEFAULT gen_random_uuid(),
    atendente_codigo text        NOT NULL UNIQUE, -- o código "atd-..." que a Central Neural devolve; uma resposta por atendente
    respostas        jsonb       NOT NULL DEFAULT '{}'::jsonb, -- autoavaliação por competência, o que trava, o que ensina
    respondido_em    timestamptz NOT NULL DEFAULT now(),
    ficticio         boolean     NOT NULL DEFAULT false
);

-- ============ CONFIGURAÇÃO E AUDITORIA ============

CREATE TABLE rh.configuracoes (
    chave         text        PRIMARY KEY,
    valor         jsonb       NOT NULL,
    atualizada_em timestamptz NOT NULL DEFAULT now()
);
-- Os pesos e os cortes são configuração, não número no código (E9).
INSERT INTO rh.configuracoes (chave, valor) VALUES
    ('nota.pesos',  '{"fase1": 25, "fase2": 25, "fase3": 50}'::jsonb),
    ('nota.faixas', '{"aderente": 80, "aderente_com_plano": 60}'::jsonb);

CREATE TABLE rh.auditoria (
    id        bigint      GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    em        timestamptz NOT NULL DEFAULT now(),
    ator      text        NOT NULL,
    acao      text        NOT NULL,              -- ex.: "avaliacao.criada", "decisao.registrada"
    alvo_tipo text        NOT NULL DEFAULT '',
    alvo_id   text        NOT NULL DEFAULT '',
    detalhe   jsonb       NOT NULL DEFAULT '{}'::jsonb
);

INSERT INTO rh.migracoes (numero, nome) VALUES (1, 'tabelas iniciais');
COMMIT;
\endif
RESET ROLE;
