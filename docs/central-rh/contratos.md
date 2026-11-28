# Contratos entre o lado que mede (Paulo) e o lado que conversa (Erick)

**Situação: PROPOSTA de 28/11/2026, aguardando o aval do Paulo.** Nada daqui
está implementado. Cobre o cartão #35 e as propostas pedidas nas tarefas P6 a
P12. As decisões em aberto estão no fim.

O que a Central Neural devolve está em `contrato-analise.md`. Este documento
trata do que fica dentro do schema `rh` e de como os dois serviços se falam.

## 1. Quem roda o quê

Corrigido pelo Paulo em 28/11/2026: **o Erick chama a Central Neural, e é ela
que avalia a candidata.** Não existe serviço de avaliador separado.

| Peça | Dono | Entra no banco como | Fala com |
|---|---|---|---|
| Central de RH (API, painel, portal, simulador) | Erick | `rh_app` | a Central Neural, com a chave de API |
| Central Neural (motor de persona, três avaliadores, personas de cliente) | Paulo | `central_ti` (não enxerga o `rh`) | ninguém do RH: só responde |

Consequência da N1: a Central Neural não lê nem grava o schema `rh`. Então
toda rota de avaliação é **sem memória**: a Central de RH manda no pedido
tudo o que a avaliação precisa (as competências da persona e o material da
candidata) e recebe a nota de volta. A Central Neural não guarda o pedido nem
a resposta, e não aprende com eles. Quem grava em `rh.avaliacoes`,
`rh.persona_versoes`, `rh.persona_competencias` e `rh.personas_cliente` é a
Central de RH.

Isso pede uma mudança de permissão (ver decisão 2): hoje só `rh_avaliador`
grava nessas tabelas, e ele deixa de ter quem o use.

## 2. Persona "atendente ideal"

Tabelas `rh.persona_versoes` e `rh.persona_competencias` (já existem).

Uma competência:

| Coluna | Conteúdo |
|---|---|
| `codigo` | Estável entre versões, minúsculas e sem acento. Ex.: `conducao`. |
| `nome`, `descricao` | O comportamento observável, em uma frase. |
| `peso` | 0 a 100. A soma das competências de uma versão é 100. |
| `ancoras` | `{"1": "…", "2": "…", "3": "…", "4": "…", "5": "…"}`: o que se vê em cada nota. |
| `evidencias` | `[{"caso": "caso-…", "trecho": "…", "resultado": "ganho"}]` |

Regras da evidência (P3): só fala da **atendente**, nunca do cliente; no
máximo 300 caracteres; já anônima (vem de `/rh/cases`); o banco recusa CPF,
CNPJ, telefone e e-mail. `caso` é o código anônimo, não o número da conversa.

Nenhuma chave de atributo pessoal entra em `ancoras` nem em `evidencias`: o
banco recusa (P4).

### Como o motor mede "aparece nos que fecharam" (P6)

1. **Competências candidatas saem do manual.** A IA lê a versão vigente do
   manual (`/rh/manual`) e lista os comportamentos observáveis que ele pede.
2. **Amostra.** Do período, os atendimentos com desfecho "fechou" e a mesma
   quantidade de "perdido" (`/rh/outcomes`), com texto ainda disponível.
3. **Leitura de cada atendimento.** A IA lê o texto anônimo (`/rh/cases`) e
   marca, para cada competência: observada, não observada ou não se aplica,
   com o trecho da fala da atendente. Anota também até dois comportamentos
   que ajudaram e o manual não cita.
4. **Conta.** Para cada competência: em quantos % dos fechados aparece, em
   quantos % dos perdidos, e a diferença entre os dois.

As três listas:

| Lista | Critério proposto | Onde grava |
|---|---|---|
| Competência | Está no manual, aparece em 50% ou mais dos fechados e a diferença é positiva. Peso proporcional à diferença. | `persona_competencias` |
| Divergência | Está no manual e não passa no critério acima. | `persona_versoes.divergencias` |
| Candidata nova | Não está no manual, aparece em 30% ou mais dos fechados e a diferença é positiva. | `persona_versoes.candidatas_novas` |

Os cortes (50%, 30%) ficam em `rh.configuracoes`, não no código.

**Amostra mínima.** Com menos de 30 fechados no período o motor não calcula
peso por resultado e diz isso na resposta. Hoje o desfecho mostra zero
"Ganho" (ver decisão 1).

**Custo.** Uma chamada de IA por atendimento lido. 60 atendimentos = 60
chamadas por recálculo.

### Versão (P7)

O motor devolve a persona e o período usado; a Central de RH manda junto a
versão anterior para o motor calcular a diferença. Cada recálculo vira uma
linha em `persona_versoes`: `numero` seguinte,
`base_inicio`, `base_fim`, `base_descricao` (quantos fechados e perdidos
foram lidos), `manual_versao` (o `version` de `/rh/manual`) e `diff_anterior`:

```json
{
  "entraram": ["escuta"],
  "sairam": ["urgencia"],
  "pesos": [{ "codigo": "conducao", "de": 20, "para": 26 }],
  "ancoras_mudaram": ["clareza"]
}
```

