// Central Neural da IA — telas de gestão do conhecimento da assistente.
// JavaScript puro, sem etapa de build. Fala com /api/v1/neural (só administrador e superadministrador).
// Regras do arquivo: nada que vem do servidor entra na página como HTML (sempre textContent, via el());
// todo número mostrado sai dos dados reais; onde não há dado, a tela diz que está vazia.
'use strict';

// ================================================================= ícones
// Textos fixos deste arquivo; é o único uso de innerHTML e nunca recebe dado do servidor.
const IC = {
  setas: '<path d="m11 17-5-5 5-5M18 17l-5-5 5-5"/>',
  sair: '<path d="M10 4H6a2 2 0 0 0-2 2v12a2 2 0 0 0 2 2h4"/><path d="M15 8l4 4-4 4M19 12H9"/>',
  cerebro: '<circle cx="12" cy="12" r="3"/><circle cx="12" cy="12" r="9" stroke-dasharray="3 3"/><path d="M12 3v3M12 18v3M3 12h3M18 12h3"/>',
  roteiro: '<path d="M6 3h9l4 4v14H6z"/><path d="M14 3v5h5M9 13h7M9 17h5"/>',
  documento: '<path d="M4 6a2 2 0 0 1 2-2h4l2 2h6a2 2 0 0 1 2 2v10a2 2 0 0 1-2 2H6a2 2 0 0 1-2-2z"/>',
  conhecimento: '<path d="M12 3a6 6 0 0 0-3.5 10.9V16h7v-2.1A6 6 0 0 0 12 3Z"/><path d="M9.5 19h5M10.5 21.5h3"/>',
  aprender: '<path d="M3 9l9-5 9 5-9 5-9-5Z"/><path d="M7 11.5V16c1.5 1.5 3.2 2 5 2s3.5-.5 5-2v-4.5"/>',
  base: '<ellipse cx="12" cy="6" rx="7" ry="3"/><path d="M5 6v6c0 1.7 3.1 3 7 3s7-1.3 7-3V6M5 12v6c0 1.7 3.1 3 7 3s7-1.3 7-3v-6"/>',
  visao: '<path d="M4 20V10M10 20V4M16 20v-8M22 20H2"/>',
  voltar: '<path d="M10 6l-6 6 6 6M4 12h16"/>',
  lupa: '<circle cx="11" cy="11" r="7"/><path d="m20 20-3.5-3.5"/>', x: '<path d="M6 6l12 12M18 6 6 18"/>',
  mais: '<path d="M12 5v14M5 12h14"/>', menos: '<path d="M5 12h14"/>',
  enquadrar: '<path d="M4 9V4h5M20 9V4h-5M4 15v5h5M20 15v5h-5"/>',
  expandir: '<path d="M7 9l5-5 5 5M7 15l5 5 5-5"/>',
  recolher: '<path d="M7 4l5 5 5-5M7 20l5-5 5 5"/>',
  editar: '<path d="M4 20h4L19 9l-4-4L4 16v4Z"/><path d="m13.5 6.5 4 4"/>',
  lixo: '<path d="M4 7h16M10 11v6M14 11v6"/><path d="M6 7l1 12a2 2 0 0 0 2 2h6a2 2 0 0 0 2-2l1-12"/><path d="M9 7V5a1 1 0 0 1 1-1h4a1 1 0 0 1 1 1v2"/>',
  elo: '<path d="M10 14a4 4 0 0 0 5.7 0l3-3a4 4 0 0 0-5.7-5.7l-1 1"/><path d="M14 10a4 4 0 0 0-5.7 0l-3 3a4 4 0 0 0 5.7 5.7l1-1"/>',
  baixar: '<path d="M12 4v11M7 11l5 5 5-5M5 20h14"/>', enviar: '<path d="M12 16V5M7 9l5-5 5 5M5 20h14"/>',
  mira: '<circle cx="12" cy="12" r="7"/><path d="M12 2v4M12 18v4M2 12h4M18 12h4"/>',
  balao: '<path d="M4 5h16v11H9l-5 4V5Z"/><path d="m9 10.5 2 2 4-4"/>',
  relogio: '<circle cx="12" cy="12" r="9"/><path d="M12 7v5l3 2"/>',
  papo: '<path d="M21 12a8 8 0 0 1-11.6 7.1L4 20l1-4.6A8 8 0 1 1 21 12Z"/><path d="M8.5 12h.01M12 12h.01M15.5 12h.01"/>',
  raio: '<path d="M13 3 5 13h6l-1 8 8-10h-6l1-8Z"/>', abrir: '<path d="M2 12s3.6-7 10-7 10 7 10 7-3.6 7-10 7-10-7-10-7Z"/><circle cx="12" cy="12" r="3"/>',
};
function ic(nome, tam = 18) {
  const s = document.createElement('span');
  s.innerHTML = `<svg width="${tam}" height="${tam}" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.9" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true">${IC[nome]}</svg>`;
  return s.firstChild;
}
for (const alvo of document.querySelectorAll('[data-ic]')) alvo.replaceWith(ic(alvo.dataset.ic, Number(alvo.dataset.tam) || 18));

// ============================================================== utilidades
const $ = (id) => document.getElementById(id);
function el(tag, props = {}, ...filhos) {
  const n = document.createElement(tag);
  for (const [chave, valor] of Object.entries(props)) {
    if (valor === null || valor === undefined) continue;
    if (chave === 'style') n.style.cssText = valor;
    else if (chave === 'role' || chave === 'for' || chave.startsWith('aria-') || chave.startsWith('data-')) n.setAttribute(chave, valor);
    else n[chave] = valor;
  }
  n.append(...filhos.filter((f) => f !== null && f !== undefined && f !== false));
  return n;
}
const texto = (v) => (v === null || v === undefined ? '' : String(v));
const mil = (n) => Number(n || 0).toLocaleString('pt-BR');
const plural = (n, um, varios) => `${mil(n)} ${n === 1 ? um : varios}`;
const semAcento = (s) => texto(s).normalize('NFD').replace(/[̀-ͯ]/g, '').toLowerCase();
function quando(iso) {
  const d = iso ? new Date(iso) : null;
  if (!d || Number.isNaN(d.getTime())) return 'Sem data';
  const hoje = new Date(), hora = d.toLocaleTimeString('pt-BR', { hour: '2-digit', minute: '2-digit' });
  if (d.toDateString() === hoje.toDateString()) return `Hoje, ${hora}`;
  if (d.toDateString() === new Date(hoje.getTime() - 864e5).toDateString()) return `Ontem, ${hora}`;
  return `${d.toLocaleDateString('pt-BR')}, ${hora}`;
}
const recente = (iso) => Boolean(iso) && Date.now() - new Date(iso).getTime() < 7 * 864e5;
function tamanho(bytes) { return bytes >= 1048576 ? `${(bytes / 1048576).toLocaleString('pt-BR', { maximumFractionDigits: 1 })} MB` : `${Math.max(1, Math.round(bytes / 1024)).toLocaleString('pt-BR')} KB`; }
const botao = (rotulo, icone, classe = 'btn claro mini') => el('button', { type: 'button', className: classe }, icone ? ic(icone, 16) : null, rotulo);
const iconeBotao = (icone, rotulo, classe = '') => el('button', { type: 'button', className: `icone ${classe}`, title: rotulo, 'aria-label': rotulo }, ic(icone, 17));
const selo = (classe, rotulo) => el('span', { className: `selo ${classe}`, textContent: rotulo });
const vazio = (titulo, frase, extra) => el('div', { className: 'vazio' }, el('b', { textContent: titulo }), frase ? el('span', { textContent: frase }) : null, extra || null);

// Personas de cliente do Agente RH (enviadas pela Central de RH): situação → grupo no mapa e cor do ponto.
const PERSONA_GRUPOS = { approved: 'Personas aprovadas', proposed: 'Personas propostas', rejected: 'Personas rejeitadas' };
const PERSONA_ESTADO = { approved: 'active', proposed: 'pending', rejected: 'disabled' };
const PERSONA_SITUACAO = { approved: 'Aprovada', proposed: 'Proposta', rejected: 'Rejeitada' };
const TIPOS = {
  script: { um: 'Roteiro', varios: 'Roteiros', cor: MAPA_CORES.script },
  document: { um: 'Documento', varios: 'Documentos', cor: MAPA_CORES.document },
  knowledge: { um: 'Conhecimento', varios: 'Conhecimentos operacionais', cor: MAPA_CORES.knowledge },
  system: { um: 'Aprendizado sobre os sistemas', varios: 'Sistemas da Pontual', cor: MAPA_CORES.system },
  attendant: { um: 'Atendente', varios: 'Atendentes', cor: MAPA_CORES.attendant },
  suggestion: { um: 'Sugestão pendente', varios: 'Aprendizado', cor: MAPA_CORES.suggestion },
  siape: { um: 'Valor liberado', varios: 'Valor liberado (SIAPE)', cor: MAPA_CORES.siape },
  manual: { um: 'Manual de comunicação', varios: 'Manual de comunicação', cor: MAPA_CORES.manual },
};
const SUGESTOES = { correction: 'Correção de atendente', gap: 'Lacuna de conhecimento', new_info: 'Informação nova', review: 'Conteúdo a revisar' };
const SITUACAO = { pending: 'Pendente', approved: 'Aprovada', rejected: 'Rejeitada' };
const ORIGENS = { manual: 'Cadastro manual', arquivo: 'Arquivo enviado', atendentes: 'Sugestão aprovada', sistema: 'Carga inicial' };
const CATEGORIAS = ['Procedimentos', 'Orientações', 'Regras', 'Instruções', 'Informações sobre bancos', 'Processos', 'Dúvidas frequentes', 'Conteúdos complementares'];
const ESTADOS = { active: 'Ativo', disabled: 'Desativado', pending: 'Aguardando leitor de PDF' };
const estadoDe = (i) => (i.enabled ? 'active' : i.fileStatus === 'no_text' ? 'pending' : 'disabled');
const VISTAS = {
  mapa: ['Cérebro Neural', 'Tudo o que alimenta a IA da Pontual e como se conecta.'],
  conversa: ['Conversar com a IA', 'Pergunte à IA Pontual o que ela sabe e veja como ela responde às atendentes.'],
  roteiros: ['Roteiros', 'Os roteiros de cada banco e convênio, com o ranking do que mais vende: é isso que a IA responde quando perguntam qual é o melhor roteiro.'],
  documentos: ['Documentos', 'PDF, DOCX, TXT e planilhas (XLSX, CSV): o texto é extraído e entra na base.'],
  aprendizado: ['Aprendizado das atendentes', 'O que as conversas ensinam. Nada vira fonte oficial sem a sua aprovação.'],
  horarios: ['Horários da IA', 'Os dias e os horários em que a IA pode atender os clientes no lugar de cada atendente.'],
  faltas: ['Mensagens de quem faltou', 'A IA respondeu os clientes de quem faltou hoje. Aprove aqui antes de enviar.'],
  funil: ['Funil de atendimento', 'O cliente de tráfego que acabou de mandar mensagem recebe na hora a saudação do tipo dele, no jeito da atendente; depois anda pelas etapas.'],
  aprovar: ['Mensagens para aprovar', 'Clientes perdidos e valor liberado: as mensagens que a IA escreveu para os clientes do CRM. As de quem faltou hoje ficam na aba Mensagens de quem faltou.'],
  crm: ['Clientes do CRM', 'A IA escreve a resposta para os clientes do sistema interno; nada vai ao cliente sem a sua aprovação.'],
  nexus: ['Consulta no Nexus', 'A atendente manda o CPF no chat da IA e vê em qual banco o cliente passa, pelo roteiro do Nexus.'],
  siape: ['Valor liberado (SIAPE)', 'Todo mês a Central lê a base do SIAPE, a IA escreve para quem está com valor liberado acima do mínimo e a mensagem sai pelo CRM depois de aprovada.'],
  base: ['Base de Conhecimento', 'Tudo o que a IA possui, em um só lugar.'],
  visao: ['Visão Geral', 'Os números reais do cérebro da IA.'],
};

// ================================================================== estado
const E = {
  eu: null, d: null, vista: 'mapa', mapa: null, gaveta: null,
  ocultos: new Set(), estadoMapa: '', listas: {}, sugestoes: null, situacao: 'pending',
  horarios: new Map(), // horários mexidos e ainda não salvos, por máquina
  itemAberto: null, ligando: null, ligarEscolha: null, sugestaoAberta: null, substituir: null, envios: [],
};
const item = (id) => (E.d ? E.d.items.find((i) => i.id === id) : null) || null;
const itensDe = (tipo) => (E.d ? E.d.items.filter((i) => i.kind === tipo) : []);

// ===================================================================== API
class ErroApi extends Error { constructor(status, mensagem) { super(mensagem); this.status = status; } }
async function api(metodo, caminho, corpo) {
  const opcoes = { method: metodo, credentials: 'same-origin', headers: { Accept: 'application/json' } };
  if (metodo !== 'GET') opcoes.headers['X-Pontual'] = '1';
  if (corpo !== undefined) { opcoes.headers['Content-Type'] = 'application/json'; opcoes.body = JSON.stringify(corpo); }
  let resposta;
  try { resposta = await fetch(`/api/v1${caminho}`, opcoes); } catch { throw new ErroApi(0, 'Sem conexão com o servidor. Tente de novo em instantes.'); }
  let dados = null;
  if (resposta.status !== 204) { const bruto = await resposta.text().catch(() => ''); if (bruto) { try { dados = JSON.parse(bruto); } catch { dados = null; } } }
  if (resposta.ok) return dados;
  if (resposta.status === 401) { location.href = '/central/'; }
  const padrao = { 403: 'A sua função não permite fazer isso.', 404: 'Não encontrado. O item pode ter sido removido.', 413: 'Os dados enviados são grandes demais.', 429: 'Muitas tentativas em pouco tempo. Aguarde um minuto.' };
  throw new ErroApi(resposta.status, (dados && typeof dados.error === 'string' && dados.error.trim()) || padrao[resposta.status] || `O servidor respondeu com o erro ${resposta.status}.`);
}

let relogioRecado = null;
function recado(mensagem, falhou = false) {
  clearTimeout(relogioRecado);
  $('recado-texto').textContent = mensagem;
  $('recado').classList.toggle('falha', falhou);
  $('recado').hidden = false;
  if (!falhou) relogioRecado = setTimeout(() => { $('recado').hidden = true; }, 7000);
}
$('recado-fechar').onclick = () => { $('recado').hidden = true; };

// Executa uma ação: trava o botão, mostra o resultado e recarrega a base.
async function agir(alvo, fazer, ok) {
  if (alvo) alvo.disabled = true;
  try {
    const resultado = await fazer();
    await carregar();
    if (ok) recado(typeof ok === 'function' ? ok(resultado) : ok);
    return resultado ?? true;
  } catch (e) {
    recado(e.message, true);
    return null;
  } finally { if (alvo && alvo.isConnected) alvo.disabled = false; }
}

// ================================================================= partida
// Vindo da Central do TI pelo portal (app.js), a Neural se abre como uma íris a partir do orbe da tela de carga.
// O aviso é lido e apagado já na carga: recarregar a página depois não repete a animação.
const VEIO_DO_PORTAL = (() => {
  try { const sim = sessionStorage.getItem('pontual.portal-neural') === '1'; sessionStorage.removeItem('pontual.portal-neural'); return sim; } catch (e) { return false; }
})();
function chegadaDoPortal() {
  if (!VEIO_DO_PORTAL || !$('app').animate || matchMedia('(prefers-reduced-motion: reduce)').matches) return;
  $('app').animate({ clipPath: ['circle(32px at 50% 50%)', 'circle(75% at 50% 50%)'], opacity: [0.4, 1] },
    { duration: 750, easing: 'cubic-bezier(0.2, 0.7, 0.2, 1)' });
}
async function iniciar() {
  let eu;
  try { eu = await api('GET', '/auth/me'); } catch (e) {
    if (e.status === 401) return;
    $('carga').hidden = true; $('negado').hidden = false;
    $('negado-titulo').textContent = 'Sem conexão'; $('negado-texto').textContent = e.message;
    return;
  }
  if (!['admin', 'superadmin'].includes(eu.role)) { $('carga').hidden = true; $('negado').hidden = false; return; }
  E.eu = eu;
  $('eu-nome').textContent = eu.name;
  $('eu-avatar').textContent = String(eu.name || '?').trim().split(/\s+/).slice(0, 2).map((p) => p[0]).join('').toUpperCase();
  $('eu').title = eu.name || '';
  $('eu-funcao').textContent = eu.role === 'superadmin' ? 'Superadministrador' : 'Administrador';
  try { E.d = await api('GET', '/neural'); } catch (e) {
    $('carga').hidden = true; $('negado').hidden = false;
    $('negado-titulo').textContent = 'Não foi possível abrir'; $('negado-texto').textContent = e.message;
    return;
  }
  $('carga').hidden = true; $('app').hidden = false;
  chegadaDoPortal();
  E.mapa = new MapaNeural($('mapa'), { aoSelecionar: aoSelecionarNo, aoPassar: dicaDoNo });
  ir(VISTAS[location.hash.slice(1)] ? location.hash.slice(1) : 'mapa');
}

async function carregar() {
  E.d = await api('GET', '/neural');
  E.sugestoes = null;
  desenhar();
}

function ir(vista) {
  E.vista = vista;
  for (const b of document.querySelectorAll('#nav button')) { if (b.dataset.ir === vista) b.setAttribute('aria-current', 'page'); else b.removeAttribute('aria-current'); }
  for (const s of document.querySelectorAll('.vista')) s.hidden = s.dataset.vista !== vista;
  [$('titulo').textContent, $('subtitulo').textContent] = VISTAS[vista];
  history.replaceState(null, '', `#${vista}`);
  if (vista !== 'mapa') fecharGaveta();
  desenhar();
  if (vista === 'mapa') E.mapa.redimensionar();
}
for (const b of document.querySelectorAll('#nav button')) b.onclick = () => ir(b.dataset.ir);

function desenhar() {
  const d = E.d;
  $('n-roteiros').textContent = mil(itensDe('script').length);
  $('n-documentos').textContent = mil(itensDe('document').length);
  $('n-base').textContent = mil(d.items.length);
  $('n-pendentes').textContent = mil(d.suggestions.pending); $('n-pendentes').hidden = !d.suggestions.pending;
  contarFaltas();

  const chip = $('chip-modo');
  chip.classList.toggle('atencao', !d.settings.hasKey);
  if (!d.settings.hasKey) { chip.textContent = 'Sem chave da IA'; chip.title = 'Cadastre a chave em Central do TI → Assistente. Sem ela a assistente não responde nem analisa conversas.'; }
  else if (d.brain.mode === 'inline') { chip.textContent = 'Leitura completa'; chip.title = 'A base cabe inteira: a IA lê tudo a cada pergunta.'; }
  else { chip.textContent = 'Índice + consulta'; chip.title = 'A base cresceu: a IA lê o índice e abre só o que a pergunta pede.'; }

  E.mapa.setDados(grafo());
  desenharFiltrosMapa();
  if (E.vista === 'roteiros') desenharRoteiros();
  else if (E.vista === 'documentos') desenharLista('documentos');
  else if (E.vista === 'base') desenharLista('base');
  else if (E.vista === 'aprendizado') desenharAprendizado();
  else if (E.vista === 'horarios') desenharHorarios();
  else if (E.vista === 'crm') desenharCrm();
  else if (E.vista === 'aprovar') desenharAprovar();
  else if (E.vista === 'funil') desenharFunil();
  else if (E.vista === 'faltas') desenharFaltas();
  else if (E.vista === 'nexus') desenharNexus();
  else if (E.vista === 'siape') desenharSiape();
  else if (E.vista === 'visao') desenharVisao();
  else if (E.vista === 'conversa') desenharConversa();
}

// ==================================================================== mapa
function grafo() {
  const d = E.d, nos = [{ id: 'ia', pai: null, tipo: 'nucleo', rotulo: 'IA Pontual' }];
  for (const tipo of ['script', 'document', 'knowledge', 'system']) {
    const itens = itensDe(tipo), ramo = `r:${tipo}`;
    nos.push({ id: ramo, pai: 'ia', tipo: 'ramo', ramo: tipo, rotulo: TIPOS[tipo].varios, n: itens.length });
    const bancos = new Map();
    for (const i of itens) { const b = i.bank || ''; if (!bancos.has(b)) bancos.set(b, []); bancos.get(b).push(i); }
    // Com muitos itens de bancos diferentes, cada banco vira um grupo que abre e fecha.
    const agrupar = itens.length > 12 && bancos.size > 1;
    if (agrupar) for (const [banco, lista] of [...bancos].sort((a, b) => a[0].localeCompare(b[0], 'pt-BR'))) {
      nos.push({ id: `g:${tipo}:${banco}`, pai: ramo, tipo: 'grupo', ramo: tipo, rotulo: banco || (tipo === 'system' ? 'Sistema CRM' : 'Sem banco definido'), n: lista.length });
    }
    for (const i of itens) {
      nos.push({ id: i.id, pai: agrupar ? `g:${tipo}:${i.bank || ''}` : ramo, tipo, rotulo: i.title, sub: i.bank, estado: estadoDe(i), novo: recente(i.updatedAt) });
    }
    // O Agente RH: um círculo à parte, ligado ao núcleo por API, entre Documentos e Conhecimentos (desenho do dono).
    // Só o superadministrador vê. Dele pende a atendente ideal (os pontos fortes de todas num perfil só).
    if (tipo === 'document' && d.rh) {
      nos.push({ id: 'rh', pai: 'ia', tipo: 'agente', ramo: 'agente', rotulo: 'Agente RH' });
      nos.push({ id: 'a:ideal', pai: 'rh', tipo: 'rh', ramo: 'agente', rotulo: 'Atendente ideal', estado: d.ideal?.generated ? 'active' : 'pending' });
      // A persona por competências (a régua das candidatas): um ramo sempre visível, com uma ponta por versão.
      const versoes = d.rhPersonaVersions || [];
      nos.push({ id: 'a:persona', pai: 'rh', tipo: 'rh', ramo: 'agente', rotulo: 'Persona por competências',
        estado: versoes.some((v) => v.active) ? 'active' : versoes.length ? 'pending' : 'disabled' });
      for (const v of versoes) {
        nos.push({ id: `pv:${v.number}`, pai: 'a:persona', tipo: 'rh', ramo: 'agente',
          rotulo: `Versão ${v.number}${v.active ? ' · vigente' : v.status === 'building' ? ' · em construção' : v.status === 'failed' ? ' · falhou' : ''}`,
          estado: v.active ? 'active' : v.status === 'failed' ? 'disabled' : 'pending', novo: recente(v.createdAt) });
      }
      // As personas de cliente (simulação da fase 3): um ramo sempre visível, em grupos pela situação.
      const personas = d.rhPersonas || [];
      nos.push({ id: 'a:clientes', pai: 'rh', tipo: 'rh', ramo: 'agente', rotulo: `Personas de cliente (${mil(personas.length)})`,
        estado: personas.some((p) => p.status === 'approved') ? 'active' : personas.length ? 'pending' : 'disabled' });
      for (const [st, rotulo] of Object.entries(PERSONA_GRUPOS)) {
        const n = personas.filter((p) => p.status === st).length;
        if (n) nos.push({ id: `g:persona:${st}`, pai: 'a:clientes', tipo: 'grupo', ramo: 'agente', rotulo, n });
      }
      for (const p of personas) {
        nos.push({ id: `p:${p.id}`, pai: `g:persona:${p.status}`, tipo: 'persona', ramo: 'agente', rotulo: `${p.code}${p.temperament ? ` · ${p.temperament}` : ''}`,
          estado: PERSONA_ESTADO[p.status] || 'pending', novo: recente(p.updatedAt) });
      }
    }
  }
  nos.push({ id: 'r:attendant', pai: 'ia', tipo: 'ramo', ramo: 'attendant', rotulo: 'Atendentes', n: d.attendants.length });
  // Computadores e celulares em grupos separados dentro do ramo Atendentes.
  for (const [g, rotulo, cel] of [['g:att:pc', 'Atendentes PC', false], ['g:att:cel', 'Atendentes celular', true]]) {
    const n = d.attendants.filter((a) => !!a.phone === cel).length;
    if (n) nos.push({ id: g, pai: 'r:attendant', tipo: 'grupo', ramo: 'attendant', rotulo, n });
  }
  for (const a of d.attendants) {
    nos.push({ id: `a:${a.deviceId}`, pai: a.phone ? 'g:att:cel' : 'g:att:pc', tipo: 'attendant', rotulo: a.name, estado: a.hasProfile ? 'active' : a.questions || a.whatsappPending || a.crmPending ? 'pending' : 'disabled', novo: (a.newMessages > 0 || a.whatsappPending > 0 || a.crmPending > 0) && a.hasProfile });
  }
  nos.push({ id: 'r:suggestion', pai: 'ia', tipo: 'ramo', ramo: 'suggestion', rotulo: 'Aprendizado', n: d.suggestions.pending });
  const agruparSug = d.pendingSuggestions.length > 10;
  if (agruparSug) for (const tipo of Object.keys(SUGESTOES)) {
    const n = d.pendingSuggestions.filter((s) => s.kind === tipo).length;
    if (n) nos.push({ id: `g:sug:${tipo}`, pai: 'r:suggestion', tipo: 'grupo', ramo: 'suggestion', rotulo: SUGESTOES[tipo], n });
  }
  for (const s of d.pendingSuggestions) nos.push({ id: `s:${s.id}`, pai: agruparSug ? `g:sug:${s.kind}` : 'r:suggestion', tipo: 'suggestion', rotulo: s.title, estado: 'pending' });
  // O manual de comportamento e comunicação: um ramo com um único texto, que a IA lê em toda resposta.
  const manual = Boolean(d.settings.manual);
  nos.push({ id: 'r:manual', pai: 'ia', tipo: 'ramo', ramo: 'manual', rotulo: 'Manual de comunicação', n: (manual ? 1 : 0) + 1 });
  nos.push({ id: 'm:manual', pai: 'r:manual', tipo: 'manual', ramo: 'manual', rotulo: 'Comportamento e comunicação com o cliente', estado: manual ? 'active' : 'disabled' });
  // Os exemplos reais (2ª etapa do manual): pares cliente → atendente do CRM, achados pela busca por sentido.
  const ex = d.examples || { total: 0 };
  nos.push({ id: 'm:exemplos', pai: 'r:manual', tipo: 'manual', ramo: 'manual', rotulo: `Exemplos reais (${mil(ex.total)})`, estado: ex.total ? 'active' : 'pending' });
  // Valor liberado do SIAPE: a base no SQL e as mensagens que a IA escreveu neste mês, por situação.
  const sp = d.siape || { month: [] }, mes = sp.month || [];
  nos.push({ id: 'r:siape', pai: 'ia', tipo: 'ramo', ramo: 'siape', rotulo: 'Valor liberado', n: mes.length + 1 });
  nos.push({ id: 'z:base', pai: 'r:siape', tipo: 'siape', ramo: 'siape', rotulo: 'Base do SIAPE (SQL)', estado: sp.configured ? (sp.enabled ? 'active' : 'pending') : 'disabled' });
  const grupoDe = (m) => (m.status === 'pending' || m.status === 'failed' ? 'pending' : m.status === 'sent' ? 'sent' : 'other');
  for (const [g, rotulo] of [['pending', 'Esperando aprovação'], ['sent', 'Enviadas este mês'], ['other', 'Recusadas e outras']]) {
    const n = mes.filter((m) => grupoDe(m) === g).length;
    if (n) nos.push({ id: `g:siape:${g}`, pai: 'r:siape', tipo: 'grupo', ramo: 'siape', rotulo, n });
  }
  for (const m of mes) nos.push({ id: `z:${m.id}`, pai: `g:siape:${grupoDe(m)}`, tipo: 'siape', ramo: 'siape', rotulo: m.contact || m.phone, estado: grupoDe(m) === 'pending' ? 'pending' : grupoDe(m) === 'sent' ? 'active' : 'disabled', novo: grupoDe(m) === 'sent' && recente(m.sentAt) });
  return { nos, ligacoes: d.links.map((l) => ({ a: l.from, b: l.to })) };
}

