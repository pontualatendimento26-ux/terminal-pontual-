// Central Neural — cartão "Motivo de não fechar", na aba Clientes do CRM. O admin sobe uma planilha com telefones,
// a IA acha cada cliente no CRM, lê a conversa e diz por que ele não fechou; volta a mesma planilha com as colunas
// novas no fim. Usa as funções e o estado de neural.js (carregado antes). Nada do servidor entra como HTML.
'use strict';

E.motivos = null;
let relogioMotivos = null;

async function carregarMotivos() {
  try { E.motivos = await api('GET', '/neural/crm/reasons'); } catch { return; }
  if (E.vista === 'crm') {
    const atual = document.getElementById('cartao-motivos');
    if (atual) atual.replaceWith(cartaoMotivos());
  }
  clearTimeout(relogioMotivos);
  if (E.motivos?.job?.state === 'rodando') relogioMotivos = setTimeout(carregarMotivos, 3000);
}

function enviarPlanilhaMotivos(arquivo, botaoEnviar) {
  botaoEnviar.disabled = true; botaoEnviar.textContent = 'Enviando…';
  const x = new XMLHttpRequest();
  x.open('POST', '/api/v1/neural/crm/reasons');
  x.setRequestHeader('X-Pontual', '1'); x.setRequestHeader('X-File-Name', encodeURIComponent(arquivo.name)); x.setRequestHeader('Content-Type', 'application/octet-stream');
  x.onerror = () => { recado('A conexão com o servidor caiu durante o envio.', true); carregarMotivos(); };
  x.onload = () => {
    let dados = null; try { dados = JSON.parse(x.responseText); } catch { dados = null; }
    if (x.status >= 200 && x.status < 300) recado(dados?.message || 'Análise começou.');
    else recado((dados && dados.error) || `O servidor respondeu com o erro ${x.status}.`, true);
    carregarMotivos();
  };
  x.send(arquivo);
}

function cartaoMotivos() {
  const m = E.motivos, job = m?.job;
  if (!m) { carregarMotivos(); }
  const escolher = el('input', { type: 'file', accept: '.xlsx', hidden: true });
  const enviar = botao('Subir planilha (.xlsx)', null, 'btn mini');
  enviar.onclick = () => { escolher.value = ''; escolher.click(); };
  escolher.onchange = () => { if (escolher.files[0]) enviarPlanilhaMotivos(escolher.files[0], enviar); };
  const rodando = job?.state === 'rodando';
  if (rodando) { enviar.disabled = true; enviar.title = 'Espere a análise atual terminar ou clique em Parar.'; }

  const partes = [];
  if (job) {
    const pct = job.total ? Math.round((job.done / job.total) * 100) : 0;
    const estados = { rodando: ['pending', 'Analisando'], pronto: ['active', 'Pronta'], parado: ['disabled', 'Parada'], falhou: ['disabled', 'Falhou'] };
    const [tipo, rotulo] = estados[job.state] || ['disabled', job.state];
    partes.push(el('div', { className: 'botoes', style: 'align-items:center' }, selo(tipo, rotulo),
      el('b', { textContent: job.fileName }), el('small', { textContent: `aba "${job.sheet}", coluna "${job.phoneColumn}" · enviada por ${job.by} ${quando(job.startedAt)}` })));
    partes.push(el('div', { style: 'height:10px;border-radius:6px;background:rgba(127,127,127,.25);overflow:hidden', role: 'progressbar', 'aria-valuenow': String(pct), 'aria-valuemin': '0', 'aria-valuemax': '100' },
      el('div', { style: `height:100%;width:${pct}%;background:var(--ciano)` })));
    partes.push(el('p', { className: 'nota', textContent: `${mil(job.done)} de ${mil(job.total)} telefones (${pct}%). A IA leu ${mil(job.asked)} conversa(s); o resto saiu sem gastar (não achado no CRM ou ninguém respondeu).${job.invalid ? ` ${mil(job.invalid)} linha(s) sem telefone válido.` : ''}` }));
    if (job.note && job.state !== 'rodando') partes.push(el('p', { className: job.state === 'pronto' ? 'nota' : 'nota aviso', textContent: job.note }));
    const tabela = (titulo, lista) => lista?.length ? [el('h4', { textContent: titulo }), el('div', { style: 'display:grid;grid-template-columns:1fr auto;gap:4px 16px;max-width:520px' },
      ...lista.flatMap((c) => [el('span', { textContent: c.reason }), el('b', { textContent: `${mil(c.count)} (${Math.round((c.count / job.done) * 100)}%)` })]))] : [];
    partes.push(...tabela('Por motivo', job.counts), ...tabela('Por convênio', job.agreements));
    const botoes = [];
    if (job.done > 0) botoes.push(el('a', { className: 'btn mini', href: '/api/v1/neural/crm/reasons/file', download: '' }, ic('baixar', 16), rodando ? 'Baixar o que já foi feito' : 'Baixar planilha com motivos'));
    if (rodando) {
      const parar = botao('Parar', null, 'btn claro mini');
      parar.onclick = async () => { parar.disabled = true; try { recado((await api('POST', '/neural/crm/reasons/stop')).message); } catch (e) { recado(e.message, true); } carregarMotivos(); };
      botoes.push(parar);
    }
    if (botoes.length) partes.push(el('div', { className: 'botoes' }, ...botoes));
  }

  return el('div', { className: 'cartao', id: 'cartao-motivos' },
    el('div', { className: 'cartao-topo' }, el('div', {},
      el('h2', { textContent: 'Motivo de não fechar' }),
      el('p', { textContent: 'Suba uma planilha do Excel com uma coluna de telefone. A IA acha cada cliente no CRM, lê a conversa inteira e diz por que ele não fechou. Você baixa a mesma planilha com cinco colunas novas no fim: Motivo, Convênio, O que aconteceu, Como recuperar e Última mensagem. Não manda nada para o cliente e não mexe no CRM.' }))),
    el('p', { className: 'nota', textContent: 'Usa o modelo mais barato (Haiku). Quem não está no CRM ou nunca recebeu resposta sai sem gastar IA. Uma análise por vez; se a Central reiniciar no meio, é só subir a planilha de novo.' }),
    el('div', { className: 'botoes' }, enviar, escolher),
    ...partes);
}
