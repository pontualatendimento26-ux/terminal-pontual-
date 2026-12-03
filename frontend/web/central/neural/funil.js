// Central Neural — aba Funil de atendimento. O cliente com a etiqueta de tráfego no CRM manda a primeira mensagem;
// a Central reconhece o tipo de cliente pela mensagem e manda NA HORA a saudação daquele tipo, no jeito da atendente
// dele. Só quem acabou de escrever: nunca clientes perdidos nem conversas antigas. Depois o cliente anda pelas etapas.
// Tudo numa aba só (pedido do dono em 03/12/2026): o interruptor, o funil em colunas e os tipos com as saudações.
// Usa as funções e o estado de neural.js (carregado antes). Nada do servidor entra como HTML.
'use strict';

E.funil = null;
E.funilDias = E.funilDias || 7;
E.funilNovo = false;

async function carregarFunil() {
  try { E.funil = await api('GET', `/neural/funnel?days=${E.funilDias}`); }
  catch (e) { if (E.vista === 'funil') recado(e.message, true); return; }
  contarFunil();
  const ativo = document.activeElement;
  const escrevendo = ativo && $('v-funil').contains(ativo) && ['TEXTAREA', 'INPUT', 'SELECT'].includes(ativo.tagName);
  if (E.vista === 'funil' && !escrevendo) desenharFunil();
}
setInterval(() => { if (!document.hidden && E.eu) carregarFunil(); }, 15000);

// Número no menu: clientes de agora esperando alguém escolher o tipo (ou com envio que falhou).
function contarFunil() {
  const b = $('n-funil');
  if (!b || !E.funil) return;
  b.textContent = mil(E.funil.waitingNow); b.hidden = !E.funil.waitingNow;
}

// Toda ação da tela devolve a tela inteira: troca o estado, mostra o recado e redesenha.
async function agirFunil(alvo, metodo, caminho, corpo, ok) {
  if (alvo) alvo.disabled = true;
  try {
    E.funil = await api(metodo, `${caminho}${caminho.includes('?') ? '&' : '?'}days=${E.funilDias}`, corpo);
    recado(E.funil.message || ok);
    contarFunil(); desenharFunil();
    return true;
  } catch (e) { recado(e.message, true); return false; }
  finally { if (alvo && alvo.isConnected) alvo.disabled = false; }
}

const COMO_TIPO = { frase: 'pela frase do anúncio', palavra: 'pelas palavras do convênio', semelhanca: 'pela semelhança com as frases', ia: 'pela IA', padrao: 'tipo padrão', pessoa: 'escolhido na Central' };
const SITUACAO_FUNIL = { sent: ['Saudação enviada', 'active'], waiting: ['Esperando você', 'pending'], failed: ['Não foi enviada', 'error'], skipped: ['Sem saudação', 'disabled'] };

function desenharFunil() {
  const f = E.funil;
  if (!f) { $('v-funil').replaceChildren(el('p', { className: 'nota', textContent: 'Carregando…' })); carregarFunil(); return; }
  $('v-funil').replaceChildren(
    numerosFunil(f),
    cartaoLigarFunil(f),
    cartaoQuadroFunil(f),
    cartaoTiposFunil(f),
    cartaoComoFuncionaFunil(f));
}

// ------------------------------------------------------------------ números de hoje
function numerosFunil(f) {
  const t = f.today;
  return el('div', { className: 'numeros' },
    tile(t.arrived, 'Chegaram hoje', 'Clientes de tráfego que mandaram mensagem'),
    tile(t.sent, 'Saudações enviadas', 'Foram sozinhas, na hora'),
    tile(f.waitingNow, 'Esperando você', f.waitingNow ? 'Escolha o tipo para mandar a saudação' : 'Ninguém esperando agora', f.waitingNow > 0),
    tile(t.skipped, 'Sem saudação', 'Atendente já tinha respondido, cliente antigo…'),
    tile(t.withoutTag, 'Sem a etiqueta', `Clientes novos sem "${f.tag}": ficaram de fora`));
}

