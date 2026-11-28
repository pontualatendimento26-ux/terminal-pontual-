-- Central de RH · P3 e P4 · As travas do schema rh, postas no próprio banco.
-- Rodar como administrador do Postgres, depois do 001 e do 002:
--   psql -h localhost -U postgres -d <banco> -f 003_guardas.sql
-- Pode rodar mais de uma vez.
--
-- P4 (atributo pessoal): idade, gênero, estado civil, origem, aparência, sotaque e parecidos não entram no
--   perfil nem na nota. Não é validação de formulário: não pode EXISTIR lugar para o dado.
--     a) Coluna: criar ou alterar tabela do schema rh com uma coluna dessas é recusado pelo banco.
--     b) Chave de JSON: as colunas jsonb de persona, nota e questionário recusam chave com esse nome.
--   Exceção única e escrita: rh.personas_cliente.perfil, o perfil do cliente SINTÉTICO (faixa etária do
--   cliente inventado). Não é candidata nem atendente, e a tabela só aceita sintetica = true.
--
-- P3 (dado de cliente): o schema rh REFERENCIA o atendimento pelo código anônimo ("caso-…") e a atendente pelo
--   código ("atd-…"), que vêm da Central Neural. Ele só MATERIALIZA trecho curto, já anônimo, como evidência.
--     a) Coluna: não pode existir coluna para documento, telefone, contrato, benefício ou endereço, nem
--        coluna de nome/contato de cliente.
--     b) Chave de JSON: nenhuma coluna jsonb aceita chave com esses nomes.
--     c) Conteúdo: as colunas onde trecho de atendimento pode ser copiado recusam texto com CPF, CNPJ,
--        telefone ou e-mail.
--   O contato e o nome da CANDIDATA (rh.candidatas) não são dado de cliente e ficam.
--   Limite conhecido: nome de pessoa solto no meio de um texto não é reconhecido por regra. Por isso a evidência
--   guarda só a fala da atendente, curta, já passada pelo anonimizador da Central Neural.

\set ON_ERROR_STOP on
BEGIN;

-- Minúsculas, sem acento e com "_" no lugar de espaço e traço, para a regra valer para "gênero", "GENERO",
-- "Estado Civil" e "estado-civil".
CREATE OR REPLACE FUNCTION rh.nome_plano(nome text) RETURNS text
LANGUAGE sql IMMUTABLE PARALLEL SAFE
SET search_path = pg_catalog
AS $$ SELECT regexp_replace(translate(lower(nome), 'áàâãäéèêëíìîïóòôõöúùûüç', 'aaaaaeeeeiiiiooooouuuuc'), '[^a-z0-9]+', '_', 'g') $$;

-- P4: o nome é de atributo pessoal?
CREATE OR REPLACE FUNCTION rh.nome_de_atributo_pessoal(nome text) RETURNS boolean
LANGUAGE sql IMMUTABLE PARALLEL SAFE
SET search_path = pg_catalog
AS $$
  SELECT rh.nome_plano(nome) ~ ('(^|[^a-z])('
    || 'idade|faixa_etaria|faixaetaria|nascimento|data_nasc|dt_nasc|aniversario|anos_de_idade'
    || '|sexo|genero'
    || '|estado_civil|estadocivil|casad[oa]|solteir[oa]|divorciad[oa]|viuv[oa]|conjuge|filhos|gravid[ae]z|gravida|gestante'
    || '|raca|etnia|cor_da_pele|cor_pele'
    || '|naturalidade|nacionalidade|cidade_natal|origem_etnica|origem_social|origem_regional|regiao_de_origem'
    || '|sotaque|aparencia|altura|peso_corporal|foto|fotografia'
    || '|religiao|orientacao_sexual|deficiencia'
    || ')([^a-z]|$)')
$$;

