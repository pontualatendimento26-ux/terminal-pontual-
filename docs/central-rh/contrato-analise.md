# Contrato da Central Neural para a Central de RH (`rh-analise/1`)

Como a Central de RH lê, por programa, o que a Central Neural sabe e pede a
ela o que precisa da IA. Cobre as tarefas N3 a N6 (lado da Central) e resume
a N1.

Quem consome: o cliente da neural (P5), o motor de persona (P6) e os
avaliadores. O código do Erick não chama estas rotas direto; passa pelo
cliente P5.

## O que este contrato garante

- **Os nomes dos campos são fixos.** A análise interna grava o perfil com os
  nomes do prompt (`pontos_fortes`, `dificuldades`…). As rotas traduzem para
  os nomes deste documento. Se o prompt mudar, a tradução muda junto e a
  saída continua igual.
- **Campo nunca falta.** Texto que a análise não escreveu vem `""`; lista vem
  `[]`. Só os campos marcados abaixo podem vir `null`.
- **A versão vai em cada resposta**, no campo `contract`. Campo novo não muda
  o número. Tirar, renomear ou mudar o sentido de um campo vira
  `rh-analise/2`, avisado no Trello antes.
- **Nada de cliente.** Nenhuma resposta traz nome, CPF, telefone, e-mail,
  número de contrato, benefício ou conta.
- **As rotas `GET` são só leitura e não chamam a IA.** Consultar não gasta
  saldo e devolve o que está gravado. As três rotas `POST` da seção "Rotas
  que chamam a IA" gastam saldo.
- **Mão única.** A Central de RH consulta a Central Neural. A Central Neural
  nunca chama a de RH e nunca aprende com dado de RH (seção "Isolamento").
  A única coisa que a Central de RH escreve aqui é o banco de questões do
  Agente RH, que fica à parte e que a IA não lê.

## O que este contrato NÃO entrega

Dito aqui para ninguém construir em cima de algo que não existe.

1. **Análise por atendimento.** A IA escreve uma leitura por atendente, não
   uma avaliação de cada conversa. Não há nota, categoria nem competência por
   atendimento. O que existe por atendimento é o desfecho (Ganho, Perdido).
2. **Valor e pagamento.** O desfecho é a etapa do cartão do cliente no funil
   do CRM, marcada pela equipe. A Central não recebe o valor da operação nem
   a confirmação de proposta paga.
3. **Leitura isolada por período.** Cada leitura de comportamento é
   acumulada: a análise recebe o perfil anterior e o atualiza com o material
   novo. A leitura de uma data é "como a IA via a atendente até ali". Para
   ver evolução, compare duas leituras.
4. **Passado.** O histórico das leituras começou em 27/11/2026 e o do manual
   em 28/11/2026. O desfecho começou a ser conferido em 28/11/2026.
5. **Texto de atendimento com mais de 30 dias.** A Central apaga as mensagens
   do CRM depois desse prazo; o código do caso deixa de abrir. O desfecho e
   quem conduziu continuam consultáveis.

## Acesso

- Base: `http://<central>:5080/api/v1/rh`
- A **Central de RH** entra com a chave de API, no cabeçalho
  `Authorization: Bearer rhk_…`. A chave abre as rotas deste documento e mais
  nada da Central. Chave errada ou revogada: `401`.
- O **superadministrador** logado no painel também entra. Administrador
  comum: `403`.
- Ler pontos fortes, leitura de comportamento, texto de caso, desfecho, e
  cada pedido à IA, ficam na auditoria com o nome da chave.

### A chave de API

Só o superadministrador, pelo painel (não pela chave):

| Rota | O que faz |
|---|---|
| `POST /rh/keys` com `{ "name": "Central de RH" }` | Cria. A resposta traz `key`, que aparece **só desta vez**. |
| `GET /rh/keys` | Lista: nome, começo da chave, criada por, último uso, ativa ou revogada. |
| `DELETE /rh/keys/{id}` | Revoga. Para de valer na hora. |

A Central guarda só o resumo criptográfico da chave. Ainda não há tela para
isso no painel. A chave vai no `.env` da Central de RH, nunca em cartão do
Trello nem no Git. A comunicação é HTTP dentro da rede local, sem
criptografia: a chave não deve sair da rede.

## Códigos