// ------------------------------------------------------------------ ligar e configurar
function cartaoLigarFunil(f) {
  const chave = el('button', { type: 'button', className: 'interruptor', role: 'switch', 'aria-checked': String(f.enabled), 'aria-label': 'Saudação automática' });
  chave.onclick = async () => {
    const ligar = !f.enabled;
    if (ligar && !f.types.some((t) => t.enabled && (t.greeting || t.greetings.length))) {
      recado('Cadastre pelo menos um tipo de cliente com saudação antes de ligar.', true); return;
    }
    if (ligar && !(await confirmar({ titulo: 'Ligar a saudação automática?', texto: `A partir de agora, todo cliente com a etiqueta "${f.tag}" que mandar a primeira mensagem recebe a saudação do tipo dele na hora, sem ninguém conferir.`, botao: 'Ligar' }))) return;
    agirFunil(chave, 'PUT', '/neural/funnel/settings', { enabled: ligar }, ligar ? 'Saudação automática ligada.' : 'Saudação automática desligada.');
  };
  const etiqueta = el('input', { className: 'campo', value: f.tag, maxLength: 60, autocomplete: 'off', placeholder: 'tráfego' });
  const padrao = el('select', { className: 'campo' },
    el('option', { value: '', textContent: 'Esperar alguém escolher aqui', selected: !f.defaultTypeId }),
    ...f.types.filter((t) => t.enabled).map((t) => el('option', { value: t.id, textContent: `Usar o tipo "${t.name}"`, selected: f.defaultTypeId === t.id })));
  const salvar = botao('Salvar', null, 'btn mini');
  salvar.onclick = () => agirFunil(salvar, 'PUT', '/neural/funnel/settings', { tag: etiqueta.value, defaultTypeId: padrao.value }, 'Funil salvo.');
  const semSaudacao = f.types.filter((t) => t.enabled && !t.greeting && !t.greetings.length);

  return el('div', { className: 'cartao' },
    el('div', { className: 'cartao-topo' },
      el('div', {}, el('h2', { textContent: 'Saudação automática' }),
        el('p', { textContent: f.enabled ? 'Ligada: o cliente de tráfego que acabou de escrever recebe a saudação do tipo dele na hora.' : 'Desligada: nenhuma saudação sai. Os tipos e as saudações ficam guardados.' })),
      selo(f.enabled ? 'active' : 'disabled', f.enabled ? 'Ligada' : 'Desligada'), chave),
    el('div', { className: 'cartao-corpo funil-config' },
      el('label', { className: 'siape-campo' }, el('span', { textContent: 'Etiqueta do CRM que marca o cliente de tráfego' }), etiqueta,
        el('small', { textContent: 'Sem diferença de maiúscula e acento. "TRÁFEGO PAGO" também vale.' })),
      el('label', { className: 'siape-campo' }, el('span', { textContent: 'Quando a mensagem não mostra o tipo' }), padrao,
        el('small', { textContent: `Esperando, o cliente aparece aqui e alguém escolhe o tipo (até ${f.manualHours} horas depois da mensagem).` })),
      el('div', { className: 'botoes funil-salvar' }, salvar),
      semSaudacao.length ? el('p', { className: 'aviso funil-toda', textContent: `Sem saudação: ${semSaudacao.map((t) => t.name).join(', ')}. Esses clientes vão esperar aqui até a saudação existir.` }) : null,
      !f.semantic ? el('p', { className: 'nota funil-toda', textContent: 'A busca por semelhança (sem custo) não está carregada nesta Central: quando a frase não bate, quem reconhece o tipo é a IA.' }) : null));
}