function aplicarFiltroMapa() {
  E.mapa.setFiltro((no) => {
    if (E.ocultos.has(no.tipo)) return false;
    if (!E.estadoMapa) return true;
    if (E.estadoMapa === 'novo') return Boolean(no.novo);
    return no.estado === E.estadoMapa;
  });
}

function desenharFiltrosMapa() {
  const d = E.d, contagem = { script: itensDe('script').length, document: itensDe('document').length, knowledge: itensDe('knowledge').length, system: itensDe('system').length, attendant: d.attendants.length, suggestion: d.suggestions.pending, manual: d.settings.manual ? 1 : 0, siape: (d.siape?.month || []).length };
  const chips = Object.keys(contagem).map((tipo) => {
    const b = el('button', { type: 'button', className: 'filtro', style: `--c:${TIPOS[tipo].cor}`, 'aria-pressed': String(!E.ocultos.has(tipo)), title: `Mostrar ou esconder: ${TIPOS[tipo].varios}` },
      el('i'), tipo === 'suggestion' ? 'Sugestões pendentes' : TIPOS[tipo].varios, el('b', { textContent: mil(contagem[tipo]) }));
    b.onclick = () => { if (E.ocultos.has(tipo)) E.ocultos.delete(tipo); else E.ocultos.add(tipo); aplicarFiltroMapa(); desenharFiltrosMapa(); };
    return b;
  });
  const estado = el('select', { className: 'filtro', 'aria-label': 'Filtrar o mapa por situação' },
    ...[['', 'Todas as situações'], ['active', 'Ativos'], ['disabled', 'Desativados'], ['pending', 'Pendentes'], ['novo', 'Atualizados em 7 dias']]
      .map(([v, r]) => el('option', { value: v, textContent: r, selected: v === E.estadoMapa })));
  estado.onchange = () => { E.estadoMapa = estado.value; aplicarFiltroMapa(); };
  $('mapa-filtros').replaceChildren(...chips, estado);
  $('mapa-rodape').textContent = `${plural(d.items.length, 'conhecimento', 'conhecimentos')} · ${plural(d.links.length, 'ligação', 'ligações')} · ${plural(d.attendants.length, 'atendente', 'atendentes')}. Arraste o fundo para mover o mapa e um círculo para mudá-lo de lugar; role para aproximar; clique num ramo para abrir ou fechar; segure um ramo (ou o centro) parado para girar o que sai dele.`;
}

$('z-mais').onclick = () => E.mapa.zoom(1.25);
$('z-menos').onclick = () => E.mapa.zoom(1 / 1.25);
$('z-tudo').onclick = () => E.mapa.arrumar();   // enquadra e devolve ao lugar os círculos arrastados
$('z-abrir').onclick = () => E.mapa.expandirTudo();
$('z-fechar').onclick = () => E.mapa.recolherTudo();

function fecharMenu() { $('mapa-menu').hidden = true; $('mapa-novo').setAttribute('aria-expanded', 'false'); }
$('mapa-novo').onclick = (e) => { e.stopPropagation(); const abrir = $('mapa-menu').hidden; $('mapa-menu').hidden = !abrir; $('mapa-novo').setAttribute('aria-expanded', String(abrir)); };
for (const b of document.querySelectorAll('#mapa-menu [data-novo]')) b.onclick = () => { fecharMenu(); if (b.dataset.novo === 'document') escolherArquivo(null); else abrirFormulario(null, b.dataset.novo); };
document.addEventListener('click', (e) => { if (!e.target.closest('.menu-caixa')) fecharMenu(); if (!e.target.closest('#busca-caixa')) $('busca-lista').hidden = true; });

function dicaDoNo(no, x, y) {
  const dica = $('dica-no');
  if (!no) { dica.hidden = true; return; }
  const linhas = [];
  if (no.tipo === 'nucleo') linhas.push('O núcleo: a assistente da Pontual.', 'Clique para ver como ela lê a base.');
  else if (no.tipo === 'ramo' || no.tipo === 'grupo') linhas.push(`${plural(no.n ?? no.filhos.length, 'item', 'itens')}. Clique para ${E.mapa.recolhidos.has(no.id) ? 'abrir' : 'fechar'}.`);
  else if (no.tipo === 'agente') linhas.push('Agente ligado à Central Neural por API', 'Só o superadministrador vê. Clique para abrir.');
  else if (no.id === 'a:ideal') linhas.push('Os pontos fortes de todas as atendentes num perfil só', no.estado === 'active' ? 'Perfil montado pela IA' : 'Ainda não montado');
  else if (no.id === 'a:persona') linhas.push('A régua das candidatas: competências que aparecem nos atendimentos que fecharam', no.estado === 'active' ? 'Tem versão vigente' : no.estado === 'pending' ? 'Nenhuma versão vigente ainda' : 'Nenhuma versão ainda. Clique para recalcular');
  else if (no.id === 'a:clientes') linhas.push('Clientes fictícios para a simulação da fase 3', no.estado === 'active' ? 'Há personas aprovadas' : no.estado === 'pending' ? 'Esperando a operação aprovar' : 'Nenhuma ainda. Clique para gerar');
  else if (no.id.startsWith('pv:')) linhas.push('Versão da persona por competências', no.estado === 'active' ? 'Vigente: é a que dá as notas' : no.estado === 'disabled' ? 'Falhou' : 'Não vigente. Clique para ver');
  else if (no.tipo === 'persona') linhas.push('Persona de cliente sintética (Central de RH)', no.estado === 'active' ? 'Aprovada' : no.estado === 'pending' ? 'Proposta, esperando decisão' : 'Rejeitada');
  else if (no.tipo === 'attendant') linhas.push('Atendente', no.estado === 'active' ? 'Perfil montado pela IA' : no.estado === 'pending' ? 'Tem conversas ainda sem análise' : 'Ainda sem conversas para analisar');
  else if (no.tipo === 'suggestion') linhas.push('Sugestão pendente de aprovação');
  else if (no.id === 'm:exemplos') linhas.push('Conversas reais do CRM: o que o cliente escreveu e o que a atendente respondeu', no.estado === 'active' ? 'A IA recebe os mais parecidos ao escrever a um cliente' : 'Colhendo do CRM');
  else if (no.tipo === 'manual') linhas.push('Como a IA se comporta e escreve para o cliente', no.estado === 'active' ? 'Escrito e em uso em toda resposta' : 'Ainda não escrito');
  else if (no.tipo === 'siape') linhas.push(no.id === 'z:base' ? 'A base do SIAPE no SQL Server da Kamila' : 'Mensagem de valor liberado', no.id === 'z:base' ? (no.estado === 'active' ? 'Ligada: a busca roda todo mês' : no.estado === 'pending' ? 'Configurada, busca mensal desligada' : 'Ligação ainda não configurada') : no.estado === 'pending' ? 'Esperando aprovação' : no.estado === 'active' ? 'Enviada pelo CRM' : 'Recusada ou não enviada');
  else linhas.push(`${TIPOS[no.tipo].um}${no.sub ? ` · ${no.sub}` : ''}`, `${ESTADOS[no.estado] || ''}${no.novo ? ' · atualizado nos últimos 7 dias' : ''}`);
  dica.replaceChildren(el('b', { textContent: no.rotulo }), ...linhas.filter(Boolean).map((l) => el('span', { textContent: l })));
  dica.hidden = false;
  const caixa = dica.getBoundingClientRect();
  dica.style.left = `${Math.min(x + 16, window.innerWidth - caixa.width - 12)}px`;
  dica.style.top = `${Math.min(y + 16, window.innerHeight - caixa.height - 12)}px`;
}

function aoSelecionarNo(no) {
  $('dica-no').hidden = true;
  if (!no) { fecharGaveta(); return; }
  if (no.tipo === 'nucleo') gavetaNucleo();
  else if (no.tipo === 'ramo' || no.tipo === 'grupo') gavetaRamo(no);
  else if (no.tipo === 'agente') gavetaAgenteRh();
  else if (no.id === 'a:ideal') gavetaIdeal();
  else if (no.id === 'a:persona' || no.id === 'a:clientes') gavetaAgenteRh();
  else if (no.id.startsWith('pv:')) abrirVersaoPersona(Number(no.id.slice(3)));
  else if (no.tipo === 'persona') gavetaPersona(no.id.slice(2));
  else if (no.tipo === 'attendant') gavetaAtendente(no.id.slice(2));
  else if (no.tipo === 'suggestion') gavetaSugestao(no.id.slice(2));
  else if (no.id === 'm:exemplos') gavetaExemplos();
  else if (no.tipo === 'manual') gavetaManual();
  else if (no.tipo === 'siape') gavetaMargem(no.id.slice(2));
  else gavetaItem(no.id);
}

// Vai ao mapa, leva a câmera até o nó e abre os detalhes dele.
function verNoMapa(id) {
  if (E.vista !== 'mapa') ir('mapa');
  if (!E.mapa.focar(id)) { E.ocultos.clear(); E.estadoMapa = ''; aplicarFiltroMapa(); desenharFiltrosMapa(); E.mapa.focar(id); }
  const no = E.mapa.no(id);
  if (no) aoSelecionarNo(no);
}

// ================================================================== gaveta
function gaveta(chave, ...partes) {
  E.gaveta = chave;
  $('gaveta-corpo').replaceChildren(...partes.filter(Boolean));
  $('gaveta').hidden = false;
  $('gaveta-corpo').scrollTop = 0;
}
function fecharGaveta() { E.gaveta = null; $('gaveta').hidden = true; if (E.mapa) E.mapa.selecionar(null); }
function topoGaveta(...selos) {
  const fechar = iconeBotao('x', 'Fechar os detalhes'); fechar.onclick = fecharGaveta;
  return el('div', { className: 'gaveta-topo' }, ...selos, fechar);
}
const dado = (rotulo, valor) => el('div', {}, el('dt', { textContent: rotulo }), el('dd', { textContent: valor || '—' }));
const secao = (titulo, ...filhos) => el('section', {}, el('h3', { textContent: titulo }), ...filhos);

function gavetaNucleo() {
  const d = E.d, cheio = Math.min(100, Math.round((d.brain.enabledChars / d.brain.inlineBudget) * 100));
  gaveta('ia',
    topoGaveta(selo('script liso', 'Núcleo')),
    el('h2', { textContent: 'IA Pontual' }),
    el('p', { className: 'frase', textContent: 'A assistente que responde às atendentes pelo Terminal. Tudo o que ela sabe está nos ramos em volta deste núcleo.' }),
    el('dl', { className: 'dados' },
      dado('Modelo', d.settings.model), dado('Chave da IA', d.settings.hasKey ? 'Cadastrada' : 'Não cadastrada'),
      dado('Conhecimentos ativos', mil(d.items.filter((i) => i.enabled).length)), dado('Texto ativo', `${mil(d.brain.enabledChars)} caracteres`)),
    secao('Como ela lê a base',
      el('p', { className: 'frase', textContent: d.brain.mode === 'inline'
        ? 'Leitura completa: a base ativa cabe inteira, então a IA lê tudo a cada pergunta. É o modo mais preciso.'
        : 'Índice + consulta: a base passou do que cabe inteiro. A IA lê o índice (título, resumo e palavras-chave) e abre só os conhecimentos que a pergunta pede.' }),
      el('div', { className: `medidor${cheio >= 100 ? ' cheio' : ''}`, style: `--p:${cheio}%` }),
      el('p', { className: 'nota', textContent: `${mil(d.brain.enabledChars)} de ${mil(d.brain.inlineBudget)} caracteres da leitura completa. Acima disso, a troca para o índice é automática.` })),
    d.settings.hasKey ? null : el('p', { className: 'aviso', textContent: 'Sem a chave da IA a assistente não responde. Cadastre em Central do TI → Assistente.' }));
}

function gavetaRamo(no) {
  const filhos = no.filhos.slice().sort((a, b) => a.rotulo.localeCompare(b.rotulo, 'pt-BR'));
  const lista = filhos.map((f) => {
    const b = el('button', { type: 'button' }, el('i', { className: 'ponto', style: `--c:${E.mapa.cor(f)}` }), el('span', { className: 'nome', textContent: f.rotulo }),
      f.filhos.length ? el('small', { className: 'nota', textContent: mil(f.filhos.length) }) : null);
    b.onclick = () => verNoMapa(f.id);
    return b;
  });
  const novo = { 'r:script': 'script', 'r:knowledge': 'knowledge', 'r:system': 'system', 'r:document': 'document' }[no.id];
  let acao = null;
  if (novo) { acao = botao(novo === 'document' ? 'Enviar documento' : `Novo ${TIPOS[novo].um.toLowerCase()}`, novo === 'document' ? 'enviar' : 'mais', 'btn mini'); acao.onclick = () => (novo === 'document' ? escolherArquivo(null) : abrirFormulario(null, novo)); }
  if (no.id === 'r:suggestion') { acao = botao('Abrir o aprendizado', 'aprender', 'btn mini'); acao.onclick = () => ir('aprendizado'); }
  if (no.id === 'r:manual') { acao = botao(E.d.settings.manual ? 'Editar o manual' : 'Escrever o manual', 'editar', 'btn mini'); acao.onclick = abrirManual; }
  if (no.id === 'r:siape' || no.id.startsWith('g:siape:')) { acao = botao(no.id === 'g:siape:pending' ? 'Aprovar as mensagens' : 'Abrir Valor liberado', 'raio', 'btn mini'); acao.onclick = () => ir(no.id === 'g:siape:pending' ? 'aprovar' : 'siape'); }
  const vazios = { 'r:script': 'Nenhum roteiro cadastrado.', 'r:document': 'Nenhum documento enviado ainda.', 'r:knowledge': 'Nenhum conhecimento operacional cadastrado ainda.', 'r:system': 'Nenhum aprendizado sobre os sistemas da Pontual ainda. Cole aqui o resumo de como funciona cada sistema (Terminal, Central, IA) para a IA saber explicar.', 'r:attendant': 'Nenhuma máquina aprovada ainda.', 'r:suggestion': 'Nenhuma sugestão pendente. Elas aparecem quando uma atendente corrige uma resposta ou quando a IA analisa as conversas.', 'r:manual': 'O manual ainda não foi escrito.', 'r:siape': 'Nenhuma mensagem de valor liberado neste mês.' };
  gaveta(no.id,
    topoGaveta(selo(`${no.ramo} liso`, no.tipo === 'ramo' ? 'Ramo' : 'Grupo')),
    el('h2', { textContent: no.rotulo }),
    el('p', { className: 'frase', textContent: plural(no.n ?? filhos.length, 'item', 'itens') }),
    acao ? el('div', { className: 'botoes' }, acao) : null,
    lista.length ? el('div', { className: 'lista-simples' }, ...lista) : el('p', { className: 'nota', textContent: vazios[no.id] || 'Nada aqui com os filtros atuais.' }));
}

// Uma mensagem de valor liberado do SIAPE (ou a própria base): o resumo e o atalho para a aba.
function gavetaMargem(id) {
  const sp = E.d.siape || { month: [] };
  const abrir = botao('Abrir Valor liberado', 'raio', 'btn mini'); abrir.onclick = () => ir('siape');
  if (id === 'base') {
    gaveta('z:base', topoGaveta(selo('siape liso', 'Base')), el('h2', { textContent: 'Base de margens do SIAPE' }),
      el('p', { className: 'frase', textContent: 'O SQL Server da Kamila com a base de margens dos servidores federais. Todo mês a Central lê a base nova, compara com a anterior e a IA escreve para quem ganhou margem.' }),
      el('dl', { className: 'dados' }, dado('Ligação', sp.configured ? 'Configurada' : 'Não configurada'), dado('Busca mensal', sp.enabled ? 'Ligada' : 'Desligada'), dado('Envio', sp.autoSend ? 'Direto, sem aprovação' : 'Com aprovação'), dado('Base do mês', sp.table || 'Automática (a mais nova com telefone)'), dado('Mensagens neste mês', mil(sp.month.length))),
      el('div', { className: 'botoes' }, abrir));
    return;
  }
  const m = sp.month.find((x) => x.id === id);
  if (!m) { fecharGaveta(); return; }
  const [rotulo, classe] = SITUACAO_CRM[m.status] || [m.status, 'liso'];
  const aprovar = botao('Aprovar na fila', 'balao', 'btn mini'); aprovar.onclick = () => ir('aprovar');
  gaveta(`z:${id}`, topoGaveta(selo('siape liso', 'Valor liberado'), selo(classe, rotulo)), el('h2', { textContent: m.contact || m.phone }),
    el('p', { className: 'frase', textContent: m.phone }),
    el('dl', { className: 'dados' }, dado('Escrita', quando(m.createdAt)), dado('Enviada', m.sentAt ? quando(m.sentAt) : 'Ainda não')),
    secao('Dados da base do SIAPE', el('p', { className: 'citacao', style: 'white-space:pre-wrap', textContent: m.incoming })),
    m.reply ? secao('Mensagem da IA', el('p', { className: 'citacao', style: 'white-space:pre-wrap', textContent: m.reply })) : null,
    m.reason ? el('p', { className: 'nota', textContent: `Motivo da IA: ${m.reason}` }) : null,
    m.error ? el('p', { className: 'erro', textContent: m.error }) : null,
    el('div', { className: 'botoes' }, m.status === 'pending' || m.status === 'failed' ? aprovar : null, abrir));
}

async function gavetaItem(id) {
  const resumo = item(id);
  if (!resumo) { fecharGaveta(); return; }
  gaveta(id, topoGaveta(selo(resumo.kind, TIPOS[resumo.kind].um)), el('h2', { textContent: resumo.title }), el('p', { className: 'nota', textContent: 'Carregando…' }));
  let c;
  try { c = await api('GET', `/neural/items/${id}`); } catch (e) { if (E.gaveta === id) gaveta(id, topoGaveta(), el('p', { className: 'erro', textContent: e.message })); return; }
  if (E.gaveta !== id) return;
  const i = c.item, estado = estadoDe(i);

  const chave = el('button', { type: 'button', className: 'interruptor', role: 'switch', 'aria-checked': String(i.enabled), 'aria-label': `${i.enabled ? 'Desativar' : 'Ativar'} ${i.title}`, disabled: !c.content });
  chave.onclick = () => agir(chave, () => api('PUT', `/neural/items/${id}`, { enabled: !i.enabled }), `${i.title}: ${i.enabled ? 'desativado, a IA deixou de usar' : 'ativado, a IA já usa'}.`).then(() => E.gaveta === id && gavetaItem(id));

  const interna = el('button', { type: 'button', className: 'interruptor', role: 'switch', 'aria-checked': String(!!i.staffOnly), 'aria-label': `Só para atendentes: ${i.title}` });
  interna.onclick = () => agir(interna, () => api('PUT', `/neural/items/${id}`, { staffOnly: !i.staffOnly }), `${i.title}: ${i.staffOnly ? 'a IA que responde os clientes também passa a usar' : 'agora só para as atendentes'}.`).then(() => E.gaveta === id && gavetaItem(id));

  const editar = botao('Editar', 'editar', 'btn mini'); editar.onclick = () => abrirFormulario(c);
  const ligar = botao('Vincular', 'elo'); ligar.onclick = () => abrirLigar(i);
  const abrir = botao('Abrir o texto', 'abrir'); abrir.disabled = !c.content;
  abrir.onclick = () => { $('texto-titulo').textContent = i.title; $('texto-sub').textContent = `${mil(c.content.length)} caracteres${c.parts > 1 ? `, lidos pela IA em ${c.parts} partes no modo índice` : ''}.`; $('texto-corpo').textContent = c.content; $('dlg-texto').showModal(); };
  const excluir = botao('Excluir', 'lixo'); excluir.onclick = () => excluirItem(i);
  const ranking = botao(i.salesRank > 0 ? 'Ranking de venda' : 'Marcar venda', 'raio'); ranking.onclick = () => abrirRanking(i);
  const botoes = [editar, abrir, ligar, ranking];
  if (i.kind === 'document') {
    const trocar = botao('Atualizar arquivo', 'enviar'); trocar.onclick = () => escolherArquivo(id);
    botoes.push(trocar);
    if (i.fileName) botoes.push(el('a', { className: 'btn claro mini', href: `/api/v1/neural/items/${id}/file`, download: i.fileName }, ic('baixar', 16), 'Baixar original'));
  }
  botoes.push(excluir);

  const porTipo = (tipo) => c.links.filter((l) => l.kind === tipo).map((l) => {
    const ir = el('button', { type: 'button', className: 'nome', style: 'background:none;border:none;color:inherit;text-align:left;padding:0', textContent: l.title }); ir.onclick = () => verNoMapa(l.id);
    const soltar = iconeBotao('x', `Desvincular de ${l.title}`); soltar.onclick = () => agir(soltar, () => api('DELETE', `/neural/links/${l.linkId}`), 'Ligação desfeita.').then(() => E.gaveta === id && gavetaItem(id));
    return el('div', {}, el('i', { className: 'ponto', style: `--c:${TIPOS[l.kind].cor}` }), ir, soltar);
  });
  const vinculos = ['script', 'document', 'knowledge', 'system'].map((tipo) => { const linhas = porTipo(tipo); return linhas.length ? secao(`${TIPOS[tipo].varios} vinculados`, el('div', { className: 'lista-simples' }, ...linhas)) : null; });

  gaveta(id,
    topoGaveta(selo(i.kind, TIPOS[i.kind].um), selo(estado, ESTADOS[estado]), i.salesRank > 0 ? selo('system liso', rotuloRank(i.salesRank)) : null, recente(i.updatedAt) ? selo('liso', 'Atualizado há pouco') : null),
    el('h2', { textContent: i.title }),
    i.description ? el('p', { className: 'frase', textContent: i.description }) : null,
    el('div', { className: 'linha-opcao' }, el('div', {}, el('b', { textContent: i.enabled ? 'Em uso pela IA' : 'Fora de uso' }), el('small', { textContent: c.content ? 'Desligue para guardar sem a IA usar.' : 'Sem texto, não há o que a IA ler.' })), chave),
    el('div', { className: 'linha-opcao' }, el('div', {}, el('b', { textContent: 'Só para atendentes' }), el('small', { textContent: i.staffOnly ? 'A IA que responde os clientes na cobertura de ausência não vê este conhecimento.' : 'Ligue para logins, senhas e o que nunca pode chegar ao cliente.' })), interna),
    i.fileStatus === 'no_text' ? el('p', { className: 'aviso', textContent: i.fileError }) : null,
    el('dl', { className: 'dados' },
      dado('Banco ou assunto', i.bank), dado('Categoria', i.category),
      dado('UF', i.uf), dado('Ranking de venda', textoRanking(i)),
      dado('Origem', ORIGENS[i.source] || i.source), dado('Tamanho', `${mil(i.chars)} caracteres`),
      dado('Criado em', quando(i.createdAt)), dado('Atualizado', `${quando(i.updatedAt)}${i.updatedBy ? `, por ${i.updatedBy}` : ''}`),
      i.fileName ? dado('Arquivo', `${i.fileName} (${tamanho(i.fileSize)})`) : null,
      i.fileName ? dado('Processamento', { processed: 'Texto extraído', no_text: 'Sem texto: aguardando leitor', error: 'Erro na leitura' }[i.fileStatus] || '—') : null),
    el('div', { className: 'botoes' }, ...botoes),
    i.keywords ? secao('Palavras-chave', el('div', { className: 'marcas' }, ...i.keywords.split(',').map((p) => p.trim()).filter(Boolean).map((p) => el('span', { textContent: p })))) : null,
    ...secoesConvenio(i),
    c.aiInstructions ? secao('Instruções para a IA', el('p', { className: 'frase', textContent: c.aiInstructions })) : null,
    c.content ? secao('Conteúdo', el('div', { className: `trecho${c.content.length > 900 ? ' cortado' : ''}`, textContent: c.content.slice(0, 900) })) : null,
    ...vinculos,
    c.links.length ? null : secao('Vínculos', el('p', { className: 'nota', textContent: 'Nenhum vínculo. Use "Vincular" para ligar este conteúdo a um roteiro, documento ou conhecimento relacionado.' })),
    c.notes ? secao('Observações internas', el('p', { className: 'frase', textContent: c.notes })) : null);
}

