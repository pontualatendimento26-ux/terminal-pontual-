// Central Neural — aba Faltas das atendentes. Junta num lugar só tudo o que é da falta: quem faltou hoje e as
// respostas que a IA escreveu no lugar dela, no WhatsApp do computador (cobertura de ausência) e no CRM (fila do
// CRM sem kind). Usa as funções e o estado de neural.js e aprovar.js (carregados antes). Nada do servidor entra como HTML.
'use strict';

// Atendentes que podem ter resposta de falta: marcadas hoje ou com resposta ainda esperando.
// Só quem está marcada como ausente hoje: respostas de outras atendentes ou de faltas antigas não entram aqui.
const comFalta = () => (E.d ? E.d.attendants.filter((a) => a.absent) : []);
const nomeIgual = (x) => semAcento(texto(x)).trim().toLowerCase();
const faltasCrm = () => {
  const ausentes = new Set(comFalta().map((a) => nomeIgual(a.name)));
  return E.crm && ausentes.size ? E.crm.pending.filter((r) => !r.kind && ausentes.has(nomeIgual(r.attendant))) : [];
};

// Número no menu: respostas do WhatsApp esperando + respostas do CRM da falta esperando.
function contarFaltas() {
  const n = comFalta().reduce((s, a) => s + (a.coveragePending || 0), 0) + faltasCrm().length;
  const b = $('n-faltas');
  if (b) { b.textContent = mil(n); b.hidden = !n; }
}

let vezFaltas = 0;
async function desenharFaltas() {
  const alvo = $('v-faltas');
  if (!E.crm) { carregarCrm(); }
  const vez = ++vezFaltas;
  if (!alvo.childElementCount) alvo.replaceChildren(el('p', { className: 'nota', textContent: 'Carregando…' }));

  // As respostas do WhatsApp ficam na ficha de cada atendente: busca só de quem tem falta.
  const fichas = await Promise.all(comFalta().map((a) => api('GET', `/neural/attendants/${a.deviceId}`).then((f) => ({ a, f })).catch((e) => ({ a, erro: e.message }))));
  if (vez !== vezFaltas || E.vista !== 'faltas') return;

  const pendentesWpp = fichas.flatMap(({ a, f }) => (f && f.coverage ? f.coverage.replies.filter((r) => r.status === 'pending' || r.status === 'failed').map((r) => ({ a, r })) : []));
  const crm = faltasCrm();
  const ausentes = E.d.attendants.filter((a) => a.absent);

  const numeros = el('div', { className: 'numeros' },
    tile(ausentes.length, 'Faltaram hoje', ausentes.length ? ausentes.map((a) => a.name).join(', ') : 'Ninguém marcado'),
    tile(pendentesWpp.length, 'WhatsApp esperando', 'Valor, prazo ou proposta: a IA não envia sozinha', pendentesWpp.length > 0),
    tile(crm.length, 'CRM esperando', 'Nada vai ao cliente sem a sua aprovação', crm.length > 0));

  // Quem faltou: um botão por atendente para marcar ou desmarcar.
  // Só computadores: a cobertura roda no Terminal do PC; celular não entra.
  const computadores = E.d.attendants.filter((a) => !a.phone);
  const pessoas = computadores.length
    ? el('div', { className: 'lista-simples' }, ...computadores.map((a) => el('div', { className: 'pessoa' },
        el('div', {}, el('b', { textContent: a.name }), a.hostname && a.hostname !== a.name ? el('small', { textContent: `Computador: ${a.hostname}` }) : null,
          el('small', { className: a.absent ? 'aviso' : null, textContent: a.absent ? 'Faltou hoje: a IA está respondendo os clientes dela' : 'Trabalhando' })),
        el('div', { className: 'botoes' }, botaoFalta(a.deviceId, a.name, a.absent)))))
    : vazio('Nenhuma atendente ainda', 'As máquinas aprovadas na Central do TI aparecem aqui.');

  // WhatsApp: agrupado por atendente, com a resposta editável.
  const porAtendente = new Map();
  for (const x of pendentesWpp) { if (!porAtendente.has(x.a.deviceId)) porAtendente.set(x.a.deviceId, []); porAtendente.get(x.a.deviceId).push(x); }
  const erros = fichas.filter((x) => x.erro).map((x) => el('p', { className: 'erro', textContent: `${x.a.name}: ${x.erro}` }));
  const wpp = pendentesWpp.length
    ? [...porAtendente.values()].flatMap((lista) => [
        el('h4', { textContent: `${lista[0].a.name} (${mil(lista.length)})` }),
        ...lista.map(({ a, r }) => cartaoCobertura(a.deviceId, r, true, () => desenharFaltas()))])
    : [el('p', { className: 'nota', textContent: 'Nenhuma resposta do WhatsApp esperando. O que é simples a IA envia sozinha; só o que envolve valor, prazo ou proposta para aqui.' })];

  alvo.replaceChildren(
    numeros,
    secao('Quem faltou hoje', el('p', { className: 'nota', textContent: 'A IA só responde pela atendente no dia marcado, nos horários da aba Horários da IA. Amanhã volta sozinha ao normal.' }), pessoas),
    secao(`WhatsApp do computador — esperando aprovação (${mil(pendentesWpp.length)})`, ...erros, ...wpp),
    secao(`CRM — esperando aprovação (${mil(crm.length)})`,
      E.crm && !E.crm.enabled ? el('p', { className: 'aviso', textContent: 'A IA está desligada para o CRM. Ligue em Clientes do CRM para ela voltar a escrever.' }) : null,
      carrosselConversas(crm, 'Todas as atendentes', null, { chave: 'faltasCarrosselId',
        vazio: ['Nenhuma resposta de falta esperando no CRM', comFalta().length ? 'As respostas da IA para os clientes das linhas de quem faltou hoje aparecem aqui.' : 'Ninguém marcado como ausente hoje. Marque a falta acima para ver as respostas da atendente que faltou.'] })));
  contarFaltas();
}