A versão nasce **não vigente**. Vira vigente por ação de uma pessoa (ver
decisão 4). Toda nota aponta a versão que a produziu (já é coluna obrigatória).

## 3. Avaliação

O Erick chama a Central Neural quando a fase termina, mandando a persona e o
material. A Central Neural devolve a nota; a Central de RH grava em
`rh.avaliacoes`.

| Chamada na Central Neural | A Central de RH manda |
|---|---|
| `POST /api/v1/rh/evaluations/interview` | as competências da persona e, por competência, a nota de 1 a 5 e a evidência escrita |
| `POST /api/v1/rh/evaluations/test` | as competências, as questões (tipo, enunciado, gabarito, peso, competência) e as respostas |
| `POST /api/v1/rh/evaluations/simulation` | as competências, a persona de cliente, a faixa de dificuldade e a transcrição |

Em todas vai também `persona_versao` (o número), que volta igual na resposta.
Nenhum pedido leva nome, contato ou qualquer dado pessoal da candidata: só o
que ela respondeu.

Resposta, igual nas três:

```json
{
  "fase": 3,
  "nota": 72.5,
  "persona_versao": 2,
  "avaliador": "fase3/1",
  "detalhe": [
    { "competencia": "conducao", "peso": 26, "nota": 75, "justificativa": "…", "trechos": ["…"] }
  ]
}
```

`detalhe` é o que vai gravado em `rh.avaliacoes.detalhe`. `nota` da fase é a
média das notas das competências, ponderada pelo `peso`.

- **Fase 1 (P8), sem IA.** Nota da competência = (nota de 1 a 5 − 1) ÷ 4 ×
  100. A justificativa cita a âncora daquela nota e a evidência que o
  entrevistador escreveu. Mesma ficha, mesma nota, sempre.
- **Fase 2 (P9).** Múltipla escolha: confere o gabarito, sem IA. Escrita: a
  IA compara a resposta com as âncoras da competência, e o que for afirmação
  de produto passa por `/rh/knowledge/check`.
- **Fase 3 (P10).** A IA lê a transcrição inteira e dá 1 a 5 por competência
  com o trecho que justifica. Afirmação de produto da candidata passa por
  `/rh/knowledge/check`. A faixa de dificuldade fica registrada e **não muda
  a nota** (ver decisão 5).

Erros: `400` pedido incompleto, `502`/`504` IA falhou ou demorou. Em erro não
há nota: a Central de RH não grava nada e pode tentar de novo.

### Transcrição da simulação

Formato de `rh.simulacoes.transcricao`, já definido na tabela:

```json
[
  { "autor": "cliente", "texto": "…", "em": "2026-12-02T14:03:10Z" },
  { "autor": "candidata", "texto": "…", "em": "2026-12-02T14:03:55Z" }
]
```

O simulador pede a fala do cliente direto à Central Neural
(`POST /api/v1/rh/client/reaction`, que já existe). O simulador não avalia
nada.

## 4. Persona de cliente (P11)

A Central de RH chama `POST /api/v1/rh/personas/generate` (já existe) várias
vezes, passando em `avoid` o que já saiu, e grava em `rh.personas_cliente`:

| Coluna | Vem de |
|---|---|
| `codigo` | `PC-01` a `PC-50`, na ordem de criação. |
| `perfil` | `{"faixa_etaria", "tipo_beneficio", "situacao_margem", "produto"}` |
| `temperamento`, `objecao_tipica` | Direto da neural. |
| `faixa_dificuldade` | 1, 2 ou 3. |
| `cenario` | Rótulo curto: temperamento + produto. |
| `texto` | Um parágrafo que a operação lê e edita na tela do Erick (E7). |
| `situacao` | Nasce `proposta`. |

Distribuição proposta das 50: 15 fáceis, 20 médias, 15 difíceis.

A faixa etária é do cliente inventado. É a única exceção da trava de atributo
pessoal, e está escrita na migration `003_guardas.sql`.

## 5. Recalibração (P12)

Só depois do piloto. Lê `rh.decisoes` onde `contra_sugestao` é verdadeiro.
O motivo em texto livre não vai para a IA: só a escolha de uma lista de
motivos (ver decisão 6).

## 6. Decisões que faltam

1. **Qual etapa do CRM conta como "fechou".** Sem isso a P6 não mede nada.
2. **Permissão de gravação.** Como quem grava passa a ser a Central de RH,
   `rh_app` precisa de INSERT em `persona_versoes`, `persona_competencias`,
   `personas_cliente` e `avaliacoes`. Proposta: conceder e aposentar o
   `rh_avaliador`.
3. **Quem dispara o recálculo da persona.** O motor roda na Central Neural
   (`POST /api/v1/rh/persona/build`) e devolve a persona; a Central de RH
   grava como versão nova. Proposta: botão no painel do RH.
4. **Quem torna uma versão da persona vigente.** Proposta: uma pessoa, no
   painel do RH.
5. **A faixa de dificuldade muda a nota da fase 3?** Proposta: não.
6. **Motivo da decisão do RH:** lista de opções ou texto livre.
7. **Persona para o Erick desenvolver.** `rh.vagas` exige uma persona.
   Proposta: gravar agora uma persona de teste marcada `ficticio`, e a v1
   de verdade quando a decisão 1 existir.