async function excluirItem(i) {
  const sim = await confirmar({ titulo: `Excluir "${i.title}"?`, texto: `A IA deixa de conhecer este ${TIPOS[i.kind].um.toLowerCase()} e os vínculos dele somem${i.kind === 'document' ? ', junto com o arquivo guardado' : ''}. Se for só por um tempo, prefira desativar.`, botao: 'Excluir' });
  if (!sim) return;
  if (await agir(null, () => api('DELETE', `/neural/items/${i.id}`), `"${i.title}" foi excluído.`)) { if (E.gaveta === i.id) fecharGaveta(); }
}

async function gavetaAtendente(deviceId) {
  const chave = `a:${deviceId}`, resumo = E.d.attendants.find((a) => a.deviceId === deviceId);
  if (!resumo) { fecharGaveta(); return; }
  gaveta(chave, topoGaveta(selo('attendant', 'Atendente')), el('h2', { textContent: resumo.name }), el('p', { className: 'nota', textContent: 'Carregando…' }));
  let a;
  try { a = await api('GET', `/neural/attendants/${deviceId}`); } catch (e) { if (E.gaveta === chave) gaveta(chave, topoGaveta(), el('h2', { textContent: resumo.name }), el('p', { className: 'erro', textContent: e.message })); return; }
  if (E.gaveta !== chave) return;
  const p = a.profile;
  const analisar = botao(p ? 'Atualizar o perfil agora' : 'Montar o perfil agora', 'raio', 'btn mini');
  analisar.disabled = !(a.newMessages || a.whatsappPending || a.crmPending) || !E.d.settings.hasKey;
  analisar.onclick = () => analisarAtendente(deviceId, a.name, analisar);
  const lista = (itens) => (itens && itens.length ? el('ul', { className: 'pontos' }, ...itens.map((t) => el('li', { textContent: t }))) : el('p', { className: 'nota', textContent: 'Nada registrado.' }));
  const maior = p && p.bancos && p.bancos.length ? Math.max(...p.bancos.map((b) => b.perguntas || 0), 1) : 1;
  const experiencia = { iniciante: 'Iniciante', intermediaria: 'Intermediária', experiente: 'Experiente', indefinida: 'Ainda indefinida' };

  gaveta(chave,
    topoGaveta(selo('attendant', 'Atendente'), p ? selo('liso', `Experiência: ${experiencia[p.experiencia] || 'indefinida'}`) : null),
    el('h2', { textContent: a.name }),
    el('dl', { className: 'dados' },
      dado('Computador', a.hostname), dado('Perguntas feitas', mil(a.questions)),
      dado('Falas analisadas', mil(a.messagesAnalyzed)), dado('Falas novas', mil(a.newMessages)),
      dado('Conversas de WhatsApp analisadas', mil(a.whatsappAnalyzed)), dado('Conversas de WhatsApp na fila', mil(a.whatsappPending)),
      dado('Conversas do CRM analisadas', mil(a.crmAnalyzed)), dado('Mensagens novas dela no CRM', mil(a.crmPending)),
      dado('Respostas que ajudaram', mil(a.feedback.helpful)), dado('Respostas corrigidas', mil(a.feedback.notHelpful))),
    el('div', { className: 'botoes' }, analisar),
    !E.d.settings.hasKey ? el('p', { className: 'aviso', textContent: 'Sem a chave da IA não há análise.' }) : !a.newMessages && !a.whatsappPending && !a.crmPending && !p ? el('p', { className: 'nota', textContent: 'Ainda não há conversas dela para analisar.' }) : null,
    secaoCobertura(deviceId, a),
    a.history ? secaoHistorico(a.history, lista) : null,
    p ? secao('Resumo', el('p', { className: 'frase', textContent: p.resumo })) : a.history ? null : vazio('Perfil ainda não montado', 'A IA monta o perfil lendo as conversas dela com os clientes no WhatsApp e no CRM e as perguntas que ela faz à assistente.'),
    p && p.atendimento ? secao('Como atende os clientes', el('p', { className: 'frase', textContent: p.atendimento })) : null,
    p ? secao('Como pergunta à assistente', el('p', { className: 'frase', textContent: p.estilo })) : null,
    p && p.bancos && p.bancos.length ? secao('Bancos mais consultados', el('div', { className: 'barras' }, ...p.bancos.slice().sort((x, y) => y.perguntas - x.perguntas).slice(0, 8).map((b) => el('div', {}, el('span', { textContent: b.nome }), el('b', { textContent: mil(b.perguntas) }), el('i', { style: `--p:${Math.round((b.perguntas / maior) * 100)}%` }))))) : null,
    p && p.temas && p.temas.length ? secao('Assuntos frequentes', el('div', { className: 'marcas' }, ...p.temas.map((t) => el('span', { textContent: t })))) : null,
    p ? secao('Dificuldades recorrentes', lista(p.dificuldades)) : null,
    p ? secao('Pontos fortes', lista(p.pontos_fortes)) : null,
    p ? secao('Recomendações para a supervisão', lista(p.recomendacoes)) : null,
    a.instructions ? secao('Orientações escritas para ela', el('p', { className: 'frase', textContent: a.instructions })) : null,
    a.suggestions.length ? secao('Sugestões que vieram dela', el('div', { className: 'lista-simples' }, ...a.suggestions.map((s) => el('div', {}, el('i', { className: 'ponto', style: `--c:${MAPA_CORES.suggestion}` }), el('span', { className: 'nome', textContent: s.title }), selo(`${s.status} liso`, SITUACAO[s.status]))))) : null,
    p ? el('p', { className: 'nota', textContent: `Perfil montado pela IA em ${quando(a.analyzedAt)}, a partir de ${plural(a.whatsappAnalyzed, 'conversa de WhatsApp', 'conversas de WhatsApp')}, de ${plural(a.crmAnalyzed, 'conversa do CRM', 'conversas do CRM')} e de ${plural(a.messagesAnalyzed, 'fala', 'falas')} com a assistente. As conversas do WhatsApp são apagadas do servidor depois de analisadas. Esta leitura ficou registrada na auditoria.` }) : null);
}

// ============================================================= cobertura de ausência
// Quando a atendente falta, a assistente responde os clientes dela no WhatsApp, como ela. O simples vai
// sozinho; o que envolve dinheiro fica aqui esperando aprovação. "Ensaio" escreve as respostas sem enviar.
// Como a IA age no dia em que a atendente faltou. Fora da falta marcada ela nunca responde por ninguém.
const MODOS_COBERTURA = { on: 'Responde e envia', test: 'Ensaio (só escreve)' };
const SITUACAO_COBERTURA = {
  draft: ['Ensaio (não enviada)', 'liso'], pending: ['Esperando aprovação', 'pending'], approved: ['Aprovada, enviando', 'approved'],
  sending: ['Enviando', 'approved'], sent: ['Enviada', 'active'], rejected: ['Recusada', 'rejected'], failed: ['Não saiu', 'error'], skipped: ['Sem resposta', 'disabled'],
};
const DECISAO_COBERTURA = { send: 'a IA enviaria sozinha', queue: 'pede aprovação', none: 'não precisava responder' };

// Os três botões Desligada / Ensaio / Ligada. Usados na ficha da atendente e na aba Horários da IA.
function segmentoCobertura(deviceId, nome, atual, depois) {
  const efetivo = atual === 'test' ? 'test' : 'on';
  return el('div', { className: 'segmento', role: 'group', 'aria-label': `No dia em que ${nome} faltar, a IA` }, ...Object.entries(MODOS_COBERTURA).map(([modo, rotulo]) => {
    const b = el('button', { type: 'button', textContent: rotulo, 'aria-pressed': String(efetivo === modo) });
    b.onclick = async () => {
      if (modo === efetivo) return;
      if (await agir(b, () => api('PUT', `/neural/attendants/${deviceId}/coverage`, { mode: modo }), `Quando ${nome} faltar, a IA ${rotulo.toLowerCase()}.`) && depois) depois();
    };
    return b;
  }));
}

// "Faltou hoje": a IA passa a responder pela atendente na hora, só no dia marcado.
function botaoFalta(deviceId, nome, ausente, depois) {
  const b = botao(ausente ? 'Desmarcar a falta' : `${nome} faltou hoje`, null, ausente ? 'btn claro' : 'btn');
  b.title = ausente ? `A IA para de responder por ${nome}.` : `A IA responde os clientes de ${nome} no WhatsApp, hoje.`;
  b.onclick = async () => {
    if (!ausente && !confirm(`Marcar que ${nome} faltou hoje?\n\nNo CRM: a IA escreve a resposta para os clientes que mandarem mensagem nas linhas de ${nome}, e cada resposta espera a sua aprovação em Clientes do CRM.\n\nNo WhatsApp do computador: a IA passa a abrir as conversas não lidas do WhatsApp de ${nome} e responder na hora, como ${nome}. O que envolver valor, prazo ou proposta espera a sua aprovação na ficha dela.\n\nVale só por hoje, nos horários da aba Horários da IA. O computador de ${nome} precisa estar ligado, com o Terminal e o WhatsApp abertos nele.`)) return;
    if (await agir(b, () => api('PUT', `/neural/attendants/${deviceId}/absence`, { absent: !ausente }),
      ausente ? `Falta de ${nome} desmarcada.` : `${nome} marcada como ausente hoje. A IA responde por ela.`) && depois) depois();
  };
  return b;
}

// As linhas de WhatsApp da atendente no CRM: no dia da falta, a IA escreve (para aprovação) aos clientes delas.
function linhasCrm(deviceId, nome, c) {
  const atuais = (c.crmLines || '').split(',').filter(Boolean);
  const campo = el('input', { className: 'campo', value: atuais.join(', '), placeholder: 'Ex.: 556182378969', 'aria-label': `Linhas do CRM de ${nome}` });
  const salvar = botao('Salvar linhas', null, 'btn mini');
  salvar.onclick = async () => { if (await agir(salvar, () => api('PUT', `/neural/attendants/${deviceId}/crm-lines`, { lines: campo.value }), `Linhas do CRM de ${nome} salvas.`)) gavetaAtendente(deviceId); };
  const sugestoes = (c.knownLines || []).filter((l) => !atuais.some((x) => x.slice(-8) === l.number.slice(-8))).map((l) => {
    const b = botao(`+ ${l.name || l.number}`, null, 'btn claro mini');
    b.title = l.number;
    b.onclick = () => { campo.value = [...campo.value.split(',').map((x) => x.trim()).filter(Boolean), l.number].join(', '); };
    return b;
  });
  return el('div', {},
    el('h4', { textContent: `Linhas de ${nome} no CRM` }),
    el('p', { className: 'nota', textContent: atuais.length
      ? 'No dia da falta, a IA escreve a resposta para quem mandar mensagem nessas linhas no CRM. Nada vai ao cliente sem a sua aprovação em Clientes do CRM.'
      : `Nenhuma linha ligada: no dia da falta, a IA não atende os clientes de ${nome} no CRM. Escreva o número da linha de WhatsApp dela (com 55 e DDD) ou escolha abaixo.` }),
    el('div', { className: 'botoes' }, campo, salvar),
    sugestoes.length ? el('p', { className: 'nota', textContent: 'Linhas que já mandaram aviso ao CRM (clique para acrescentar e depois salve):' }) : null,
    sugestoes.length ? el('div', { className: 'botoes' }, ...sugestoes) : null);
}

function secaoCobertura(deviceId, a) {
  const c = a.coverage || { mode: '', replies: [] };
  const segmento = segmentoCobertura(deviceId, a.name, c.mode, () => gavetaAtendente(deviceId));
  const falta = botaoFalta(deviceId, a.name, c.absent, () => gavetaAtendente(deviceId));
  const agenda = botao('Dias e horários', 'relogio'); agenda.onclick = () => ir('horarios');
  const explica = c.mode === 'test'
    ? `Ensaio: no dia da falta a assistente lê as mensagens novas e escreve a resposta, mas nada vai para o cliente. Use para conferir antes de deixar enviar.`
    : `No dia da falta a assistente responde sozinha, como ${a.name}, o que é simples. O que envolve dinheiro espera aprovação abaixo, com um aviso curto ao cliente na hora.`;
  const pendentes = c.replies.filter((r) => r.status === 'pending' || r.status === 'failed');
  const outras = c.replies.filter((r) => !pendentes.includes(r)).slice(0, 25);
  return secao('Cobertura de ausência',
    el('div', { className: 'botoes' }, falta),
    el('p', { className: 'nota', textContent: c.absent
      ? `${a.name} faltou hoje: a IA está respondendo os clientes dela na hora, como se fosse ela. Amanhã volta sozinha ao normal.`
      : `A IA só responde pelos clientes de ${a.name} no dia em que você marcar a falta. Se ${a.name} veio trabalhar e não está respondendo o WhatsApp, a IA não entra.` }),
    linhasCrm(deviceId, a.name, c),
    el('h4', { textContent: `No dia em que ${a.name} faltar, a IA` }),
    el('div', { className: 'botoes' }, segmento, agenda),
    el('p', { className: 'nota', textContent: explica }),
    c.absent && !c.withinHours ? el('p', { className: 'nota aviso', textContent: `Fora do horário agora: a IA só atende por ${a.name} em ${c.hours}. Se precisar que ela responda agora, mude o horário na aba Horários da IA.` }) : null,
    c.absent && c.withinHours && !c.status ? el('p', { className: 'nota', textContent: 'O Terminal dela ainda não contou o que está fazendo. Em até um minuto aparece aqui.' }) : null,
    c.absent && c.status ? el('p', { className: 'nota', textContent: `Agora no computador: ${c.status}${c.statusAt ? ` (${quando(c.statusAt)})` : ''}` }) : null,
    pendentes.length ? el('h4', { textContent: `Esperando aprovação (${pendentes.length})` }) : null,
    ...pendentes.map((r) => cartaoCobertura(deviceId, r, true)),
    outras.length ? el('h4', { textContent: 'Últimas respostas' }) : null,
    ...outras.map((r) => cartaoCobertura(deviceId, r, false)),
    !c.replies.length && c.mode ? el('p', { className: 'nota', textContent: 'Nenhuma mensagem tratada ainda. As conversas aparecem aqui assim que chegar mensagem nova de cliente no WhatsApp desse computador.' }) : null);
}

// depois: o que redesenhar ao aprovar/recusar (padrão: a ficha da atendente; a aba Faltas passa a dela).
function cartaoCobertura(deviceId, r, editavel, depois) {
  const redesenhar = depois || (() => gavetaAtendente(deviceId));
  const [rotulo, classe] = SITUACAO_COBERTURA[r.status] || [r.status, 'liso'];
  const partes = [
    el('header', {}, selo(classe, rotulo), el('b', { textContent: r.contact }), el('small', { textContent: quando(r.sentAt || r.createdAt) })),
    r.attendant ? el('p', { className: 'nota', textContent: `Cliente de ${r.attendant}, que faltou hoje.` }) : null,
    el('div', { className: 'citacao' }, el('b', { textContent: 'Cliente escreveu' }), r.incoming),
  ];
  if (r.holding) partes.push(el('div', { className: 'citacao' }, el('b', { textContent: 'Aviso enviado na hora' }), r.holding));
  if (editavel) {
    const campo = el('textarea', { className: 'campo', value: r.reply, 'aria-label': `Resposta para ${r.contact}` });
    const aprovar = botao('Aprovar e enviar', null, 'btn mini');
    aprovar.onclick = async () => { if (await agir(aprovar, () => api('POST', `/neural/coverage/${r.id}/approve`, { message: campo.value }), 'Aprovada. O Terminal envia na próxima volta.')) redesenhar(); };
    const recusar = botao('Recusar', null);
    recusar.onclick = async () => { if (await agir(recusar, () => api('POST', `/neural/coverage/${r.id}/reject`), 'Resposta recusada. Nada foi enviado.')) redesenhar(); };
    partes.push(el('b', { textContent: 'Resposta proposta (você pode editar)' }), campo, el('div', { className: 'botoes' }, aprovar, recusar));
  } else if (r.reply) {
    partes.push(el('div', { className: 'citacao' }, el('b', { textContent: r.status === 'draft' ? `Resposta escrita (${DECISAO_COBERTURA[r.decision] || ''})` : 'Resposta' }), r.reply));
  }
  if (r.reason) partes.push(el('p', { className: 'nota', textContent: `Motivo: ${r.reason}${r.reviewedBy ? ` · aprovada por ${r.reviewedBy}` : ''}` }));
  if (r.error) partes.push(el('p', { className: 'erro', textContent: r.error }));
  partes.push(detalhesConversa('Ver a conversa como estava', r.transcript, `cobertura:${r.id}`));
  return el('div', { className: 'sugestao' }, ...partes);
}

// ================================================================ horários da IA
// Em que dias e horários a IA pode atender os clientes no lugar de cada atendente (a cobertura de ausência).
// O servidor manda sete dias por atendente, na posição do dia da semana (0 = domingo); a tela começa na segunda.
const DIAS = ['Domingo', 'Segunda', 'Terça', 'Quarta', 'Quinta', 'Sexta', 'Sábado'];
const ORDEM_DIAS = [1, 2, 3, 4, 5, 6, 0];
const mesmosDias = (a, b) => a.every((x, i) => x.on === b[i].on && (!x.on || (x.from === b[i].from && x.to === b[i].to)));
const corpoHorario = (dias) => ({ days: dias.map((x, day) => ({ day, on: x.on, from: x.from, to: x.to })) });

function desenharHorarios() {
  const cartoes = E.d.attendants.map(cartaoHorario);
  $('v-horarios').replaceChildren(
    el('div', { className: 'cartao' }, el('div', { className: 'cartao-topo' }, el('div', {},
      el('h2', { textContent: 'Quando a IA pode atender por cada atendente' }),
      el('p', { textContent: 'Marque os dias e escreva o horário de cada atendente. A IA só responde os clientes dela no WhatsApp no dia em que você marcar a falta dela na Central Neural, e dentro do horário marcado aqui; fora disso ela não abre nem responde nada. Os horários são de Brasília e a mudança chega ao Terminal em menos de um minuto.' })))),
    cartoes.length ? el('div', { className: 'horarios' }, ...cartoes) : vazio('Nenhuma atendente ainda', 'As máquinas aprovadas na Central do TI aparecem aqui.'));
}

function cartaoHorario(a) {
  const salvo = a.schedule, dias = E.horarios.get(a.deviceId) || salvo.map((x) => ({ ...x }));
  const salvar = botao('Salvar', null, 'btn mini'), desfazer = botao('Desfazer', null), copiar = botao('Usar em todas', null);
  const situacao = el('p', { className: 'nota' });
  const atualizar = () => {
    const mudou = !mesmosDias(dias, salvo);
    if (mudou) E.horarios.set(a.deviceId, dias); else E.horarios.delete(a.deviceId);
    salvar.disabled = desfazer.disabled = !mudou;
    situacao.textContent = mudou ? 'Há mudanças ainda não salvas neste cartão.'
      : !dias.some((x) => x.on) ? 'Nenhum dia marcado: a IA não atende por ela, mesmo no dia em que faltar.'
      : !a.absent ? 'Estes horários valem no dia em que você marcar que ela faltou.'
      : a.coverageNow ? (a.coverage === 'test' ? 'Faltou hoje e está dentro do horário: a IA está escrevendo as respostas em ensaio, sem enviar.' : 'Faltou hoje e está dentro do horário: a IA está atendendo por ela.')
      : 'Faltou hoje, mas agora está fora do horário: a IA não está atendendo por ela.';
  };
  const linhas = ORDEM_DIAS.map((n) => {
    const dia = dias[n];
    const marca = el('input', { type: 'checkbox', checked: dia.on });
    const de = el('input', { type: 'time', className: 'campo', value: dia.from, disabled: !dia.on, 'aria-label': `${DIAS[n]} de ${a.name}: início` });
    const ate = el('input', { type: 'time', className: 'campo', value: dia.to, disabled: !dia.on, 'aria-label': `${DIAS[n]} de ${a.name}: fim` });
    const linha = el('div', { className: `dia${dia.on ? '' : ' fora'}` }, el('label', {}, marca, DIAS[n]), de, el('span', { textContent: 'até' }), ate);
    marca.onchange = () => { dia.on = marca.checked; de.disabled = ate.disabled = !dia.on; linha.classList.toggle('fora', !dia.on); atualizar(); };
    de.onchange = () => { dia.from = de.value; atualizar(); };
    ate.onchange = () => { dia.to = ate.value; atualizar(); };
    return linha;
  });
  salvar.onclick = () => agir(salvar, () => api('PUT', `/neural/attendants/${a.deviceId}/coverage/schedule`, corpoHorario(dias)), `Horários de ${a.name} salvos.`);
  desfazer.onclick = () => { E.horarios.delete(a.deviceId); desenharHorarios(); };
  copiar.hidden = E.d.attendants.length < 2;
  copiar.onclick = async () => {
    if (!(await confirmar({ titulo: `Usar os horários de ${a.name} em todas?`, texto: `Os dias e horários deste cartão passam a valer para as ${E.d.attendants.length} atendentes, no lugar dos que cada uma tem hoje. Isso não liga nem desliga a cobertura de ninguém.`, botao: 'Usar em todas' }))) return;
    agir(copiar, async () => {
      for (const outra of E.d.attendants) await api('PUT', `/neural/attendants/${outra.deviceId}/coverage/schedule`, corpoHorario(dias));
      E.horarios.clear();
    }, 'Horários aplicados a todas as atendentes.');
  };
  atualizar();
  return el('div', { className: 'cartao' },
    el('div', { className: 'cartao-topo' },
      el('div', {}, el('h2', { textContent: a.name }), el('p', { textContent: a.hostname })),
      segmentoCobertura(a.deviceId, a.name, a.coverage)),
    el('div', { className: 'cartao-corpo' }, el('div', { className: 'dias' }, ...linhas), situacao, el('div', { className: 'botoes' }, salvar, desfazer, copiar)));
}

