// Central Neural — aba "Conversar com a IA". O administrador conversa com a mesma IA Pontual das atendentes
// (mesma base, manual e regras). Pode escolher uma atendente para ver como a IA responderia a ela.
// A conversa fica só neste navegador (localStorage, por pessoa); o servidor não grava as falas.
// Usa as funções e o estado de neural.js (carregado antes). Nada do servidor entra como HTML.
'use strict';

const PAPO_MAX_GUARDADAS = 120; // falas guardadas no navegador
const PAPO_MAX_ENVIADAS = 40; // falas mandadas à IA como contexto
const PAPO_SUGESTOES = [
  'O que você sabe fazer e de onde vêm as suas respostas?',
  'Quais assuntos a sua base ainda não cobre bem?',
  'Quais bancos e convênios você conhece?',
  'Como você explicaria a portabilidade do INSS para uma cliente com pouca leitura?',
];

const P = { falas: null, atendente: '', enviando: null, status: '', erro: '' };

const papoChave = () => `pontual.neural.conversa.${E.eu && (E.eu.id || E.eu.email) || 'eu'}`;
function papoCarregar() {
  if (P.falas) return;
  try {
    const salvo = JSON.parse(localStorage.getItem(papoChave()) || 'null');
    P.falas = Array.isArray(salvo && salvo.falas) ? salvo.falas.filter((f) => f && (f.role === 'user' || f.role === 'assistant') && typeof f.text === 'string') : [];
    P.atendente = typeof (salvo && salvo.atendente) === 'string' ? salvo.atendente : '';
  } catch { P.falas = []; P.atendente = ''; }
}
function papoSalvar() {
  try { localStorage.setItem(papoChave(), JSON.stringify({ atendente: P.atendente, falas: P.falas.slice(-PAPO_MAX_GUARDADAS) })); } catch { /* navegador cheio: segue sem guardar */ }
}
const papoAtendentes = () => (E.d ? E.d.attendants.filter((a) => a.deviceId && a.name) : []).slice().sort((a, b) => texto(a.name).localeCompare(texto(b.name), 'pt-BR'));
const papoNome = (id) => { const a = papoAtendentes().find((x) => x.deviceId === id); return a ? a.name : ''; };

// --------------------------------------------------- texto da IA (markdown simples, sem HTML)
function papoLinha(linha) {
  // **negrito** vira <b>; o resto é texto puro.
  const partes = []; const re = /\*\*([^*]+)\*\*/g; let ultimo = 0, m;
  while ((m = re.exec(linha))) { if (m.index > ultimo) partes.push(linha.slice(ultimo, m.index)); partes.push(el('b', { textContent: m[1] })); ultimo = re.lastIndex; }
  if (ultimo < linha.length) partes.push(linha.slice(ultimo));
  return partes;
}
function papoTexto(bruto) {
  const caixa = el('div', { className: 'papo-texto' });
  let lista = null, paragrafo = [];
  const fecharParagrafo = () => { if (paragrafo.length) { caixa.append(el('p', {}, ...paragrafo.flatMap((l, i) => (i ? [el('br'), ...papoLinha(l)] : papoLinha(l))))); paragrafo = []; } };
  for (const linha of texto(bruto).split('\n')) {
    const item = /^\s*(?:[-*•]|\d+[.)])\s+(.*)$/.exec(linha), titulo = /^\s*#{1,6}\s+(.*)$/.exec(linha);
    if (item) {
      fecharParagrafo();
      const numerada = /^\s*\d/.test(linha);
      if (!lista || lista.tagName !== (numerada ? 'OL' : 'UL')) { lista = el(numerada ? 'ol' : 'ul'); caixa.append(lista); }
      lista.append(el('li', {}, ...papoLinha(item[1])));
    } else if (titulo) { fecharParagrafo(); lista = null; caixa.append(el('h4', {}, ...papoLinha(titulo[1]))); }
    else if (!linha.trim()) { fecharParagrafo(); lista = null; }
    else { lista = null; paragrafo.push(linha); }
  }
  fecharParagrafo();
  return caixa;
}