| Código | Formato | O que é |
|---|---|---|
| Atendente | `atd-` + 12 letras/números | Derivado do nome. Computador e celular com o mesmo nome são a mesma pessoa. Não é o número da máquina. Muda se o nome da atendente for corrigido na Central. |
| Caso | `caso-` + 12 letras/números | Derivado do número da conversa no CRM, sem dar para voltar a ele. |

## Período

Parâmetros `from` e `to`, no formato `aaaa-mm-dd`, em dias de Brasília, os
dois inclusive. Sem `to`: hoje. Sem `from`: 29 dias antes de `to` (30 dias no
total).

Os números dos exemplos deste documento são ilustrativos.

## Rotas de leitura

### `GET /rh`

Situação da porta. Serve para o cliente conferir a versão antes de ler.

```json
{ "contract": "rh-analise/1", "attendants": 6, "strengths": 31, "knowledge": 120, "cases": 1032 }
```

### `GET /rh/attendants`

As atendentes com máquina aprovada, em ordem de nome.

```json
[
  { "id": "atd-3f9a1c0b7d2e", "name": "Maria Souza", "profileUpdatedAt": "2026-11-28T15:48:55Z", "profileVersions": 2 }
]
```

| Campo | Tipo | Sentido |
|---|---|---|
| `id` | texto | Código da atendente. |
| `name` | texto | Nome como está na Central. |
| `profileUpdatedAt` | data UTC ou `null` | Última leitura gravada. `null` = ainda sem leitura. |
| `profileVersions` | inteiro | Quantas leituras existem no histórico. |

### `GET /rh/attendants/{id}/behavior?from=&to=`

As leituras de comportamento gravadas no período, da mais antiga para a mais
nova. Uma leitura nasce a cada análise da atendente (no máximo uma a cada
20 horas, e só quando há material novo).

```json
{
  "contract": "rh-analise/1",
  "from": "2026-11-01",
  "to": "2026-11-28",
  "readings": [
    {
      "at": "2026-11-28T15:48:55Z",
      "model": "…",
      "summary": "…",
      "service": "…",
      "style": "…",
      "experience": "intermediaria",
      "strengths": ["…"],
      "difficulties": ["…"],
      "recommendations": ["…"],
      "topics": ["…"],
      "messagesAnalyzed": 16,
      "whatsAppAnalyzed": 0,
      "crmAnalyzed": 808
    }
  ]
}
```

| Campo | Tipo | Sentido |
|---|---|---|
| `at` | data UTC | Quando a leitura foi escrita. |
| `model` | texto | Modelo de IA que escreveu. |
| `summary` | texto | Com quais bancos e operações ela trabalha. |
| `service` | texto | Como atende o cliente: clareza, tom, condução, pedido de dados. |
| `style` | texto | Como escreve e como pergunta à assistente. |
| `experience` | texto | `iniciante`, `intermediaria`, `experiente`, `indefinida` ou `""`. |
| `strengths` | lista de texto | O que ela já domina. |
| `difficulties` | lista de texto | Dificuldades recorrentes. |
| `recommendations` | lista de texto | Como ajudá-la melhor. |
| `topics` | lista de texto | Assuntos que aparecem no trabalho dela. |
| `messagesAnalyzed` | inteiro | Perguntas à assistente lidas até ali (acumulado). |
| `whatsAppAnalyzed` | inteiro | Conversas de WhatsApp lidas até ali (acumulado). |
| `crmAnalyzed` | inteiro | Conversas do CRM lidas até ali (acumulado). |

Os três contadores dizem com quanto material a leitura foi feita. Leitura
com contador baixo é amostra pequena.

Os textos são escritos pela IA em linguagem livre. O contrato fixa os campos,
não as palavras: não compare texto por igualdade.

### `GET /rh/attendants/{id}/services?from=&to=&limit=`

Os atendimentos da atendente no período, do mais recente para o mais antigo.
Entra a conversa do CRM em que ela escreveu no período e em que cliente e
equipe têm pelo menos 2 mensagens cada. `limit` vai de 1 a 500 (padrão 100).

```json
{
  "contract": "rh-analise/1",
  "from": "2026-11-22",
  "to": "2026-11-28",
  "total": 214,
  "efficacyAvailable": true,
  "efficacyNote": "O campo effective vem da etapa do cartão do cliente no funil do CRM…",
  "items": [
    { "caseId": "caso-8c1e04a7b9f2", "day": "2026-11-27", "lines": 18, "clientLines": 9, "attendantLines": 7, "effective": true, "stage": "Ganho" }
  ]
}
```