-- P3: o nome é de dado que identifica cliente?
CREATE OR REPLACE FUNCTION rh.nome_de_dado_de_cliente(nome text) RETURNS boolean
LANGUAGE sql IMMUTABLE PARALLEL SAFE
SET search_path = pg_catalog
AS $$
  SELECT rh.nome_plano(nome) ~ ('(^|[^a-z])('
    || 'cpf|cnpj|rg|documento|identidade'
    || '|telefone|celular|fone|whatsapp'
    -- "tipo de benefício" é perfil e fica; o NÚMERO do benefício identifica e não entra.
    || '|contrato|matricula|numero_beneficio|numero_do_beneficio|beneficio_numero|nb|conta_bancaria|agencia'
    || '|endereco|cep|logradouro'
    || '|nome_cliente|cliente_nome|nome_do_cliente|contato_cliente|cliente_contato|email_cliente|cliente_email'
    || ')([^a-z]|$)')
$$;

-- Todas as chaves de um JSON, em qualquer profundidade.
CREATE OR REPLACE FUNCTION rh.chaves_do_json(valor jsonb) RETURNS SETOF text
LANGUAGE sql IMMUTABLE PARALLEL SAFE
SET search_path = pg_catalog
AS $$ SELECT jsonb_path_query(valor, 'strict $.** ? (@.type() == "object").keyvalue().key') #>> '{}' $$;

CREATE OR REPLACE FUNCTION rh.json_sem_atributo_pessoal(valor jsonb) RETURNS boolean
LANGUAGE sql IMMUTABLE PARALLEL SAFE
SET search_path = pg_catalog
AS $$ SELECT valor IS NULL OR NOT EXISTS (SELECT 1 FROM rh.chaves_do_json(valor) chave WHERE rh.nome_de_atributo_pessoal(chave)) $$;

CREATE OR REPLACE FUNCTION rh.json_sem_dado_de_cliente(valor jsonb) RETURNS boolean
LANGUAGE sql IMMUTABLE PARALLEL SAFE
SET search_path = pg_catalog
AS $$ SELECT valor IS NULL OR NOT EXISTS (SELECT 1 FROM rh.chaves_do_json(valor) chave WHERE rh.nome_de_dado_de_cliente(chave)) $$;

-- P3: o texto traz CPF, CNPJ, telefone ou e-mail? (os mesmos formatos do anonimizador da Central Neural)
CREATE OR REPLACE FUNCTION rh.texto_sem_dado_identificavel(texto text) RETURNS boolean
LANGUAGE sql IMMUTABLE PARALLEL SAFE
SET search_path = pg_catalog
AS $$
  SELECT texto IS NULL OR NOT (
       texto ~ '[[:alnum:]_.+-]+@[[:alnum:]-]+(\.[[:alnum:]-]+)+'                                  -- e-mail
    OR texto ~ '(^|[^0-9])[0-9]{2}\.?[0-9]{3}\.?[0-9]{3}/[0-9]{4}-?[0-9]{2}([^0-9]|$)'              -- CNPJ
    OR texto ~ '(^|[^0-9])[0-9]{3}\.[0-9]{3}\.[0-9]{3} ?-? ?[0-9]{2}([^0-9]|$)'                      -- CPF com pontos
    OR texto ~ '(^|[^0-9a-z.,-])[0-9]{11}([^0-9]|$)'                                                     -- CPF ou celular só dígitos
    OR texto ~ '(^|[^0-9a-z.,-])(\+?55[ .-]?)?(\([0-9]{2}\)|[0-9]{2})[ .-]?(9[ .-]?)?[0-9]{4}[ .-]?[0-9]{4}([^0-9]|$)' -- telefone
  )
$$;

-- ---- Colunas: o banco recusa a tabela ----

