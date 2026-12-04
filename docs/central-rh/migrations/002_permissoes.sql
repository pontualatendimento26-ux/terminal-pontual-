-- Central de RH · P1 · Quem pode o quê em cada tabela do schema rh.
-- Rodar como administrador do Postgres, depois do 001_tabelas.sql:
--   psql -h localhost -U postgres -d <banco> -f 002_permissoes.sql
-- Pode rodar mais de uma vez: tira tudo e concede de novo, então este arquivo é sempre a verdade.
--
-- Regra geral: os dois LEEM tudo do schema rh; cada um GRAVA só no que é dele.
--   rh_app (Erick, o que conversa com gente): candidata, entrevista, questões, teste, simulação, nota final, decisão.
--   rh_avaliador (Paulo, o que mede): persona, personas de cliente, nota de cada fase.
-- Ninguém apaga linha (DELETE): o descarte por prazo de guarda entra numa migration própria, quando o prazo for decidido.
-- Nota, nota final, decisão e auditoria só aceitam linha nova (sem UPDATE): o que foi registrado não é reescrito.

\set ON_ERROR_STOP on

REVOKE ALL ON ALL TABLES IN SCHEMA rh FROM PUBLIC, rh_app, rh_avaliador;
GRANT SELECT ON ALL TABLES IN SCHEMA rh TO rh_app, rh_avaliador;

-- ---- rh_app: o serviço do Erick ----
GRANT INSERT, UPDATE ON
    rh.vagas, rh.candidatas,
    rh.entrevistas, rh.entrevista_respostas,
    rh.questoes, rh.testes_situacionais, rh.teste_respostas,
    rh.simulacoes, rh.questionario_equipe, rh.configuracoes
    TO rh_app;
GRANT INSERT ON rh.notas_finais, rh.decisoes, rh.auditoria TO rh_app;
-- Personas de cliente: o serviço do Erick chama a Central Neural (/rh/personas/generate), GRAVA o que veio e a
-- operação edita o texto e aprova ou rejeita (E7). Decisão do dono em 01/12/2026 (opção A): o rh_app também cria.
-- Continua sem DELETE: persona rejeitada fica, com a situação marcada.
GRANT INSERT ON rh.personas_cliente TO rh_app;
GRANT UPDATE (cenario, perfil, temperamento, objecao_tipica, texto, faixa_dificuldade, situacao, aprovada_por, aprovada_em)
    ON rh.personas_cliente TO rh_app;

-- Usuários e sessões do painel e do portal (004): só o serviço do Erick. Aqui o rh_app também APAGA: sessão
-- vencida e usuário removido saem da tabela. É a única exceção à regra de ninguém apagar linha.
-- O rh_avaliador não lê estas duas (têm resumo de senha e de token).
DO $$
BEGIN
  IF to_regclass('rh.usuarios') IS NOT NULL THEN
    GRANT INSERT, UPDATE, DELETE ON rh.usuarios, rh.sessoes TO rh_app;
    REVOKE ALL ON rh.usuarios, rh.sessoes FROM rh_avaliador;
  END IF;
END $$;

-- ---- rh_avaliador: motor de persona e avaliadores do Paulo ----
GRANT INSERT, UPDATE ON rh.persona_versoes, rh.persona_competencias TO rh_avaliador;
-- Currículos (005): a Central de RH manda o arquivo para a Central Neural (POST /api/v1/rh/curriculos/ler), recebe o
-- texto e os dados lidos pela IA e GRAVA com o rh_app (decisão do dono em 02/12/2026: "a leitura vai ser feita por api").
-- O rh_avaliador continua podendo gravar. Sem UPDATE nem DELETE: currículo novo é linha nova.
DO $$
BEGIN
  IF to_regclass('rh.curriculos') IS NOT NULL THEN
    GRANT INSERT ON rh.curriculos TO rh_app, rh_avaliador;
  END IF;
END $$;
GRANT INSERT ON rh.personas_cliente, rh.avaliacoes, rh.auditoria TO rh_avaliador;