// ------------------------------------------------------------------ o funil em colunas
function cartaoQuadroFunil(f) {
  const periodo = el('select', { className: 'campo funil-periodo', 'aria-label': 'Período' },
    ...[[1, 'Hoje e ontem'], [7, 'Últimos 7 dias'], [30, 'Últimos 30 dias']].map(([d, r]) => el('option', { value: d, textContent: r, selected: E.funilDias === d })));
  periodo.onchange = () => { E.funilDias = Number(periodo.value); carregarFunil(); };
  const atualizar = botao('Ler as etapas no CRM', 'relogio');
  atualizar.title = 'Lê agora a coluna do cartão de cada cliente no CRM (a Central faz isso sozinha a cada 20 minutos).';
  atualizar.onclick = () => agirFunil(atualizar, 'POST', '/neural/funnel/stages/refresh', undefined, 'Etapas lidas.');

  const noFunil = f.leads.filter((l) => l.status !== 'skipped');
  const fora = f.leads.filter((l) => l.status === 'skipped');
  // Quantos clientes de cada convênio (tipo) chegaram no período.
  const porTipo = new Map();
  for (const l of noFunil) porTipo.set(l.typeName || 'Convênio não reconhecido', (porTipo.get(l.typeName || 'Convênio não reconhecido') || 0) + 1);
  const convenios = porTipo.size ? el('div', { className: 'funil-convenios', 'aria-label': 'Clientes por convênio' },
    el('small', { textContent: 'Por convênio:' }),
    ...[...porTipo].sort((a, b) => b[1] - a[1]).map(([nome, n]) => selo('script liso', `${nome} · ${mil(n)}`))) : null;
  const colunas = el('div', { className: 'funil-quadro' }, ...f.stages.map((s) => {
    const lista = noFunil.filter((l) => l.stage === s.id);
    const esperando = lista.filter((l) => l.status !== 'sent').length;
    return el('section', { className: `funil-coluna${esperando ? ' atencao' : ''}`, 'aria-label': s.name },
      el('header', {}, el('b', { textContent: s.name }), el('em', { textContent: mil(lista.length) })),
      el('div', { className: 'funil-cartoes' }, ...(lista.length ? lista.map((l) => cartaoClienteFunil(f, l)) : [el('p', { className: 'nota funil-vazio', textContent: 'Ninguém aqui.' })])));
  }));

  return el('div', { className: 'cartao' },
    el('div', { className: 'cartao-topo' },
      el('div', {}, el('h2', { textContent: 'Funil' }),
        el('p', { textContent: 'A etapa anda sozinha: a resposta do cliente leva à Qualificação e o resto vem da coluna do cartão dele no CRM. Dá para mudar à mão.' })),
      periodo, atualizar),
    el('div', { className: 'cartao-corpo' }, convenios, noFunil.length ? colunas
      : vazio('Nenhum cliente de tráfego no período', f.enabled ? `Quando um cliente com a etiqueta "${f.tag}" mandar a primeira mensagem, ele aparece aqui.` : 'Ligue a saudação automática para os clientes de tráfego entrarem no funil.'),
      fora.length ? manterAberto(el('details', { className: 'funil-fora' },
        el('summary', {}, `Não receberam saudação (${mil(fora.length)})`),
        el('div', { className: 'funil-fora-lista' }, ...fora.map((l) => el('div', { className: 'funil-fora-item' },
          el('b', { textContent: l.contact || l.phone }), el('small', { textContent: `${quando(l.messageAt)} · ${l.lineName || 'linha?'}` }),
          el('p', { textContent: l.reason }))))), 'funil-fora') : null));
}