CREATE OR REPLACE FUNCTION rh.guarda_colunas() RETURNS event_trigger
LANGUAGE plpgsql
SECURITY DEFINER                 -- roda como o dono: quem cria tabela em outro schema não enxerga o rh
SET search_path = pg_catalog
AS $$
DECLARE ruim record;
BEGIN
  SELECT c.relname AS tabela, a.attname AS coluna,
         CASE WHEN rh.nome_de_atributo_pessoal(a.attname) THEN 'atributo pessoal (P4)' ELSE 'dado que identifica cliente (P3)' END AS motivo
    INTO ruim
    FROM pg_attribute a
    JOIN pg_class c ON c.oid = a.attrelid
    JOIN pg_namespace n ON n.oid = c.relnamespace
   WHERE n.nspname = 'rh' AND c.relkind IN ('r', 'p', 'v', 'm') AND a.attnum > 0 AND NOT a.attisdropped
     AND (rh.nome_de_atributo_pessoal(a.attname) OR rh.nome_de_dado_de_cliente(a.attname))
   LIMIT 1;
  IF FOUND THEN
    RAISE EXCEPTION 'Coluna rh.%.% recusada: %. O schema de RH não tem lugar para esse dado.', ruim.tabela, ruim.coluna, ruim.motivo
      USING ERRCODE = 'check_violation';
  END IF;
END $$;

DROP EVENT TRIGGER IF EXISTS rh_guarda_colunas;
CREATE EVENT TRIGGER rh_guarda_colunas ON ddl_command_end
  WHEN TAG IN ('CREATE TABLE', 'CREATE TABLE AS', 'SELECT INTO', 'ALTER TABLE', 'CREATE VIEW', 'CREATE MATERIALIZED VIEW')
  EXECUTE FUNCTION rh.guarda_colunas();

-- ---- Chaves de JSON e conteúdo: restrições nas tabelas ----

CREATE OR REPLACE FUNCTION pg_temp.restringir(tabela text, nome text, expressao text) RETURNS void
LANGUAGE plpgsql AS $$
BEGIN
  EXECUTE format('ALTER TABLE rh.%I DROP CONSTRAINT IF EXISTS %I', tabela, nome);
  EXECUTE format('ALTER TABLE rh.%I ADD CONSTRAINT %I CHECK (%s)', tabela, nome, expressao);
END $$;

-- P4: nenhuma chave de atributo pessoal em persona, nota, decisão, questão e questionário.
SELECT pg_temp.restringir('persona_versoes', 'p4_sem_atributo_pessoal',
  'rh.json_sem_atributo_pessoal(diff_anterior) AND rh.json_sem_atributo_pessoal(divergencias) AND rh.json_sem_atributo_pessoal(candidatas_novas)');
SELECT pg_temp.restringir('persona_competencias', 'p4_sem_atributo_pessoal',
  'rh.json_sem_atributo_pessoal(ancoras) AND rh.json_sem_atributo_pessoal(evidencias)');
SELECT pg_temp.restringir('avaliacoes', 'p4_sem_atributo_pessoal', 'rh.json_sem_atributo_pessoal(detalhe)');
SELECT pg_temp.restringir('notas_finais', 'p4_sem_atributo_pessoal',
  'rh.json_sem_atributo_pessoal(pesos) AND rh.json_sem_atributo_pessoal(justificativa)');
SELECT pg_temp.restringir('questoes', 'p4_sem_atributo_pessoal', 'rh.json_sem_atributo_pessoal(alternativas)');
SELECT pg_temp.restringir('questionario_equipe', 'p4_sem_atributo_pessoal', 'rh.json_sem_atributo_pessoal(respostas)');
SELECT pg_temp.restringir('simulacoes', 'p4_sem_atributo_pessoal', 'rh.json_sem_atributo_pessoal(transcricao)');
SELECT pg_temp.restringir('configuracoes', 'p4_sem_atributo_pessoal', 'rh.json_sem_atributo_pessoal(valor)');
SELECT pg_temp.restringir('auditoria', 'p4_sem_atributo_pessoal', 'rh.json_sem_atributo_pessoal(detalhe)');
-- rh.personas_cliente.perfil fica de fora de propósito: é o cliente sintético (ver o cabeçalho).