| Campo | Tipo | Sentido |
|---|---|---|
| `total` | inteiro | Quantos atendimentos existem no período (pode ser maior que `items`). |
| `efficacyAvailable` | booleano | `true` quando a Central já conferiu etapas no CRM. |
| `efficacyNote` | texto | Diz de onde o desfecho vem e o que ele não cobre. |
| `caseId` | texto | Abre o texto em `/rh/cases/{caseId}`. |
| `day` | `aaaa-mm-dd` | Dia de Brasília em que a conversa começou. |
| `lines` | inteiro | Mensagens do cliente e da equipe na conversa. |
| `clientLines` | inteiro | Mensagens do cliente. |
| `attendantLines` | inteiro | Mensagens desta atendente no período. |
| `effective` | booleano ou `null` | `true` = Ganho, `false` = Perdido, `null` = outra etapa, sem cartão ou ainda não conferido. |
| `stage` | texto | A etapa como o CRM escreve; `""` se não há. |

### `GET /rh/cases/{caseId}`

O texto do atendimento, sem dados pessoais. Até 150 mensagens; mensagem com
mais de 1.500 caracteres é cortada com ` […]`.

```json
{ "id": "caso-8c1e04a7b9f2", "lines": 18, "text": "[dia 1 14:02] Cliente: …\n[dia 1 14:03] Atendente: Oi [CLIENTE]! …" }
```

Cada linha: `[dia N HH:mm] Cliente|Atendente: texto`. O dia é contado do
começo da conversa; a data real não aparece.

Marcadores que substituem o dado pessoal: `[CPF]`, `[CNPJ]`, `[TELEFONE]`,
`[EMAIL]`, `[NUMERO]`, `[CLIENTE]`, `[ATENDENTE]`, `[NOME]`. Valores em
dinheiro, datas e horários ficam.

Limite conhecido: a troca é por regra fixa, sem IA. Um nome que a Central não
conhece e aparece solto no meio da frase pode passar. Quem copiar trecho de
caso para o schema de RH deve tratar isso (ver P3).

### `GET /rh/outcomes?from=&to=&result=&limit=`

Desfecho e produção (N4): quais atendimentos fecharam no período e quem os
conduziu. `result` = `won` (padrão), `lost`, `open` ou `all`. O período vale
pela **última mensagem** do atendimento. `limit` vai de 1 a 1000 (padrão 200).

```json
{
  "contract": "rh-analise/1",
  "from": "2026-11-01", "to": "2026-11-28", "result": "won",
  "total": 37,
  "checkedThrough": "2026-11-28T19:40:00Z",
  "note": "O campo effective vem da etapa do cartão do cliente no funil do CRM…",
  "items": [
    { "caseId": "caso-8c1e04a7b9f2", "attendantId": "atd-3f9a1c0b7d2e", "attendantName": "Maria Souza",
      "day": "2026-11-27", "stage": "Ganho", "effective": true, "stageSeenAt": "2026-11-28T19:40:00Z" }
  ],
  "production": [
    { "attendantId": "atd-3f9a1c0b7d2e", "attendantName": "Maria Souza", "services": 120, "won": 37, "lost": 22, "open": 61 }
  ]
}
```

| Campo | Sentido |
|---|---|
| `attendantId` / `attendantName` | Quem mais escreveu pela equipe na conversa. `null` e `""` quando essa pessoa não é atendente cadastrada na Central. |
| `day` | Dia de Brasília da última mensagem do atendimento. |
| `stageSeenAt` | Quando a Central **viu** a etapa pela primeira vez. Não é a hora em que a equipe mudou o cartão. Pode vir `null`. |
| `checkedThrough` | A conferência mais recente entre os atendimentos do período. `null` se não há nenhum. |
| `production` | Por atendente, sempre com todos os resultados do período (não depende de `result`): atendimentos, ganhos, perdidos e em aberto. |

O que este desfecho é e não é:

- É a etapa do cartão do cliente no funil "Atendimento Portabilidade" do
  CRM. Quem move o cartão é a equipe. Se a equipe não move, o atendimento
  fica em aberto para sempre.
- A etapa é do **cliente** (pelo telefone), não da conversa: duas conversas
  do mesmo cliente recebem a mesma etapa.