function cartaoClienteFunil(f, l) {
  const [rotulo, classe] = SITUACAO_FUNIL[l.status] || [l.status, 'disabled'];
  const etapa = el('select', { className: 'campo', 'aria-label': 'Etapa' }, ...f.stages.map((s) => el('option', { value: s.id, textContent: s.name, selected: s.id === l.stage })));
  etapa.onchange = () => agirFunil(etapa, 'PUT', `/neural/funnel/leads/${l.id}/stage`, { stage: etapa.value }, 'Etapa alterada.');

  let acao = null;
  const dentroDoPrazo = Date.now() - new Date(l.messageAt).getTime() <= f.manualHours * 36e5;
  if (l.status === 'waiting' || l.status === 'failed') {
    if (dentroDoPrazo) {
      const tipo = el('select', { className: 'campo', 'aria-label': 'Tipo de cliente' },
        el('option', { value: '', textContent: '— escolha o convênio (tipo) —', selected: !l.typeId }),
        ...f.types.filter((t) => t.enabled).map((t) => el('option', { value: t.id, textContent: t.name, selected: t.id === l.typeId })));
      const mandar = botao('Mandar a saudação', 'enviar', 'btn mini');
      mandar.onclick = () => {
        if (!tipo.value) { recado('Escolha o tipo de cliente.', true); return; }
        agirFunil(mandar, 'POST', `/neural/funnel/leads/${l.id}/send`, { typeId: tipo.value }, 'Saudação enviada.');
      };
      acao = el('div', { className: 'funil-acao' }, tipo, mandar,
        el('small', { className: 'nota', textContent: l.typeId ? 'A saudação sai na hora, se ninguém da equipe respondeu.' : 'A mensagem do cliente vira frase de exemplo do tipo escolhido.' }));
    } else {
      acao = el('p', { className: 'nota', textContent: `Passou de ${f.manualHours} horas: a saudação do funil é só para quem acabou de chegar.` });
    }
  }

  return manterAberto(el('details', { className: `funil-cliente ${classe}` },
    el('summary', {},
      el('span', { className: 'funil-nome' }, el('b', { textContent: l.contact || l.phone }), el('small', { textContent: quando(l.messageAt) })),
      el('span', { className: 'funil-marcas' },
        l.typeName ? selo('script liso', l.typeName) : selo('pending liso', 'Convênio?'),
        l.agreement && l.agreement !== l.typeName ? selo('liso', l.agreement) : null,
        l.status !== 'sent' ? selo(`${classe} liso`, rotulo) : null)),
    el('div', { className: 'funil-detalhe' },
      el('p', { className: 'nota', textContent: [l.attendant && `Atendente: ${l.attendant}`, l.lineName && `Linha: ${l.lineName}`, l.typeHow && `Tipo ${COMO_TIPO[l.typeHow] || l.typeHow}`, l.crmStage && `No CRM: ${l.crmStage}`].filter(Boolean).join(' · ') }),
      el('div', { className: 'funil-fala cliente' }, el('small', { textContent: 'Cliente escreveu' }), el('p', { textContent: l.firstMessage })),
      l.greeting ? el('div', { className: 'funil-fala pontual' }, el('small', { textContent: `Saudação enviada ${quando(l.greetedAt)}` }), el('p', { textContent: l.greeting })) : null,
      l.reason ? el('p', { className: l.status === 'failed' ? 'erro' : 'nota', textContent: l.reason }) : null,
      acao,
      el('label', { className: 'siape-campo' }, el('span', { textContent: 'Etapa' }), etapa))), `funil-cliente-${l.id}`);
}

// ------------------------------------------------------------------ tipos de cliente e saudações
function cartaoTiposFunil(f) {
  const novo = botao('Novo tipo de cliente', 'mais', 'btn mini');
  novo.onclick = () => { E.funilNovo = true; desenharFunil(); const n = $('funil-novo-nome'); if (n) n.focus(); };
  // Os tipos por convênio prontos: INSS, SIAPE, Forças Armadas, CLT, FGTS, governo do estado, prefeitura, tribunais e "Não disse o convênio".
  const prontos = botao(f.types.length ? 'Criar os convênios que faltam' : 'Criar os convênios prontos', 'raio', f.types.length ? 'btn' : 'btn mini');
  prontos.title = 'Cria INSS, SIAPE, Forças Armadas (Exército, Marinha, Aeronáutica), CLT, FGTS, Governo do estado, Prefeitura, Tribunais e outros órgãos e "Não disse o convênio", com as palavras, o passo a passo e uma saudação geral. Os que já existem não mudam.';
  prontos.onclick = () => agirFunil(prontos, 'POST', '/neural/funnel/types/presets', undefined, 'Convênios criados.');
  const cartoes = f.types.map((t) => cartaoTipoFunil(f, t));
  if (E.funilNovo) cartoes.unshift(cartaoTipoFunil(f, null));
  return el('div', { className: 'cartao' },
    el('div', { className: 'cartao-topo' },
      el('div', {}, el('h2', { textContent: 'Tipos de cliente e saudações' }),
        el('p', { textContent: 'Cada tipo é um convênio (INSS, SIAPE, Exército, CLT, FGTS, governos, prefeituras…) com as palavras que mostram o convênio, as frases do anúncio, o passo a passo e a saudação no jeito de cada atendente. Escreva {nome} onde vai o primeiro nome do cliente e {convenio} onde vai o convênio que ele disse.' })),
      el('div', { className: 'botoes' }, prontos, novo)),
    el('div', { className: 'cartao-corpo funil-tipos' }, ...(cartoes.length ? cartoes
      : [vazio('Nenhum tipo cadastrado', 'Clique em "Criar os convênios prontos" para começar com INSS, SIAPE, Forças Armadas, CLT, FGTS, governos e prefeituras, ou crie um tipo à mão.')])));
}

