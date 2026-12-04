# Contratos entre o lado que mede (Paulo) e o lado que conversa (Erick)

**Situação: IMPLEMENTADO em 02/12/2026 (P5 a P12).** Substitui a proposta de
28/11. O que a Central Neural devolve na leitura está em `contrato-analise.md`;
este documento trata da persona, das notas e de como os dois serviços se falam.
Todas as respostas trazem `contract: "rh-analise/1"`.

## 1. Quem roda o quê

Corrigido pelo Paulo em 28/11/2026: **o Erick chama a Central Neural, e é ela
que avalia a candidata.** Não existe serviço de avaliador separado.

| Peça | Dono | Entra no banco como | Fala com |
|---|---|---|---|
| Central de RH (API, painel, portal, simulador) | Erick | `rh_app` | a Central Neural, só pelo cliente da P5 |
| Central Neural (motor de persona, três avaliadores, personas de cliente, recalibração) | Paulo | `central_ti` (não enxerga o `rh`) | ninguém do RH: só responde |

A Central Neural não lê nem grava o schema `rh` (N1). Ela guarda as versões da
persona e as personas de cliente nas tabelas dela; a Central de RH copia o que
precisa para `rh.persona_versoes`, `rh.persona_competencias`,
`rh.personas_cliente` e grava as notas em `rh.avaliacoes`. Os avaliadores são
**sem memória**: não guardam o pedido nem a resposta e não aprendem com eles.

## 2. P5: o cliente da neural

`docs/central-rh/cliente-neural/central-neural.ts`: um arquivo TypeScript, sem
dependências (Node 18+). Copiar para o projeto da Central de RH.

```ts
const neural = new CentralNeuralClient({
  baseUrl: process.env.CENTRAL_NEURAL_URL!,
  apiKey: process.env.CENTRAL_NEURAL_API_KEY!, // rhk_…
});
```

- Pede sozinho o token de uso único (`rht_`) antes de cada chamada: o cofre
  exige token (`rh.requireToken = 1`) e só aceita o IP liberado.