// Perfil tirado do histórico de atendimentos com clientes (importado de uma vez, não pela análise diária).
function secaoHistorico(h, lista) {
  return secao('Do histórico de atendimentos com clientes',
    h.resumo ? el('p', { className: 'frase', textContent: h.resumo }) : null,
    h.atendimento ? el('p', { className: 'frase', textContent: h.atendimento }) : null,
    h.estilo ? el('p', { className: 'frase', textContent: h.estilo }) : null,
    h.pontos_fortes && h.pontos_fortes.length ? el('h4', { textContent: 'Pontos fortes' }) : null,
    h.pontos_fortes && h.pontos_fortes.length ? lista(h.pontos_fortes) : null,
    h.dificuldades && h.dificuldades.length ? el('h4', { textContent: 'Dificuldades' }) : null,
    h.dificuldades && h.dificuldades.length ? lista(h.dificuldades) : null,
    h.recomendacoes && h.recomendacoes.length ? el('h4', { textContent: 'Como a assistente pode ajudá-la' }) : null,
    h.recomendacoes && h.recomendacoes.length ? lista(h.recomendacoes) : null,
    el('p', { className: 'nota', textContent: 'Este trecho vai junto para a assistente desta atendente.' }));
}

async function analisarAtendente(deviceId, nome, alvo) {
  recado(`Analisando as conversas de ${nome}… pode levar até um minuto.`);
  const r = await agir(alvo, () => api('POST', `/neural/attendants/${deviceId}/analyze`),
    (x) => (x.messagesRead || x.conversationsRead || x.crmRead ? `Perfil de ${nome} atualizado: ${plural(x.conversationsRead, 'conversa de WhatsApp lida', 'conversas de WhatsApp lidas')}, ${plural(x.crmRead || 0, 'conversa do CRM lida', 'conversas do CRM lidas')}, ${plural(x.messagesRead, 'fala com a assistente', 'falas com a assistente')}, ${plural(x.newSuggestions, 'sugestão nova', 'sugestões novas')}${x.more ? '. Ainda há material na fila; rode de novo para continuar' : ''}.` : `${nome} não tem nada novo para analisar.`));
  if (r && E.gaveta === `a:${deviceId}`) gavetaAtendente(deviceId);
}

// ------------------------------------------------- Agente RH
// Um agente dentro da Central, só para o superadministrador. Lê a Central pela API interna dela; não atende clientes.
async function gavetaAgenteRh() {
  const pronta = Boolean(E.d.ideal?.generated), sobre = 'Um agente ligado à Central Neural por API. Ele enxerga o que a Central sabe, e o assunto dele são as atendentes: parte dos pontos fortes de cada uma para montar a referência da equipe. Não atende clientes e não decide contratação: quem decide é o RH.';
  const topo = () => topoGaveta(selo('liso', 'Agente'), selo('liso', 'Só superadministrador'));
  gaveta('rh', topo(), el('h2', { textContent: 'Agente RH' }), el('p', { className: 'frase', textContent: sobre }), el('p', { className: 'nota', textContent: 'Conferindo a ligação com a IA Pontual…' }));
  let r = null, erro = '';
  try { r = await api('GET', '/rh'); } catch (e) { erro = e.message; }
  // O banco de questões que a Central de RH envia. Fica à parte da base de conhecimento (tem gabarito).
  let q = null, v = null;
  try { q = await api('GET', '/rh/questions'); } catch { /* a seção avisa */ }
  try { v = await api('GET', '/rh/vault'); } catch { /* a seção avisa */ }
  let pv = null, jobs = null;
  try { pv = await api('GET', '/rh/persona/versions'); jobs = await api('GET', '/rh/persona/jobs'); } catch { /* a seção avisa */ }
  if (E.gaveta !== 'rh') return;
  const TIPO_QUESTAO = { multiple_choice: 'Múltipla escolha', written: 'Escrita' };
  const abrirQuestao = (x) => {
    $('texto-titulo').textContent = `Questão · ${x.competence}`;
    $('texto-sub').textContent = `${TIPO_QUESTAO[x.type] || x.type} · peso ${x.weight} · ${x.active ? 'ativa' : `inativa${x.inactiveReason ? ` (${x.inactiveReason})` : ''}`} · enviada por ${x.updatedBy || 'Central de RH'}`;
    $('texto-corpo').textContent = [x.statement, ...(x.alternatives.length ? ['', ...x.alternatives.map((a) => `${a.id === x.answer ? '✔' : ' '} ${a.id}) ${a.text}`), '', `Gabarito: ${x.answer}`] : [])].join('\n');
    $('dlg-texto').showModal();
  };
  const linhaQuestao = (x) => {
    const l = el('div', { title: 'Abrir a questão' }, el('i', { className: 'ponto', style: `--c:${MAPA_CORES.agente}` }),
      el('span', { className: 'nome', textContent: `${x.competence}: ${x.statement.length > 90 ? `${x.statement.slice(0, 90)}…` : x.statement}` }),
      selo(`${x.active ? 'active' : 'disabled'} liso`, x.active ? TIPO_QUESTAO[x.type] || x.type : 'Inativa'));
    l.style.cursor = 'pointer'; l.onclick = () => abrirQuestao(x);
    return l;
  };
  const questoes = secao(q ? `Banco de questões (${mil(q.total)})` : 'Banco de questões',
    el('p', { className: 'frase', textContent: 'Enviadas pela Central de RH, que é onde elas são cadastradas e alteradas. Aqui é só leitura.' }),
    !q ? el('p', { className: 'erro', textContent: 'As questões não puderam ser lidas agora.' })
      : q.total ? el('div', { className: 'lista-simples' }, ...q.questions.map(linhaQuestao))
        : el('p', { className: 'nota', textContent: 'Nenhuma questão recebida ainda.' }),
    el('p', { className: 'nota', textContent: 'As questões têm gabarito e por isso ficam separadas da base de conhecimento: a assistente das atendentes, o cliente simulado e a análise não leem este banco.' }));
  const lp = E.d.rhPersonas || [];
  const personas = secao(`Personas de cliente (${mil(lp.length)})`,
    el('p', { className: 'frase', textContent: 'Clientes fictícios para a simulação da fase 3. A IA gera aqui; a operação aprova ou rejeita na Central de RH. No mapa, pendem do Agente RH.' }),
    lp.length ? el('div', { className: 'lista-simples' }, ...lp.map((p) => {
      const l = el('div', { title: 'Abrir a persona' }, el('i', { className: 'ponto', style: `--c:${MAPA_CORES.agente}` }),
        el('span', { className: 'nome', textContent: `${p.code}${p.temperament ? ` · ${p.temperament}` : ''}` }),
        selo(`${PERSONA_ESTADO[p.status] || 'pending'} liso`, PERSONA_SITUACAO[p.status] || p.status));
      l.style.cursor = 'pointer'; l.onclick = () => verNoMapa(`p:${p.id}`);
      return l;
    })) : el('p', { className: 'nota', textContent: 'Nenhuma persona recebida ainda.' }));
  const persona = secaoPersonaRh(pv, jobs);
  const vigente = Boolean(pv && pv.versions.some((x) => x.active));
  const faltam = jobs ? jobs.personasMissing.easy + jobs.personasMissing.medium + jobs.personasMissing.hard : 0;
  const gerar = botao(faltam === 50 ? 'Gerar as 50 personas' : `Gerar as ${faltam} que faltam`, 'mais', 'btn mini');
  gerar.hidden = !jobs || faltam === 0 || jobs.seed.running;
  gerar.title = 'A IA cria perfis fictícios de cliente (15 fáceis, 20 médias, 15 difíceis). Nascem propostas: a operação aprova na Central de RH. Gasta saldo da IA (cerca de 6 chamadas).';
  gerar.onclick = async () => {
    if (!(await confirmar({ titulo: `Gerar ${faltam} personas de cliente?`, texto: 'A IA cria perfis FICTÍCIOS de cliente para a simulação, a partir dos assuntos dos atendimentos e dos títulos da base (nunca de um cliente real). Todas nascem propostas e só entram em sorteio depois que a operação aprovar na Central de RH. Leva alguns minutos e gasta saldo da IA.', botao: 'Gerar' }))) return;
    if (await agir(gerar, () => api('POST', '/rh/personas/seed'), 'Geração começou. Acompanhe nesta gaveta.')) atualizarRh();
  };
  // Enquanto o recálculo ou a geração rodam, a gaveta e o mapa se atualizam sozinhos a cada 10 segundos.
  if (jobs && (jobs.build.running || jobs.seed.running)) setTimeout(() => { if (E.gaveta === 'rh') atualizarRh(); }, 10000);
  const geracao = jobs && (jobs.seed.running || jobs.seed.error) ? el('p', { className: jobs.seed.error ? 'erro' : 'nota', textContent: jobs.seed.error ? `A última geração falhou: ${jobs.seed.error}` : jobs.seed.progress }) : null;
  const ver = botao('Abrir a atendente ideal', 'abrir', 'btn mini'); ver.onclick = () => verNoMapa('a:ideal');
  const caso = botao('Ver um caso anônimo', 'abrir'); caso.disabled = !r || !r.cases; caso.title = 'Abre o atendimento mais recente como o agente o recebe: sem nome, CPF, telefone nem contrato.';
  caso.onclick = () => agir(caso, async () => {
    const lista = await api('GET', '/rh/cases?limit=1');
    if (!lista.length) throw new Error('Nenhum atendimento disponível como caso.');
    const c = await api('GET', `/rh/cases/${lista[0].id}`);
    $('texto-titulo').textContent = `Caso anônimo ${c.id}`; $('texto-sub').textContent = `${plural(c.lines, 'fala', 'falas')}. É assim que o Agente RH recebe o atendimento. Esta leitura ficou registrada na auditoria.`;
    $('texto-corpo').textContent = c.text; $('dlg-texto').showModal();
  });
  const linha = (nome, situacao, classe) => el('div', {}, el('i', { className: 'ponto', style: `--c:${MAPA_CORES.agente}` }), el('span', { className: 'nome', textContent: nome }), selo(`${classe} liso`, situacao));
  gaveta('rh', topo(),
    el('h2', { textContent: 'Agente RH' }),
    el('p', { className: 'frase', textContent: sobre }),
    r ? secao('Ligação com a IA Pontual (api)',
      el('p', { className: 'frase', textContent: 'Funcionando. É por aqui que o agente lê a Central; ele não acessa o banco direto.' }),
      el('dl', { className: 'dados' },
        dado('Atendentes com pontos fortes', mil(r.attendants)), dado('Pontos fortes', mil(r.strengths)),
        dado('Conhecimentos da base', mil(r.knowledge)), dado('Casos de atendimento (anônimos)', mil(r.cases))),
      el('p', { className: 'nota', textContent: 'Os casos são as conversas do CRM dos últimos 30 dias e chegam ao agente sem nome, CPF, telefone nem número de contrato. Conhecimento marcado como "só para atendentes" (logins e senhas) não passa.' }))
      : el('p', { className: 'erro', textContent: `A ligação com a IA Pontual não respondeu: ${erro}` }),
    el('div', { className: 'botoes' }, ver, caso),
    persona,
    questoes,
    personas, el('div', { className: 'botoes' }, gerar), geracao,
    secaoCofre(v),
    secao('O que ele tem', el('div', { className: 'lista-simples' },
      linha('Ligação com a Central (api)', r ? 'Funcionando' : 'Sem resposta', r ? 'active' : 'error'),
      linha('Atendente ideal (soma dos pontos fortes)', pronta ? 'Pronta' : 'Aguardando perfis', pronta ? 'active' : 'pending'),
      linha('Persona por competências, com versões', vigente ? 'Vigente' : pv && pv.versions.length ? 'Sem versão vigente' : 'Nenhuma versão ainda', vigente ? 'active' : 'pending'),
      linha('Avaliadores das fases 1, 2 e 3', vigente ? 'Prontos' : 'Esperam a persona vigente', vigente ? 'active' : 'pending'),
      linha('Personas de cliente (50)', `${mil(lp.length)} recebidas`, lp.length >= 50 ? 'active' : 'pending'),
      linha('Recalibração com as decisões do RH', 'Depois do piloto', 'pending'),
      linha('Roteiro, simulador, nota final e decisão', 'Na Central de RH (Erick)', 'disabled'),
      linha('Mapa de forças e lacunas da equipe', 'A construir', 'disabled'))),
    el('p', { className: 'nota', textContent: 'Este círculo só aparece para o superadministrador.' }));
}

// ------------------------------------------------- persona por competências (P6, P7)
const PERSONA_VERSAO = { building: ['pending', 'Em construção'], ready: ['active', 'Pronta'], failed: ['error', 'Falhou'] };
function textoPersona(x) {
  const pct = (n) => `${Math.round(n)}%`;
  const est = (s) => (s ? ` (fecharam ${pct(s.wonRate)}, perdidos ${pct(s.lostRate)})` : '');
  const linhas = [x.basis?.description || '', ...(x.report?.warnings || []).map((w) => `Aviso: ${w}`), '', 'COMPETÊNCIAS'];
  for (const c of x.competences) {
    linhas.push(`• ${c.name} [${c.code}], peso ${c.weight}${est(c.stats)}`, `  ${c.description}`);
    for (const k of ['1', '2', '3', '4', '5']) linhas.push(`  ${k}: ${c.anchors?.[k] || ''}`);
    for (const e of c.evidence || []) linhas.push(`  “${e.excerpt}” (${e.case})`);
  }
  if (!x.competences.length) linhas.push('Nenhuma.');
  linhas.push('', 'DIVERGÊNCIAS (o manual pede e não aparece nos que fecharam)', ...(x.divergences.length ? x.divergences.map((d) => `• ${d.name}: ${d.reason}`) : ['Nenhuma.']));
  linhas.push('', 'CANDIDATAS NOVAS (aparece nos que fecharam e o manual não cita)', ...(x.newCandidates.length ? x.newCandidates.map((d) => `• ${d.name}: ${d.reason}`) : ['Nenhuma.']));
  const nm = x.report?.notMeasured || [];
  if (nm.length) linhas.push('', 'NÃO MEDIDAS', ...nm.map((d) => `• ${d.name}: ${d.reason}`));
  const d = x.diff || {};
  if (d.from) {
    linhas.push('', `O QUE MUDOU EM RELAÇÃO À VERSÃO ${d.from}`,
      `Entraram: ${d.entered?.length ? d.entered.join(', ') : 'nenhuma'}`, `Saíram: ${d.left?.length ? d.left.join(', ') : 'nenhuma'}`,
      `Pesos: ${d.weights?.length ? d.weights.map((w) => `${w.code} ${w.from} → ${w.to}`).join('; ') : 'iguais'}`,
      `Âncoras mudaram: ${d.anchorsChanged?.length ? d.anchorsChanged.join(', ') : 'nenhuma'}`);
  }
  return linhas.join('\n');
}
// Relê a Central (o mapa ganha as versões e personas novas) e reabre a gaveta do Agente RH.
async function atualizarRh() {
  try { await carregar(); } catch { /* o mapa fica como estava */ }
  if (E.gaveta === 'rh') gavetaAgenteRh();
}
// Abre uma versão inteira da persona (da gaveta do Agente RH ou de uma ponta do mapa).
async function abrirVersaoPersona(numero) {
  let full = null;
  try { full = await api('GET', `/rh/persona/versions/${numero}`); } catch (e) { recado(e.message, true); return; }
  $('texto-titulo').textContent = `Persona · versão ${full.number}${full.active ? ' (vigente)' : ''}`;
  $('texto-sub').textContent = full.error || `Pedida por ${full.createdBy}. Manual versão ${full.manualVersion ?? '—'}.${full.activatedBy ? ` Vigente por decisão de ${full.activatedBy}.` : ''}`;
  $('texto-corpo').textContent = textoPersona(full); $('dlg-texto').showModal();
}
function secaoPersonaRh(pv, jobs) {
  if (!pv || !jobs) return secao('Persona por competências', el('p', { className: 'erro', textContent: 'As versões da persona não puderam ser lidas agora.' }));
  const reabrir = () => atualizarRh();
  const recalcular = botao('Recalcular a persona', 'cerebro', 'btn mini');
  recalcular.hidden = jobs.build.running;
  recalcular.title = 'Lê o manual de comportamento e os atendimentos dos últimos 30 dias que fecharam e que se perderam. Gasta saldo da IA (cerca de 15 chamadas).';
  recalcular.onclick = async () => {
    if (!(await confirmar({ titulo: 'Recalcular a persona?', texto: 'A IA tira as competências do manual de comportamento e marca o que a atendente fez em até 30 atendimentos que fecharam e 30 que se perderam (últimos 30 dias, anônimos, sem dizer à IA qual fechou). A conta de fechou x perdeu é feita pela Central, sem IA. Nasce uma versão nova, NÃO vigente. Leva alguns minutos e gasta saldo da IA.', botao: 'Recalcular' }))) return;
    if (await agir(recalcular, () => api('POST', '/rh/persona/build', {}), (r) => `Versão ${r.number} em construção. Acompanhe nesta gaveta.`)) reabrir();
  };
  const linhas = pv.versions.map((x) => {
    const [classe, nome] = x.active ? ['active', 'Vigente'] : PERSONA_VERSAO[x.status] || ['pending', x.status];
    const l = el('div', { title: x.error || 'Abrir a versão' }, el('i', { className: 'ponto', style: `--c:${MAPA_CORES.agente}` }),
      el('span', { className: 'nome', textContent: `Versão ${x.number} · ${x.origin === 'recalibration' ? `recalibrada da ${x.previous}` : `${x.from} a ${x.to}`} · ${plural(x.competences, 'competência', 'competências')}` }),
      selo(`${classe} liso`, nome));
    l.style.cursor = 'pointer';
    l.onclick = () => abrirVersaoPersona(x.number);
    if (x.status === 'ready' && !x.active && x.competences > 0) {
      const valer = botao('Tornar vigente', 'mira', 'btn mini');
      valer.onclick = async (ev) => {
        ev.stopPropagation();
        if (!(await confirmar({ titulo: `Tornar vigente a versão ${x.number}?`, texto: 'As próximas notas das candidatas usam esta versão quando a Central de RH não disser qual usar. As notas já dadas continuam apontando a versão que as produziu.', botao: 'Tornar vigente' }))) return;
        if (await agir(valer, () => api('POST', `/rh/persona/versions/${x.number}/activate`), `Versão ${x.number} vigente.`)) reabrir();
      };
      l.append(valer);
    }
    return l;
  });
  return secao(`Persona por competências (${mil(pv.versions.length)} ${pv.versions.length === 1 ? 'versão' : 'versões'})`,
    el('p', { className: 'frase', textContent: 'A régua das candidatas: competências do manual de comportamento que aparecem mais nos atendimentos que fecharam, com peso, âncoras de 1 a 5 e trechos anônimos. Cada recálculo vira uma versão nova; uma pessoa decide qual vale.' }),
    jobs.build.running || jobs.build.error ? el('p', { className: jobs.build.error ? 'erro' : 'nota', textContent: jobs.build.error ? `O último recálculo falhou: ${jobs.build.error}` : jobs.build.progress }) : null,
    linhas.length ? el('div', { className: 'lista-simples' }, ...linhas) : el('p', { className: 'nota', textContent: 'Nenhuma versão ainda.' }),
    el('div', { className: 'botoes' }, recalcular),
    el('p', { className: 'nota', textContent: '"Fechou" = cartão do cliente no CRM em Ganho, Aguardando Digitação, Digitação, Pen. Assinatura ou Cip. Perdido = Perdido.' }));
}

// ------------------------------------------------- cofre da Central de RH
// A chave fixa do Erick só pede token; cada token vale uma requisição e vence em 2 minutos. Tudo fica registrado.
const TOKEN_ESTADO = { used: ['active', 'Usado'], waiting: ['pending', 'Aguardando uso'], expired: ['disabled', 'Venceu sem uso'] };
function secaoCofre(v) {
  if (!v) return secao('Cofre de tokens', el('p', { className: 'erro', textContent: 'O cofre não pôde ser lido agora.' }));
  const reabrir = () => gavetaAgenteRh();
  const exige = el('input', { type: 'checkbox', checked: v.requireToken });
  const ips = el('input', { className: 'campo', value: v.allowedIps.join(', '), placeholder: 'Ex.: 192.168.0.249', 'aria-label': 'IPs liberados para a Central de RH' });
  const salvar = botao('Salvar o cofre', 'salvar', 'btn mini');
  salvar.onclick = async () => { if (await agir(salvar, () => api('PUT', '/rh/vault', { requireToken: exige.checked, allowedIps: ips.value }), 'Cofre salvo.')) reabrir(); };
  const nova = botao('Criar chave', 'mais', 'btn mini');
  nova.onclick = async () => {
    const nome = prompt('Nome da chave (ex.: Central de RH do Erick):', 'Central de RH');
    if (!nome) return;
    const r = await agir(nova, () => api('POST', '/rh/keys', { name: nome }));
    if (!r) return;
    $('texto-titulo').textContent = `Chave "${r.info.name}"`;
    $('texto-sub').textContent = 'Copie agora e entregue ao Erick por um canal seguro (nunca no Trello). Ela não aparece de novo.';
    $('texto-corpo').textContent = r.key; $('dlg-texto').showModal(); reabrir();
  };
  const chaves = v.keys.map((k) => {
    const revogar = botao('Revogar', 'lixo', 'btn mini'); revogar.hidden = !k.active;
    revogar.onclick = async () => { if (confirm(`Revogar a chave "${k.name}"? A Central de RH para de conseguir tokens com ela.`) && await agir(revogar, () => api('DELETE', `/rh/keys/${k.id}`), 'Chave revogada.')) reabrir(); };
    return el('div', {}, el('i', { className: 'ponto', style: `--c:${MAPA_CORES.agente}` }),
      el('span', { className: 'nome', textContent: `${k.name} · ${k.prefix}… · ${k.lastUsedAt ? `último uso ${quando(k.lastUsedAt)}` : 'nunca usada'}` }),
      selo(`${k.active ? 'active' : 'disabled'} liso`, k.active ? 'Ativa' : 'Revogada'), revogar);
  });
  const tokens = v.tokens.slice(0, 30).map((t) => {
    const [classe, nome] = TOKEN_ESTADO[t.state] || ['pending', t.state];
    return el('div', { title: `Emitido para ${t.issuedIp || '?'}${t.usedIp ? `, usado por ${t.usedIp}` : ''}` }, el('i', { className: 'ponto', style: `--c:${MAPA_CORES.agente}` }),
      el('span', { className: 'nome', textContent: `${quando(t.issuedAt)} · ${t.key}${t.route ? ` · ${t.route}` : ''}` }), selo(`${classe} liso`, nome));
  });
  return secao('Cofre de tokens',
    el('p', { className: 'frase', textContent: `A Central de RH guarda uma chave fixa que serve só para pedir token. Cada requisição usa um token novo, que vale uma vez e vence em ${Math.round(v.lifetimeSeconds / 60)} minutos.` }),
    el('label', {}, exige, ' Exigir token em toda requisição (a chave sozinha deixa de abrir as rotas)'),
    el('p', { className: 'nota', textContent: 'IPs liberados (separados por vírgula; vazio libera qualquer IP):' }), ips,
    el('div', { className: 'botoes' }, salvar, nova),
    chaves.length ? el('div', { className: 'lista-simples' }, ...chaves) : el('p', { className: 'nota', textContent: 'Nenhuma chave criada ainda.' }),
    el('p', { className: 'nota', textContent: `${plural(v.issuedToday, 'token emitido', 'tokens emitidos')} nas últimas 24 horas. Os registros ficam 90 dias.` }),
    tokens.length ? el('div', { className: 'lista-simples' }, ...tokens) : el('p', { className: 'nota', textContent: 'Nenhum token emitido ainda.' }));
}