// ------------------------------------------------------------------------- tela
function desenharConversa() {
  papoCarregar();
  const alvo = $('v-conversa');
  const atendentes = papoAtendentes();
  if (P.atendente && !atendentes.some((a) => a.deviceId === P.atendente)) P.atendente = '';

  const quem = el('select', { className: 'campo', id: 'papo-quem', 'aria-label': 'A IA responde como responderia a' },
    el('option', { value: '', textContent: 'Você (administração)' }),
    ...atendentes.map((a) => el('option', { value: a.deviceId, textContent: `Como para ${a.name}` })));
  quem.value = P.atendente;
  quem.onchange = () => { P.atendente = quem.value; papoSalvar(); papoPintarAviso(); };
  quem.disabled = Boolean(P.enviando);

  const nova = botao('Nova conversa', 'mais', 'btn claro mini');
  nova.id = 'papo-nova';
  nova.disabled = Boolean(P.enviando) || !P.falas.length;
  nova.onclick = () => { P.falas = []; P.erro = ''; papoSalvar(); desenharConversa(); $('papo-caixa').focus(); };

  const anterior = $('papo-caixa') ? $('papo-caixa').value : '';
  const caixa = el('textarea', { className: 'campo', id: 'papo-caixa', rows: 2, maxLength: 8000, placeholder: 'Escreva para a IA Pontual. Enter envia; Shift+Enter quebra a linha.', 'aria-label': 'Mensagem para a IA' });
  caixa.onkeydown = (ev) => { if (ev.key === 'Enter' && !ev.shiftKey && !ev.isComposing) { ev.preventDefault(); papoEnviar(); } };
  caixa.value = anterior;
  caixa.oninput = () => { caixa.style.height = 'auto'; caixa.style.height = `${Math.min(caixa.scrollHeight, 220)}px`; };
  const enviar = el('button', { type: 'button', className: 'btn', id: 'papo-enviar' }, ic(P.enviando ? 'x' : 'enviar', 16), P.enviando ? 'Parar' : 'Enviar');
  enviar.onclick = () => (P.enviando ? P.enviando.abort() : papoEnviar());

  alvo.replaceChildren(el('div', { className: 'papo cartao' },
    el('div', { className: 'cartao-topo' },
      el('div', {}, el('h2', { textContent: 'Conversar com a IA Pontual' }),
        el('p', { textContent: 'A mesma IA das atendentes, com a mesma base, o mesmo manual e as mesmas regras. Cada mensagem usa saldo da IA.' })),
      el('label', { className: 'papo-quem' }, el('span', { textContent: 'Responder' }), quem), nova),
    el('p', { className: 'papo-aviso', id: 'papo-aviso', hidden: true }),
    el('div', { className: 'papo-falas', id: 'papo-falas', role: 'log', 'aria-live': 'polite', 'aria-label': 'Conversa com a IA' }),
    el('div', { className: 'papo-rodape' },
      el('p', { className: 'erro', id: 'papo-erro', role: 'alert', hidden: true }),
      el('div', { className: 'papo-escrever' }, caixa, enviar),
      el('p', { className: 'nota', textContent: 'A conversa fica só neste navegador e não entra na base da IA. Para ensinar algo à IA, cadastre na Base de Conhecimento.' }))));
  papoPintarAviso();
  papoPintarFalas();
  if (!P.enviando) caixa.focus();
}

function papoPintarAviso() {
  const aviso = $('papo-aviso'); if (!aviso) return;
  const nome = papoNome(P.atendente);
  aviso.hidden = !nome;
  aviso.textContent = nome ? `A IA está respondendo como responderia a ${nome}: com o perfil, as orientações e o que aprendeu dela. Ela sabe que quem escreve é você.` : '';
}

function papoPintarFalas() {
  const lista = $('papo-falas'); if (!lista) return;
  const erro = $('papo-erro'); if (erro) { erro.textContent = P.erro; erro.hidden = !P.erro; }
  if (!P.falas.length) {
    const sugestoes = el('div', { className: 'papo-sugestoes' }, ...PAPO_SUGESTOES.map((s) => {
      const b = botao(s, null, 'btn claro mini'); b.onclick = () => { $('papo-caixa').value = s; papoEnviar(); }; return b;
    }));
    const semChave = E.d && E.d.settings && !E.d.settings.hasKey;
    lista.replaceChildren(el('div', { className: 'papo-vazio' }, el('span', { className: 'orbe', 'aria-hidden': 'true' }),
      el('b', { textContent: semChave ? 'A chave da IA não está cadastrada' : 'Pergunte qualquer coisa à IA Pontual' }),
      el('span', { textContent: semChave ? 'Cadastre a chave em Central do TI → Assistente para conversar.' : 'Teste o que ela sabe, veja como explica um roteiro ou encontre o que falta na base.' }),
      semChave ? null : sugestoes));
    return;
  }
  const eu = (E.eu && E.eu.name) || 'Você';
  lista.replaceChildren(...P.falas.map((f, i) => {
    const ultima = i === P.falas.length - 1, digitando = ultima && P.enviando && f.role === 'assistant';
    const corpo = f.role === 'assistant'
      ? (f.text ? papoTexto(f.text) : el('div', { className: 'papo-texto papo-pensando', textContent: P.status || 'Pensando…' }))
      : el('div', { className: 'papo-texto simples', textContent: f.text });
    const quem = f.role === 'assistant' ? (f.como ? `IA Pontual · como para ${f.como}` : 'IA Pontual') : eu;
    const acoes = f.role === 'assistant' && f.text && !digitando ? (() => {
      const copiar = botao('Copiar', null, 'btn claro mini papo-copiar');
      copiar.onclick = async () => { try { await navigator.clipboard.writeText(f.text); copiar.textContent = 'Copiado'; setTimeout(() => { copiar.textContent = 'Copiar'; }, 1600); } catch { recado('Não foi possível copiar.', true); } };
      return copiar;
    })() : null;
    return el('div', { className: `papo-fala ${f.role === 'assistant' ? 'ia' : 'eu'}${f.falhou ? ' falhou' : ''}` },
      el('div', { className: 'papo-topo' }, el('b', { textContent: quem }), el('small', { textContent: f.at ? quando(f.at) : '' })),
      corpo,
      digitando && f.text && P.status ? el('small', { className: 'papo-status', textContent: P.status }) : null,
      acoes);
  }));
  lista.scrollTop = lista.scrollHeight;
}