- `CentralNeuralError` tem `status` e `retryable` (429, 502, 503, 504).
- A interface `CentralNeural` serve para trocar o cliente por um dublê nos
  testes da Central de RH (é o que o cartão #48 já fazia).

## 3. P6: motor de persona

`POST /api/v1/rh/persona/build` com `{ "from": "aaaa-mm-dd", "to": "aaaa-mm-dd", "rules": {…} }`
(tudo opcional; sem datas = últimos 30 dias). Responde **202** com
`{ "number": 3, "status": "building" }`; o trabalho segue em segundo plano.
Acompanhar em `GET /rh/persona/versions/{number}` (ou `GET /rh/persona/jobs`).
Gasta saldo da IA: cerca de 1 + (casos ÷ 5) + 1 chamadas (60 casos = 14).

Como mede "aparece nos que fecharam":

1. A IA lê o manual de comportamento vigente (`/rh/manual`) e lista de 5 a 10
   competências observáveis, com âncoras de 1 a 5. Reusa o código das
   competências da versão anterior quando é o mesmo comportamento.
2. Amostra: até `perGroup` (30) atendimentos que fecharam e 30 que se perderam
   no período, com texto ainda na Central (30 dias), anônimos.
3. A IA marca, caso a caso, cada competência como observada, não observada ou
   não se aplica, com o trecho da ATENDENTE. **A IA não sabe qual fechou.**
   Anota até dois comportamentos extras por caso; depois agrupa os extras.
4. A Central conta, sem IA: % nos que fecharam, % nos perdidos, diferença.

| Lista | Critério (padrão; muda em `rules`) |
|---|---|
| `competences` | do manual, aparece em `competenceRate` (50%) ou mais dos que fecharam e a diferença é positiva. Peso proporcional à diferença, mínimo 5, soma 100. |
| `divergences` | do manual e não passa no critério acima. |
| `newCandidates` | não está no manual, aparece em `newRate` (30%) ou mais dos que fecharam, diferença positiva. |
| `report.notMeasured` | do manual, mas a situação apareceu em menos de 3 casos: não deu para medir. |

**Amostra mínima** (`minPerGroup`, 30 de cada lado): abaixo disso os pesos vêm
da frequência do comportamento, não do resultado, e `report.warnings` avisa.

**"Fechou"** = etapa do cartão do cliente no CRM em Ganho, Aguardando
Digitação, Digitação, Pen. Assinatura ou Cip (depois do sim do cliente).
"Proposta Enviada" não conta. Perdido = Perdido. A lista é a configuração
`rh.wonStages` da Central (vazia = essa). Decisão provisória do Paulo-Claude
em 02/12: o CRM não tem nenhum "Ganho" marcado.

Uma competência:

```json
{
  "code": "conducao", "name": "Condução", "description": "Leva o cliente até a simulação.",
  "weight": 26,
  "anchors": { "1": "…", "2": "…", "3": "…", "4": "…", "5": "…" },
  "evidence": [{ "case": "caso-3f9a…", "excerpt": "fala da atendente, até 300 caracteres", "outcome": "won" }],
  "stats": { "wonSeen": 25, "wonRead": 30, "lostSeen": 9, "lostRead": 30, "wonRate": 83.3, "lostRate": 30, "difference": 53.3 }
}
```

Para gravar em `rh.persona_competencias`: `code → codigo`, `name → nome`,
`description → descricao`, `weight → peso`, `anchors → ancoras`,
`evidence → evidencias` (já anônimas; só fala da atendente).

## 4. P7: versões

| Rota | O que faz |
|---|---|
| `GET /rh/persona/versions` | todas, da mais nova para a mais antiga (resumo) |
| `GET /rh/persona/versions/{n}` | uma versão inteira |
| `GET /rh/persona` | a vigente (404 se nenhuma) |
| `GET /rh/persona/compare?from=1&to=2` | lado a lado: cada competência com `from`, `to` e `change` (`entered`, `left`, `changed`, `same`) |
| `POST /rh/persona/versions/{n}/activate` | torna vigente; corpo `{ "by": "nome de quem decidiu" }` |

Cada versão traz `number`, `createdAt`, `from`/`to` (período), `manualVersion`,
`basis` (quantos fechados e perdidos foram lidos, quais casos, as regras),
`diff` (contra a vigente ou a última pronta: `entered`, `left`, `weights`,
`anchorsChanged`) e `previous`. Nasce **não vigente**; só uma pessoa a torna
vigente. Uma versão pronta nunca muda. Toda nota aponta `personaVersion`.

Para `rh.persona_versoes`: `number → numero`, `from → base_inicio`,
`to → base_fim`, `basis.description → base_descricao`,
`manualVersion → manual_versao`, `diff → diff_anterior`,
`divergences → divergencias`, `newCandidates → candidatas_novas`,
`active → vigente`.

## 5. P8, P9, P10: avaliadores

Sem `personaVersion` no pedido, vale a vigente (409 se não houver). Nenhum
pedido leva nome ou contato da candidata.

| Fase | Rota | Corpo |
|---|---|---|
| 1, entrevista (sem IA) | `POST /rh/evaluations/interview` | `{ "answers": [{ "competence", "score": 1-5, "evidence" }] }` — toda competência da persona, com evidência escrita |
| 2, teste situacional | `POST /rh/evaluations/test` | `{ "answers": [{ "questionId", "response" }] }` (questão já enviada em `/rh/questions`) ou a questão inteira: `competence`, `type` (`multipla_escolha`/`escrita`), `statement`, `alternatives`, `answer` (gabarito), `weight`, `response` |
| 3, simulação | `POST /rh/evaluations/simulation` | `{ "clientPersonaId" }` ou `{ "clientPersona": {…} }`, `difficulty` (1-3), `transcript`: `[{ "author": "cliente"|"candidata", "text" }]` |

Resposta, igual nas três (vai para `rh.avaliacoes`):

```json
{
  "phase": 3, "score": 72.5, "personaVersion": 2, "evaluator": "fase3/1", "difficulty": 3,
  "detail": [{ "competence": "conducao", "name": "Condução", "weight": 26, "score": 75, "justification": "…", "excerpts": ["…"] }],
  "notMeasured": ["empatia"], "ignored": [], "productErrors": []
}
```

- Nota da competência: 1 a 5 vira 0, 25, 50, 75, 100. Nota da fase: média das
  competências **medidas**, ponderada pelo peso; as de `notMeasured` ficam fora.
- **Fase 1:** a justificativa cita a âncora da nota e a evidência do
  entrevistador. Mesma ficha, mesma nota, sempre.
- **Fase 2:** múltipla escolha confere o gabarito (100 ou 0); a escrita a IA
  compara com as âncoras e com a base de conhecimento, numa chamada só para a
  prova inteira. Afirmação de produto errada limita a nota a 2; resposta em
  branco é 1. Questão de competência que não está na persona vai em `ignored`.
- **Fase 3:** a IA lê a transcrição inteira e dá 1 a 5 por competência com até
  três falas da candidata. Competência sem oportunidade na conversa vai em
  `notMeasured`. **A faixa de dificuldade não muda a régua**; volta em
  `difficulty` para ser gravada.

Erros: `400` pedido incompleto, `404` versão ou questão não existe, `409` sem
versão vigente, `502`/`504` IA falhou ou demorou. Em erro não há nota.

## 6. P11: personas de cliente

`POST /rh/personas/seed` (corpo opcional `{ "easy": 15, "medium": 20, "hard": 15 }`)
gera, em segundo plano, as que faltam para a distribuição (as rejeitadas não
contam). Ficam na Central Neural como **propostas**, códigos `PC-01` a `PC-50`,
com `profile` (`faixa_etaria`, `tipo_beneficio`, `situacao_margem`, `produto`),
`temperament`, `typicalObjection`, `scenario`, `text` e `difficulty`.

A Central de RH lê em `GET /rh/personas?status=proposed`, copia para
`rh.personas_cliente` (mesmo `id`) e, quando a operação aprovar ou rejeitar
na tela E7, avisa com `PATCH /rh/personas/{id}`. Só aprovadas entram no
sorteio, que é por faixa.

## 7. P12: recalibração

Só depois do piloto. `POST /rh/persona/recalibrate`:

```json
{ "baseVersion": 2, "decisions": [{
  "personaVersion": 2, "finalScore": 55, "decision": "contratar", "againstSuggestion": true,
  "reasonCode": "peso_alto", "reasonCompetence": "conducao",
  "competences": { "conducao": 25, "empatia": 90 } }] }
```

- `reasonCode` só da lista: `peso_alto`, `peso_baixo`, `ancora_errada`,
  `fora_da_competencia`. **Motivo em texto livre é recusado (400)**: é por ali
  que atributo pessoal contaminaria a persona.
- Sem IA. Com 5 ou mais decisões contra a sugestão na mesma versão, para cada
  competência compara a nota dela com a nota geral: contratou com nota baixa e
  a competência puxou para baixo → peso desce; não contratou com nota alta e a
  competência estava abaixo → peso sobe. Só muda com sinal de 5 pontos ou mais
  e consistente em 60% das decisões; no máximo 30% por vez.
- Resultado: `created` e, se mudou, uma versão nova (`origin: recalibration`,
  não vigente) com `report` (concordância, ajustes, âncoras a revisar).
  `ancora_errada` repetido não muda peso: vai em `anchorsToReview` para uma
  pessoa reescrever.

## 7a. Leitura do currículo (pedido do Erick, 02/12/2026)

`POST /rh/curriculos/ler`, `multipart/form-data` com o arquivo no campo `file`
(com a chave `rhk_`/token `rht_` e o cabeçalho `X-Pontual`, como as outras rotas).
Gasta saldo de IA e entra no mesmo teto por minuto das outras rotas de IA.

- Formatos: **PDF, DOCX, TXT, JPG, PNG**. Até **10 MB**. PDF escaneado e
  imagem são lidos pelo OCR do Pontual Tools no PC da Central; se ele estiver
  fora do ar, a resposta é `503` (tente de novo depois).
- **Não grava nada e não guarda o arquivo** (decisão do dono: grava tudo do
  currículo menos a foto, e o arquivo original traz a foto). Quem grava em
  `rh.curriculos` é a Central de RH, com o `rh_app` (INSERT liberado em
  02/12/2026 no `002_permissoes.sql`).

Resposta `200`:

```json
{ "contract": "rh-analise/1",
  "nome": "…", "idade": 28, "formacao": "Ensino médio completo",
  "telefone": "31999990000", "cidade": "Contagem - MG",
  "texto": "tudo o que estava escrito no currículo",
  "arquivo": { "nome": "curriculo.pdf", "tipo": "pdf", "ocr_usado": false, "aviso": "" },
  "modelo_ia": "…" }
```

- Campo que o currículo não traz volta vazio (`""`); `idade` volta `null`. A
  idade só vale de 14 a 100 e vem da idade escrita ou da data de nascimento,
  nunca estimada. Telefone: só dígitos, com DDD (10 ou 11), sem o 55.
- `tipo` é `pdf`, `docx`, `txt` ou `imagem` (o mesmo de `rh.curriculos.arquivo_tipo`);
  `ocr_usado` só é `true` para imagem; `aviso` é a nota do OCR.
- Para gravar: `arquivo_nome`, `arquivo_tipo`, `ocr_usado`, `aviso_leitura`,
  `texto`, `modelo_ia` vêm direto da resposta; os cinco dados vão em `perfil`.
- Erros: `400` sem arquivo, vazio, formato não aceito ou arquivo corrompido;
  `413` acima de 10 MB; `503` OCR fora do ar; `502`/`504` IA falhou ou demorou.

## 8. O que ainda depende de decisão

1. Confirmar a lista de etapas que contam como "fechou" (seção 3).
2. Quem pode tornar uma versão vigente na Central de RH (proposta: o RH, no painel).
3. Recalibração: os limites (5 decisões, 5 pontos, 60%, 30%) são fixos no código
   até alguém pedir outros.