- A conferência é feita aos poucos: cada atendimento em aberto é conferido
  de novo a cada 20 horas, e o encerrado a cada 3 dias.
- O registro guarda o código do caso, a etapa e quem conduziu, sem nome nem
  telefone do cliente.
- Não há valor da operação. Conversão e volume saem de `production`.

### Manual de comportamento (N5)

O manual é o texto das orientações gerais da IA, editado na Central. Cada vez
que ele é salvo diferente nasce uma versão.

- `GET /rh/manual/versions`: todas as versões, da mais nova para a mais
  antiga, sem o texto.
- `GET /rh/manual`: a versão de agora. Com `?version=N`: aquela versão. Com
  `?at=aaaa-mm-dd`: a que valia no fim daquele dia de Brasília.
- `GET /rh/manual/diff?from=N&to=M`: a diferença entre duas versões.

```json
{ "contract": "rh-analise/1", "version": 2, "at": "2026-11-28T19:30:27Z", "approvedBy": "Paulo", "note": "…", "text": "…" }
```

```json
{
  "contract": "rh-analise/1",
  "from": { "version": 1, "at": "…", "approvedBy": "", "note": "…", "chars": 7242 },
  "to": { "version": 2, "at": "…", "approvedBy": "Paulo", "note": "…", "chars": 7310 },
  "added": 2, "removed": 1,
  "lines": [ { "op": "=", "text": "…" }, { "op": "-", "text": "…" }, { "op": "+", "text": "…" } ]
}
```

| Campo | Sentido |
|---|---|
| `version` | Número da versão. É o que a persona deve guardar. |
| `at` | Quando a versão passou a valer. |
| `approvedBy` | Quem salvou o texto no painel. Vazio na versão 1. |
| `note` | O que mudou, quando quem salvou escreveu. Pode vir vazio; a diferença é calculada. |
| `op` | `=` linha igual, `-` saiu, `+` entrou. |

Limites: a versão 1 é o texto que já valia quando o histórico começou, em
28/11/2026; as anteriores não foram guardadas, então `?at=` com data anterior
responde `404`. "Quem aprovou" é quem salvou: não existe etapa separada de
aprovação.

## Login de TI na Central de RH

`POST /rh/auth/verify` confere o e-mail e a senha de um usuário "TI", que é
um superadministrador ativo da Central do TI.

```json
{ "email": "pessoa@empresa.com.br", "password": "…" }
```

```json
{ "contract": "rh-analise/1", "name": "Paulo", "email": "pessoa@empresa.com.br" }
```

- Só responde `200` quando a senha confere **e** a conta é de
  superadministrador **e** está ativa.
- Todo o resto responde o mesmo `401` com a mesma mensagem: e-mail que não
  existe, senha errada, conta desativada, administrador comum.
- Não abre sessão no painel da Central do TI e não devolve mais nada.
- Teto de tentativas: o mesmo do login do painel, 20 por minuto por endereço
  de origem. Passou disso: `429`. Como todas as chamadas saem do servidor da
  Central de RH, o teto é somado entre todos os usuários; a trava por pessoa
  (5 erros, 10 minutos) é a do lado da Central de RH.
- A conferência que dá certo fica na auditoria da Central. A senha não é
  guardada em lugar nenhum; ela viaja em HTTP dentro da rede local, como no
  login do painel.

## Banco de questões do Agente RH (escrita)

É a **única escrita** que a chave da Central de RH faz na Central Neural.
A Central de RH continua sendo onde a questão é cadastrada e alterada; ela
envia cada mudança para cá, e a Central Neural mostra as questões na tela do
Agente RH (só leitura, só superadministrador).

As questões têm gabarito. Por isso ficam numa tabela à parte (`RhQuestions`),
fora da base de conhecimento: a assistente das atendentes, o cliente simulado,
a conferência de resposta e a análise não leem esse banco.

| Rota | O que faz |
|---|---|
| `GET /rh/questions` | Lista. `?active=true` ou `false` filtra. |
| `PUT /rh/questions/{id}` | Cria ou troca o conteúdo. O `id` é o uuid de `rh.questoes`: reenviar não duplica. |
| `PATCH /rh/questions/{id}` | `{ "active": false, "reason": "…" }` inativa; `{ "active": true }` reativa. |

Corpo do `PUT`:

```json
{
  "competence": "produto",
  "type": "multiple_choice",
  "statement": "Na portabilidade, o que acontece com a parcela?",
  "alternatives": [ { "id": "a", "text": "Pode aumentar" }, { "id": "b", "text": "Não pode aumentar" } ],
  "answer": "b",
  "weight": 2
}
```

| Campo | Regra |
|---|---|
| `competence` | O `competencia_codigo` de `rh.questoes`. Obrigatório. |
| `type` | `multiple_choice` (`multipla_escolha` de lá) ou `written` (`escrita`). |
| `statement` | O enunciado. Até 4.000 caracteres. |
| `alternatives`, `answer` | Só na múltipla escolha: 2 a 10 alternativas com `id` diferente, e `answer` é o `id` da certa. Na escrita não vão. |
| `weight` | Maior que 0, até 100. Sem ele: 1 na criação, mantém na alteração. |
| `active` | Opcional. Sem ele a questão nova nasce ativa e a existente mantém o estado. |

A resposta das três rotas traz a questão inteira: os campos acima mais
`inactiveReason`, `createdAt`, `updatedAt` e `updatedBy`. A lista vem em
`{ "contract", "total", "questions": [...] }`.

Não existe rota para apagar: questão inativa continua guardada. `404` no
`PATCH` quer dizer que a questão ainda não foi enviada para cá.

Fonte da verdade: `rh.questoes`, na Central de RH. O que está aqui é cópia
para a tela. A Central Neural não usa as questões em nenhuma avaliação hoje.

## Personas de cliente do Agente RH (escrita)

Mesmo molde do banco de questões. A Central de RH gera as personas
(`POST /rh/personas/generate`), grava no schema dela, aprova ou rejeita e
**manda para cá**. A Central Neural guarda numa tabela à parte (`RhPersonas`) e
mostra no mapa, pendendo da Atendente ideal, em grupos pela situação. A
assistente das atendentes, a análise e o cliente simulado **não leem** esta
tabela: na simulação, a persona continua indo no corpo de `/rh/client/reaction`.
Nada é apagado.

### `GET /rh/personas?status=`

`status` (opcional): `proposed`, `approved` ou `rejected`.

```json
{ "contract": "rh-analise/1", "total": 1, "personas": [
  { "id": "…", "code": "P-001", "scenario": "Aposentada quer saber da portabilidade",
    "profile": { "ageRange": "60 a 69 anos", "benefitType": "aposentadoria do INSS", "product": "portabilidade" },
    "temperament": "desconfiado", "typicalObjection": "Acha que a parcela vai aumentar.", "text": "…", "difficulty": 2,
    "status": "approved", "decidedBy": "Nome de quem aprovou no RH", "decidedAt": "…", "reason": "",
    "synthetic": true, "createdAt": "…", "updatedAt": "…", "updatedBy": "Central de RH (chave …)" } ] }
```

### `PUT /rh/personas/{id}`

Cria ou troca o conteúdo. O `id` é o de `rh.personas_cliente`: reenviar não
duplica.

| Campo | Regra |
|---|---|
| `code` | Obrigatório, até 40 caracteres, único (outro id com o mesmo código = 409). |
| `scenario`, `temperament`, `typicalObjection` | Opcionais, texto. |
| `profile` | Opcional, objeto (o que `/rh/personas/generate` devolve serve). Até 4.000 caracteres. |
| `text` | Opcional, até 4.000 caracteres. Ao menos um de `text`, `scenario` ou `profile`. |
| `difficulty` | 1 a 3. **Obrigatória para aprovar** (mesma regra de `personas_cliente_check`). |
| `status`, `decidedBy`, `reason` | Opcionais: para enviar uma persona já decidida. |

Sem `status`, a persona nova nasce `proposed`. Se o conteúdo de uma persona já
decidida mudar, ela **volta para `proposed`**, porque a aprovação valia para o
texto antigo; reenviar o mesmo conteúdo mantém a decisão.

### `PATCH /rh/personas/{id}`

```json
{ "status": "rejected", "decidedBy": "Nome de quem decidiu no RH", "reason": "repetida" }
```

`status` obrigatório (`approved`, `rejected` ou `proposed`). Sem `decidedBy`,
fica o nome da chave. 404 se a persona não existe aqui.

Correspondência com o schema rh: `proposed` = `proposta`, `approved` =
`aprovada`, `rejected` = `rejeitada`; `decidedBy`/`decidedAt` =
`aprovada_por`/`aprovada_em`.