-- P3: nenhuma chave de dado de cliente em coluna jsonb nenhuma.
SELECT pg_temp.restringir('persona_versoes', 'p3_sem_chave_de_cliente',
  'rh.json_sem_dado_de_cliente(diff_anterior) AND rh.json_sem_dado_de_cliente(divergencias) AND rh.json_sem_dado_de_cliente(candidatas_novas)');
SELECT pg_temp.restringir('persona_competencias', 'p3_sem_chave_de_cliente',
  'rh.json_sem_dado_de_cliente(ancoras) AND rh.json_sem_dado_de_cliente(evidencias)');
SELECT pg_temp.restringir('personas_cliente', 'p3_sem_chave_de_cliente', 'rh.json_sem_dado_de_cliente(perfil)');
SELECT pg_temp.restringir('avaliacoes', 'p3_sem_chave_de_cliente', 'rh.json_sem_dado_de_cliente(detalhe)');
SELECT pg_temp.restringir('notas_finais', 'p3_sem_chave_de_cliente', 'rh.json_sem_dado_de_cliente(justificativa)');
SELECT pg_temp.restringir('simulacoes', 'p3_sem_chave_de_cliente', 'rh.json_sem_dado_de_cliente(transcricao)');
SELECT pg_temp.restringir('questionario_equipe', 'p3_sem_chave_de_cliente', 'rh.json_sem_dado_de_cliente(respostas)');
SELECT pg_temp.restringir('auditoria', 'p3_sem_chave_de_cliente', 'rh.json_sem_dado_de_cliente(detalhe)');

-- P3: onde trecho de atendimento real pode ser copiado, o texto não pode trazer CPF, CNPJ, telefone ou e-mail.
SELECT pg_temp.restringir('persona_versoes', 'p3_sem_dado_identificavel',
  'rh.texto_sem_dado_identificavel(base_descricao) AND rh.texto_sem_dado_identificavel(diff_anterior::text)'
  || ' AND rh.texto_sem_dado_identificavel(divergencias::text) AND rh.texto_sem_dado_identificavel(candidatas_novas::text)');
SELECT pg_temp.restringir('persona_competencias', 'p3_sem_dado_identificavel',
  'rh.texto_sem_dado_identificavel(descricao) AND rh.texto_sem_dado_identificavel(ancoras::text) AND rh.texto_sem_dado_identificavel(evidencias::text)');
SELECT pg_temp.restringir('personas_cliente', 'p3_sem_dado_identificavel',
  'rh.texto_sem_dado_identificavel(cenario) AND rh.texto_sem_dado_identificavel(perfil::text) AND rh.texto_sem_dado_identificavel(temperamento)'
  || ' AND rh.texto_sem_dado_identificavel(objecao_tipica) AND rh.texto_sem_dado_identificavel(texto)');

-- As funções são do dono do schema, como as tabelas.
DO $$
DECLARE item record;
BEGIN
  FOR item IN SELECT p.oid::regprocedure AS assinatura FROM pg_proc p JOIN pg_namespace n ON n.oid = p.pronamespace
              WHERE n.nspname = 'rh' AND p.proname <> 'guarda_colunas'
  LOOP
    EXECUTE format('ALTER FUNCTION %s OWNER TO rh_dono', item.assinatura);
  END LOOP;
END $$;
-- A guarda de colunas roda com o poder do dono dela (o administrador) e ninguém a chama à mão.
REVOKE ALL ON FUNCTION rh.guarda_colunas() FROM PUBLIC;

INSERT INTO rh.migracoes (numero, nome) VALUES (3, 'guardas de atributo pessoal e de dado de cliente (P3, P4)')
  ON CONFLICT (numero) DO NOTHING;
COMMIT;