function cartaoTipoFunil(f, t) {
  const novo = !t;
  const id = novo ? 'novo' : t.id;
  const campo = (rotulo, controle, dica) => el('label', { className: 'siape-campo' }, el('span', { textContent: rotulo }), controle, dica ? el('small', { textContent: dica }) : null);
  const nome = el('input', { className: 'campo', id: novo ? 'funil-novo-nome' : null, value: novo ? '' : t.name, maxLength: 60, autocomplete: 'off', placeholder: 'Ex.: Portabilidade INSS' });
  const descricao = el('textarea', { className: 'campo', value: novo ? '' : t.description, maxLength: 1500, placeholder: 'Do que se trata e como reconhecer. Ex.: aposentado ou pensionista do INSS que quer trocar o empréstimo de banco para pagar parcela menor.' });
  const frases = el('textarea', { className: 'campo', value: novo ? '' : t.examples, maxLength: 4000, placeholder: 'Uma por linha. Ex.:\nOlá! Quero saber mais sobre a portabilidade do meu empréstimo do INSS.\nVi o anúncio da redução de parcela' });
  const palavras = el('textarea', { className: 'campo', value: novo ? '' : t.keywords, maxLength: 2000, placeholder: 'Uma por linha. Ex.:\ninss\naposentado\npensionista' });
  const passos = el('textarea', { className: 'campo', value: novo ? '' : t.steps, maxLength: 4000, placeholder: 'Uma etapa por linha. A saudação já puxa a primeira. Ex.:\n1. Confirmar se é aposentado ou pensionista\n2. Pedir o extrato de empréstimos do Meu INSS\n3. Simular e mandar a proposta' });
  const geral = el('textarea', { className: 'campo', value: novo ? '' : t.greeting, maxLength: 1000, placeholder: 'Olá, {nome}! Tudo bem? …' });
  const ligado = el('button', { type: 'button', className: 'interruptor', role: 'switch', 'aria-checked': String(novo ? true : t.enabled), 'aria-label': 'Tipo ligado' });
  ligado.onclick = () => ligado.setAttribute('aria-checked', String(ligado.getAttribute('aria-checked') !== 'true'));

  const corpo = () => ({ name: nome.value, description: descricao.value, examples: frases.value, keywords: palavras.value, steps: passos.value, greeting: geral.value, enabled: ligado.getAttribute('aria-checked') === 'true' });
  const salvar = botao(novo ? 'Criar tipo' : 'Salvar tipo', null, 'btn mini');
  salvar.onclick = async () => {
    const ok = novo ? await agirFunil(salvar, 'POST', '/neural/funnel/types', corpo(), 'Tipo criado.') : await agirFunil(salvar, 'PUT', `/neural/funnel/types/${t.id}`, corpo(), 'Tipo salvo.');
    if (ok && novo) { E.funilNovo = false; desenharFunil(); }
  };
  const cancelar = novo ? botao('Cancelar') : null;
  if (cancelar) cancelar.onclick = () => { E.funilNovo = false; desenharFunil(); };
  const apagar = novo ? null : iconeBotao('lixo', `Apagar o tipo ${t.name}`, 'perigo');
  if (apagar) apagar.onclick = async () => {
    if (!(await confirmar({ titulo: `Apagar o tipo "${t.name}"?`, texto: 'As frases, o passo a passo e as saudações deste tipo somem. Os clientes que já passaram por ele continuam no funil.', botao: 'Apagar' }))) return;
    agirFunil(apagar, 'DELETE', `/neural/funnel/types/${t.id}`, undefined, 'Tipo apagado.');
  };

  const conteudo = el('div', { className: 'funil-tipo-corpo' },
    el('div', { className: 'siape-grade' },
      campo('Nome do tipo', nome),
      el('div', { className: 'linha-opcao funil-ligado' }, el('div', {}, el('b', { textContent: 'Tipo ligado' }), el('small', { textContent: 'Desligado, a Central não reconhece este tipo.' })), ligado)),
    campo('Do que se trata', descricao, 'A IA lê isto quando a frase do cliente não bate com nenhuma frase de exemplo.'),
    campo('Frases que o cliente manda', frases, 'O texto pronto do anúncio e as variações. Quando a Central não reconhece e alguém escolhe o tipo, a mensagem entra aqui sozinha.'),
    campo('Palavras que mostram o convênio', palavras, 'Se a mensagem do cliente tem uma destas palavras, é este convênio, sem custo e antes da IA. Palavra curta (inss, pm, tj) só vale inteira. "Aposentado", "federal", "militar", "estadual" e "municipal" valem só quando nenhum outro convênio aparece: "aposentado do Exército" é Forças Armadas.'),
    campo('Passo a passo do atendimento', passos),
    campo('Saudação geral do tipo', geral, 'Vai para o cliente cuja atendente ainda não tem saudação própria neste tipo.'),
    el('div', { className: 'botoes' }, salvar, cancelar, apagar),
    novo ? null : saudacoesDoTipo(f, t));

  if (novo) return el('div', { className: 'funil-tipo aberto' }, el('h3', { textContent: 'Novo tipo de cliente' }), conteudo);
  const nPalavras = (t.keywords || '').split(/[\n,;]/).filter((x) => x.trim()).length;
  const resumo = `${nPalavras ? `${plural(nPalavras, 'palavra', 'palavras')} · ` : ''}${plural(t.greetings.length, 'saudação de atendente', 'saudações de atendentes')}${t.greeting ? ' + geral' : ''}${t.id === f.defaultTypeId ? ' · tipo padrão' : ''}`;
  return manterAberto(el('details', { className: 'funil-tipo' },
    el('summary', {}, el('b', { textContent: t.name }), selo(t.enabled ? 'active liso' : 'disabled liso', t.enabled ? 'Ligado' : 'Desligado'),
      el('small', { textContent: resumo })),
    conteudo), `funil-tipo-${id}`);
}