// ------------------------------------------------- atendente ideal
// A IA soma o que cada atendente faz de melhor num perfil só. Nasce e se atualiza sozinha (junto da análise diária); o botão refaz na hora.
async function gavetaIdeal() {
  const chave = 'a:ideal', titulo = 'Atendente ideal';
  gaveta(chave, topoGaveta(selo('attendant', 'Referência da equipe')), el('h2', { textContent: titulo }), el('p', { className: 'nota', textContent: 'Carregando…' }));
  let r;
  try { r = await api('GET', '/neural/ideal'); } catch (e) { if (E.gaveta === chave) gaveta(chave, topoGaveta(), el('h2', { textContent: titulo }), el('p', { className: 'erro', textContent: e.message })); return; }
  if (E.gaveta !== chave) return;
  const p = r.profile, nomes = (lista) => (lista && lista.length ? lista.join(', ') : '—');
  const montar = botao(p ? 'Atualizar agora' : 'Montar agora', 'raio', 'btn mini');
  montar.disabled = !r.canGenerate || !E.d.settings.hasKey;
  montar.onclick = () => montarIdeal(montar);
  const aviso = !E.d.settings.hasKey ? 'Sem a chave da IA não há como montar o perfil.'
    : !r.canGenerate ? `É preciso ter o perfil de pelo menos ${r.minProfiles} atendentes. Hoje há ${r.profiles.length}: analise as conversas das outras primeiro.`
      : p && r.news ? `${plural(r.news, 'perfil novo ou atualizado', 'perfis novos ou atualizados')} desde a última montagem. A IA refaz sozinha em até um dia; o botão refaz agora.` : null;

  gaveta(chave,
    topoGaveta(selo('attendant', 'Referência da equipe'), selo(p ? 'active' : 'pending', p ? 'Montado' : 'Ainda não montado')),
    el('h2', { textContent: titulo }),
    el('p', { className: 'frase', textContent: 'A atendente criada pela IA com a soma dos pontos fortes de todas as atendentes. Entram só os pontos fortes; as dificuldades de cada uma ficam de fora. Ela ainda não atende clientes.' }),
    el('dl', { className: 'dados' },
      dado('Atendentes com perfil', mil(r.profiles.length)), dado('Montado em', p ? quando(r.generatedAt) : 'Ainda não'),
      p ? dado('Montado por', r.by) : null, p ? dado('Perfis usados', mil(r.sources.length)) : null),
    el('div', { className: 'botoes' }, montar),
    aviso ? el('p', { className: 'aviso', textContent: aviso }) : null,
    p ? null : vazio('Perfil ainda não montado', r.canGenerate ? `A IA cria sozinha em alguns minutos, com os perfis de: ${nomes(r.profiles)}. O botão cria agora.` : 'Ela nasce quando pelo menos duas atendentes tiverem perfil.'),
    p ? secao('Retrato', el('p', { className: 'frase', textContent: p.resumo })) : null,
    p && p.atendimento ? secao('Como ela atende, do começo ao fim', el('p', { className: 'frase', textContent: p.atendimento })) : null,
    p && p.qualidades && p.qualidades.length ? secao('Pontos fortes somados', ...p.qualidades.flatMap((q) => [
      el('h4', { textContent: q.titulo }),
      el('p', { className: 'frase', textContent: q.descricao }),
      q.atendentes && q.atendentes.length ? el('div', { className: 'marcas' }, ...q.atendentes.map((n) => el('span', { textContent: n }))) : null,
    ])) : null,
    p && p.destaques && p.destaques.length ? secao('O que vem de cada atendente', el('ul', { className: 'pontos' }, ...p.destaques.map((x) => el('li', {}, el('b', { textContent: `${x.atendente}: ` }), x.ponto_forte)))) : null,
    p ? el('p', { className: 'nota', textContent: `Montado pela IA a partir dos perfis de ${nomes(r.sources)}. Atualizado sozinho quando o perfil de alguma atendente muda. Ainda não é usada no atendimento. Esta leitura ficou registrada na auditoria.` }) : null);
}

// Uma persona de cliente da Central de RH: só leitura (aprovar e rejeitar é lá).
const PERSONA_CAMPOS = { ageRange: 'Faixa etária', benefitType: 'Benefício', marginSituation: 'Margem', product: 'Produto', temperament: 'Temperamento', typicalObjection: 'Objeção típica', difficulty: 'Dificuldade' };
async function gavetaPersona(id) {
  const chave = `p:${id}`, titulo = 'Persona de cliente';
  gaveta(chave, topoGaveta(selo('attendant', 'Agente RH')), el('h2', { textContent: titulo }), el('p', { className: 'nota', textContent: 'Carregando…' }));
  let r;
  try { r = await api('GET', '/rh/personas'); } catch (e) { if (E.gaveta === chave) gaveta(chave, topoGaveta(), el('h2', { textContent: titulo }), el('p', { className: 'erro', textContent: e.message })); return; }
  if (E.gaveta !== chave) return;
  const p = r.personas.find((x) => x.id === id);
  if (!p) { gaveta(chave, topoGaveta(), el('h2', { textContent: titulo }), vazio('Persona não encontrada', 'Ela pode ter sido trocada pela Central de RH. Atualize a página.')); return; }
  const perfil = Object.entries(p.profile || {}).filter(([, v]) => v !== null && v !== '' && typeof v !== 'object');
  gaveta(chave,
    topoGaveta(selo('attendant', 'Agente RH'), selo(PERSONA_ESTADO[p.status] || 'pending', PERSONA_SITUACAO[p.status] || p.status)),
    el('h2', { textContent: `${titulo} ${p.code}` }),
    p.scenario ? el('p', { className: 'frase', textContent: p.scenario }) : null,
    el('dl', { className: 'dados' },
      p.temperament ? dado('Temperamento', p.temperament) : null,
      p.difficulty ? dado('Dificuldade', `${p.difficulty} de 3`) : null,
      dado('Situação', PERSONA_SITUACAO[p.status] || p.status),
      p.decidedBy ? dado(p.status === 'rejected' ? 'Rejeitada por' : 'Aprovada por', p.decidedBy) : null,
      p.decidedAt ? dado('Decidida em', quando(p.decidedAt)) : null,
      dado('Enviada por', p.updatedBy || 'Central de RH'), dado('Atualizada em', quando(p.updatedAt))),
    p.reason ? el('p', { className: 'aviso', textContent: `Motivo: ${p.reason}` }) : null,
    p.typicalObjection ? secao('Objeção típica', el('p', { className: 'frase', textContent: p.typicalObjection })) : null,
    p.text ? secao('Descrição', el('p', { className: 'frase', textContent: p.text })) : null,
    perfil.length ? secao('Perfil', el('dl', { className: 'dados' }, ...perfil.map(([k, v]) => dado(PERSONA_CAMPOS[k] || k, String(v))))) : null,
    el('p', { className: 'nota', textContent: 'Persona sintética: não é um cliente real. Gerada, aprovada ou rejeitada na Central de RH, que manda para cá; aqui é só leitura. A assistente das atendentes, a análise e o cliente simulado não leem as personas guardadas.' }));
}

async function montarIdeal(alvo) {
  recado('Juntando os pontos fortes de todas as atendentes… pode levar até um minuto.');
  const r = await agir(alvo, () => api('POST', '/neural/ideal/generate'), (x) => `Perfil da atendente ideal montado com os perfis de ${plural(x.sources.length, 'atendente', 'atendentes')}.`);
  if (r && E.gaveta === 'a:ideal') gavetaIdeal();
}

async function buscarSugestoes() {
  if (!E.sugestoes) E.sugestoes = await api('GET', '/neural/suggestions');
  return E.sugestoes;
}
async function gavetaSugestao(id) {
  const chave = `s:${id}`;
  gaveta(chave, topoGaveta(selo('suggestion', 'Sugestão')), el('p', { className: 'nota', textContent: 'Carregando…' }));
  let s;
  try { s = (await buscarSugestoes()).find((x) => x.id === id); } catch (e) { gaveta(chave, topoGaveta(), el('p', { className: 'erro', textContent: e.message })); return; }
  if (E.gaveta !== chave) return;
  if (!s) { fecharGaveta(); return; }
  gaveta(chave, topoGaveta(selo('suggestion', SUGESTOES[s.kind] || 'Sugestão'), selo(`${s.status} liso`, SITUACAO[s.status])), ...corpoSugestao(s, true));
}

// ============================================================== formulário
function contar(campo, alvo, limite) { const n = campo.value.length; alvo.textContent = `${mil(n)} de ${mil(limite)} caracteres`; alvo.classList.toggle('erro', n > limite); }
$('item-texto').oninput = () => contar($('item-texto'), $('item-conta'), E.d.limits.item);

function opcoesDeLista() {
  const bancos = [...new Set(E.d.items.map((i) => i.bank).filter(Boolean))].sort((a, b) => a.localeCompare(b, 'pt-BR'));
  const categorias = [...new Set([...CATEGORIAS, ...E.d.items.map((i) => i.category).filter(Boolean)])];
  $('lista-bancos').replaceChildren(...bancos.map((b) => el('option', { value: b })));
  $('lista-categorias').replaceChildren(...categorias.map((c) => el('option', { value: c })));
}

// completo = resposta de GET /neural/items/{id} (edição); nulo = novo do tipo indicado.
function abrirFormulario(completo, tipo = 'script') {
  E.itemAberto = completo;
  const i = completo ? completo.item : null, documento = i && i.kind === 'document';
  opcoesDeLista();
  $('item-titulo-dlg').textContent = i ? `Editar ${TIPOS[i.kind].um.toLowerCase()}` : `Novo ${TIPOS[tipo].um.toLowerCase()}`;
  $('item-explica').textContent = documento
    ? 'O texto abaixo foi extraído do arquivo. Você pode corrigir o que saiu errado; a IA lê exatamente o que está aqui.'
    : 'Depois de salvo e ativo, a IA passa a usar este conteúdo na pergunta seguinte.';
  $('item-tipo-caixa').hidden = Boolean(documento);
  $('item-tipo').value = i && !documento ? i.kind : tipo;
  $('item-status').value = i && !i.enabled ? '0' : '1';
  $('item-nome').value = i ? i.title : ''; $('item-descricao').value = i ? i.description : '';
  $('item-banco').value = i ? i.bank : ''; $('item-categoria').value = i ? i.category : ''; $('item-chaves').value = i ? i.keywords : '';
  $('item-uf').value = i ? (i.uf || '') : ''; pintarConvenio(i ? i.details : null);
  $('item-texto').value = completo ? completo.content : ''; $('item-instrucoes').value = completo ? completo.aiInstructions : ''; $('item-obs').value = completo ? completo.notes : '';
  $('item-erro').hidden = true;
  contar($('item-texto'), $('item-conta'), E.d.limits.item);
  $('dlg-item').showModal();
  $('item-nome').focus();
}

const exigir = (condicao, mensagem) => { if (!condicao) throw new Error(mensagem); };
function aoEnviar(idDialogo, idErro, enviar) {
  const dlg = $(idDialogo), form = dlg.querySelector('form');
  form.addEventListener('submit', async (e) => {
    e.preventDefault();
    const erro = $(idErro), ok = form.querySelector('[type="submit"]');
    erro.hidden = true; ok.disabled = true;
    try { const mensagem = await enviar(); dlg.close(); if (mensagem) recado(mensagem); }
    catch (falha) { erro.textContent = falha.message; erro.hidden = false; }
    finally { ok.disabled = false; }
  });
}
for (const b of document.querySelectorAll('[data-fechar]')) b.onclick = () => b.closest('dialog').close();

// ------------------------------------------------- manual de comunicação
// Um texto só, gravado na mesma chave das "orientações gerais" da Central do TI → Assistente.
function gavetaManual() {
  const texto = E.d.settings.manual || '', limite = E.d.limits.manual;
  const editar = botao(texto ? 'Editar o manual' : 'Escrever o manual', 'editar', 'btn mini'); editar.onclick = abrirManual;
  const abrir = botao('Abrir o texto', 'abrir'); abrir.disabled = !texto;
  abrir.onclick = () => { $('texto-titulo').textContent = 'Manual de comunicação'; $('texto-sub').textContent = `${mil(texto.length)} caracteres. A IA lê este texto em toda resposta.`; $('texto-corpo').textContent = texto; $('dlg-texto').showModal(); };
  gaveta('m:manual',
    topoGaveta(selo('manual liso', 'Manual'), selo(texto ? 'active' : 'disabled', texto ? 'Em uso' : 'Não escrito')),
    el('h2', { textContent: 'Comportamento e comunicação com o cliente' }),
    el('p', { className: 'frase', textContent: 'Como a IA escreve para o cliente: lê a pessoa pela conversa, ajusta a explicação à necessidade dela e preserva o jeito da atendente. Não ensina o que a Pontual faz; isso vem da base. Vale no chat das atendentes e na cobertura de ausência.' }),
    el('dl', { className: 'dados' },
      dado('Tamanho', texto ? `${mil(texto.length)} de ${mil(limite)} caracteres` : 'Nenhum texto'),
      dado('Quando a IA lê', 'Em toda resposta, junto das regras fixas')),
    el('div', { className: 'botoes' }, editar, abrir),
    texto
      ? secao('Começo do texto', el('p', { className: 'frase', textContent: texto.length > 600 ? `${texto.slice(0, 600)}…` : texto }))
      : el('p', { className: 'nota', textContent: 'Sem manual, a IA segue só as regras fixas e trata todo cliente do mesmo jeito.' }));
}

// Exemplos reais: a busca de teste mostra o que a IA receberia para uma mensagem de cliente.
function gavetaExemplos() {
  const x = E.d.examples || { total: 0, ready: 0, good: 0, removed: 0, attendants: [], semantic: false, problem: '' };
  const campo = el('textarea', { className: 'campo', rows: 3, placeholder: 'Cole uma mensagem de cliente, por exemplo: quando cai o dinheiro na minha conta?' });
  const quem = el('select', { className: 'campo' }, el('option', { value: '', textContent: 'Responder como: qualquer atendente' }),
    ...(x.attendants || []).map((a) => el('option', { value: a.name, textContent: `Responder como: ${a.name} (${mil(a.count)})` })));
  const lista = el('div', { className: 'exemplos-lista' });
  const buscar = botao('Procurar parecidos', 'lupa', 'btn mini');
  const procurar = async () => {
    const q = campo.value.trim();
    if (!q) { campo.focus(); return; }
    buscar.disabled = true;
    try {
      const r = await api('GET', `/neural/examples/search?q=${encodeURIComponent(q)}&attendant=${encodeURIComponent(quem.value)}`);
      lista.replaceChildren(...(r.hits.length ? r.hits.map((h) => cartaoExemplo(h, r.minimum, procurar)) : [el('p', { className: 'nota', textContent: 'Nenhum exemplo parecido ainda.' })]));
    } catch (e) { recado(e.message, true); } finally { buscar.disabled = false; }
  };
  buscar.onclick = procurar;
  campo.onkeydown = (e) => { if (e.key === 'Enter' && (e.ctrlKey || e.metaKey)) procurar(); };
  gaveta('m:exemplos',
    topoGaveta(selo('manual liso', 'Manual'), selo(x.total ? 'active' : 'pending', x.total ? 'Em uso' : 'Colhendo')),
    el('h2', { textContent: 'Exemplos reais de comunicação' }),
    el('p', { className: 'frase', textContent: 'A cada 30 minutos a Central lê as conversas do CRM e guarda cada par "o que o cliente escreveu → o que a atendente respondeu", como foi enviado (sem anonimização). Quando a IA escreve a um cliente (CRM, clientes perdidos, cobertura de ausência e resposta pronta no chat com o WhatsApp aberto), ela recebe os 4 pares de sentido mais parecido, de preferência da mesma atendente, para calibrar a forma. A análise diária marca os bons e tira os ruins; você também pode.' }),
    el('dl', { className: 'dados' },
      dado('Exemplos', mil(x.total)),
      dado('Prontos para a busca', `${mil(x.ready)} de ${mil(x.total)}`),
      dado('Marcados como bons', mil(x.good)),
      dado('Tirados', mil(x.removed)),
      dado('Busca', x.semantic ? 'Por sentido, com um modelo que roda na própria Central (não gasta saldo da IA)' : (x.problem || 'Por palavras'))),
    secao('Testar a busca', campo, quem, el('div', { className: 'botoes' }, buscar), lista));
}

function cartaoExemplo(h, minimo, depois) {
  const pct = `${Math.round(h.similarity * 1000) / 10}% parecido`;
  const fora = h.similarity < minimo;
  const avaliar = (rating) => async () => {
    try { await api('PUT', `/neural/examples/${h.id}`, { rating }); E.d = await api('GET', '/neural'); recado(rating === -1 ? 'Exemplo tirado: a IA não recebe mais.' : rating === 1 ? 'Marcado como bom: passa na frente nas buscas.' : 'Exemplo voltou ao normal.'); depois(); }
    catch (e) { recado(e.message, true); }
  };
  const bom = botao(h.rating === 1 ? 'Desmarcar bom' : 'Bom exemplo', 'aprender'); bom.onclick = avaliar(h.rating === 1 ? 0 : 1);
  const tirar = botao(h.rating === -1 ? 'Devolver' : 'Tirar', h.rating === -1 ? 'voltar' : 'lixo'); tirar.onclick = avaliar(h.rating === -1 ? 0 : -1);
  const dia = h.at ? new Date(h.at).toLocaleDateString('pt-BR') : '';
  const marcas = [pct, h.attendant || 'equipe', h.sameAttendant ? 'mesma atendente' : '', h.won ? 'fechou' : '', dia, h.rating === 1 ? 'bom' : h.rating === -1 ? 'tirado' : ''].filter(Boolean).join(' · ');
  return el('article', { className: `exemplo-real${fora ? ' fora' : ''}` },
    el('div', { className: 'exemplo-topo', textContent: marcas }),
    fora ? el('p', { className: 'nota', textContent: 'Abaixo do mínimo de semelhança: este não iria para a IA.' }) : null,
    h.context ? el('div', { className: 'citacao', textContent: h.context }) : null,
    el('div', { className: 'citacao' }, el('b', { textContent: `Cliente${h.contact ? ` · ${h.contact}` : ''}` }), h.client),
    el('div', { className: 'citacao atendente' }, el('b', { textContent: 'Resposta da atendente' }), h.reply),
    h.note ? el('p', { className: 'nota', textContent: `${h.note}${h.ratedBy && !h.note.includes(h.ratedBy) ? ` (${h.ratedBy})` : ''}` }) : null,
    el('div', { className: 'botoes' }, bom, tirar));
}

function abrirManual() {
  const campo = $('manual-texto'), limite = E.d.limits.manual;
  campo.value = E.d.settings.manual || '';
  $('manual-erro').hidden = true;
  const contar = () => { $('manual-conta').textContent = `${mil(campo.value.length)} de ${mil(limite)} caracteres.`; };
  campo.oninput = contar; contar();
  $('dlg-manual').showModal();
}

aoEnviar('dlg-manual', 'manual-erro', async () => {
  const texto = $('manual-texto').value.trim();
  exigir(texto.length <= E.d.limits.manual, `O manual aceita no máximo ${mil(E.d.limits.manual)} caracteres.`);
  await api('PUT', '/neural/settings', { manual: texto });
  await carregar();
  if (E.gaveta === 'm:manual') gavetaManual();
  return texto ? 'Manual salvo. A IA já usa na próxima resposta.' : 'Manual apagado. A IA volta a seguir só as regras fixas.';
});

aoEnviar('dlg-item', 'item-erro', async () => {
  const aberto = E.itemAberto, i = aberto ? aberto.item : null;
  const corpo = {
    title: $('item-nome').value.trim(), description: $('item-descricao').value.trim(), bank: $('item-banco').value.trim(), category: $('item-categoria').value.trim(),
    keywords: $('item-chaves').value.trim(), content: $('item-texto').value.trim(), aiInstructions: $('item-instrucoes').value.trim(), notes: $('item-obs').value.trim(),
    enabled: $('item-status').value === '1', uf: $('item-uf').value.trim().toUpperCase(), details: lerConvenio(),
  };
  if (!i || i.kind !== 'document') corpo.kind = $('item-tipo').value;
  exigir(corpo.title, 'Informe o nome.');
  const semTexto = !corpo.content;
  exigir(!semTexto || (i && i.kind === 'document'), 'Escreva o texto: é ele que a IA lê.');
  exigir(corpo.content.length <= E.d.limits.item, `O texto passou do limite de ${mil(E.d.limits.item)} caracteres. Divida em partes.`);
  if (semTexto) corpo.enabled = false;
  const salvo = i ? await api('PUT', `/neural/items/${i.id}`, corpo) : await api('POST', '/neural/items', corpo);
  await carregar();
  if (E.vista === 'mapa') verNoMapa(salvo.id); else if (E.gaveta === salvo.id) gavetaItem(salvo.id);
  return `"${salvo.title}" foi salvo${salvo.enabled ? ' e a IA já responde com ele' : ' (desativado: a IA não usa)'}.`;
});

function confirmar({ titulo, texto: mensagem, botao: rotulo }) {
  return new Promise((resolver) => {
    const dlg = $('dlg-confirmar'), form = dlg.querySelector('form');
    $('conf-titulo').textContent = titulo; $('conf-texto').textContent = mensagem; $('conf-ok').textContent = rotulo;
    let sim = false;
    form.onsubmit = (e) => { e.preventDefault(); sim = true; dlg.close(); };
    dlg.onclose = () => resolver(sim);
    dlg.showModal();
  });
}

// ---------------------------------------------------------------- vínculos
function abrirLigar(origem) {
  E.ligando = origem; E.ligarEscolha = null;
  $('ligar-titulo').textContent = `Vincular "${origem.title}"`;
  $('ligar-busca').value = ''; $('ligar-erro').hidden = true;
  pintarLigar();
  $('dlg-ligar').showModal();
  $('ligar-busca').focus();
}
function pintarLigar() {
  const q = semAcento($('ligar-busca').value), origem = E.ligando;
  const candidatos = E.d.items.filter((i) => i.id !== origem.id && (!q || semAcento(`${i.title} ${i.bank} ${i.category}`).includes(q))).slice(0, 60);
  $('ligar-lista').replaceChildren(...(candidatos.length ? candidatos.map((i) => {
    const b = el('button', { type: 'button', role: 'option', 'aria-selected': String(E.ligarEscolha === i.id) }, el('i', { className: 'ponto', style: `width:8px;height:8px;border-radius:50%;background:${TIPOS[i.kind].cor}` }), el('span', { textContent: i.title }));
    b.onclick = () => { E.ligarEscolha = i.id; pintarLigar(); };
    return b;
  }) : [el('p', { className: 'nota', textContent: 'Nenhum outro conhecimento com esse nome.' })]));
}
$('ligar-busca').oninput = pintarLigar;
aoEnviar('dlg-ligar', 'ligar-erro', async () => {
  exigir(E.ligarEscolha, 'Escolha o conhecimento a vincular.');
  const origem = E.ligando;
  await api('POST', '/neural/links', { from: origem.id, to: E.ligarEscolha });
  await carregar();
  if (E.gaveta === origem.id) gavetaItem(origem.id);
  return 'Conhecimentos vinculados. A ligação aparece tracejada no mapa.';
});

// -------------------------------------------------------------- documentos
function escolherArquivo(substituirId) { E.substituir = substituirId; $('arquivo').multiple = !substituirId; $('arquivo').value = ''; $('arquivo').click(); }
$('arquivo').onchange = () => { const arquivos = [...$('arquivo').files]; if (arquivos.length) enviarArquivos(arquivos, E.substituir); };

function enviarUm(arquivo, substituirId, progresso) {
  return new Promise((resolver, rejeitar) => {
    const x = new XMLHttpRequest();
    x.open('POST', `/api/v1/neural/documents${substituirId ? `?replace=${encodeURIComponent(substituirId)}` : ''}`);
    x.setRequestHeader('X-Pontual', '1'); x.setRequestHeader('X-File-Name', encodeURIComponent(arquivo.name)); x.setRequestHeader('Content-Type', 'application/octet-stream');
    x.upload.onprogress = (e) => { if (e.lengthComputable) progresso(e.loaded / e.total); };
    x.onerror = () => rejeitar(new Error('A conexão com o servidor caiu durante o envio.'));
    x.onload = () => {
      let dados = null; try { dados = JSON.parse(x.responseText); } catch { dados = null; }
      if (x.status >= 200 && x.status < 300 && dados) resolver(dados);
      else rejeitar(new Error((dados && dados.error) || (x.status === 413 ? 'O arquivo é grande demais.' : `O servidor respondeu com o erro ${x.status}.`)));
    };
    x.send(arquivo);
  });
}