## Rotas que chamam a IA (N6)

As três gastam saldo da IA a cada chamada. Teto: 30 chamadas por minuto por
chave. Prazo: 90 segundos. Nenhuma devolve dado de cliente: a IA recebe a
base de conhecimento e padrões gerais, nunca uma conversa real, e o que volta
ainda passa pela mesma troca por marcadores dos casos. O conteúdo "só para
atendentes" da base (logins, senhas) não entra.

### `POST /rh/knowledge/check`

Conhecimento operacional: a resposta da candidata sobre produto está certa?

```json
{ "question": "O que muda na portabilidade?", "answer": "O contrato muda de banco." }
```

```json
{
  "contract": "rh-analise/1",
  "verdict": "partial",
  "errors": [],
  "missing": ["Dizer que a parcela não pode aumentar."],
  "explanation": "…",
  "sources": ["Portabilidade"]
}
```

| Campo | Sentido |
|---|---|
| `verdict` | `correct`, `partial`, `incorrect` ou `no_basis`. |
| `errors` | O que ela afirmou e contraria a base, com o que a base diz. |
| `missing` | O que era essencial e ela não disse. |
| `sources` | Títulos dos itens da base usados na comparação. |

`no_basis` = a base de conhecimento não trata do assunto. Nesse caso a IA
não inventa: quem avalia decide. Quando nenhum item da base casa com a
pergunta, a resposta sai sem chamar a IA. `question` até 2.000 caracteres,
`answer` até 6.000. Julga só o conteúdo de produto, não tom nem ortografia.

### `POST /rh/client/reaction`

Reação de cliente: a próxima fala do cliente simulado.

```json
{
  "persona": { "product": "portabilidade", "temperament": "desconfiado", "typicalObjection": "acha que a parcela vai aumentar", "difficulty": 2 },
  "conversation": [
    { "role": "client", "text": "Quero saber da portabilidade." },
    { "role": "attendant", "text": "Claro! Seu contrato vai para outro banco." }
  ]
}
```

```json
{ "contract": "rh-analise/1", "reply": "Mas a parcela aumenta?", "state": "doubtful", "ended": false }
```

| Campo | Sentido |
|---|---|
| `persona` | Objeto livre com o perfil (o que `/rh/personas/generate` devolve serve). Até 4.000 caracteres. |
| `conversation` | Falas na ordem, `role` = `client` ou `attendant`. Vazia = o cliente abre a conversa. Até 80 falas de 2.000 caracteres. |
| `state` | `interested`, `doubtful`, `resistant`, `irritated`, `convinced` ou `gave_up`. |
| `ended` | `true` quando o cliente dá a conversa por terminada. |

A rota não guarda a conversa: o simulador manda o histórico inteiro a cada
chamada.

### `POST /rh/personas/generate`

Geração de personas: perfis sintéticos de cliente.

```json
{ "count": 5, "difficulty": 2, "avoid": ["pensionista irritada com refinanciamento"] }
```

```json
{
  "contract": "rh-analise/1",
  "synthetic": true,
  "personas": [
    { "ageRange": "60 a 69 anos", "benefitType": "aposentadoria do INSS", "marginSituation": "quase toda tomada",
      "product": "portabilidade", "temperament": "desconfiado", "typicalObjection": "Acha que vai pagar mais.", "difficulty": 3 }
  ]
}
```

`count` de 1 a 10 por chamada (padrão 5). `difficulty` (1 a 3) é opcional:
sem ele a IA distribui. `avoid` recebe resumos das personas que já existem,
para não repetir; para chegar a 50, chame várias vezes passando o que já
saiu. A resposta pode trazer menos personas que o pedido.

De onde saem os padrões: dos assuntos que a análise dos atendimentos já
resumiu (sem dado pessoal) e dos títulos de produtos e convênios da base.
A IA não lê nenhuma conversa de cliente para isso, então nenhuma persona é
rastreável a uma pessoa. A Central não guarda as personas: quem grava é a
Central de RH, no schema dela.

### `POST /rh/questions/distractors`

Alternativas incorretas para uma questão de múltipla escolha (o botão
"Gerar incorretas com IA" da Central de RH).

```json
{
  "statement": "O que muda na portabilidade?",
  "correct": "O contrato muda de banco e a parcela não pode aumentar.",
  "incorrect": ["A parcela pode aumentar se a taxa for menor."],
  "theme": "Produtos",
  "count": 3
}
```