// As saudações do tipo, uma por atendente: a IA monta com as conversas reais de cada uma; dá para editar e salvar.
function saudacoesDoTipo(f, t) {
  const nomes = [...new Set([...f.attendants.map((a) => a.name), ...t.greetings.map((g) => g.attendant)])];
  const montar = botao('Montar com a IA', 'raio', 'btn mini');
  montar.title = 'A IA lê as conversas reais de cada atendente e escreve a saudação deste tipo no jeito dela. Saudação editada à mão não é trocada.';
  montar.onclick = async () => {
    if (!t.steps && !(await confirmar({ titulo: 'Montar sem o passo a passo?', texto: 'O passo a passo deste tipo está vazio: a IA vai pedir o básico (convênio ou CPF). Salve o passo a passo antes para a saudação já puxar a primeira etapa.', botao: 'Montar assim' }))) return;
    montar.replaceChildren('Montando… pode levar um minuto');
    await agirFunil(montar, 'POST', `/neural/funnel/types/${t.id}/greetings/build`, {}, 'Saudações montadas.');
  };
  const refazer = botao('Refazer todas', null);
  refazer.title = 'Monta de novo todas as saudações deste tipo, inclusive as editadas à mão.';
  refazer.onclick = async () => {
    if (!(await confirmar({ titulo: 'Refazer todas as saudações?', texto: 'A IA escreve de novo as saudações de todas as atendentes e a geral, trocando também as que foram editadas à mão.', botao: 'Refazer' }))) return;
    refazer.replaceChildren('Montando…');
    await agirFunil(refazer, 'POST', `/neural/funnel/types/${t.id}/greetings/build`, { overwrite: true }, 'Saudações refeitas.');
  };

  const linhas = nomes.map((nome) => {
    const g = t.greetings.find((x) => x.attendant === nome);
    const a = f.attendants.find((x) => x.name === nome);
    const caixa = el('textarea', { className: 'campo', value: g ? g.text : '', maxLength: 1000, placeholder: `Sem saudação própria: vai a geral do tipo. Clique em Montar com a IA ou escreva aqui.` });
    const salvar = botao('Salvar', null);
    salvar.onclick = () => agirFunil(salvar, 'PUT', `/neural/funnel/types/${t.id}/greetings`, { attendant: nome, text: caixa.value }, caixa.value.trim() ? 'Saudação salva.' : 'Saudação apagada: vai a geral do tipo.');
    return el('div', { className: 'funil-saudacao' },
      el('div', { className: 'funil-saudacao-topo' }, el('b', { textContent: nome }),
        el('small', { textContent: g ? (g.source === 'ia' ? `Montada pela IA ${quando(g.updatedAt)}` : `Editada por ${g.updatedBy} ${quando(g.updatedAt)}`) : a && a.examples ? `${plural(a.examples, 'conversa real', 'conversas reais')} para a IA aprender` : 'Sem saudação própria' }),
        salvar),
      caixa);
  });

  return el('div', { className: 'funil-saudacoes' },
    el('div', { className: 'funil-saudacoes-topo' }, el('h4', { textContent: 'Saudação de cada atendente' }), montar, refazer),
    el('p', { className: 'nota', textContent: 'A Central usa a saudação da atendente dona do cliente no CRM (Responsável) ou, sem ela, a dona da linha. As atendentes aparecem aqui quando há conversas reais delas colhidas do CRM.' }),
    ...(linhas.length ? linhas : [el('p', { className: 'nota', textContent: 'Ainda não há conversas reais de atendentes colhidas do CRM. Use a saudação geral do tipo.' })]));
}