async function enviarArquivos(arquivos, substituirId) {
  const limites = E.d.limits, enviados = [];
  for (const arquivo of arquivos) {
    const envio = { nome: arquivo.name, p: 0, estado: 'enviando', nota: 'Enviando…' };
    E.envios.unshift(envio); pintarEnvios();
    const extensao = arquivo.name.slice(arquivo.name.lastIndexOf('.')).toLowerCase();
    try {
      exigir(limites.extensions.includes(extensao), 'Formato não aceito. Envie PDF, DOCX, TXT, XLSX ou CSV.');
      exigir(arquivo.size > 0, 'O arquivo está vazio.');
      exigir(arquivo.size <= limites.upload, `O arquivo tem ${tamanho(arquivo.size)}; o máximo é ${tamanho(limites.upload)}.`);
      const doc = await enviarUm(arquivo, substituirId, (p) => { envio.p = p; envio.nota = p >= 1 ? 'Lendo o texto…' : `${Math.round(p * 100)}%`; pintarEnvios(); });
      envio.p = 1; envio.estado = 'ok';
      envio.nota = doc.fileStatus === 'processed' ? `Texto extraído: ${mil(doc.chars)} caracteres` : 'Guardado sem texto (PDF escaneado)';
      enviados.push(doc);
    } catch (e) { envio.estado = 'falha'; envio.nota = e.message; }
    pintarEnvios();
  }
  E.envios = E.envios.slice(0, 8);
  if (!enviados.length) { if (E.vista !== 'documentos') recado(E.envios[0].nota, true); return; }
  await carregar();
  const escaneados = enviados.filter((d) => d.fileStatus === 'no_text').length;
  recado(substituirId ? `Arquivo de "${enviados[0].title}" atualizado.` : `${plural(enviados.length, 'documento enviado', 'documentos enviados')}${escaneados ? `; ${escaneados} sem texto (escaneado), guardado e desativado até o leitor de PDF ser conectado` : ''}. Complete o banco e a categoria para organizar o mapa.`, false);
  if (enviados.length === 1) {
    // Um documento só: abre o cadastro para completar descrição, banco e categoria.
    try { abrirFormulario(await api('GET', `/neural/items/${enviados[0].id}`)); } catch { /* o documento já está na lista */ }
  }
}
function pintarEnvios() {
  const alvo = $('envios');
  if (!alvo) return;
  alvo.replaceChildren(...E.envios.map((e) => el('div', { className: `envio ${e.estado}` }, el('span', { textContent: e.nome }), el('em', { textContent: e.nota }), e.estado === 'enviando' ? el('i', { style: `--p:${Math.round(e.p * 100)}%` }) : null)));
}

// ================================================================== listas
function filtrosDe(vista) {
  if (!E.listas[vista]) E.listas[vista] = { q: '', tipo: '', banco: '', categoria: '', estado: '', origem: '', ordem: 'atualizado' };
  return E.listas[vista];
}
function desenharLista(vista) {
  const f = filtrosDe(vista), alvo = $(`v-${vista}`), fixo = { roteiros: 'script', documentos: 'document' }[vista] || null;
  const universo = fixo ? itensDe(fixo) : E.d.items;
  const unicos = (campo) => [...new Set(universo.map((i) => i[campo]).filter(Boolean))].sort((a, b) => a.localeCompare(b, 'pt-BR'));
  const escolha = (chave, rotulo, opcoes) => {
    const s = el('select', { className: 'campo', 'aria-label': rotulo }, el('option', { value: '', textContent: rotulo }), ...opcoes.map(([v, r]) => el('option', { value: v, textContent: r, selected: f[chave] === v })));
    s.onchange = () => { f[chave] = s.value; pintarTabela(vista); };
    return s;
  };
  const busca = el('input', { className: 'campo cresce', type: 'search', placeholder: 'Filtrar por nome, banco, categoria ou palavra-chave', 'aria-label': 'Filtrar a lista', value: f.q });
  busca.oninput = () => { f.q = busca.value; pintarTabela(vista); };
  const ordem = el('select', { className: 'campo', 'aria-label': 'Ordenar' }, ...[['atualizado', 'Mais recentes'], ['nome', 'Nome'], ['tamanho', 'Maiores'], ['criado', 'Criação']].map(([v, r]) => el('option', { value: v, textContent: `Ordem: ${r}`, selected: f.ordem === v })));
  ordem.onchange = () => { f.ordem = ordem.value; pintarTabela(vista); };

  const acoes = [];
  if (vista !== 'documentos') { const b = botao('Novo roteiro', 'mais', 'btn'); b.onclick = () => abrirFormulario(null, 'script'); acoes.push(b); }
  if (vista === 'base') { const b = botao('Novo conhecimento', 'mais', 'btn claro'); b.onclick = () => abrirFormulario(null, 'knowledge'); acoes.push(b); }
  if (vista !== 'roteiros') { const b = botao('Enviar documento', 'enviar', vista === 'documentos' ? 'btn' : 'btn claro'); b.onclick = () => escolherArquivo(null); acoes.push(b); }

  const titulos = { roteiros: ['Roteiros cadastrados', 'Cada roteiro ativo é lido pela IA. Clique numa linha para ver os detalhes e os vínculos.'], documentos: ['Documentos da base', 'O texto extraído de cada arquivo é o que a IA lê. O arquivo original fica guardado.'], base: ['Explorador de conhecimento', 'Roteiros, documentos e conhecimentos operacionais, com todos os filtros.'] };
  const partes = [];
  if (vista === 'base' && E.d.suggestions.pending) {
    const ver = botao('Revisar', 'aprender'); ver.onclick = () => ir('aprendizado');
    partes.push(el('div', { className: 'cartao' }, el('div', { className: 'cartao-topo' }, el('div', {}, el('h2', { textContent: `${plural(E.d.suggestions.pending, 'conhecimento pendente', 'conhecimentos pendentes')} de aprovação` }), el('p', { textContent: 'Sugestões das atendentes e da análise das conversas. Só entram na base depois de aprovadas.' })), ver)));
  }
  const cartao = el('div', { className: 'cartao' },
    el('div', { className: 'cartao-topo' }, el('div', {}, el('h2', { textContent: titulos[vista][0] }), el('p', { textContent: titulos[vista][1] })), ...acoes));
  if (vista === 'documentos') {
    const solte = el('div', { className: 'solte', role: 'button', tabIndex: 0, 'aria-label': 'Enviar documentos: solte os arquivos aqui ou pressione Enter para escolher' },
      ic('enviar', 30), el('b', { textContent: 'Arraste os arquivos para cá' }), el('span', { textContent: `ou clique para escolher. PDF, DOCX, TXT, XLSX ou CSV, até ${tamanho(E.d.limits.upload)} cada.` }),
      el('span', { className: 'nota', textContent: 'PDF escaneado (imagem) fica guardado e desativado até o leitor de PDF escaneado ser conectado.' }));
    solte.onclick = () => escolherArquivo(null);
    solte.onkeydown = (e) => { if (e.key === 'Enter' || e.key === ' ') { e.preventDefault(); escolherArquivo(null); } };
    solte.ondragover = (e) => { e.preventDefault(); solte.classList.add('sobre'); };
    solte.ondragleave = () => solte.classList.remove('sobre');
    solte.ondrop = (e) => { e.preventDefault(); solte.classList.remove('sobre'); const arquivos = [...e.dataTransfer.files]; if (arquivos.length) enviarArquivos(arquivos, null); };
    cartao.append(solte, el('div', { className: 'envios', id: 'envios' }));
  }
  cartao.append(el('div', { className: 'ferramentas' }, busca,
    fixo ? null : escolha('tipo', 'Todos os tipos', ['script', 'document', 'knowledge', 'system'].map((t) => [t, TIPOS[t].varios])),
    escolha('banco', 'Todos os bancos', unicos('bank').map((b) => [b, b])),
    escolha('categoria', 'Todas as categorias', unicos('category').map((c) => [c, c])),
    escolha('estado', 'Todas as situações', [['active', 'Ativos'], ['disabled', 'Desativados'], ['pending', 'Aguardando leitor de PDF'], ['instrucoes', 'Com instruções para a IA']]),
    fixo ? null : escolha('origem', 'Todas as origens', Object.entries(ORIGENS)),
    ordem), el('div', { className: 'rolagem-x' }, el('table', { id: `tb-${vista}` })));
  partes.push(cartao);
  alvo.replaceChildren(...partes);
  pintarEnvios();
  pintarTabela(vista);
}

function pintarTabela(vista) {
  const f = filtrosDe(vista), fixo = { roteiros: 'script', documentos: 'document' }[vista] || null, q = semAcento(f.q);
  let lista = (fixo ? itensDe(fixo) : E.d.items).filter((i) =>
    (!f.tipo || i.kind === f.tipo) && (!f.banco || i.bank === f.banco) && (!f.categoria || i.category === f.categoria) && (!f.origem || i.source === f.origem)
    && (!f.estado || (f.estado === 'instrucoes' ? i.hasInstructions : estadoDe(i) === f.estado))
    && (!q || semAcento(`${i.title} ${i.description} ${i.bank} ${i.category} ${i.keywords} ${i.fileName}`).includes(q)));
  const ordens = { atualizado: (a, b) => new Date(b.updatedAt) - new Date(a.updatedAt), nome: (a, b) => a.title.localeCompare(b.title, 'pt-BR'), tamanho: (a, b) => b.chars - a.chars, criado: (a, b) => new Date(b.createdAt) - new Date(a.createdAt) };
  lista = lista.slice().sort(ordens[f.ordem]);

  const colunas = ['Nome', fixo ? null : 'Tipo', 'Banco', 'Categoria', 'Situação', 'Tamanho', 'Atualizado', ''].filter((c) => c !== null);
  const cab = el('thead', {}, el('tr', {}, ...colunas.map((c) => el('th', { scope: 'col', className: c === 'Tamanho' ? 'num' : '', textContent: c }))));
  const tabela = $(`tb-${vista}`);
  if (!lista.length) {
    const nenhum = !(fixo ? itensDe(fixo) : E.d.items).length;
    const frases = { roteiros: 'Use "Novo roteiro" para cadastrar o primeiro.', documentos: 'Arraste um PDF, DOCX, TXT ou planilha para a área acima.', base: 'Cadastre um roteiro ou envie um documento para começar.' };
    tabela.replaceChildren(cab, el('tbody', {}, el('tr', {}, el('td', { colSpan: colunas.length }, nenhum ? vazio('Nada cadastrado ainda', frases[vista]) : vazio('Nada com esses filtros', 'Limpe a busca ou troque os filtros.')))));
    return;
  }
  tabela.replaceChildren(cab, el('tbody', {}, ...lista.map((i) => {
    const estado = estadoDe(i);
    const chave = el('button', { type: 'button', className: 'interruptor', role: 'switch', 'aria-checked': String(i.enabled), 'aria-label': `${i.enabled ? 'Desativar' : 'Ativar'} ${i.title}`, disabled: !i.chars });
    chave.onclick = (e) => { e.stopPropagation(); agir(chave, () => api('PUT', `/neural/items/${i.id}`, { enabled: !i.enabled }), `${i.title}: ${i.enabled ? 'desativado' : 'ativado'}.`); };
    const mapa = iconeBotao('mira', `Ver ${i.title} no mapa`); mapa.onclick = (e) => { e.stopPropagation(); verNoMapa(i.id); };
    const editar = iconeBotao('editar', `Editar ${i.title}`); editar.onclick = async (e) => { e.stopPropagation(); try { abrirFormulario(await api('GET', `/neural/items/${i.id}`)); } catch (erro) { recado(erro.message, true); } };
    const excluir = iconeBotao('lixo', `Excluir ${i.title}`, 'perigo'); excluir.onclick = (e) => { e.stopPropagation(); excluirItem(i); };
    const linha = el('tr', { className: 'clicavel' },
      el('td', { className: 'nome' }, el('b', { textContent: i.title }), el('small', { textContent: i.description || (i.fileName ? i.fileName : '') })),
      fixo ? null : el('td', {}, selo(i.kind, TIPOS[i.kind].um)),
      el('td', { textContent: i.bank || '—' }), el('td', { textContent: i.category || '—' }),
      el('td', {}, el('div', { style: 'display:flex;align-items:center;gap:10px' }, chave, selo(`${estado} liso`, ESTADOS[estado]))),
      el('td', { className: 'num', textContent: mil(i.chars) }),
      el('td', { textContent: quando(i.updatedAt), title: i.updatedBy ? `por ${i.updatedBy}` : '' }),
      el('td', { className: 'acoes-linha' }, mapa, editar, excluir));
    linha.onclick = () => { gavetaItem(i.id); };
    return linha;
  })));
}

// ============================================================= aprendizado
function corpoSugestao(s, naGaveta) {
  const origem = s.source === 'attendant' ? `Enviada por ${s.attendant || 'uma atendente'} pelo chat`
    : s.source === 'import' ? `Tirada do histórico de conversas com clientes${s.attendant ? ` (${s.attendant})` : ''}`
    : `Encontrada pela IA nas conversas${s.attendant ? ` de ${s.attendant}` : ''}`;
  const partes = [
    el('h3', { textContent: s.title, style: naGaveta ? 'font:600 19px Sora,Inter,sans-serif;letter-spacing:0;text-transform:none;color:var(--texto)' : null }),
    el('p', { className: 'nota', textContent: `${origem} · ${quando(s.updatedAt)}${s.occurrences > 1 ? ` · apareceu ${mil(s.occurrences)} vezes` : ''}${s.bank ? ` · ${s.bank}` : ''}` }),
    s.detail ? el('p', { textContent: s.detail }) : null,
    s.question ? el('div', { className: 'citacao' }, el('b', { textContent: 'Pergunta' }), s.question) : null,
    s.answer ? el('div', { className: 'citacao' }, el('b', { textContent: 'Resposta que a assistente deu' }), s.answer) : null,
    s.proposedContent ? el('div', { className: 'citacao' }, el('b', { textContent: 'Texto sugerido' }), s.proposedContent) : null,
  ];
  const botoes = el('div', { className: 'botoes' });
  if (s.status === 'pending') {
    const revisar = botao('Revisar e aprovar', 'editar', 'btn mini'); revisar.onclick = () => abrirSugestao(s);
    const rejeitar = botao('Rejeitar', 'x');
    rejeitar.onclick = async () => { if (await confirmar({ titulo: 'Rejeitar esta sugestão?', texto: 'Ela sai da fila e a IA continua sem esta informação. Dá para reabrir depois.', botao: 'Rejeitar' })) { await agir(rejeitar, () => api('POST', `/neural/suggestions/${s.id}/reject`), 'Sugestão rejeitada.'); if (naGaveta) fecharGaveta(); } };
    botoes.append(revisar, rejeitar);
  } else {
    const reabrir = botao('Reabrir', 'voltar'); reabrir.onclick = async () => { await agir(reabrir, () => api('POST', `/neural/suggestions/${s.id}/reopen`), 'Sugestão reaberta: voltou para a fila.'); if (naGaveta) fecharGaveta(); };
    botoes.append(reabrir);
    if (s.itemId && item(s.itemId)) { const ver = botao('Ver o conhecimento', 'mira'); ver.onclick = () => verNoMapa(s.itemId); botoes.append(ver); }
    partes.push(el('p', { className: 'nota', textContent: `${SITUACAO[s.status]} por ${s.reviewedBy || '—'} em ${quando(s.reviewedAt)}.` }));
  }
  partes.push(botoes);
  return partes;
}

function desenharAprendizado() {
  const d = E.d, alvo = $('v-aprendizado');
  const numeros = el('div', { className: 'numeros' },
    el('div', { className: `numero${d.suggestions.pending ? ' destaque' : ''}` }, el('b', { textContent: mil(d.suggestions.pending) }), el('span', { textContent: 'Sugestões pendentes' }), el('small', { textContent: 'aguardando a sua revisão' })),
    el('div', { className: 'numero' }, el('b', { textContent: mil(d.suggestions.approved) }), el('span', { textContent: 'Aprovadas' }), el('small', { textContent: 'viraram conhecimento' })),
    el('div', { className: 'numero' }, el('b', { textContent: mil(d.suggestions.rejected) }), el('span', { textContent: 'Rejeitadas' })),
    el('div', { className: 'numero' }, el('b', { textContent: mil(d.feedback.helpful) }), el('span', { textContent: 'Respostas que ajudaram' }), el('small', { textContent: 'avaliadas pelas atendentes' })),
    el('div', { className: 'numero' }, el('b', { textContent: mil(d.feedback.notHelpful) }), el('span', { textContent: 'Respostas corrigidas' }), el('small', { textContent: 'marcadas como "não ajudou"' })));

  const auto = el('button', { type: 'button', className: 'interruptor', role: 'switch', 'aria-checked': String(d.settings.autoAnalysis), 'aria-label': 'Análise automática das conversas' });
  auto.onclick = () => agir(auto, () => api('PUT', '/neural/settings', { autoAnalysis: !d.settings.autoAnalysis }), `Análise automática ${d.settings.autoAnalysis ? 'desligada' : 'ligada'}.`);

  const zap = el('button', { type: 'button', className: 'interruptor', role: 'switch', 'aria-checked': String(d.settings.whatsappLearning), 'aria-label': 'Aprender com as conversas do WhatsApp' });
  zap.onclick = async () => {
    if (d.settings.whatsappLearning && !(await confirmar({ titulo: 'Parar de aprender com o WhatsApp?', texto: 'Os Terminais deixam de registrar as conversas e o que está na fila, ainda sem análise, é apagado. Os perfis e as sugestões já criados continuam.', botao: 'Desligar' }))) return;
    agir(zap, () => api('PUT', '/neural/settings', { whatsappLearning: !d.settings.whatsappLearning }), `Aprendizado com o WhatsApp ${d.settings.whatsappLearning ? 'desligado' : 'ligado'}.`);
  };

  const segmento = el('div', { className: 'segmento', role: 'group', 'aria-label': 'Situação das sugestões' }, ...Object.entries({ pending: 'Pendentes', approved: 'Aprovadas', rejected: 'Rejeitadas' }).map(([v, r]) => {
    const b = el('button', { type: 'button', 'aria-pressed': String(E.situacao === v), textContent: r });
    b.onclick = () => { E.situacao = v; desenharAprendizado(); };
    return b;
  }));
  const fila = el('div', { className: 'sugestoes', id: 'fila' }, el('p', { className: 'nota', textContent: 'Carregando…' }));

  const pessoas = d.attendants.map((a) => {
    const ver = botao(a.hasProfile ? 'Ver o perfil' : 'Abrir', 'abrir'); ver.onclick = () => verNoMapa(`a:${a.deviceId}`);
    const temNovo = a.newMessages > 0 || a.whatsappPending > 0 || a.crmPending > 0;
    const analisar = botao('Analisar agora', 'raio', 'btn mini'); analisar.disabled = !temNovo || !d.settings.hasKey;
    analisar.title = !d.settings.hasKey ? 'Cadastre a chave da IA primeiro.' : temNovo ? 'Lê só o que é novo e atualiza o perfil.' : 'Não há nada novo.';
    analisar.onclick = () => analisarAtendente(a.deviceId, a.name, analisar);
    const falta = botaoFalta(a.deviceId, a.name, a.absent);
    return el('div', { className: 'pessoa' },
      el('div', {}, el('b', { textContent: a.name }), el('small', { textContent: `${plural(a.questions, 'pergunta', 'perguntas')} à assistente · ${a.newMessages ? plural(a.newMessages, 'fala nova', 'falas novas') : 'nenhuma fala nova'}` }),
        el('small', { textContent: a.whatsappPending ? `${plural(a.whatsappPending, 'conversa de WhatsApp', 'conversas de WhatsApp')} na fila da análise` : 'Nenhuma conversa de WhatsApp na fila' }),
        el('small', { textContent: a.crmPending ? `${plural(a.crmPending, 'mensagem nova dela', 'mensagens novas dela')} no CRM para analisar` : 'Nenhuma mensagem nova dela no CRM' }),
        el('small', { textContent: a.hasProfile ? `Perfil atualizado: ${quando(a.analyzedAt)}` : 'Perfil ainda não montado' }),
        a.absent ? el('small', { className: 'aviso', textContent: 'Faltou hoje: a IA está respondendo os clientes dela' }) : null,
        a.coverage === 'test' || a.coveragePending ? el('small', { className: a.coveragePending ? 'aviso' : null, textContent: `${a.coverage === 'test' ? 'Na falta, a IA só escreve (ensaio)' : 'Cobertura de ausência'}${a.coveragePending ? ` · ${plural(a.coveragePending, 'resposta esperando', 'respostas esperando')} aprovação` : ''}` }) : null),
      el('div', { className: 'botoes' }, falta, analisar, ver));
  });

  // A atendente ideal é do Agente RH: o atalho só aparece para o superadministrador.
  const verIdeal = d.rh ? botao('Atendente ideal', 'raio') : null;
  if (verIdeal) { verIdeal.title = 'Os pontos fortes de todas as atendentes num perfil só.'; verIdeal.onclick = () => verNoMapa('a:ideal'); }

  alvo.replaceChildren(numeros,
    el('div', { className: 'cartao' },
      el('div', { className: 'cartao-topo' }, el('div', {}, el('h2', { textContent: 'Sugestões de conhecimento' }), el('p', { textContent: 'Correções enviadas pelas atendentes e lacunas que a IA encontrou nas conversas. Você revisa, edita e decide.' })), segmento),
      fila),
    el('div', { className: 'cartao' },
      el('div', { className: 'cartao-topo' }, el('div', {}, el('h2', { textContent: 'Perfil de cada atendente' }), el('p', { textContent: 'A IA lê as conversas de cada atendente com os clientes no WhatsApp e no CRM e as perguntas que ela faz à assistente, atualiza o perfil de atendimento e aponta o que falta na base.' })), verIdeal),
      el('div', { className: 'cartao-corpo', style: 'display:grid;gap:16px' },
        el('div', { className: 'linha-opcao' }, el('div', {}, el('b', { textContent: 'Aprender com o WhatsApp' }),
          el('small', { textContent: 'O Terminal (versão 2.4.0 ou mais nova) registra cada conversa que a atendente abre no WhatsApp. A conversa fica no servidor só até ser analisada e depois é apagada; o que não for analisado em 7 dias também.' })), zap),
        el('div', { className: 'linha-opcao' }, el('div', {}, el('b', { textContent: 'Análise automática' }),
          el('small', { textContent: 'Uma vez por dia por atendente, quando há conversas novas e a última já terminou há 20 minutos. Desligada, a análise roda só pelo botão.' })), auto)),
      pessoas.length ? el('div', { className: 'pessoas' }, ...pessoas) : vazio('Nenhuma atendente ainda', 'As máquinas aprovadas na Central do TI aparecem aqui.')));
  pintarFila();
}

async function pintarFila() {
  let todas;
  try { todas = await buscarSugestoes(); } catch (e) { const f = $('fila'); if (f) f.replaceChildren(el('div', { className: 'vazio erro', textContent: e.message })); return; }
  const fila = $('fila');
  if (!fila || E.vista !== 'aprendizado') return;
  const lista = todas.filter((s) => s.status === E.situacao);
  if (!lista.length) {
    const frases = { pending: ['Nenhuma sugestão pendente', 'Elas chegam quando uma atendente marca "não ajudou" numa resposta e escreve a correção, ou quando a IA analisa as conversas.'], approved: ['Nenhuma sugestão aprovada ainda', ''], rejected: ['Nenhuma sugestão rejeitada', ''] };
    fila.replaceChildren(vazio(...frases[E.situacao]));
    return;
  }
  fila.replaceChildren(...lista.map((s) => el('article', { className: 'sugestao' },
    el('header', {}, selo('suggestion', SUGESTOES[s.kind] || 'Sugestão'), selo(`${s.status} liso`, SITUACAO[s.status])), ...corpoSugestao(s, false))));
}

function ajustarDestino() {
  const existente = $('sug-destino').value === 'existente';
  $('sug-item-caixa').hidden = !existente;
  for (const id of ['sug-nome-caixa', 'sug-banco-caixa', 'sug-categoria-caixa']) $(id).hidden = existente;
  $('sug-dica').textContent = existente ? 'Este texto é acrescentado ao fim do conhecimento escolhido. Vazio = só vincula a sugestão a ele.' : 'Este texto vira um conhecimento novo, ativo, que a IA usa na pergunta seguinte.';
}
$('sug-destino').onchange = ajustarDestino;