```json
{
  "contract": "rh-analise/1",
  "alternatives": ["O contrato continua no mesmo banco, só muda a taxa.", "…"],
  "sources": ["Portabilidade"]
}
```

| Campo | Sentido |
|---|---|
| `statement` | Enunciado, obrigatório, até 4.000 caracteres. |
| `correct` | A alternativa correta, obrigatória, até 1.000 caracteres. |
| `incorrect` | As incorretas que já existem (opcional), para não repetir. Até 8, de 1.000 caracteres (a questão tem no máximo 10 alternativas). |
| `theme` | Tema da questão (opcional), só para dar contexto. |
| `count` | Quantas pedir, de 1 a 5 (padrão 3). A resposta pode trazer menos. |
| `sources` | Títulos da base consultados para saber o que é certo e errado. Vazio se a base não cobre o assunto. |

É só sugestão: a Central Neural não grava nada. O RH revisa, edita e salva
pela rota normal (`PUT /rh/questions/{id}`). A resposta nunca repete a
correta nem uma incorreta que já existe (ignora maiúsculas e ponto final).
Sem nenhuma alternativa aproveitável, responde `502`.

## Erros

Todo erro vem como `{ "error": "mensagem em português" }`.

| Status | Quando |
|---|---|
| `400` | Dado inválido: data fora do formato, período invertido, campo obrigatório vazio ou grande demais. |
| `401` | Sem login e sem chave, ou chave inválida ou revogada. |
| `403` | Logado no painel, mas não é superadministrador. |
| `404` | Atendente, caso ou versão do manual não encontrado. |
| `409` | A Central não tem a chave da IA cadastrada (rotas que chamam a IA). |
| `429` | Passou do teto de chamadas por minuto. |
| `502` | A IA falhou ou devolveu resposta fora do formato. Nada é inventado no lugar. |
| `504` | A IA não respondeu no prazo. Pode tentar de novo. |

## Isolamento (N1)

Três camadas, em `src/server/Pontual.Server/Data/CorpusGuard.cs`:

1. A Central só conhece uma lista declarada de tabelas, todas no schema
   `public`. Nenhuma rotina varre o banco nem pastas atrás do que indexar.
   Tabela nova tem de ser declarada na lista, senão um teste falha.
2. A conexão da Central só procura nomes no schema `public`. Uma tabela de
   RH com o mesmo nome de uma tabela da operação nunca é lida no lugar dela.
3. Se a conexão da Central passar a enxergar o schema `rh`, a análise para
   até a permissão ser corrigida.

No banco, o usuário da Central (`central_ti`) não tem acesso ao schema `rh`.

Teste: `RhShieldTests.cs` cria o schema `rh` com conteúdo marcado, roda a
análise e falha se a marca aparecer no que foi para a IA ou em qualquer
tabela da Central. Só roda no Postgres (variável `PONTUAL_TEST_POSTGRES`).

## De onde vem cada coisa

| Saída | Tabela na Central | Observação |
|---|---|---|
| Leituras | `AttendantInsightHistory` | Uma linha por análise. O perfil atual continua em `AttendantInsights`. |
| Atendimentos e casos | `CrmEvents` | Mensagens do CRM, guardadas por 30 dias. |
| Atendentes | `Devices` | Máquinas aprovadas com nome de atendente. |
| Desfecho | `CrmOutcomes` | Etapa do cartão no CRM por atendimento, sem dado de cliente. |
| Manual | `ManualVersions` | Uma linha por versão. |
| Chaves | `RhApiKeys` | Só o resumo da chave. |

Código: pasta `src/server/Pontual.Server/Rh/`, `Api/RhEndpoints.cs`,
`Api/RhEndpoints.Ai.cs` e `Assistant/CrmOutcomes.cs`. Testes: os arquivos
`Rh*Tests.cs` em `tests/server/Pontual.Server.Tests/Api/`.

## Volume em 28/11/2026

- 6 atendentes com leitura, 6 leituras no histórico (uma cada).
- Material lido pelas 6 leituras: 2.815 conversas do CRM, 39 conversas de
  WhatsApp e 69 perguntas à assistente.
- CRM guardado desde 23/11/2026: 2.291 conversas, das quais 1.032 servem de
  caso (cliente e equipe com 2 mensagens ou mais).