function cartaoComoFuncionaFunil(f) {
  return manterAberto(el('details', { className: 'cartao apr-como' },
    el('summary', {}, ic('aprender', 16), 'Como funciona'),
    el('div', { className: 'cartao-corpo' },
      el('ul', { className: 'pontos' },
        el('li', { textContent: `Só entra quem acabou de mandar mensagem (até ${5} minutos) e tem a etiqueta "${f.tag}" no CRM. A etiqueta é conferida na hora e de novo em 30 e 60 segundos, caso o CRM ponha depois.` }),
        el('li', { textContent: 'Não vai saudação se a atendente já falou com o cliente, se o fluxo de chegada do CRM já cumprimentou, se o cliente já tinha conversa antes nessa linha ou se ele já entrou no funil nos últimos 30 dias. Cliente perdido nunca entra.' }),
        el('li', { textContent: 'O convênio (tipo) é achado primeiro pela frase do anúncio, depois pelas palavras do convênio e pela semelhança com as frases (os dois sem custo) e por último pela IA, que só vale com certeza alta. Sem convênio, vai o tipo padrão (ex.: "Não disse o convênio", que pergunta) ou o cliente espera aqui.' }),
        el('li', { textContent: 'O convênio exato que o cliente disser também aparece no cartão: "Prefeitura de Anápolis", "Governo de Goiás", "Exército", "TJ-MS". Se a primeira mensagem não disse, a Central lê as respostas dele nas 24 horas seguintes e acerta o convênio; se ele ainda não tinha recebido saudação e está escrevendo agora, a do convênio sai.' }),
        el('li', { textContent: 'A saudação é a da atendente dona do cliente; sem ela, a geral do tipo. O {nome} vira o primeiro nome do cliente (some quando o nome do WhatsApp não parece nome de pessoa). Sai pela linha do cliente, em nome do usuário da IA, e o cliente ganha a etiqueta "Atendida pela IA".' }),
        el('li', { textContent: 'Depois, a conversa segue com a atendente no CRM. A resposta do cliente leva à Qualificação e as próximas etapas vêm da coluna do cartão no CRM, lida a cada 20 minutos.' })))), 'funil-como');
}