// ---------------------------------------------------------------------- envio
async function papoEnviar() {
  const caixa = $('papo-caixa');
  const pergunta = texto(caixa && caixa.value).trim();
  if (!pergunta || P.enviando) return;
  P.erro = '';
  const como = papoNome(P.atendente);
  P.falas.push({ role: 'user', text: pergunta, at: new Date().toISOString() });
  const resposta = { role: 'assistant', text: '', at: new Date().toISOString(), como: como || undefined };
  const contexto = P.falas.filter((f) => !f.falhou && f.text).slice(-PAPO_MAX_ENVIADAS).map((f) => ({ role: f.role, text: f.text }));
  P.falas.push(resposta);
  P.enviando = new AbortController(); P.status = '';
  caixa.value = '';
  papoSalvar();
  desenharConversa();

  try {
    const r = await fetch('/api/v1/neural/chat', {
      method: 'POST', credentials: 'same-origin', signal: P.enviando.signal,
      headers: { Accept: 'text/event-stream', 'Content-Type': 'application/json', 'X-Pontual': '1' },
      body: JSON.stringify({ messages: contexto, attendantId: P.atendente || null }),
    });
    if (r.status === 401) { location.href = '/central/'; return; }
    if (!r.ok) {
      const dados = await r.json().catch(() => null);
      throw new Error((dados && dados.error) || (r.status === 429 ? 'Muitas mensagens em pouco tempo. Aguarde um minuto.' : `O servidor respondeu com o erro ${r.status}.`));
    }
    const leitor = r.body.getReader(), dec = new TextDecoder();
    let resto = '', fim = false;
    while (!fim) {
      const { value, done } = await leitor.read();
      if (done) break;
      resto += dec.decode(value, { stream: true });
      let corte;
      while ((corte = resto.indexOf('\n\n')) >= 0) {
        const bloco = resto.slice(0, corte); resto = resto.slice(corte + 2);
        if (!bloco.startsWith('data: ')) continue;
        let ev; try { ev = JSON.parse(bloco.slice(6)); } catch { continue; }
        if (ev.delta) { resposta.text += ev.delta; P.status = ''; }
        else if (ev.status) P.status = ev.status;
        else if (ev.error) { throw new Error(ev.error); }
        else if (ev.done) fim = true;
        papoPintarFalas();
      }
    }
    if (!resposta.text) throw new Error('A IA não respondeu. Tente de novo.');
  } catch (e) {
    if (e.name === 'AbortError') {
      if (!resposta.text) { resposta.text = '(Resposta interrompida.)'; resposta.falhou = true; } else resposta.text += '\n\n(Resposta interrompida.)';
    } else {
      P.erro = e.message || 'Sem conexão com o servidor. Tente de novo.';
      if (!resposta.text) P.falas.pop(); else resposta.falhou = true;
      // A pergunta que não teve resposta volta para a caixa, para reenviar.
      if (!resposta.text) { const pergunta2 = P.falas.pop(); if (pergunta2) setTimeout(() => { const c = $('papo-caixa'); if (c && !c.value) c.value = pergunta2.text; }, 0); }
    }
  } finally {
    P.enviando = null; P.status = '';
    papoSalvar();
    if (E.vista === 'conversa') desenharConversa();
  }
}