function abrirSugestao(s) {
  E.sugestaoAberta = s;
  opcoesDeLista();
  $('sug-origem').replaceChildren(...[
    s.question ? el('div', { className: 'citacao' }, el('b', { textContent: 'Pergunta' }), s.question) : null,
    s.answer ? el('div', { className: 'citacao' }, el('b', { textContent: 'Resposta que a assistente deu' }), s.answer) : null,
    s.detail ? el('div', { className: 'citacao' }, el('b', { textContent: s.kind === 'correction' ? 'O que a atendente escreveu' : 'O que a análise encontrou' }), s.detail) : null,
  ].filter(Boolean));
  $('sug-destino').value = 'knowledge';
  $('sug-item').replaceChildren(...E.d.items.slice().sort((a, b) => a.title.localeCompare(b.title, 'pt-BR')).map((i) => el('option', { value: i.id, textContent: `${i.title} (${TIPOS[i.kind].um.toLowerCase()})`, selected: i.id === s.itemId })));
  $('sug-nome').value = s.title; $('sug-banco').value = s.bank; $('sug-categoria').value = s.category;
  // Numa correção, o que a atendente escreveu é o ponto de partida; o administrador reescreve como regra.
  $('sug-texto').value = s.proposedContent || (s.kind === 'correction' ? s.detail : '');
  $('sug-erro').hidden = true;
  ajustarDestino();
  $('dlg-sugestao').showModal();
  $('sug-texto').focus();
  if (s.status === 'pending' && (!$('sug-texto').value.trim() || !$('sug-categoria').value.trim())) preencherSugestao(s);
}
// Texto e categoria vazios são preenchidos pela IA ao abrir (uma vez: o rascunho fica gravado na sugestão).
// Assunto de senha nunca é preenchido.
async function preencherSugestao(s) {
  const dica = $('sug-dica'), texto = $('sug-texto'), antes = dica.textContent;
  dica.textContent = 'Preenchendo o texto e a categoria com a IA…';
  texto.disabled = true;
  try {
    const r = await api('POST', `/neural/suggestions/${s.id}/draft`);
    if (E.sugestaoAberta !== s || !$('dlg-sugestao').open) return;
    if (r.passwordTopic) { dica.textContent = 'Assunto de senha: não é preenchido sozinho. Escreva você mesmo.'; return; }
    if (!texto.value.trim()) texto.value = r.suggestion.proposedContent;
    if (!$('sug-categoria').value.trim()) $('sug-categoria').value = r.suggestion.category;
    Object.assign(s, { proposedContent: r.suggestion.proposedContent, category: r.suggestion.category });
    dica.textContent = antes + ' Rascunho preenchido pela IA: confira as lacunas "___" antes de aprovar.';
  } catch (e) {
    if (E.sugestaoAberta === s) dica.textContent = antes + ' (Não deu para preencher sozinho: ' + e.message + ')';
  } finally { texto.disabled = false; }
}
$('sug-rascunho').onclick = async () => {
  const s = E.sugestaoAberta;
  try {
    await api('PUT', `/neural/suggestions/${s.id}`, { title: $('sug-nome').value.trim() || s.title, proposedContent: $('sug-texto').value.trim(), bank: $('sug-banco').value.trim(), category: $('sug-categoria').value.trim() });
    $('dlg-sugestao').close();
    await carregar();
    recado('Rascunho salvo. A sugestão continua pendente.');
  } catch (e) { $('sug-erro').textContent = e.message; $('sug-erro').hidden = false; }
};
aoEnviar('dlg-sugestao', 'sug-erro', async () => {
  const s = E.sugestaoAberta, destino = $('sug-destino').value, conteudo = $('sug-texto').value.trim();
  const corpo = destino === 'existente'
    ? { itemId: $('sug-item').value, content: conteudo }
    : { createKind: destino, title: $('sug-nome').value.trim(), bank: $('sug-banco').value.trim(), category: $('sug-categoria').value.trim(), content: conteudo };
  exigir(destino !== 'existente' || corpo.itemId, 'Escolha o conhecimento que recebe o texto.');
  exigir(destino === 'existente' || corpo.title, 'Informe o nome do novo conhecimento.');
  exigir(destino === 'existente' || conteudo, 'Escreva o texto que a IA vai usar.');
  const r = await api('POST', `/neural/suggestions/${s.id}/approve`, corpo);
  await carregar();
  if (E.gaveta === `s:${s.id}`) fecharGaveta();
  return `Sugestão aprovada: "${r.item.title}" ${destino === 'existente' ? 'foi atualizado' : 'entrou na base'} e a IA já usa.`;
});

// ============================================================= visão geral
function desenharVisao() {
  const d = E.d, itens = d.items, docs = itensDe('document');
  const numero = (valor, rotulo, nota, destaque) => el('div', { className: `numero${destaque ? ' destaque' : ''}` }, el('b', { textContent: mil(valor) }), el('span', { textContent: rotulo }), nota ? el('small', { textContent: nota }) : null);
  const semTexto = docs.filter((x) => x.fileStatus === 'no_text').length;
  const perguntas = d.attendants.reduce((s, a) => s + a.questions, 0);
  const numeros = el('div', { className: 'numeros' },
    numero(itensDe('script').length, 'Roteiros'), numero(docs.length, 'Documentos', `${mil(docs.filter((x) => x.fileStatus === 'processed').length)} com texto extraído`),
    numero(itensDe('knowledge').length, 'Conhecimentos operacionais'), numero(itens.filter((i) => i.enabled).length, 'Ativos', `de ${mil(itens.length)} no total`),
    numero(d.suggestions.pending, 'Pendentes de aprovação', 'sugestões de aprendizado', d.suggestions.pending > 0),
    numero(semTexto, 'Documentos sem texto', 'PDF escaneado, aguardando leitor', semTexto > 0),
    numero(d.links.length, 'Ligações'), numero(perguntas, 'Perguntas das atendentes', `${mil(d.attendants.filter((a) => a.hasProfile).length)} com perfil montado`));

  const cheio = Math.min(100, Math.round((d.brain.enabledChars / d.brain.inlineBudget) * 100));
  const leitura = el('div', { className: 'cartao' },
    el('div', { className: 'cartao-topo' }, el('div', {}, el('h2', { textContent: 'Como a IA lê a base' }), el('p', { textContent: d.brain.mode === 'inline' ? 'Leitura completa: tudo o que está ativo vai em cada pergunta.' : 'Índice + consulta: a IA abre só o que a pergunta pede.' }))),
    el('div', { className: 'cartao-corpo' },
      el('div', { className: `medidor${cheio >= 100 ? ' cheio' : ''}`, style: `--p:${cheio}%` }),
      el('p', { className: 'nota', textContent: `${mil(d.brain.enabledChars)} de ${mil(d.brain.inlineBudget)} caracteres da leitura completa (${cheio}%). Quando a base passar disso, a IA muda sozinha para o índice, para a pergunta não ficar cara. O teto total é de ${mil(d.brain.limitChars)} caracteres.` }),
      el('p', { className: 'nota', textContent: `Modelo: ${d.settings.model}. Manual de comunicação: ${d.settings.generalInstructions ? `${mil(d.settings.generalInstructions)} caracteres` : 'ainda não escrito'} (no ramo Manual de comunicação do mapa; é o mesmo texto das orientações gerais em Central do TI → Assistente).` })));

  const barras = (campo, vazioTexto) => {
    const conta = new Map();
    for (const i of itens) if (i[campo]) conta.set(i[campo], (conta.get(i[campo]) || 0) + 1);
    const lista = [...conta].sort((a, b) => b[1] - a[1]).slice(0, 8), maior = lista.length ? lista[0][1] : 1;
    return lista.length ? el('div', { className: 'barras' }, ...lista.map(([nome, n]) => el('div', {}, el('span', { textContent: nome }), el('b', { textContent: mil(n) }), el('i', { style: `--p:${Math.round((n / maior) * 100)}%` })))) : el('p', { className: 'nota', textContent: vazioTexto });
  };
  const cartao = (titulo, frase, corpo) => el('div', { className: 'cartao' }, el('div', { className: 'cartao-topo' }, el('div', {}, el('h2', { textContent: titulo }), frase ? el('p', { textContent: frase }) : null)), el('div', { className: 'cartao-corpo' }, corpo));

  const recentes = itens.slice().sort((a, b) => new Date(b.updatedAt) - new Date(a.updatedAt)).slice(0, 8).map((i) => {
    const b = el('button', { type: 'button' }, el('i', { className: 'ponto', style: `--c:${TIPOS[i.kind].cor}` }), el('span', { className: 'nome', textContent: i.title }), el('small', { className: 'nota', textContent: quando(i.updatedAt) }));
    b.onclick = () => verNoMapa(i.id);
    return b;
  });
  const novos = itens.slice().sort((a, b) => new Date(b.createdAt) - new Date(a.createdAt)).slice(0, 8).map((i) => {
    const b = el('button', { type: 'button' }, el('i', { className: 'ponto', style: `--c:${TIPOS[i.kind].cor}` }), el('span', { className: 'nome', textContent: i.title }), el('small', { className: 'nota', textContent: ORIGENS[i.source] || i.source }));
    b.onclick = () => verNoMapa(i.id);
    return b;
  });
  const sugestoes = d.pendingSuggestions.slice(0, 6).map((s) => {
    const b = el('button', { type: 'button' }, el('i', { className: 'ponto', style: `--c:${MAPA_CORES.suggestion}` }), el('span', { className: 'nome', textContent: s.title }), s.occurrences > 1 ? el('small', { className: 'nota', textContent: `${mil(s.occurrences)}×` }) : null);
    b.onclick = () => ir('aprendizado');
    return b;
  });

  $('v-visao').replaceChildren(numeros, leitura, el('div', { className: 'duas' },
    cartao('Últimas atualizações', '', recentes.length ? el('div', { className: 'lista-simples' }, ...recentes) : vazio('Nada cadastrado ainda', '')),
    cartao('Adicionados recentemente', '', novos.length ? el('div', { className: 'lista-simples' }, ...novos) : vazio('Nada cadastrado ainda', '')),
    cartao('Categorias mais usadas', '', barras('category', 'Nenhum conhecimento tem categoria definida ainda.')),
    cartao('Bancos e assuntos', '', barras('bank', 'Nenhum conhecimento tem banco definido ainda.')),
    cartao('Sugestões de aprendizado', 'As pendentes que mais se repetem.', sugestoes.length ? el('div', { className: 'lista-simples' }, ...sugestoes) : el('p', { className: 'nota', textContent: 'Nenhuma sugestão pendente.' }))));
}

// =================================================================== busca
let relogioBusca = null, versaoBusca = 0;
function resultado(titulo, nota, aoClicar) {
  const b = el('button', { type: 'button', role: 'option' }, el('span', { textContent: titulo }), nota ? el('small', { textContent: nota }) : null);
  b.onclick = () => { $('busca-lista').hidden = true; aoClicar(); };
  return b;
}
async function buscar() {
  const q = $('busca').value.trim(), lista = $('busca-lista'), versao = ++versaoBusca;
  if (q.length < 2) { lista.hidden = true; return; }
  const dobra = semAcento(q);
  const pessoas = E.d.attendants.filter((a) => semAcento(a.name).includes(dobra)).slice(0, 5);
  const grupos = [...new Set(E.d.items.flatMap((i) => [i.bank, i.category]).filter((v) => v && semAcento(v).includes(dobra)))].slice(0, 5);
  let r;
  try { r = await api('GET', `/neural/search?q=${encodeURIComponent(q)}`); } catch (e) { if (versao === versaoBusca) { lista.replaceChildren(el('p', { className: 'vazio erro', textContent: e.message })); lista.hidden = false; } return; }
  if (versao !== versaoBusca) return;
  const partes = [];
  if (r.items.length) partes.push(el('h3', { textContent: 'Conhecimentos' }), ...r.items.slice(0, 12).map((i) => resultado(i.title, `${TIPOS[i.kind].um}${i.bank ? ` · ${i.bank}` : ''}${i.enabled ? '' : ' · desativado'}${i.parts > 1 ? ` · parte ${i.part} de ${i.parts}` : ''} — ${i.snippet}`, () => verNoMapa(i.id))));
  if (grupos.length) partes.push(el('h3', { textContent: 'Bancos e categorias' }), ...grupos.map((g) => resultado(g, 'Filtrar a Base de Conhecimento', () => { const f = filtrosDe('base'); Object.assign(f, { q: g, tipo: '', banco: '', categoria: '', estado: '', origem: '' }); ir('base'); })));
  if (pessoas.length) partes.push(el('h3', { textContent: 'Atendentes' }), ...pessoas.map((a) => resultado(a.name, a.hasProfile ? 'Perfil montado pela IA' : 'Sem perfil ainda', () => verNoMapa(`a:${a.deviceId}`))));
  if (r.suggestions.length) partes.push(el('h3', { textContent: 'Sugestões' }), ...r.suggestions.map((s) => resultado(s.title, `${SITUACAO[s.status]} — ${s.snippet}`, () => { E.situacao = s.status; ir('aprendizado'); })));
  lista.replaceChildren(...(partes.length ? partes : [el('p', { className: 'vazio', textContent: 'Nada encontrado na base para essa busca.' })]));
  lista.hidden = false;
}
$('busca').oninput = () => { clearTimeout(relogioBusca); relogioBusca = setTimeout(buscar, 240); };
$('busca').onfocus = () => { if ($('busca').value.trim().length >= 2) buscar(); };
$('busca').onkeydown = (e) => {
  if (e.key === 'ArrowDown') { const primeiro = $('busca-lista').querySelector('button'); if (primeiro) { e.preventDefault(); primeiro.focus(); } }
  if (e.key === 'Enter') { const primeiro = $('busca-lista').querySelector('button'); if (primeiro && !$('busca-lista').hidden) { e.preventDefault(); primeiro.click(); } }
};
$('busca-lista').onkeydown = (e) => {
  const botoes = [...$('busca-lista').querySelectorAll('button')], i = botoes.indexOf(document.activeElement);
  if (e.key === 'ArrowDown' && botoes[i + 1]) { e.preventDefault(); botoes[i + 1].focus(); }
  if (e.key === 'ArrowUp') { e.preventDefault(); (botoes[i - 1] || $('busca')).focus(); }
};
document.addEventListener('keydown', (e) => {
  if ((e.ctrlKey || e.metaKey) && e.key.toLowerCase() === 'k') { e.preventDefault(); $('busca').focus(); $('busca').select(); }
  if (e.key === 'Escape' && !document.querySelector('dialog[open]')) {
    if (!$('busca-lista').hidden) { $('busca-lista').hidden = true; return; }
    if (!$('mapa-menu').hidden) { fecharMenu(); return; }
    if (!$('gaveta').hidden) fecharGaveta();
  }
});

// ========================================================= clientes do CRM
// A IA escreve as respostas para os clientes do CRM (sistema interno). Cada uma espera aqui até alguém aprovar,
// editar, recusar ou passar a conversa para uma atendente. A tela se atualiza sozinha, sem apagar o que está sendo editado.
const SITUACAO_CRM = {
  pending: ['Esperando aprovação', 'pending'], failed: ['Não enviada', 'error'], sent: ['Enviada', 'active'],
  rejected: ['Recusada', 'disabled'], human: ['Passada para atendente', 'active'], skipped: ['Não pedia resposta', 'disabled'],
  outdated: ['Saiu da fila', 'disabled'],
};
const DECISAO_CRM = { responder: 'A IA sugere responder', humano: 'A IA sugere passar para uma atendente', nada: 'Não precisa responder' };
E.crm = null; E.crmTextos = new Map(); E.crmPara = new Map(); E.crmUsuarios = null; E.abertos = new Map();
let usuariosCrmPedido = null;
// Os usuários do CRM, uma vez por abertura da tela (a lista muda pouco).
function carregarUsuariosCrm() {
  usuariosCrmPedido ??= api('GET', '/neural/crm/users').then((l) => { E.crmUsuarios = l; }).catch((e) => { usuariosCrmPedido = null; recado(`Não deu para ler as atendentes do CRM: ${e.message}`, true); });
  return usuariosCrmPedido;
}

async function carregarCrm() {
  try { E.crm = await api('GET', '/neural/crm'); } catch (e) { if (E.vista === 'crm') recado(e.message, true); return; }
  const n = E.crm.pending.length - faltasCrm().length;
  $('n-aprovar').textContent = mil(n); $('n-aprovar').hidden = !n;
  contarFaltas();
  const margem = E.crm.pending.filter((r) => r.kind === 'margem').length;
  $('n-siape').textContent = mil(margem); $('n-siape').hidden = !margem;
  // Não redesenha com alguém escrevendo: perderia o cursor.
  const ativo = document.activeElement;
  const editando = (id) => ativo && $(id).contains(ativo) && ['TEXTAREA', 'INPUT', 'SELECT'].includes(ativo.tagName);
  if (E.vista === 'crm' && !editando('v-crm')) desenharCrm();
  if (E.vista === 'aprovar' && !editando('v-aprovar')) desenharAprovar();
  if (E.vista === 'faltas' && !editando('v-faltas')) desenharFaltas();
}
setInterval(() => { if (!document.hidden && E.eu) carregarCrm(); }, 10000);

async function agirCrm(alvo, fazer, ok) {
  if (alvo) alvo.disabled = true;
  try { const r = await fazer(); recado(ok); await carregarCrm(); return r ?? true; }
  catch (e) { recado(e.message, true); await carregarCrm(); return null; }
  finally { if (alvo && alvo.isConnected) alvo.disabled = false; }
}

function desenharCrm() {
  const c = E.crm;
  if (!c) { $('v-crm').replaceChildren(el('p', { className: 'nota', textContent: 'Carregando…' })); carregarCrm(); return; }
  const pend = c.pending, recentes = c.recent;
  const irAprovar = botao(pend.length ? `Abrir as ${mil(pend.length)} mensagens para aprovar` : 'Abrir Mensagens para aprovar', null, 'btn mini');
  irAprovar.onclick = () => ir('aprovar');
  $('v-crm').replaceChildren(...[
    cartaoLigacaoCrm(c),
    typeof cartaoMotivos === 'function' ? cartaoMotivos() : null,
    el('div', { className: 'cartao' },
      el('h2', { textContent: 'Respostas esperando aprovação' }),
      el('p', { className: 'nota', textContent: 'Agora ficam na aba Mensagens para aprovar, separadas por atendente.' }),
      el('div', { className: 'botoes' }, irAprovar)),
    recentes.length ? el('div', { className: 'cartao' }, el('h2', { textContent: 'Últimas tratadas' }), ...recentes.map((r) => cartaoCrm(r, false))) : null,
    manterAberto(el('details', { className: 'cartao' }, el('summary', { textContent: `Últimos avisos recebidos do CRM (${c.events.length})` }),
      el('p', { className: 'nota', textContent: 'O que o CRM mandou, do jeito que chegou. Serve para conferir se a ligação está funcionando.' }),
      ...(c.events.length ? c.events.map(cartaoAvisoCrm) : [el('p', { className: 'nota', textContent: 'Nenhum aviso recebido ainda.' })])), 'avisos-crm')].filter(Boolean));
}

// ================================================== mensagens para aprovar
// Só as respostas da IA para os clientes do CRM, agrupadas pela atendente dona do cliente. O que é aprovado
// e enviado volta para a IA como exemplo (o servidor manda as últimas aprovadas, primeiro as da mesma atendente).
const SEM_ATENDENTE = 'Sem atendente definida';
E.aprovarFiltro = '';

const diaMes = (iso) => iso.split('-').slice(1).reverse().join('/');
// Com um período escolhido, a lista só tem os clientes daquelas datas; aqui diz isso e deixa voltar a ver todas.
function avisoPeriodo(c) {
  if (!c.lostPeriod) return null;
  const todas = botao('Mostrar todas as datas', null, 'btn claro mini');
  todas.title = 'A lista volta a mostrar os clientes de qualquer data, e a busca automática volta a olhar os últimos 15 dias.';
  todas.onclick = () => agirCrm(todas, () => api('DELETE', '/neural/crm/lost/period'), 'Mostrando os clientes de todas as datas.');
  return el('div', { className: 'botoes', style: 'align-items:center' },
    el('p', { className: 'nota', style: 'margin:0', textContent: `Mostrando só os clientes de ${diaMes(c.lostPeriod.from)} a ${diaMes(c.lostPeriod.to)}.${c.lostHidden ? ` ${plural(c.lostHidden, 'cliente de outra data está escondido', 'clientes de outras datas estão escondidos')}.` : ''}` }), todas);
}

// A busca dos clientes perdidos: no funil Atendimento Portabilidade, quem escreveu por último e está sem resposta
// há mais de um dia (até 15 dias). Roda sozinha a cada meia hora, das 8h às 18h, de segunda a sábado, se ligada.
function cartaoPerdidos(c) {
  const [quandoRodou, , , nota] = (c.lostLastRun || '').split('|');
  const ligar = botao(c.lostEnabled ? 'Desligar a busca automática' : 'Ligar a busca automática', null, c.lostEnabled ? 'btn claro mini' : 'btn mini');
  ligar.onclick = () => agirCrm(ligar, () => api('PUT', '/neural/crm/lost', { enabled: !c.lostEnabled }), c.lostEnabled ? 'Busca automática desligada.' : 'Busca automática ligada: roda a cada meia hora, das 8h às 18h.');
  // Período da busca (dias de Brasília, inclusive). Padrão: de 15 dias atrás até ontem.
  const dia = (n) => { const d = new Date(); d.setDate(d.getDate() - n); return `${d.getFullYear()}-${String(d.getMonth() + 1).padStart(2, '0')}-${String(d.getDate()).padStart(2, '0')}`; };
  E.perdidosDe ??= c.lostPeriod?.from || dia(15); E.perdidosAte ??= c.lostPeriod?.to || dia(1);
  const de = el('input', { type: 'date', className: 'campo', value: E.perdidosDe, min: dia(60), max: dia(0), style: 'width:auto;color-scheme:dark', 'aria-label': 'Data de início da busca' });
  const ate = el('input', { type: 'date', className: 'campo', value: E.perdidosAte, min: dia(60), max: dia(0), style: 'width:auto;color-scheme:dark', 'aria-label': 'Data de fim da busca' });
  // Trocar a data já filtra a lista (espera a pessoa terminar de digitar; não busca nem gasta IA).
  const trocou = () => {
    E.perdidosDe = de.value; E.perdidosAte = ate.value;
    clearTimeout(E.perdidosEspera);
    if (!de.value || !ate.value || !de.validity.valid || !ate.validity.valid || de.value > ate.value) return;
    E.perdidosEspera = setTimeout(() => {
      if (document.activeElement === de || document.activeElement === ate) document.activeElement.blur();
      agirCrm(null, () => api('PUT', '/neural/crm/lost/period', { from: de.value, to: ate.value }), `Mostrando só os clientes de ${diaMes(de.value)} a ${diaMes(ate.value)}.`);
    }, 1200);
  };
  de.onchange = trocou;
  ate.onchange = trocou;
  const agora = botao('Buscar neste período', null, 'btn mini');
  agora.title = 'Procura os clientes que escreveram por último entre as duas datas e ficaram sem resposta. Cada conversa lida usa a IA (no máximo 25 por busca).';
  agora.onclick = async () => {
    if (!de.value || !ate.value) { recado('Preencha a data de início e a data de fim.', true); return; }
    clearTimeout(E.perdidosEspera);
    if (de.value > ate.value) { recado('A data de início precisa ser antes da data de fim.', true); return; }
    agora.disabled = true; agora.textContent = 'Buscando… (pode levar alguns minutos)';
    try { const r = await api('POST', '/neural/crm/lost/scan', { from: de.value, to: ate.value }); recado(r.message); }
    catch (e) { recado(e.message, true); }
    finally { agora.disabled = false; agora.textContent = 'Buscar neste período'; await carregarCrm(); }
  };
  const periodo = el('div', { className: 'botoes', style: 'align-items:end' },
    el('label', { style: 'display:grid;gap:4px' }, 'Data de início', de),
    el('label', { style: 'display:grid;gap:4px' }, 'Data de fim', ate),
    agora);
  return el('div', { className: 'cartao' },
    el('div', { className: 'cartao-topo' }, el('div', {},
      el('h2', { textContent: 'Clientes perdidos' }),
      el('p', { textContent: 'A IA procura no funil Atendimento Portabilidade os clientes que escreveram por último e estão sem resposta há mais de um dia (até 15 dias para trás). Ela lê a conversa, vê quem é a responsável no CRM e escreve a retomada no jeito dela. Quem só mandou "ok" ou "obrigado" e quem já foi finalizado (Ganho ou Perdido no CRM, ou conversa já encerrada) fica de fora. Se aparecer algum, clique em "Já foi finalizado": a IA aprende.' })),
      selo(c.lostEnabled ? 'active' : 'disabled', c.lostEnabled ? 'Busca automática ligada' : 'Busca automática desligada')),
    el('h4', { textContent: 'Buscar agora, escolhendo o período' }),
    el('p', { className: 'nota', textContent: 'A IA procura os clientes que mandaram a última mensagem entre as duas datas (incluindo os dois dias) e ficaram sem resposta. Quem escreveu há menos de 1 hora fica de fora: a atendente pode estar respondendo. Dá para olhar até 60 dias para trás.' }),
    periodo,
    avisoPeriodo(c),
    el('h4', { textContent: 'Busca automática' }),
    el('p', { className: 'nota', textContent: `Ligada, roda sozinha a cada meia hora, das 8h às 18h, de segunda a sábado, ${c.lostPeriod ? `olhando só o período escolhido (${diaMes(c.lostPeriod.from)} a ${diaMes(c.lostPeriod.to)}) e quem espera há mais de 24 horas.` : 'olhando de 15 dias atrás até 24 horas atrás.'}` }),
    el('div', { className: 'botoes' }, ligar),
    quandoRodou ? el('p', { className: 'nota', textContent: `Última busca ${quando(quandoRodou)}: ${nota}` }) : el('p', { className: 'nota', textContent: 'A busca ainda não rodou.' }));
}

function desenharAprovar() {
  const c = E.crm;
  if (!c) { $('v-aprovar').replaceChildren(el('p', { className: 'nota', textContent: 'Carregando…' })); carregarCrm(); return; }
  const nomeDe = (r) => r.attendant || SEM_ATENDENTE;
  const grupos = new Map();
  for (const r of c.pending) { const n = nomeDe(r); if (!grupos.has(n)) grupos.set(n, []); grupos.get(n).push(r); }
  const nomes = [...grupos.keys()].sort((a, b) => (a === SEM_ATENDENTE) - (b === SEM_ATENDENTE) || grupos.get(b).length - grupos.get(a).length || a.localeCompare(b));
  if (E.aprovarFiltro && !grupos.has(E.aprovarFiltro)) E.aprovarFiltro = '';
  const aprendeu = new Map((c.learned || []).map((l) => [l.attendant || SEM_ATENDENTE, l]));
  const totalAprendido = (c.learned || []).reduce((s, l) => s + l.approved, 0);

  const filtro = el('div', { className: 'segmento', role: 'group', 'aria-label': 'Mostrar as mensagens de qual atendente', style: 'flex-wrap:wrap' },
    ...[['', `Todas (${mil(c.pending.length)})`], ...nomes.map((n) => [n, `${n} (${mil(grupos.get(n).length)})`])].map(([v, rotulo]) => {
      const b = el('button', { type: 'button', textContent: rotulo, 'aria-pressed': String(E.aprovarFiltro === v) });
      b.onclick = () => { E.aprovarFiltro = v; desenharAprovar(); };
      return b;
    }));

  const mostrar = E.aprovarFiltro ? [E.aprovarFiltro] : nomes;
  const blocos = mostrar.map((n) => {
    const l = aprendeu.get(n);
    const dela = n === SEM_ATENDENTE ? 'sem atendente' : `de ${n}`;
    const aprendido = l
      ? `A IA já aprendeu com ${plural(l.approved, 'resposta aprovada', 'respostas aprovadas')} ${dela}${l.edited ? `, ${mil(l.edited)} delas corrigida(s) por você` : ''}.`
      : 'Ainda nenhuma resposta aprovada para esta atendente: a IA usa o jeito geral da equipe.';
    return el('div', { className: 'cartao' },
      el('div', { className: 'cartao-topo' }, el('div', {},
        el('h2', { textContent: n }),
        el('p', { textContent: `${plural(grupos.get(n).length, 'mensagem esperando aprovação', 'mensagens esperando aprovação')}. ${aprendido}` }))),
      ...grupos.get(n).map((r) => cartaoCrm(r, true)));
  });

  $('v-aprovar').replaceChildren(...[
    el('div', { className: 'cartao' },
      el('div', { className: 'cartao-topo' }, el('div', {},
        el('h2', { textContent: 'Como funciona' }),
        el('p', { textContent: 'A IA escreve a resposta no jeito da atendente de quem é o cliente. Confira, corrija se precisar e aprove: só então a mensagem vai para o cliente, pelo CRM, e ele ganha a etiqueta "Atendida pela IA". Cada resposta aprovada vira exemplo para as próximas; quando você corrige o texto, a IA aprende o jeito certo.' }))),
      el('p', { className: 'nota', textContent: totalAprendido ? `Até agora a IA aprendeu com ${plural(totalAprendido, 'resposta aprovada', 'respostas aprovadas')}.` : 'Ainda nenhuma resposta aprovada: a primeira já começa a ensinar.' }),
      c.enabled ? null : el('p', { className: 'aviso', textContent: 'A IA está desligada para o CRM. Ligue em Clientes do CRM para ela voltar a escrever.' })),
    cartaoPerdidos(c),
    c.pending.length ? el('div', { className: 'cartao' }, filtro) : null,
    ...(c.pending.length ? blocos : [el('div', { className: 'cartao' }, vazio('Nenhuma mensagem esperando', 'Quando a IA escrever uma resposta para um cliente do CRM, ela aparece aqui, na atendente dona do cliente.'))]),
  ].filter(Boolean));
}

function cartaoAvisoCrm(e) {
  const equipe = e.author === 'equipe';
  return el('div', { className: 'sugestao' },
    el('header', {}, selo(equipe ? 'disabled' : 'pending', equipe ? 'Pontual' : 'Cliente'),
      el('b', { textContent: e.contact || e.phone || (e.conversationId ? `Conversa ${e.conversationId}` : 'Aviso sem conversa') }), el('small', { textContent: quando(e.at) })),
    e.text ? el('div', { className: 'citacao', textContent: e.text }) : el('p', { className: 'nota aviso', textContent: 'Não deu para ler o texto deste aviso.' }),
    manterAberto(el('details', {}, el('summary', { textContent: 'Ver o aviso completo' }),
      el('pre', { className: 'citacao', style: 'white-space:pre-wrap;word-break:break-all;max-height:320px;overflow:auto', textContent: e.body })), `aviso:${e.id}`));
}

function cartaoLigacaoCrm(c) {
  const url = el('input', { className: 'campo', value: c.url || 'http://192.168.0.243:3000', autocomplete: 'off', 'aria-label': 'Endereço do CRM' });
  const usuario = el('input', { className: 'campo', value: c.user || '', autocomplete: 'off', 'aria-label': 'Usuário do agente no CRM' });
  const senha = el('input', { className: 'campo', type: 'password', autocomplete: 'new-password', placeholder: c.hasPassword ? 'Guardada. Preencha só para trocar' : 'Senha do usuário do agente', 'aria-label': 'Senha do usuário do agente' });
  const ligada = el('select', { className: 'campo', 'aria-label': 'IA nos clientes do CRM' },
    el('option', { value: '1', textContent: 'Ligada: a IA escreve as respostas para aprovação', selected: c.enabled }),
    el('option', { value: '0', textContent: 'Desligada: os avisos chegam, a IA não escreve', selected: !c.enabled }));
  const salvar = botao('Salvar', null, 'btn mini'), testar = botao('Testar a ligação', null), copiar = botao('Copiar', null);
  salvar.onclick = () => agirCrm(salvar, () => api('PUT', '/neural/crm/settings', { url: url.value, user: usuario.value, password: senha.value, enabled: ligada.value === '1' }), 'Ligação com o CRM salva.');
  testar.onclick = async () => { testar.disabled = true; try { const r = await api('POST', '/neural/crm/test'); recado(r.message); } catch (e) { recado(e.message, true); } finally { testar.disabled = false; } };
  copiar.onclick = async () => { try { await navigator.clipboard.writeText(c.webhookUrl); recado('Endereço copiado.'); } catch { recado('Não deu para copiar. Selecione o endereço e copie com Ctrl+C.', true); } };
  const campo = (rotulo, controle) => el('label', { style: 'display:grid;gap:4px' }, rotulo, controle);
  return el('div', { className: 'cartao' },
    el('div', { className: 'cartao-topo' }, el('div', {},
      el('h2', { textContent: 'Ligação com o CRM' }),
      el('p', { textContent: 'O CRM manda as mensagens do funil para a IA pelo "Agente Externo". Aqui ficam o endereço do CRM e a conta do agente (a senha fica cifrada neste computador).' }))),
    el('div', { style: 'display:grid;grid-template-columns:repeat(auto-fit,minmax(220px,1fr));gap:12px;margin:12px 0' },
      campo('Endereço do CRM', url), campo('Usuário do agente', usuario), campo('Senha do agente', senha), campo('IA nos clientes do CRM', ligada)),
    el('div', { className: 'botoes' }, salvar, testar),
    c.webhookUrl ? el('div', {},
      el('h4', { textContent: 'Endereço para colar no CRM' }),
      el('div', { className: 'botoes' }, el('code', { className: 'citacao', style: 'word-break:break-all', textContent: c.webhookUrl }), copiar),
      el('p', { className: 'nota', textContent: 'No CRM: Kanban › escolha o funil › Opções do Quadro › Agente de IA › aba Agente Externo. Cole o endereço em "URL do webhook", escolha o usuário do agente e ative. Guarde este endereço só com quem configura o CRM.' }))
      : el('p', { className: 'nota', textContent: 'Salve uma vez para gerar o endereço que vai no CRM.' }));
}

function cartaoCrm(r, editavel) {
  const [rotulo, classe] = SITUACAO_CRM[r.status] || [r.status, 'liso'];
  const nome = r.contact || r.phone || `Conversa ${r.conversationId}`;
  const partes = [
    el('header', {}, selo(classe, rotulo), r.kind === 'perdido' ? selo('pending', 'Cliente perdido') : null, el('b', { textContent: nome }), r.attendant ? el('small', { textContent: `Atendente: ${r.attendant}` }) : null,
      r.contact && r.phone ? el('small', { textContent: r.phone }) : null, r.sentAt ? el('small', { textContent: `enviada ${quando(r.sentAt)}` }) : r.waitingSince ? el('small', { textContent: `sem resposta desde ${quando(r.waitingSince)}` }) : el('small', { textContent: quando(r.createdAt) })),
    el('div', { className: 'citacao' }, el('b', { textContent: 'Cliente escreveu' }), r.incoming),
  ];
  if (editavel) {
    const campo = el('textarea', { className: 'campo', value: E.crmTextos.get(r.id) ?? r.reply, 'aria-label': `Resposta para ${nome}`, placeholder: 'Escreva a resposta para o cliente' });
    campo.oninput = () => E.crmTextos.set(r.id, campo.value);
    const aprovar = botao('Aprovar e enviar', null, 'btn mini');
    aprovar.onclick = async () => { if (await agirCrm(aprovar, () => api('POST', `/neural/crm/replies/${r.id}/approve`, { message: campo.value }), `Enviada para ${nome}.`)) E.crmTextos.delete(r.id); };
    const sugerido = r.decision === 'humano';
    const humano = botao(sugerido ? 'Passar para atendente (sugerido)' : 'Passar para atendente', null, sugerido ? 'btn mini' : 'btn claro mini');
    humano.title = 'Manda o texto da caixa ao cliente (se houver) e devolve a conversa para a atendente escolhida ao lado, no CRM.';
    // A conversa volta para a atendente que já é dona do cliente; a lista vem do CRM, com ela já escolhida.
    const para = el('select', { className: 'campo', style: 'width:auto;min-width:200px', 'aria-label': `Atendente que recebe a conversa de ${nome}` },
      el('option', { value: '', textContent: E.crmUsuarios ? '— escolha a atendente —' : 'Carregando atendentes…' }));
    const preencherPara = () => {
      if (!E.crmUsuarios) return;
      const dona = semAcento(r.attendant).trim();
      const achada = E.crmUsuarios.find((u) => semAcento(u.name).trim() === dona)
        || (dona && E.crmUsuarios.filter((u) => semAcento(u.name).trim().startsWith(`${dona} `)).length === 1 ? E.crmUsuarios.find((u) => semAcento(u.name).trim().startsWith(`${dona} `)) : null);
      const escolhido = E.crmPara.get(r.id) ?? achada?.id ?? '';
      para.replaceChildren(el('option', { value: '', textContent: '— escolha a atendente —' }),
        ...E.crmUsuarios.map((u) => el('option', { value: u.id, textContent: u.id === achada?.id ? `${u.name} (dona do cliente)` : u.name, selected: u.id === escolhido })));
    };
    para.onchange = () => E.crmPara.set(r.id, para.value);
    preencherPara();
    if (!E.crmUsuarios && r.kind !== 'perdido') carregarUsuariosCrm().then(preencherPara);
    humano.onclick = async () => {
      if (!para.value) { recado('Escolha a atendente que recebe a conversa.', true); para.focus(); return; }
      const quem = para.selectedOptions[0].textContent.replace(' (dona do cliente)', '');
      if (!confirm(`Passar a conversa de ${nome} para ${quem} no CRM?${campo.value.trim() ? '\n\nO texto da caixa vai para o cliente antes.' : ''}`)) return;
      if (await agirCrm(humano, () => api('POST', `/neural/crm/replies/${r.id}/human`, { message: campo.value, userId: para.value }), `Conversa de ${nome} passada para ${quem}.`)) { E.crmTextos.delete(r.id); E.crmPara.delete(r.id); }
    };
    const recusar = botao('Recusar', null);
    recusar.onclick = async () => { if (await agirCrm(recusar, () => api('POST', `/neural/crm/replies/${r.id}/reject`), 'Resposta recusada. Nada foi enviado.')) E.crmTextos.delete(r.id); };
    if (r.decision) partes.push(el('p', { className: 'nota', textContent: DECISAO_CRM[r.decision] || '' }));
    // O perdido já é da atendente no CRM: não há para quem passar. Recusar deixa com ela, sem mandar nada.
    const finalizado = botao('Já foi finalizado', null, 'btn claro mini');
    finalizado.title = 'Não envia nada, tira o cliente desta lista e ensina a IA a deixar de fora conversas parecidas.';
    finalizado.onclick = async () => { if (await agirCrm(finalizado, () => api('POST', `/neural/crm/replies/${r.id}/finished`), `${nome} marcado como já finalizado. Nada foi enviado.`)) E.crmTextos.delete(r.id); };
    const botoesDela = r.kind === 'perdido' ? [aprovar, finalizado, recusar] : [aprovar, humano, para, recusar];
    if (r.kind === 'perdido' && r.decision === 'humano') partes.push(el('p', { className: 'aviso', textContent: 'A IA acha que só a atendente pode responder este cliente. Se concordar, recuse e avise a atendente.' }));
    partes.push(el('b', { textContent: 'Resposta para o cliente (você pode editar)' }), campo, el('div', { className: 'botoes' }, ...botoesDela));
  } else if (r.reply) {
    partes.push(el('div', { className: 'citacao' }, el('b', { textContent: r.status === 'sent' || r.status === 'human' ? 'Enviado' : 'Resposta escrita' }), r.reply));
    if (r.draft && r.draft.trim() !== r.reply.trim()) partes.push(manterAberto(el('details', {}, el('summary', { textContent: 'O que a IA tinha escrito (corrigido antes de enviar)' }), el('div', { className: 'citacao', style: 'white-space:pre-wrap', textContent: r.draft })), `rascunho:${r.id}`));
  }
  if (r.reason) partes.push(el('p', { className: 'nota', textContent: `Motivo da IA: ${r.reason}${r.reviewedBy ? ` · ${r.reviewedBy}` : ''}` }));
  if (r.error) partes.push(el('p', { className: r.status === 'human' ? 'nota' : 'erro', textContent: r.error }));
  partes.push(detalhesConversa('Ver a conversa', r.transcript, `conversa:${r.id}`));
  return el('div', { className: 'sugestao' }, ...partes);
}

// A conversa salva vem em texto ("[19/11 16:27] Cliente: ..." / "[19/11 16:32] Pontual: (Nome) ...").
// Aqui ela vira balões: cliente à esquerda, equipe à direita com o nome de quem escreveu,
// um separador a cada dia e as últimas mensagens do cliente marcadas como "sem resposta".
function detalhesConversa(titulo, transcricao, chave) {
  const caixa = el('div', { className: 'conversa' });
  const detalhes = el('details', { className: 'ver-conversa' }, el('summary', { textContent: titulo }), caixa);
  const preencher = () => { if (!caixa.childElementCount) caixa.append(...baloesDaConversa(transcricao || '')); };
  const rolagem = `rolagem:${chave}`;
  if (E.abertos.has(chave)) {
    // Já estava aberta antes de a tela se redesenhar: volta aberta e na mesma altura da leitura.
    preencher();
    requestAnimationFrame(() => { caixa.scrollTop = E.abertos.get(rolagem) ?? caixa.scrollHeight; });
  }
  detalhes.addEventListener('toggle', () => {
    if (!detalhes.open) { E.abertos.delete(rolagem); return; }
    if (caixa.childElementCount) return;
    preencher();
    caixa.scrollTop = caixa.scrollHeight;
  });
  caixa.addEventListener('scroll', () => { if (caixa.isConnected && detalhes.open) E.abertos.set(rolagem, caixa.scrollTop); });
  return manterAberto(detalhes, chave);
}

// A tela do CRM se redesenha a cada 10 segundos. O que a pessoa abriu continua aberto até ela mesma fechar.
function manterAberto(detalhes, chave) {
  detalhes.open = E.abertos.has(chave);
  detalhes.addEventListener('toggle', () => { if (detalhes.open) E.abertos.set(chave, true); else E.abertos.delete(chave); });
  return detalhes;
}

function baloesDaConversa(texto) {
  const falas = [];
  for (const linha of texto.split(/\r\n?|\n/)) {
    const m = /^\[(\d{2}\/\d{2}) (\d{2}:\d{2})\] (Cliente|Pontual): ?(.*)$/.exec(linha);
    if (m) {
      let quem = '', corpo = m[4];
      const nome = m[3] === 'Pontual' && /^\(([^)]{1,80})\) ?([\s\S]*)$/.exec(corpo);
      if (nome) { quem = nome[1]; corpo = nome[2]; }
      falas.push({ dia: m[1], hora: m[2], equipe: m[3] === 'Pontual', quem, texto: corpo });
    } else if (falas.length) {
      falas[falas.length - 1].texto += '\n' + linha;
    } else if (linha.trim()) {
      falas.push({ dia: '', hora: '', equipe: false, quem: '', texto: linha, cortada: true });
    }
  }
  if (!falas.length) return [el('p', { className: 'nota', textContent: texto.trim() || 'Sem mensagens salvas.' })];

  const ultimaDaEquipe = falas.map(f => f.equipe).lastIndexOf(true);
  const saida = [];
  let diaAtual = '';
  falas.forEach((f, i) => {
    if (f.cortada) { saida.push(el('div', { className: 'conversa-dia', textContent: '… começo da conversa cortado' })); }
    if (f.dia && f.dia !== diaAtual) { diaAtual = f.dia; saida.push(el('div', { className: 'conversa-dia', textContent: f.dia })); }
    const semResposta = !f.equipe && i > ultimaDaEquipe;
    const topo = el('div', { className: 'balao-topo' },
      el('b', { textContent: f.equipe ? (f.quem || 'Pontual') : 'Cliente' }),
      el('small', { textContent: f.hora }));
    if (semResposta) topo.append(el('span', { className: 'balao-alerta', textContent: 'sem resposta' }));
    saida.push(el('div', { className: `balao-msg ${f.equipe ? 'equipe' : 'cliente'}${semResposta ? ' sem-resposta' : ''}` },
      topo, el('div', { className: 'balao-texto', textContent: f.texto.trim() })));
  });
  return saida;
}


iniciar();

// ======================================================= consulta no Nexus
// O chat da IA consulta o CPF na API de integração do Nexus. Aqui ficam o endereço e o token (cifrado neste
// computador) e o registro de quem consultou o quê. O resultado fica guardado 24 horas e depois é apagado.
const SITUACAO_NEXUS = {
  concluida: ['Concluída', 'active'], nao_encontrado: ['CPF não encontrado', 'disabled'],
  em_andamento: ['Em andamento', 'pending'], erro: ['Falhou', 'error'],
};
const SETOR_NEXUS = { siape: 'SIAPE', inss: 'INSS', exercito: 'Exército' };
E.nexus = null;

async function carregarNexus() {
  try { E.nexus = await api('GET', '/neural/nexus'); } catch (e) { if (E.vista === 'nexus') recado(e.message, true); return; }
  if (E.vista === 'nexus') desenharNexus();
}

function desenharNexus() {
  const n = E.nexus;
  if (!n) { $('v-nexus').replaceChildren(el('p', { className: 'nota', textContent: 'Carregando…' })); carregarNexus(); return; }
  const url = el('input', { className: 'campo', value: n.url || n.defaultUrl, autocomplete: 'off', 'aria-label': 'Endereço da API do Nexus' });
  const token = el('input', { className: 'campo', type: 'password', autocomplete: 'new-password', placeholder: n.hasToken ? 'Guardado. Preencha só para trocar' : 'Cole aqui o token que o Nexus mandou', 'aria-label': 'Token da Central no Nexus' });
  const salvar = botao('Salvar', null, 'btn mini'), testar = botao('Testar a ligação', null), atualizar = botao('Atualizar a lista', null);
  salvar.onclick = async () => {
    salvar.disabled = true;
    try { E.nexus = await api('PUT', '/neural/nexus/settings', { url: url.value, token: token.value }); recado('Ligação com o Nexus salva.'); desenharNexus(); }
    catch (e) { recado(e.message, true); } finally { salvar.disabled = false; }
  };
  testar.onclick = async () => { testar.disabled = true; try { const r = await api('POST', '/neural/nexus/test'); recado(r.message); } catch (e) { recado(e.message, true); } finally { testar.disabled = false; } };
  atualizar.onclick = () => carregarNexus();
  const campo = (rotulo, controle) => el('label', { style: 'display:grid;gap:4px' }, rotulo, controle);
  const u = n.last24h;
  const linhas = n.recent.map((c) => {
    const [rotulo, classe] = SITUACAO_NEXUS[c.status] || [c.status, 'liso'];
    const custo = c.status === 'erro' ? '' : c.fromCache ? 'sem custo (guardada)' : c.paga ? 'paga' : 'sem custo';
    return el('div', { className: 'cartao', style: 'padding:10px 14px;margin:0 0 8px' },
      el('header', { style: 'display:flex;flex-wrap:wrap;gap:8px;align-items:center' },
        selo(classe, rotulo), el('b', { textContent: `${SETOR_NEXUS[c.setor] || c.setor} · CPF ${c.cpf}` }),
        el('small', { textContent: c.attendant }), el('small', { textContent: quando(c.at) }), custo ? el('small', { textContent: custo }) : null),
      c.error ? el('p', { className: 'nota', textContent: c.error }) : null);
  });
  $('v-nexus').replaceChildren(
    el('div', { className: 'cartao' },
      el('div', { className: 'cartao-topo' }, el('div', {},
        el('h2', { textContent: 'Ligação com o Nexus' }),
        el('p', { textContent: 'A Central chama a API de integração do Nexus com este token. O Nexus só aceita o IP liberado desta Central. O token fica cifrado neste computador e nunca vai para o Terminal.' }))),
      el('div', { style: 'display:grid;grid-template-columns:repeat(auto-fit,minmax(260px,1fr));gap:12px;margin:12px 0' },
        campo('Endereço da API', url), campo('Token da Central', token)),
      el('div', { className: 'botoes' }, salvar, testar),
      el('p', { className: 'nota', textContent: 'No chat da IA, a atendente manda o CPF e escolhe SIAPE, INSS ou Exército (um já vem sugerido). INSS e Exército sem resultado guardado custam: o chat pede confirmação antes. O mesmo CPF no mesmo setor, nas últimas 24 horas, sai do resultado guardado, sem chamar o Nexus.' })),
    el('div', { className: 'cartao' },
      el('div', { className: 'cartao-topo' }, el('div', {},
        el('h2', { textContent: 'Consultas das últimas 24 horas' }),
        el('p', { textContent: `${mil(u.total)} consulta(s): ${mil(u.pagas)} paga(s), ${mil(u.guardadas)} sem custo por resultado guardado, ${mil(u.erros)} com falha.` }))),
      el('div', { className: 'botoes' }, atualizar)),
    el('div', { className: 'cartao' },
      el('h2', { textContent: 'Últimas consultas' }),
      ...(linhas.length ? linhas : [el('p', { className: 'nota', textContent: 'Nenhuma consulta ainda.' })])));
}

// Menu lateral recolhido (só os ícones): a escolha fica gravada neste navegador.
function aplicarRecolhido(sim) {
  $('app').classList.toggle('recolhido', sim);
  $('recolher-menu').setAttribute('aria-pressed', String(sim));
  $('recolher-menu').title = sim ? 'Abrir menu' : 'Recolher menu';
  $('recolher-menu').querySelector('span').textContent = sim ? 'Abrir menu' : 'Recolher menu';
}
try { aplicarRecolhido(localStorage.getItem('pontual.neural.recolhido') === '1'); } catch { aplicarRecolhido(false); }
$('recolher-menu').onclick = () => {
  const sim = !$('app').classList.contains('recolhido');
  aplicarRecolhido(sim);
  try { localStorage.setItem('pontual.neural.recolhido', sim ? '1' : '0'); } catch { /* vale até recarregar */ }
};
// Sair encerra a sessão (a mesma da Central do TI) e volta para a tela de entrada.
$('sair').onclick = async () => {
  try { await api('POST', '/auth/logout'); } catch { /* mesmo sem resposta, volta para o login */ }
  location.href = '/central/';
};
