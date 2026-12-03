// Central do TI — Terminal Pontual 1.0.
// JavaScript puro, sem etapa de build. Fala com a API descrita em docs/V1-CONTRATO.md.
//
// Regras que valem para o arquivo inteiro:
// - Nada que vem do servidor entra na página como HTML: sempre textContent (via el()).
// - Só salta na tela (toast) a notificação urgente que ainda não tinha sido vista.
//   Confirmações de ações do próprio administrador saem na linha de recado, dentro da tela.
// - A consulta periódica não redesenha formulário aberto e devolve o foco a quem o tinha.
'use strict';

// ================================================================= ícones
// Textos fixos deste arquivo; é o único uso de innerHTML e nunca recebe dado do servidor.
const IC = {
  search: '<circle cx="11" cy="11" r="7"/><path d="m20 20-3.5-3.5"/>', plus: '<path d="M12 5v14M5 12h14"/>', x: '<path d="M6 6l12 12M18 6 6 18"/>',
  check: '<path d="m5 12 5 5 9-10"/>', chevron: '<path d="m9 6 6 6-6 6"/>', baixo: '<path d="m6 9 6 6 6-6"/>',
  info: '<circle cx="12" cy="12" r="9"/><path d="M12 11v5M12 8h.01"/>',
  alert: '<path d="M12 4 3 20h18L12 4Z"/><path d="M12 10v4M12 17h.01"/>', bell: '<path d="M6 16V11a6 6 0 0 1 12 0v5l2 2H4l2-2Z"/><path d="M10 20a2 2 0 0 0 4 0"/>',
  monitor: '<rect x="3" y="4" width="18" height="12" rx="2"/><path d="M8 20h8M12 16v4"/>',
  wrench: '<path d="M14.5 6.5a4 4 0 0 0-5.3 5.3L4 17l3 3 5.2-5.2a4 4 0 0 0 5.3-5.3l-2.6 2.6-2-2 2.6-2.6Z"/>',
  lock: '<rect x="5" y="11" width="14" height="9" rx="2"/><path d="M8 11V8a4 4 0 0 1 8 0v3"/>',
  globe: '<circle cx="12" cy="12" r="9"/><path d="M3 12h18M12 3c3 3 3 15 0 18M12 3c-3 3-3 15 0 18"/>', window: '<rect x="3" y="5" width="18" height="14" rx="2"/><path d="M3 9h18"/>',
  history: '<path d="M4 12a8 8 0 1 0 2.5-5.8L4 8.5"/><path d="M4 4v4.5h4.5M12 8v4l3 2"/>', ban: '<circle cx="12" cy="12" r="9"/><path d="m6 6 12 12"/>',
  clock: '<circle cx="12" cy="12" r="9"/><path d="M12 7v5l3 2"/>', power: '<path d="M12 4v8"/><path d="M7 7a7 7 0 1 0 10 0"/>',
  offline: '<path d="M3 3l18 18"/><path d="M8.5 16.5a5 5 0 0 1 7 0"/><path d="M5 13a10 10 0 0 1 4-2.6M19 13a10 10 0 0 0-5.6-3"/><path d="M2 9.5a15 15 0 0 1 4.2-2.9M22 9.5a15 15 0 0 0-11.5-4.4"/><path d="M12 20h.01"/>',
  users: '<circle cx="9" cy="8" r="3.5"/><path d="M2.5 20a6.5 6.5 0 0 1 13 0"/><path d="M16 4.7a3.5 3.5 0 0 1 0 6.6M18 14.5a6.5 6.5 0 0 1 3.5 5.5"/>',
  logout: '<path d="M10 4H6a2 2 0 0 0-2 2v12a2 2 0 0 0 2 2h4"/><path d="M15 8l4 4-4 4M19 12H9"/>',
  shield: '<path d="M12 3 5 6v6c0 4.5 3 7.5 7 9 4-1.5 7-4.5 7-9V6l-7-3Z"/><path d="m9 12 2.2 2.2L15 10"/>',
  trash: '<path d="M4 7h16M10 11v6M14 11v6"/><path d="M6 7l1 12a2 2 0 0 0 2 2h6a2 2 0 0 0 2-2l1-12"/><path d="M9 7V5a1 1 0 0 1 1-1h4a1 1 0 0 1 1 1v2"/>',
  edit: '<path d="M4 20h4L19 9l-4-4L4 16v4Z"/><path d="m13.5 6.5 4 4"/>',
  video: '<rect x="3" y="6" width="13" height="12" rx="2"/><path d="m16 10 5-3v10l-5-3"/>',
  eye: '<path d="M2 12s3.6-7 10-7 10 7 10 7-3.6 7-10 7-10-7-10-7Z"/><circle cx="12" cy="12" r="3"/>',
  eyeOff: '<path d="M3 3l18 18"/><path d="M10.6 5.1A10 10 0 0 1 12 5c6.4 0 10 7 10 7a17 17 0 0 1-3.2 4.1M6.6 6.6C3.7 8.3 2 12 2 12s3.6 7 10 7a9.6 9.6 0 0 0 5.4-1.6"/><path d="M9.9 9.9a3 3 0 0 0 4.2 4.2"/>',
  moon: '<path d="M20 14.5A8 8 0 0 1 9.5 4a8 8 0 1 0 10.5 10.5Z"/>',
  grid: '<rect x="3" y="3" width="7" height="7" rx="1.5"/><rect x="14" y="3" width="7" height="7" rx="1.5"/><rect x="3" y="14" width="7" height="7" rx="1.5"/><rect x="14" y="14" width="7" height="7" rx="1.5"/>',
  apps: '<rect x="5" y="2" width="14" height="20" rx="2.5"/><path d="M11 18h2"/>',
  sparkle: '<path d="M12 3l1.8 5.2L19 10l-5.2 1.8L12 17l-1.8-5.2L5 10l5.2-1.8L12 3Z"/><path d="M19 16v4M17 18h4"/>',
  key: '<circle cx="7.5" cy="15.5" r="4"/><path d="m10.5 12.5 9-9M16 7l3 3M14 9l2 2"/>',
  recolher: '<path d="m11 17-5-5 5-5M18 17l-5-5 5-5"/>',
  qr: '<rect x="3" y="3" width="7" height="7"/><rect x="14" y="3" width="7" height="7"/><rect x="3" y="14" width="7" height="7"/><path d="M14 14h3v3h-3zM20 14v.01M14 20h.01M17 20h4v-3"/>',
  sun: '<circle cx="12" cy="12" r="4"/><path d="M12 2v2M12 20v2M2 12h2M20 12h2M4.9 4.9l1.4 1.4M17.7 17.7l1.4 1.4M4.9 19.1l1.4-1.4M17.7 6.3l1.4-1.4"/>',
};
function ic(nome, tam = 18) {
  const s = document.createElement('span');
  s.innerHTML = `<svg width="${tam}" height="${tam}" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true">${IC[nome]}</svg>`;
  return s.firstChild;
}
// Marcadores data-ic viram ícones: dentro do elemento, se for <i>; no lugar dele, se for <span>.
for (const alvo of document.querySelectorAll('[data-ic]')) {
  const icone = ic(alvo.dataset.ic, Number(alvo.dataset.tam) || 18);
  if (alvo.tagName === 'I') alvo.replaceChildren(icone); else alvo.replaceWith(icone);
}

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
const CORES = ['#0d47a1', '#1976d2', '#2e9e5b', '#0f9d76', '#0c8fd0', '#2e416d', '#4f6fcf', '#0f766e'];
const GRUPOS = ['Bancos e promotoras', 'Comunicação', 'Pontual e ferramentas'];
const FUNCOES = { superadmin: 'Superadministrador', admin: 'Administrador', support: 'Suporte', auditor: 'Auditor' };
const FUNCAO_DICA = {
  superadmin: 'Faz tudo, inclusive criar outros administradores.',
  admin: 'Gerencia máquinas, sites, programas, manutenção e alertas.',
  support: 'Acompanha as máquinas e resolve alertas. Não altera sites nem programas.',
  auditor: 'Só consulta: máquinas, alertas e o registro de auditoria.',
};
const ESTADOS = {
  // cor: fundo da etiqueta no desenho do escritório (texto branco por cima; igual nos dois temas).
  // tinta e fundo: ícone dos cartões de números; são variáveis para acompanhar o modo escuro.
  online: { rotulo: 'Online', selo: 'online', ic: 'power', cor: '#15803d', tinta: 'var(--verde-700)', fundo: 'var(--verde-100)', sala: 'online' },
  alert: { rotulo: 'Com alerta', selo: 'alerta', ic: 'alert', cor: '#b45309', tinta: 'var(--ambar-700)', fundo: 'var(--ambar-100)', sala: 'alerta' },
  offline: { rotulo: 'Offline', selo: 'offline', ic: 'ban', cor: '#64748b', tinta: 'var(--suave)', fundo: 'var(--cinza-100)', sala: 'offline' },
  maintenance: { rotulo: 'Em manutenção', selo: 'manutencao', ic: 'wrench', cor: '#3730a3', tinta: 'var(--indigo-700)', fundo: 'var(--indigo-100)', sala: 'manutencao' },
  pending: { rotulo: 'Aguardando aprovação', selo: 'pendente', ic: 'clock', cor: '#b45309', tinta: 'var(--ambar-700)', fundo: 'var(--ambar-100)', sala: 'offline' },
};
const estadoDe = (d) => ESTADOS[d.state] || ESTADOS.offline;

const texto = (v) => (v === null || v === undefined ? '' : String(v));
const somaHash = (s) => { let h = 0; for (const c of texto(s)) h = (h * 31 + c.charCodeAt(0)) >>> 0; return h; };
const cor = (nome) => CORES[somaHash(nome) % CORES.length];
const iniciais = (nome) => { const p = texto(nome).trim().split(/\s+/).filter(Boolean); if (!p.length) return '?'; return (p[0][0] + (p[1] ? p[1][0] : p[0][1] || '')).toUpperCase(); };
const avatar = (nome, classe = '') => el('span', { className: `avatar ${classe}`, textContent: iniciais(nome), style: `background:${cor(nome)}`, 'aria-hidden': 'true' });
// "Todas as atendentes" vai em minúsculas no meio de uma frase; nome de pessoa, não.
const noMeio = (frase) => (/atendente/i.test(frase) ? frase.toLowerCase() : frase);
const selo = (classe, rotulo) => el('span', { className: `selo s-${classe}`, textContent: rotulo });
const primeiro = (nome) => texto(nome).trim().split(/\s+/)[0] || '';
const nomeDe = (d) => texto(d.attendantName).trim() || texto(d.hostname) || 'Máquina sem nome';
const saudar = () => { const h = new Date().getHours(); return h < 12 ? 'Bom dia' : h < 18 ? 'Boa tarde' : 'Boa noite'; };
const plural = (n, um, varios) => `${n} ${n === 1 ? um : varios}`;

const hhmm = (d) => d.toLocaleTimeString('pt-BR', { hour: '2-digit', minute: '2-digit' });
// O contrato manda datas em UTC; se vier uma sem fuso, é lida como UTC, e não como hora local.
function dataDe(iso) {
  if (!iso) return null;
  const d = new Date(typeof iso === 'string' && /^d{4}-dd-ddT[d:.]+$/.test(iso) ? `${iso}Z` : iso);
  return Number.isNaN(d.getTime()) ? null : d;
}
function mesmoDia(a, b) { return a.getFullYear() === b.getFullYear() && a.getMonth() === b.getMonth() && a.getDate() === b.getDate(); }
function quando(iso) {
  const d = dataDe(iso);
  if (!d) return 'Sem data';
  const hoje = new Date(), ontem = new Date(hoje.getTime() - 86400000);
  if (mesmoDia(d, hoje)) return `Hoje, ${hhmm(d)}`;
  if (mesmoDia(d, ontem)) return `Ontem, ${hhmm(d)}`;
  return `${d.toLocaleDateString('pt-BR')}, ${hhmm(d)}`;
}
function quandoCurto(iso) {
  const d = dataDe(iso);
  if (!d) return '';
  return mesmoDia(d, new Date()) ? hhmm(d) : `${d.toLocaleDateString('pt-BR', { day: '2-digit', month: '2-digit' })} ${hhmm(d)}`;
}
function haQuanto(iso) {
  const d = dataDe(iso);
  if (!d) return 'nunca';
  const s = Math.max(1, Math.round((Date.now() - d.getTime()) / 1000));
  if (s < 60) return `há ${s} s`;
  if (s < 3600) return `há ${Math.floor(s / 60)} min`;
  if (s < 86400) return `há ${Math.floor(s / 3600)} h`;
  return `há ${plural(Math.floor(s / 86400), 'dia', 'dias')}`;
}
function duracao(ms) {
  const min = Math.max(0, Math.floor(ms / 60000));
  return min < 60 ? `${min} min` : `${Math.floor(min / 60)} h ${String(min % 60).padStart(2, '0')} min`;
}

// Troca os filhos de um elemento e devolve o foco a quem o tinha (pela marca data-k),
// para a atualização periódica não atrapalhar quem navega pelo teclado.
function comFoco(alvo, fazer) {
  const ativo = document.activeElement;
  const chave = ativo && ativo !== document.body && alvo.contains(ativo) ? ativo.dataset.k : null;
  let ini = null, fim = null;
  if (chave && typeof ativo.selectionStart === 'number') { ini = ativo.selectionStart; fim = ativo.selectionEnd; }
  fazer();
  if (!chave) return;
  const novo = [...alvo.querySelectorAll('[data-k]')].find((n) => n.dataset.k === chave);
  if (!novo || novo.disabled) return;
  novo.focus({ preventScroll: true });
  if (ini !== null) { try { novo.setSelectionRange(ini, fim); } catch { /* campo sem seleção */ } }
}
const trocar = (alvo, filhos) => comFoco(alvo, () => alvo.replaceChildren(...filhos.filter(Boolean)));

// ================================================================== estado
const S = {};
function zerarEstado() {
  Object.assign(S, {
    me: null, secao: 'visao', visao: 'lista', sel: null, aba: 'resumo', fTipo: 'Todos',
    devices: null, alerts: null, notifs: null, items: null, observed: null, chrome: null, aplicativos: null, audit: null, admins: null,
    erro: {}, mut: 0, hist: { id: null, linhas: null, erro: null }, notas: { id: null, linhas: null, erro: null, cor: 'yellow' },
    rascunho: new Map(), erroLinha: new Map(), novas: new Set(), notifInicial: true,
    verificacao: null, assin: {}, pendente: false, focoAntes: null, marcando: false,
  });
}
zerarEstado();
const pode = (codigo) => Boolean(S.me && Array.isArray(S.me.permissions) && S.me.permissions.includes(codigo));
const aprovadas = () => (S.devices || []).filter((d) => d.state !== 'pending');
const maquina = (id) => (S.devices || []).find((d) => d.id === id) || null;
// Só redesenha uma área quando os dados dela mudaram.
function mudou(chave, valor) {
  const assinatura = JSON.stringify(valor);
  if (S.assin[chave] === assinatura) return false;
  S.assin[chave] = assinatura;
  return true;
}

// ===================================================================== API
class ErroApi extends Error {
  constructor(status, mensagem) { super(mensagem); this.status = status; }
}
const ERRO_PADRAO = {
  400: 'O servidor recusou o pedido. Confira os dados e tente de novo.',
  401: 'Sua sessão terminou. Entre de novo.',
  403: 'A sua função não permite fazer isso.',
  404: 'Não encontrado. O item pode ter sido removido por outra pessoa.',
  409: 'Não foi possível concluir: a situação mudou. Atualize e tente de novo.',
  413: 'Os dados enviados são grandes demais.',
  429: 'Muitas tentativas em pouco tempo. Aguarde um minuto e tente de novo.',
  500: 'O servidor encontrou um erro. Tente de novo em instantes.',
};
function marcarConexao(ok) {
  $('faixa-rede').hidden = ok;
}
async function api(metodo, caminho, corpo, extra) {
  const opcoes = { method: metodo, credentials: 'same-origin', headers: { Accept: 'application/json' } };
  if (metodo !== 'GET') opcoes.headers['X-Pontual'] = '1';
  if (extra) Object.assign(opcoes.headers, extra);
  if (corpo !== undefined) { opcoes.headers['Content-Type'] = 'application/json'; opcoes.body = JSON.stringify(corpo); }
  let resposta;
  try {
    resposta = await fetch(`/api/v1${caminho}`, opcoes);
  } catch {
    marcarConexao(false);
    throw new ErroApi(0, 'Sem conexão com o servidor. Tente de novo em instantes.');
  }
  marcarConexao(true);
  let dados = null;
  if (resposta.status !== 204) {
    const bruto = await resposta.text().catch(() => '');
    if (bruto) { try { dados = JSON.parse(bruto); } catch { dados = null; } }
  }
  if (resposta.ok) return dados;
  // Ação sensível: o servidor pediu a senha de novo e/ou o motivo. Pergunta e reenvia.
  if ((resposta.status === 428 || resposta.status === 403) && dados && typeof dados.need === 'string') {
    const pedido = await pedirPasso(dados.need.split(','), resposta.status === 403 ? dados.error : '', extra);
    if (!pedido) throw new ErroApi(499, 'Ação cancelada.');
    return api(metodo, caminho, corpo, pedido);
  }
  const mensagem =(dados && typeof dados.error === 'string' && dados.error.trim())
    || ERRO_PADRAO[resposta.status] || `O servidor respondeu com o erro ${resposta.status}.`;
  // Qualquer 401 depois de entrar significa que a sessão acabou: volta ao login.
  if (resposta.status === 401 && S.me && caminho !== '/auth/login') sessaoPerdida();
  throw new ErroApi(resposta.status, mensagem);
}

const FONTES = {
  devices: ['/devices', 'devices.read'], alerts: ['/alerts', 'alerts.read'], notifs: ['/notifications', 'devices.read'],
  items: ['/items', 'apps.read'], observed: ['/observed-hosts', 'apps.read'], chrome: ['/chrome-sites', 'apps.read'], aplicativos: ['/device-apps', 'apps.read'],
  audit: ['/audit', 'audit.read'], admins: ['/admins', 'admins.manage'],
  // A seção Assistente carrega os próprios dados (assistente.js); esta linha só diz qual permissão a abre.
  assistente: ['/assistant', 'config.read'],
};
// Busca as listas pedidas. Se o administrador alterou algo enquanto a busca corria,
// o resultado é descartado para não desfazer na tela o que ele acabou de fazer.
async function carregar(...nomes) {
  const versao = S.mut, eu = S.me;
  const permitidos = nomes.filter((n) => pode(FONTES[n][1]));
  const respostas = await Promise.allSettled(permitidos.map((n) => api('GET', FONTES[n][0])));
  if (S.me !== eu || versao !== S.mut) return;
  respostas.forEach((r, i) => {
    const nome = permitidos[i];
    if (r.status === 'fulfilled') {
      S[nome] = Array.isArray(r.value) ? r.value : [];
      S.erro[nome] = null;
      if (nome === 'notifs') conferirUrgentes();
      if (nome === 'alerts') avisarChamadas();
    } else if (r.reason.status !== 401) {
      S.erro[nome] = r.reason.message;
    }
  });
}
async function carregarHistorico(id) {
  if (!pode('usage.read')) return;
  if (S.hist.id !== id) S.hist = { id, linhas: null, erro: null };
  try {
    const linhas = await api('GET', `/devices/${encodeURIComponent(id)}/history`);
    if (S.hist.id === id) { S.hist.linhas = Array.isArray(linhas) ? linhas : []; S.hist.erro = null; }
  } catch (e) {
    if (S.hist.id === id && e.status !== 401) S.hist.erro = e.message;
  }
}

// Notas adesivas da atendente (aba "Notas" da máquina). Cada leitura fica na auditoria, então só busca ao abrir a aba
// e depois de enviar ou retirar um recado; não entra na atualização automática da Central.
async function carregarNotas(id) {
  if (!pode('usage.read.individual')) return;
  if (S.notas.id !== id) S.notas = { id, linhas: null, erro: null, cor: S.notas.cor };
  try {
    const linhas = await api('GET', `/devices/${encodeURIComponent(id)}/notes`);
    if (S.notas.id === id) { S.notas.linhas = Array.isArray(linhas) ? linhas : []; S.notas.erro = null; }
  } catch (e) {
    if (S.notas.id === id && e.status !== 401) S.notas.erro = e.message;
  }
}
// O texto de uma nota chega em blocos (parágrafo ou item de lista) com trechos formatados; nunca é HTML.
const CORES_NOTA = [['yellow', 'Amarelo'], ['green', 'Verde'], ['pink', 'Rosa'], ['purple', 'Roxo'], ['blue', 'Azul'], ['gray', 'Cinza'], ['charcoal', 'Grafite']];
function textoDaNota(conteudo) {
  const filhos = [];
  let lista = null;
  for (const b of Array.isArray(conteudo) ? conteudo : []) {
    const linha = el(b && b.t === 'li' ? 'li' : 'div');
    for (const r of b && Array.isArray(b.r) ? b.r : []) {
      if (!r || typeof r.s !== 'string') continue;
      let no = document.createTextNode(r.s);
      for (const [bit, tag] of [[8, 's'], [4, 'u'], [2, 'i'], [1, 'b']]) if (r.f & bit) no = el(tag, {}, no);
      linha.append(no);
    }
    if (!linha.childNodes.length) linha.append(el('br'));
    if (b && b.t === 'li') { if (!lista) { lista = el('ul'); filhos.push(lista); } lista.append(linha); } else { lista = null; filhos.push(linha); }
  }
  return filhos;
}

// Executa uma ação do administrador: bloqueia o botão, recarrega o que mudou,
// redesenha e mostra a confirmação (ou o erro do servidor) na linha de recado.
/** Papel de parede de um computador: a imagem vai no corpo, com o nome no cabeçalho (como os documentos da Central Neural). */
async function enviarPapelDeParede(id, arquivo) {
  let resposta;
  try {
    resposta = await fetch(`/api/v1/devices/${encodeURIComponent(id)}/wallpaper`, { method: 'PUT', credentials: 'same-origin',
      headers: { Accept: 'application/json', 'X-Pontual': '1', 'X-File-Name': encodeURIComponent(arquivo.name), 'Content-Type': 'application/octet-stream' }, body: arquivo });
  } catch {
    marcarConexao(false);
    throw new ErroApi(0, 'Sem conexão com o servidor. Tente de novo em instantes.');
  }
  marcarConexao(true);
  let dados = null;
  try { dados = await resposta.json(); } catch { dados = null; }
  if (resposta.ok) return dados;
  throw new ErroApi(resposta.status, (dados && dados.error) || (resposta.status === 413 ? 'A imagem é grande demais.' : `O servidor respondeu com o erro ${resposta.status}.`));
}

async function agir(botao, fazer, { recarregar = [], ok = '' } = {}) {
  if (botao) botao.disabled = true;
  try {
    await fazer();
    S.mut += 1;
    if (recarregar.length) await carregar(...recarregar);
    desenhar();
    if (ok) recado(ok);
    return true;
  } catch (e) {
    if (e.status !== 401) recado(e.message, true);
    return false;
  } finally {
    if (botao && botao.isConnected) botao.disabled = false;
  }
}

// ======================================================== telas de entrada
function mostrarTela(nome) {
  for (const id of ['carga', 'rede', 'setup', 'login', 'conta']) $(`tela-${id}`).hidden = id !== nome;
  $('app-ad').hidden = nome !== 'app';
  // O botão do tema solto no canto é só das telas de entrada; na Central ele fica no cabeçalho.
  $('tema-entrada').hidden = nome === 'app';
}
let novaTentativa = null;
async function iniciar() {
  clearTimeout(novaTentativa);
  try {
    const situacao = await api('GET', '/setup/status');
    if (situacao && situacao.needsSetup) { mostrarTela('setup'); $('setup-nome').focus(); return; }
    let eu = null;
    try { eu = await api('GET', '/auth/me'); } catch (e) { if (e.status !== 401) throw e; }
    if (!eu) { mostrarLogin(); return; }
    await entrar(eu);
  } catch (e) {
    $('rede-texto').textContent = e.status === 0
      ? 'Não foi possível falar com o servidor do Terminal Pontual. Uma nova tentativa é feita sozinha a cada poucos segundos.'
      : `${e.message} Uma nova tentativa é feita sozinha a cada poucos segundos.`;
    mostrarTela('rede');
    novaTentativa = setTimeout(iniciar, 4000);
  }
}
$('rede-tentar').onclick = () => { mostrarTela('carga'); iniciar(); };

// Olho no campo Senha do login: mostra ou esconde o que foi digitado, sem tirar o cursor do campo.
function verSenhaLogin(mostrar) {
  const campo = $('login-senha'), botao = $('login-ver-senha');
  campo.type = mostrar ? 'text' : 'password';
  const rotulo = mostrar ? 'Esconder a senha' : 'Mostrar a senha';
  botao.setAttribute('aria-pressed', String(mostrar));
  botao.setAttribute('aria-label', rotulo); botao.title = rotulo;
  botao.replaceChildren(ic(mostrar ? 'eyeOff' : 'eye'));
}
$('login-ver-senha').addEventListener('mousedown', (e) => e.preventDefault());
$('login-ver-senha').onclick = () => {
  verSenhaLogin($('login-senha').type === 'password');
  $('login-senha').focus();
};

function mostrarLogin(aviso = '') {
  $('login-recado').textContent = aviso; $('login-recado').hidden = !aviso;
  $('login-erro').hidden = true; $('login-senha').value = ''; verSenhaLogin(false);
  mostrarTela('login');
  ($('login-email').value ? $('login-senha') : $('login-email')).focus();
}
function falharEm(id, mensagem) { $(id).textContent = mensagem; $(id).hidden = false; }

$('form-setup').addEventListener('submit', async (e) => {
  e.preventDefault();
  const nome = $('setup-nome').value.trim(), email = $('setup-email').value.trim(), senha = $('setup-senha').value;
  $('setup-erro').hidden = true;
  if (!nome) return falharEm('setup-erro', 'Informe o seu nome.');
  if (!/^\S+@\S+\.\S+$/.test(email)) return falharEm('setup-erro', 'Informe um e-mail válido.');
  if (senha.length < 10) return falharEm('setup-erro', 'A senha precisa ter no mínimo 10 caracteres.');
  if (senha !== $('setup-senha2').value) return falharEm('setup-erro', 'As duas senhas não são iguais.');
  const botao = e.target.querySelector('[type="submit"]');
  botao.disabled = true;
  try {
    await api('POST', '/setup', { name: nome, email, password: senha });
    $('setup-senha').value = ''; $('setup-senha2').value = '';
    try {
      await api('POST', '/auth/login', { email, password: senha });
      await entrar(await api('GET', '/auth/me'));
    } catch {
      $('login-email').value = email;
      mostrarLogin('Administrador criado. Entre com o e-mail e a senha que você acabou de definir.');
    }
  } catch (erro) {
    // 409: outra pessoa já criou o primeiro administrador.
    if (erro.status === 409) mostrarLogin(erro.message); else falharEm('setup-erro', erro.message);
  } finally { botao.disabled = false; }
});

$('form-login').addEventListener('submit', async (e) => {
  e.preventDefault();
  const email = $('login-email').value.trim(), senha = $('login-senha').value;
  $('login-erro').hidden = true; $('login-recado').hidden = true;
  if (!email || !senha) return falharEm('login-erro', 'Informe o e-mail e a senha.');
  const botao = e.target.querySelector('[type="submit"]');
  botao.disabled = true;
  try {
    await api('POST', '/auth/login', { email, password: senha });
    $('login-senha').value = ''; verSenhaLogin(false);
    await entrar(await api('GET', '/auth/me'));
  } catch (erro) {
    falharEm('login-erro', erro.status === 401 && erro.message === ERRO_PADRAO[401] ? 'E-mail ou senha incorretos.' : erro.message);
    $('login-senha').select();
  } finally { botao.disabled = false; }
});

// Adicionar conta pela tela de login: um superadministrador autoriza com o e-mail e a senha dele.
const CAMPOS_CONTA = ['conta-nome', 'conta-email', 'conta-senha', 'conta-senha2', 'conta-aut-email', 'conta-aut-senha'];
function dicaTipoConta() { $('conta-tipo-dica').textContent = FUNCAO_DICA[$('conta-tipo').value] || ''; }
$('conta-tipo').onchange = dicaTipoConta;
$('login-nova-conta').onclick = () => {
  for (const id of CAMPOS_CONTA) $(id).value = '';
  $('conta-tipo').value = 'admin'; dicaTipoConta();
  $('conta-erro').hidden = true;
  mostrarTela('conta');
  $('conta-nome').focus();
};
$('conta-voltar').onclick = () => { for (const id of CAMPOS_CONTA) $(id).value = ''; mostrarLogin(); };

$('form-conta').addEventListener('submit', async (e) => {
  e.preventDefault();
  const nome = $('conta-nome').value.trim(), email = $('conta-email').value.trim(), senha = $('conta-senha').value;
  const autEmail = $('conta-aut-email').value.trim(), autSenha = $('conta-aut-senha').value;
  $('conta-erro').hidden = true;
  if (!nome) return falharEm('conta-erro', 'Informe o nome de quem vai usar a conta.');
  if (!/^\S+@\S+\.\S+$/.test(email)) return falharEm('conta-erro', 'Informe um e-mail válido para a conta nova.');
  if (senha.length < 10) return falharEm('conta-erro', 'A senha precisa ter no mínimo 10 caracteres.');
  if (senha !== $('conta-senha2').value) return falharEm('conta-erro', 'As duas senhas não são iguais.');
  if (!autEmail || !autSenha) return falharEm('conta-erro', 'Informe o e-mail e a senha de um superadmin para autorizar.');
  const botao = e.target.querySelector('[type="submit"]');
  botao.disabled = true;
  try {
    await api('POST', '/auth/register', { name: nome, email, password: senha, role: $('conta-tipo').value, authEmail: autEmail, authPassword: autSenha });
    for (const id of CAMPOS_CONTA) $(id).value = '';
    $('login-email').value = email;
    mostrarLogin('Conta criada. Entre com o e-mail e a senha definidos.');
  } catch (erro) {
    falharEm('conta-erro', erro.message);
    if (erro.status === 401 || erro.status === 403) $('conta-aut-senha').select();
  } finally { botao.disabled = false; }
});

async function entrar(eu) {
  zerarEstado();
  S.me = eu;
  $('avisos').replaceChildren();
  esconderRecado();
  $('eu-avatar').textContent = iniciais(eu.name); $('eu-avatar').style.background = cor(eu.name);
  $('eu-nome').textContent = primeiro(eu.name) || eu.email;
  $('eu-funcao').textContent = eu.role === 'superadmin' ? 'Superadmin' : FUNCOES[eu.role] || texto(eu.role);
  $('eu').title = `${texto(eu.name)}, ${FUNCOES[eu.role] || texto(eu.role)}`;
  for (const b of document.querySelectorAll('.menu [data-secao]')) b.hidden = !pode(FONTES[SECOES[b.dataset.secao]][1]);
  $('sino').hidden = !pode('devices.read');
  $('ir-admins').hidden = !pode('admins.manage');
  $('nova-maquina').hidden = !pode('enrollment.create');
  $('novo-site').hidden = !pode('apps.websites.manage');
  $('novo-prog').hidden = !pode('apps.executables.propose');
  $('f-app').value = '';
  mostrarTela('app');
  irSecao('visao');
  estadoAvisoWindows = '';
  desenharAvisoWindows();
  await carregar('devices', 'alerts', 'notifs');
  desenhar();
  iniciarCiclo();
}
function encerrarLocal() {
  pararCiclo();
  for (const d of document.querySelectorAll('dialog[open]')) d.close();
  $('gaveta').hidden = true; $('gaveta-veu').hidden = true; fecharMenuEu();
  $('avisos').replaceChildren();
  zerarEstado();
}
function sessaoPerdida() {
  if (!S.me) return;
  encerrarLocal();
  mostrarLogin('Sua sessão terminou. Entre de novo.');
}
async function sair() {
  try { await api('POST', '/auth/logout'); } catch (e) { if (e.status === 0) { recado('Sem conexão com o servidor. Não foi possível sair agora.', true); return; } }
  if (!S.me) return;
  encerrarLocal();
  mostrarLogin('Você saiu da Central do TI.');
}

// ======================================================== ciclo de consulta
// Com a aba da Central em segundo plano, o navegador segura os relógios da página e a consulta passa a
// sair só uma vez por minuto: o chamado do TI chegaria atrasado. O relógio de um worker não sofre isso.
const relogioWorker = (() => {
  try {
    const w = new Worker(URL.createObjectURL(new Blob(['onmessage = (e) => setTimeout(() => postMessage(e.data[0]), e.data[1]);'], { type: 'text/javascript' })));
    w.fila = new Map(); w.conta = 0;
    w.onmessage = (e) => { const f = w.fila.get(e.data); w.fila.delete(e.data); if (f) f(); };
    return w;
  } catch { return null; }
})();
// Chama f depois de ms; devolve a função que cancela.
function depois(ms, f) {
  if (!relogioWorker) { const t = setTimeout(f, ms); return () => clearTimeout(t); }
  const id = ++relogioWorker.conta;
  relogioWorker.fila.set(id, f); relogioWorker.postMessage([id, ms]);
  return () => relogioWorker.fila.delete(id);
}
let cicloAtual = 0, relogioCiclo = null, volta = 0;
function pararCiclo() { cicloAtual += 1; if (relogioCiclo) relogioCiclo(); relogioCiclo = null; }
function iniciarCiclo() {
  pararCiclo();
  const meu = cicloAtual;
  const passo = async () => {
    if (meu !== cicloAtual || !S.me) return;
    volta += 1;
    await atualizar(volta % 3 === 0);
    if (meu === cicloAtual && S.me) relogioCiclo = depois(4000, passo);
  };
  relogioCiclo = depois(4000, passo);
}
// Máquinas, alertas, notificações, sites nos navegadores e aplicativos a cada 4 s. O resto, só o que está na tela, a cada 12 s.
async function atualizar(lento) {
  const nomes = ['devices', 'alerts', 'notifs', 'chrome', 'aplicativos'];
  if (lento) {
    if (S.secao === 'apps' || (S.sel && S.aba === 'acesso')) nomes.push('items', 'observed');
    if (S.secao === 'auditoria') nomes.push('audit');
    if (S.secao === 'admins') nomes.push('admins');
  }
  const tarefas = [carregar(...nomes)];
  if (S.sel && S.aba === 'historico') tarefas.push(carregarHistorico(S.sel));
  await Promise.all(tarefas);
  if (!S.me) return;
  if (S.secao === 'notificacoes') marcarLidas();
  desenharAvisoWindows();   // a permissão pode mudar pelo cadeado do navegador
  if (document.querySelector('dialog[open]')) S.pendente = true; else desenhar();
}

// ============================================== recado (linha dentro da tela)
let relogioRecado = null;
function esconderRecado() { clearTimeout(relogioRecado); $('recado').hidden = true; $('gaveta-recado').hidden = true; }
function recado(mensagem, falhou = false) {
  esconderRecado();
  if (S.sel) {
    const alvo = $('gaveta-recado');
    alvo.replaceChildren(ic(falhou ? 'alert' : 'check', 18), el('span', { textContent: mensagem }));
    alvo.classList.toggle('falhou', falhou); alvo.hidden = false;
  } else {
    $('recado-icone').replaceChildren(ic(falhou ? 'alert' : 'check', 18));
    $('recado-texto').textContent = mensagem;
    $('recado').classList.toggle('falhou', falhou); $('recado').hidden = false;
  }
  relogioRecado = setTimeout(esconderRecado, falhou ? 12000 : 6000);
}
$('recado-fechar').onclick = esconderRecado;

// ============================================== avisos que saltam (urgentes)
// Guarda no navegador quais notificações urgentes já saltaram, para não repetir ao recarregar.
const CHAVE_VISTAS = 'pontual.central.urgentes-vistas';
function lerVistas() { try { return new Set(JSON.parse(localStorage.getItem(CHAVE_VISTAS) || '[]')); } catch { return new Set(); } }
function gravarVistas(vistas) { try { localStorage.setItem(CHAVE_VISTAS, JSON.stringify([...vistas].slice(-300))); } catch { /* sem armazenamento: só não lembra */ } }
function conferirUrgentes() {
  const vistas = lerVistas();
  const novas = (S.notifs || []).filter((n) => n.urgent === true && !n.read && !vistas.has(n.id));
  if (novas.length) { for (const n of novas) vistas.add(n.id); gravarVistas(vistas); }
  // Ao entrar, no máximo as três mais recentes; depois, cada uma que chegar.
  const mostrar = S.notifInicial ? novas.slice(0, 3) : novas;
  S.notifInicial = false;
  for (const n of mostrar.reverse()) saltar(n);
}
// Um diálogo aberto deixa o resto da página inerte e escurecido. Para o aviso urgente
// continuar visível e clicável, a caixa de avisos acompanha o diálogo que estiver aberto.
function lugarDosAvisos() {
  const abertos = document.querySelectorAll('dialog[open]');
  const lugar = abertos.length ? abertos[abertos.length - 1] : document.body;
  if ($('avisos').parentNode !== lugar) lugar.append($('avisos'));
}
for (const d of document.querySelectorAll('dialog')) new MutationObserver(lugarDosAvisos).observe(d, { attributes: true, attributeFilter: ['open'] });
function saltar(n) {
  const ver = el('button', { type: 'button', textContent: 'Ver alertas' });
  const fechar = el('button', { type: 'button', className: 'fechar-toast', textContent: 'Dispensar' });
  const caixa = el('div', { className: 'toast urgente', role: 'alert' }, ic('alert', 20),
    el('div', {}, el('span', { textContent: texto(n.text) }), el('div', {}, pode('alerts.read') ? ver : null, fechar)));
  ver.onclick = () => { caixa.remove(); for (const d of document.querySelectorAll('dialog[open]')) d.close(); fecharGaveta(); irSecao('alertas'); };
  fechar.onclick = () => caixa.remove();
  lugarDosAvisos();
  $('avisos').prepend(caixa);
  while ($('avisos').children.length > 4) $('avisos').lastChild.remove();
  setTimeout(() => caixa.remove(), 9000);
}
async function marcarLidas() {
  if (S.marcando || !S.notifs) return;
  const naoLidas = S.notifs.filter((n) => !n.read);
  if (!naoLidas.length) return;
  for (const n of naoLidas) S.novas.add(n.id);   // continuam marcadas como "Nova" enquanto a tela está aberta
  S.marcando = true;
  try {
    const ate = Math.max(...naoLidas.map((n) => n.id));
    await api('POST', '/notifications/read', { upTo: ate });
    for (const n of S.notifs || []) if (n.id <= ate) n.read = true;
  } catch { /* tenta de novo na próxima consulta */ } finally { S.marcando = false; }
  if (S.me) { desenharTopo(); if (S.secao === 'notificacoes') desenharNotificacoes(); }
}

// ================================= aviso do Windows (só quando a atendente chama o TI)
// É a notificação do próprio navegador, que aparece por cima de qualquer janela, como a do WhatsApp Web.
// Só o "Chamou o TI" usa esse aviso; nada mais sobe por cima das outras telas. Cada chamado avisa uma vez;
// se a atendente chamar de novo com o alerta ainda aberto, o servidor renova a hora do alerta e o aviso sai outra vez.
const CHAVE_CHAMADAS = 'pontual.central.chamadas-avisadas';
const TEXTO_CHAMADO = 'Chamou o TI';
function avisarChamadas() {
  let feitos;
  try { feitos = JSON.parse(localStorage.getItem(CHAVE_CHAMADAS) || '{}') || {}; } catch { feitos = {}; }
  const agora = Date.now();
  let mudou = false;
  for (const a of S.alerts || []) {
    if (a.text !== TEXTO_CHAMADO) continue;
    const d = dataDe(a.at);
    if (!d || (feitos[a.id] || 0) >= d.getTime()) continue;
    feitos[a.id] = d.getTime(); mudou = true;
    // Chamado de mais de 10 minutos (a Central estava fechada na hora) fica só na lista de alertas.
    if (agora - d.getTime() < 10 * 60000) notificarChamado(a);
  }
  if (!mudou) return;
  const abertos = new Set((S.alerts || []).map((a) => a.id));
  for (const id of Object.keys(feitos)) if (!abertos.has(id)) delete feitos[id];
  try { localStorage.setItem(CHAVE_CHAMADAS, JSON.stringify(feitos)); } catch { /* sem armazenamento: só não lembra */ }
}
function avisoWindowsPossivel() { return 'Notification' in window && window.isSecureContext; }
function abrirAlertasPeloAviso() {
  if (!S.me) return;
  for (const d of document.querySelectorAll('dialog[open]')) d.close();
  fecharGaveta(); irSecao('alertas');
}
// O Opera GX segura até a troca de aba o aviso mostrado por service worker e o que usa "renotify" (provado em
// 03/12/2026 com o banco de notificações do Windows). O aviso direto da página, sem renotify, sai na hora.
// Uma versão anterior registrou o service worker sw-avisos.js: aqui ele é removido de quem ainda o tem.
if ('serviceWorker' in navigator) {
  navigator.serviceWorker.getRegistrations()
    .then((rs) => { for (const r of rs) if (r.active && /\/central\/sw-avisos\.js$/.test(r.active.scriptURL)) r.unregister(); })
    .catch(() => { /* sem acesso: nada a remover */ });
}
function notificarChamado(a, teste = false) {
  if (!avisoWindowsPossivel() || Notification.permission !== 'granted') return;
  const titulo = teste ? 'Teste: aviso do Windows ligado' : `${texto(a.deviceLabel)} chamou o TI`;
  const opcoes = {
    body: teste ? 'É assim que vai aparecer quando uma atendente chamar o TI.' : 'Pediu ajuda pelo Terminal. Clique para ver os alertas.',
    // Sem "renotify": o Opera GX segura até a troca de aba todo aviso que usa essa opção (provado em 03/12/2026).
    // Por isso cada chamada tem a própria etiqueta (alerta + hora): uma nova chamada da mesma atendente gera balão novo.
    tag: teste ? `chamado-teste-${Date.now()}` : `chamado-${a.id}-${dataDe(a.at)?.getTime() || Date.now()}`, requireInteraction: !teste, data: { teste },
  };
  try {
    const n = new Notification(titulo, opcoes);
    n.onclick = () => { window.focus(); n.close(); if (!teste) abrirAlertasPeloAviso(); };
  } catch { /* navegador recusou: o chamado continua na lista de alertas */ }
}
// Linha na tela de Alertas que diz se o aviso está ligado neste navegador e, se não estiver, como ligar.
let estadoAvisoWindows = '';
function desenharAvisoWindows() {
  const caixa = $('aviso-windows');
  if (!caixa) return;
  const estado = !avisoWindowsPossivel() ? 'inseguro' : Notification.permission;
  if (estado === estadoAvisoWindows) return;
  estadoAvisoWindows = estado;
  let filhos;
  if (estado === 'granted') {
    const testar = el('button', { type: 'button', className: 'btn claro p', textContent: 'Testar' });
    testar.onclick = () => notificarChamado(null, true);
    filhos = [ic('bell', 18), el('span', { textContent: 'Aviso do Windows ligado neste navegador: quando uma atendente chamar o TI, ele aparece por cima de qualquer tela.' }), testar];
  } else if (estado === 'default') {
    const ligar = el('button', { type: 'button', className: 'btn p', textContent: 'Ligar aviso' });
    ligar.onclick = async () => {
      try { await Notification.requestPermission(); } catch { /* navegador antigo */ }
      estadoAvisoWindows = ''; desenharAvisoWindows();
      if (Notification.permission === 'granted') notificarChamado(null, true);
    };
    filhos = [ic('bell', 18), el('span', { textContent: 'Ligue o aviso do Windows para saber na hora, mesmo com outra janela na frente, quando uma atendente chamar o TI.' }), ligar];
  } else if (estado === 'denied') {
    filhos = [ic('alert', 18), el('span', { textContent: 'O navegador bloqueou os avisos desta página. Clique no cadeado (ou no "Não seguro") ao lado do endereço, libere "Notificações" e recarregue a página.' })];
  } else {
    const ua = navigator.userAgent, flags = /OPR\//.test(ua) ? 'opera://flags' : /Edg\//.test(ua) ? 'edge://flags' : 'chrome://flags';
    filhos = [ic('alert', 18), el('span', { textContent: `Para o aviso do Windows funcionar neste computador: abra ${flags}, procure "Insecure origins treated as secure", escreva ${location.origin}, escolha Enabled e reinicie o navegador. Depois volte aqui e clique em Ligar aviso.` })];
  }
  caixa.classList.toggle('falhou', estado === 'denied' || estado === 'inseguro');
  caixa.replaceChildren(...filhos);
  caixa.hidden = false;
}

// ============================================================== navegação
// Troca de página: a página nova entra subindo e os blocos dela aparecem em cascata (CSS .pagina-entra).
// A classe sai ao terminar, para não deixar transform no painel (atrapalharia o que é position: fixed dentro dele).
function animarPagina(p) {
  clearTimeout(p._fimEntrada);
  p.classList.remove('pagina-entra');
  void p.offsetWidth;   // reinicia a animação mesmo se a página anterior ainda estava entrando
  p.classList.add('pagina-entra');
  p._fimEntrada = setTimeout(() => p.classList.remove('pagina-entra'), 800);
}
const SECOES = { visao: 'devices', apps: 'items', chrome: 'chrome', aplicativos: 'aplicativos', alertas: 'alerts', notificacoes: 'notifs', assistente: 'assistente', auditoria: 'audit', admins: 'admins' };
function irSecao(secao) {
  if (!pode(FONTES[SECOES[secao]][1])) secao = 'visao';
  if (S.secao === 'notificacoes' && secao !== 'notificacoes') S.novas.clear();
  const mudou = S.secao !== secao;
  S.secao = secao;
  S.assin = {};
  for (const b of document.querySelectorAll('.menu [data-secao]')) { if (b.dataset.secao === secao) b.setAttribute('aria-current', 'page'); else b.removeAttribute('aria-current'); }
  for (const p of document.querySelectorAll('[data-painel]')) {
    p.hidden = p.dataset.painel !== secao;
    if (!p.hidden && mudou) animarPagina(p);
  }
  esconderRecado();
  desenhar();
  window.scrollTo(0, 0);
  const extras = { apps: ['items', 'observed'], chrome: ['chrome'], aplicativos: ['aplicativos'], auditoria: ['audit'], admins: ['admins'] }[secao];
  if (extras) carregar(...extras).then(() => { if (S.secao === secao) desenhar(); });
  if (secao === 'notificacoes') marcarLidas();
  if (secao === 'assistente') Assistente.abrir();
}
for (const b of document.querySelectorAll('.menu [data-secao]')) b.onclick = () => irSecao(b.dataset.secao);
$('sino').onclick = () => irSecao('notificacoes');

// Modo escuro: a escolha fica gravada neste navegador (ver tema.js).
// O ícone é a animação do sol e da lua (tema-anim.js), que toca no clique; sem ela, ficam os ícones parados.
const animTema = new Map();
function desenharBotoesTema(animar = false) {
  const escuro = Tema.atual() === 'escuro';
  for (const b of [$('tema'), $('tema-entrada')]) {
    const tam = b.id === 'tema' ? 18 : 20;
    if (!animTema.has(b)) animTema.set(b, window.TemaAnim ? TemaAnim.criar(tam, escuro) : null);
    const anim = animTema.get(b);
    if (anim) anim.ir(escuro, animar);
    b.replaceChildren(anim ? anim.caixa : ic(escuro ? 'sun' : 'moon', tam));
    if (b.id === 'tema') b.append(el('span', { className: 'rot' }, escuro ? 'Modo claro' : 'Modo escuro'));
    b.setAttribute('aria-label', escuro ? 'Ativar o modo claro' : 'Ativar o modo escuro');
    b.title = escuro ? 'Modo claro' : 'Modo escuro';
  }
}
// A troca de tema nasce no botão: um círculo com o tema novo cresce a partir dele até cobrir a página.
// Usa a transição de página do navegador (View Transitions); sem ela, ou com "menos movimento" no Windows, troca direto.
// Durante a troca as transições de cor do CSS ficam desligadas (classe trocando-tema), para o círculo já mostrar as cores finais.
function trocarTema(botao) {
  const trocar = () => {
    document.documentElement.classList.add('trocando-tema');
    Tema.trocar();
    desenharBotoesTema(true);
  };
  const soltar = () => requestAnimationFrame(() => document.documentElement.classList.remove('trocando-tema'));
  const calmo = window.matchMedia && matchMedia('(prefers-reduced-motion: reduce)').matches;
  if (!document.startViewTransition || calmo) { trocar(); soltar(); return; }
  const r = botao.getBoundingClientRect();
  const x = r.left + r.width / 2, y = r.top + r.height / 2;
  const raio = Math.hypot(Math.max(x, innerWidth - x), Math.max(y, innerHeight - y));
  const t = document.startViewTransition(trocar);
  t.ready.then(() => document.documentElement.animate(
    { clipPath: [`circle(0px at ${x}px ${y}px)`, `circle(${raio}px at ${x}px ${y}px)`] },
    { duration: 650, easing: 'cubic-bezier(0.4, 0, 0.2, 1)', pseudoElement: '::view-transition-new(root)' },
  )).catch(() => {});
  t.finished.finally(soltar);
}
for (const b of [$('tema'), $('tema-entrada')]) b.onclick = () => trocarTema(b);
desenharBotoesTema();
for (const b of document.querySelectorAll('[data-visao]')) b.onclick = () => { S.visao = b.dataset.visao; desenharVisao(); };
for (const b of document.querySelectorAll('[data-aparelho]')) b.onclick = () => { S.aparelho = b.dataset.aparelho; desenharVisao(); };

function fecharMenuEu() { $('menu-eu').hidden = true; }
$('sair').onclick = () => sair();

// Menu lateral recolhido (só os ícones): a escolha fica gravada neste navegador.
// O ícone do botão é a animação da seta que vira menu (menu-anim.js), que toca no clique; sem ela, fica a seta parada.
let animMenu;
function aplicarRecolhido(sim, animar = false) {
  if (animMenu === undefined) {
    animMenu = window.MenuAnim ? MenuAnim.criar(18, sim) : null;
    const velho = $('recolher').querySelector('svg, [data-ic]');
    if (animMenu && velho) velho.replaceWith(animMenu.caixa);
  }
  if (animMenu) animMenu.ir(sim, animar);
  $('app-ad').classList.toggle('recolhido', sim);
  $('recolher').setAttribute('aria-pressed', String(sim));
  const r = $('recolher').querySelector('.rot'); if (r) r.textContent = sim ? 'Abrir menu' : 'Recolher menu';
  $('recolher').title = sim ? 'Abrir menu' : 'Recolher menu';
}
try { aplicarRecolhido(localStorage.getItem('pontual.central.recolhido') === '1'); } catch (e) { aplicarRecolhido(false); }
$('recolher').onclick = () => {
  const sim = !$('app-ad').classList.contains('recolhido');
  aplicarRecolhido(sim, true);
  try { localStorage.setItem('pontual.central.recolhido', sim ? '1' : '0'); } catch (e) { /* vale até recarregar */ }
};
document.addEventListener('click', (e) => { if (!$('menu-eu').hidden && !e.target.closest('.eu-caixa')) fecharMenuEu(); });

// Ida para a Central Neural: um portal escuro (as cores da Neural) se abre a partir do botão, com o orbe da IA no meio.
// A tela de carga da Neural é igual a ele (mesmo orbe, mesmo texto), e ela se abre do orbe quando fica pronta (neural.js, chegadaDoPortal).
// Ctrl/Shift/clique do meio abrem a Neural do jeito normal; com "menos movimento" no Windows vai direto.
document.addEventListener('click', (e) => {
  const a = e.target.closest('a[href^="/central/neural"]');
  if (!a || e.defaultPrevented || e.button !== 0 || e.ctrlKey || e.shiftKey || e.metaKey || e.altKey || a.target === '_blank') return;
  try { sessionStorage.setItem('pontual.portal-neural', '1'); } catch (erro) { /* a Neural só abre sem a animação */ }
  if (matchMedia('(prefers-reduced-motion: reduce)').matches || document.querySelector('.portal-neural')) return;
  e.preventDefault();
  const r = a.getBoundingClientRect();
  const x = r.left + r.width / 2, y = r.top + r.height / 2;
  const raio = Math.hypot(Math.max(x, innerWidth - x), Math.max(y, innerHeight - y));
  const portal = el('div', { className: 'portal-neural', role: 'status' },
    el('span', { className: 'portal-orbe', 'aria-hidden': 'true' }), el('p', {}, 'Conectando ao cérebro da IA…'));
  document.body.append(portal);
  const ir = () => { location.href = a.href; };
  portal.animate({ clipPath: [`circle(0px at ${x}px ${y}px)`, `circle(${raio}px at ${x}px ${y}px)`] },
    { duration: 650, easing: 'cubic-bezier(0.7, 0, 0.3, 1)', fill: 'both' }).finished.then(() => setTimeout(ir, 300), ir);
});
// Voltando da Neural pelo botão Voltar, o navegador pode reabrir esta página como estava: o portal sai.
window.addEventListener('pageshow', (e) => { if (e.persisted) for (const p of document.querySelectorAll('.portal-neural')) p.remove(); });

document.addEventListener('keydown', (e) => {
  if (e.key !== 'Escape') return;
  if (document.querySelector('dialog[open]')) return;   // o próprio diálogo fecha com Esc
  if (S.sel) fecharGaveta();
});
for (const d of document.querySelectorAll('dialog')) {
  for (const b of d.querySelectorAll('[data-fechar]')) b.onclick = () => d.close();
  // Clique fora do diálogo fecha, como no painel lateral.
  d.addEventListener('click', (e) => { if (e.target === d) d.close(); });
  // O que chegou do servidor enquanto o formulário estava aberto é desenhado agora.
  d.addEventListener('close', () => { if (S.me && S.pendente) { S.pendente = false; desenhar(); } });
}

// ============================================================ logo
for (const alvo of document.querySelectorAll('[data-logo]')) {
  const img = el('img', { alt: 'Pontual Consig' });
  // Sem internet, a logo é trocada pelo nome escrito.
  img.onerror = () => alvo.replaceChildren(el('span', { className: 'logo-texto' }, 'Pontual', el('em', { textContent: 'Consig' })));
  img.src = 'https://www.pontualconsig.com.br/frontend/assets/img/LOGO%20PONTUAL%20CONSIG%203.svg';
  alvo.append(img);
}

// ================================================================ desenho
function desenhar() {
  if (!S.me) return;
  desenharTopo();
  if (S.secao === 'visao') { desenharVisao(); desenharPendentes(); }
  if (S.secao === 'apps') { desenharPropostas(); desenharApps(); desenharObservados(); }
  if (S.secao === 'chrome') desenharChrome();
  if (S.secao === 'aplicativos') desenharAplicativos();
  if (S.secao === 'alertas') desenharAlertas();
  if (S.secao === 'notificacoes') desenharNotificacoes();
  if (S.secao === 'auditoria') desenharAuditoria();
  if (S.secao === 'admins') desenharAdmins();
  if (S.secao === 'assistente') Assistente.desenhar();
  desenharGaveta();
}
// Linha única para lista ainda carregando ou que falhou; nulo quando há dados.
function situacaoLista(nome) {
  if (S[nome]) return null;
  return S.erro[nome] ? `Não foi possível carregar. ${S.erro[nome]}` : 'Carregando…';
}

function desenharTopo() {
  const abertos = (S.alerts || []).length;
  $('conta-alertas').hidden = abertos === 0; $('conta-alertas').textContent = abertos;
  const esperando = (S.chrome || []).filter((c) => c.status === 'pending').length;
  $('conta-chrome').hidden = esperando === 0; $('conta-chrome').textContent = esperando;
  const appsEsperando = (S.aplicativos || []).filter((a) => a.status === 'pending').length;
  $('conta-aplicativos').hidden = appsEsperando === 0; $('conta-aplicativos').textContent = appsEsperando;
  const naoLidas = (S.notifs || []).filter((n) => !n.read).length;
  $('conta-notif').hidden = naoLidas === 0; $('conta-notif').textContent = naoLidas; $('sino-ponto').hidden = naoLidas === 0;
  $('sino').setAttribute('aria-label', naoLidas ? `Ver notificações: ${plural(naoLidas, 'nova', 'novas')}` : 'Ver notificações');
}

// ------------------------------------------------------------ visão geral
const USO_VAZIO = { offline: 'Desligado ou sem rede', maintenance: 'Fora de serviço' };
function desenharVisao() {
  const lista = aprovadas(), pendentes = (S.devices || []).length - lista.length;
  const n = {};
  for (const d of lista) { const e = ESTADOS[d.state] ? d.state : 'offline'; n[e] = (n[e] || 0) + 1; }
  const emUso = lista.filter((d) => (d.appsInUse || []).length > 0 && d.state !== 'offline').length;
  const atencao = (n.alert || 0) + (n.offline || 0);

  $('ad-saudacao').textContent = `${saudar()}, ${primeiro(S.me.name) || 'TI'}.`;
  const espera = situacaoLista('devices');
  if (espera) $('ad-frase').textContent = espera;
  else if (!lista.length) $('ad-frase').textContent = pendentes ? 'Nenhuma máquina aprovada ainda. Há máquinas aguardando a sua aprovação logo abaixo.' : 'Nenhuma máquina cadastrada ainda. Use "Cadastrar nova máquina" para começar.';
  else $('ad-frase').replaceChildren(el('strong', { textContent: emUso ? `${emUso} de ${plural(lista.length, 'computador', 'computadores')}` : 'Nenhum computador' }), emUso > 1 ? ' estão em uso agora. ' : ' está em uso agora. ',
    atencao ? el('strong', { textContent: `${atencao} ${atencao === 1 ? 'precisa' : 'precisam'} da sua atenção.` }) : 'Tudo em ordem.');

  const cartoes = ['online', 'alert', 'offline', 'maintenance'].filter((e) => n[e] || e === 'online' || e === 'alert').map((e) => [e, n[e] || 0]);
  if (pendentes) cartoes.push(['pending', pendentes]);
  if (mudou('numeros', cartoes)) $('numeros').replaceChildren(...cartoes.map(([e, total]) => {
    const i = el('i', { style: `background:${ESTADOS[e].fundo};color:${ESTADOS[e].tinta}` }, ic(ESTADOS[e].ic, 22));
    return el('div', { className: 'numero' }, i, el('div', {}, el('b', { textContent: total }), el('span', { textContent: e === 'pending' ? 'Aguardando' : ESTADOS[e].rotulo })));
  }));

  for (const b of document.querySelectorAll('[data-visao]')) b.setAttribute('aria-pressed', String(b.dataset.visao === S.visao));
  const aparelho = S.aparelho || 'pc';
  for (const b of document.querySelectorAll('[data-aparelho]')) b.setAttribute('aria-pressed', String(b.dataset.aparelho === aparelho));
  $('seg-aparelho').hidden = S.visao !== 'lista';
  $('linhas').hidden = S.visao !== 'lista';
  $('sala-area').hidden = S.visao !== 'sala';

  if (S.visao === 'lista') {
    const vazio = espera || (!lista.length ? 'Nenhuma atendente por aqui ainda. Cadastre a primeira máquina para ela aparecer nesta lista.' : null);
    const linha = (d) => {
      const e = estadoDe(d), apps = d.appsInUse || [];
      const b = el('button', { type: 'button', className: 'pessoa', 'data-k': `maq:${d.id}` }, avatar(nomeDe(d), 'g'),
        el('span', {}, el('b', { textContent: nomeDe(d) }), el('small', { textContent: [d.hostname, d.windows, d.terminalVersion ? `Terminal ${d.terminalVersion}` : ''].filter(Boolean).join(', ') })),
        el('span', { className: 'col-2' }, selo(e.selo, e.rotulo)),
        el('span', { className: 'uso', textContent: apps.length ? apps.join(', ') : USO_VAZIO[d.state] || 'Nenhum aplicativo aberto' }),
        el('small', { className: 'col-4 num', textContent: haQuanto(d.lastSeenAt) }), ic('chevron', 20));
      b.setAttribute('aria-label', `${nomeDe(d)}, ${e.rotulo}. Ver detalhes`);
      b.onclick = () => abrirGaveta(d.id);
      return el('li', {}, b);
    };
    // O botão Computadores / Celulares escolhe qual tipo de aparelho aparece na lista.
    const doTipo = lista.filter((d) => ehCelular(d) === (aparelho === 'celular'));
    const vazioTipo = vazio || (!doTipo.length ? (aparelho === 'celular' ? 'Nenhum celular cadastrado.' : 'Nenhum computador cadastrado.') : null);
    trocar($('linhas'), vazioTipo ? [el('li', { className: 'vazio', textContent: vazioTipo })] : doTipo.map(linha));
  } else {
    const mesas = mesasDaSala(), naSala = mesas.slice(0, Escritorio.MAXIMO), alvo = $('sala');
    // Botão de um aparelho: abre os detalhes dele. Na mesa com dois aparelhos, cada um ocupa metade.
    const botaoDe = (d, classe, etiqueta) => {
      const e = estadoDe(d), tipo = ehCelular(d) ? 'celular' : 'computador';
      const b = el('button', { type: 'button', className: classe, 'data-k': `mesa:${d.id}`, title: `${nomeDe(d)}: ${tipo}, ${e.rotulo}` },
        etiqueta ? null : el('b', { textContent: primeiro(nomeDe(d)) }), el('small', { textContent: etiqueta || e.rotulo, style: `background:${e.cor}` }));
      b.setAttribute('aria-label', `${nomeDe(d)}, ${tipo}, ${e.rotulo}. Ver detalhes`);
      b.onclick = () => abrirGaveta(d.id);
      return b;
    };
    comFoco(alvo, () => {
      for (const antigo of alvo.querySelectorAll('.mesa')) antigo.remove();
      naSala.forEach((m, i) => {
        const caixa = m.pc && m.celular
          ? el('div', { className: 'mesa dupla' }, botaoDe(m.pc, 'meia', 'PC'), botaoDe(m.celular, 'meia', 'Celular'), el('b', { textContent: primeiro(nomeDe(m.pc)) }))
          : botaoDe(m.pc || m.celular, 'mesa');
        Object.assign(caixa.style, Escritorio.areaDaMesa(i));
        alvo.append(caixa);
      });
    });
    const nota = espera || (!lista.length ? 'O escritório está vazio: nenhuma máquina aprovada ainda.'
      : mesas.length > Escritorio.MAXIMO ? `Mostrando as ${Escritorio.MAXIMO} primeiras de ${mesas.length} mesas. Use a Lista para ver todas.` : '');
    $('sala-nota').textContent = nota; $('sala-nota').hidden = !nota;
    pintarSala();
  }
}
// O celular se cadastra com o sistema "Android ..." (ver Core.systemLabel no aplicativo Android).
const ehCelular = (d) => /^android/i.test(texto(d.windows).trim());
// Mesas do escritório: uma por atendente. O computador e o celular com o mesmo nome de atendente
// dividem a mesa; aparelho sem nome de atendente, ou repetido do mesmo tipo, ganha mesa própria.
function mesasDaSala() {
  const mesas = [], porNome = new Map();
  for (const d of aprovadas()) {
    const nome = texto(d.attendantName).trim().toLowerCase(), tipo = ehCelular(d) ? 'celular' : 'pc';
    const dela = nome ? porNome.get(nome) || porNome.set(nome, []).get(nome) : null;
    let mesa = dela ? dela.find((m) => !m[tipo]) : null;
    if (!mesa) { mesa = { pc: null, celular: null }; mesas.push(mesa); if (dela) dela.push(mesa); }
    mesa[tipo] = d;
  }
  return mesas;
}
let quadro = 0;
const semMovimento = window.matchMedia('(prefers-reduced-motion: reduce)');
function pintarSala() {
  const mesas = mesasDaSala().slice(0, Escritorio.MAXIMO).map((m) => ({
    pc: m.pc ? estadoDe(m.pc).sala : null, celular: m.celular ? estadoDe(m.celular).sala : null,
    visual: somaHash((m.pc || m.celular).id) % 24,
  }));
  Escritorio.desenhar($('canvas'), mesas, semMovimento.matches ? 0 : quadro);
}
setInterval(() => {
  if (!S.me || S.secao !== 'visao' || S.visao !== 'sala' || semMovimento.matches || document.hidden) return;
  quadro += 1; pintarSala();
}, 320);

function desenharPendentes() {
  const alvo = $('maquinas-pendentes');
  const pendentes = (S.devices || []).filter((d) => d.state === 'pending');
  const aprova = pode('devices.manage'), recusa = pode('devices.revoke');
  if (!mudou('pendentes', [pendentes.map((d) => [d.id, d.hostname, d.windows]), [...S.erroLinha], aprova, recusa])) return;
  if (!pendentes.length) { alvo.replaceChildren(); return; }
  trocar(alvo, [el('h2', { className: 'pendencias-titulo', textContent: `Máquinas aguardando aprovação (${pendentes.length})` }),
    ...pendentes.map((d) => {
      const chave = `aprovar:${d.id}`, idCampo = `nome-${d.id}`;
      const campo = el('input', { className: 'campo', id: idCampo, value: S.rascunho.get(chave) || '', maxLength: 80, placeholder: 'Ex.: Marina Alves', autocomplete: 'off', 'data-k': `campo:${d.id}` });
      campo.oninput = () => S.rascunho.set(chave, campo.value);
      const aprovar = el('button', { type: 'submit', className: 'btn verde', 'data-k': `ok:${d.id}` }, ic('check', 18), 'Aprovar');
      const recusar = el('button', { type: 'button', className: 'btn claro', textContent: 'Recusar', 'data-k': `nao:${d.id}` });
      const erro = S.erroLinha.get(chave);
      const form = el('form', { className: 'pendencia maquina', noValidate: true }, el('i', {}, ic('monitor', 24)),
        el('div', {}, el('h3', { textContent: texto(d.hostname) || 'Máquina sem nome' }),
          el('p', { textContent: `${texto(d.windows) || 'Windows não informado'}. Confira se é o computador certo antes de aprovar.` })),
        aprova ? el('label', { for: idCampo }, 'Nome da atendente', campo) : null,
        aprova ? aprovar : null, recusa ? recusar : null,
        !aprova ? el('p', { className: 'dica', textContent: 'A sua função não permite aprovar máquinas.' }) : null,
        erro ? el('p', { className: 'erro', role: 'alert', textContent: erro }) : null);
      form.onsubmit = async (ev) => {
        ev.preventDefault();
        const nome = campo.value.trim();
        if (!nome) { S.erroLinha.set(chave, 'Informe o nome da atendente que usa esta máquina.'); desenharPendentes(); $(idCampo)?.focus(); return; }
        aprovar.disabled = true;
        try {
          await api('POST', `/devices/${encodeURIComponent(d.id)}/approve`, { attendantName: nome });
          S.mut += 1; S.rascunho.delete(chave); S.erroLinha.delete(chave);
          await carregar('devices'); desenhar();
          recado(`${texto(d.hostname)} aprovada para ${nome}. Ela já pode usar o Terminal.`);
        } catch (e) {
          if (e.status === 401) return;
          S.erroLinha.set(chave, e.message); aprovar.disabled = false; desenharPendentes();
        }
      };
      recusar.onclick = async () => {
        const sim = await confirmar({ titulo: 'Recusar esta máquina?', texto: `${texto(d.hostname)} sai da lista e o código usado por ela deixa de valer. Para cadastrar de novo, será preciso gerar outro código.`, botao: 'Recusar máquina' });
        if (!sim) return;
        S.erroLinha.delete(chave); S.rascunho.delete(chave);
        await agir(null, () => api('DELETE', `/devices/${encodeURIComponent(d.id)}`), { recarregar: ['devices'], ok: `${texto(d.hostname)} foi recusada.` });
      };
      return form;
    })]);
}

// ------------------------------------------------- cadastrar nova máquina
let relogioCodigo = null, codigoVence = null;
function pintarValidade() {
  const alvo = $('codigo-validade');
  if (!codigoVence) { alvo.replaceChildren(); return; }
  const falta = codigoVence.getTime() - Date.now();
  alvo.classList.toggle('vencido', falta <= 0);
  if (falta <= 0) { alvo.replaceChildren(ic('alert', 16), 'Este código venceu. Gere outro.'); clearInterval(relogioCodigo); return; }
  const min = Math.floor(falta / 60000), seg = Math.floor((falta % 60000) / 1000);
  alvo.replaceChildren(ic('clock', 16), `Vale até ${hhmm(codigoVence)} (mais ${min > 0 ? `${min} min ` : ''}${String(seg).padStart(2, '0')} s). Só pode ser usado uma vez.`);
}
async function gerarCodigo(botao) {
  botao.disabled = true;
  $('codigo-erro').hidden = true;
  try {
    const r = await api('POST', '/enrollment-codes');
    S.mut += 1;
    $('codigo-valor').textContent = texto(r && r.code);
    codigoVence = dataDe(r && r.expiresAt);
    clearInterval(relogioCodigo); pintarValidade(); relogioCodigo = setInterval(pintarValidade, 1000);
    if (!$('dlg-codigo').open) $('dlg-codigo').showModal();
    return true;
  } catch (e) {
    if (e.status === 401) return false;
    if ($('dlg-codigo').open) falharEm('codigo-erro', e.message); else recado(e.message, true);
    return false;
  } finally { botao.disabled = false; }
}
$('nova-maquina').onclick = () => gerarCodigo($('nova-maquina'));
$('codigo-outro').onclick = () => gerarCodigo($('codigo-outro'));
$('dlg-codigo').addEventListener('close', () => { clearInterval(relogioCodigo); $('codigo-valor').textContent = ''; codigoVence = null; carregar('devices').then(desenhar); });

// ---------------------------------------------------------------- gaveta
// Visualização ao vivo da tela de uma máquina. Enquanto o diálogo está aberto, busca a imagem mais recente
// a cada pouco mais de um segundo; ao fechar, avisa o servidor, e o computador para de enviar.
// Nada é gravado: o servidor guarda só a última imagem, na memória, e a descarta quando a janela fecha.
async function abrirTela(d, nome) {
  const dlg = $('dlg-tela'), img = $('tela-img'), estado = $('tela-estado');
  const caminho = `/devices/${encodeURIComponent(d.id)}/screen`;
  const dizer = (mensagem) => { estado.textContent = mensagem; estado.hidden = false; img.hidden = true; };
  $('t-tela').textContent = `Tela de ${texto(nome) || 'atendente'}`;
  $('tela-sub').textContent = pode('screen.control')
    ? 'Ao vivo. A barra do Terminal da atendente mostra sempre "As atividades serão monitoradas"; a abertura fica na auditoria. Para mexer no mouse e no teclado dela, clique em "Assumir o controle" — aí aparece uma plaquinha na tela dela e o que você fizer sai no nome dela.'
    : 'Ao vivo. A barra do Terminal da atendente mostra sempre "As atividades serão monitoradas", e a abertura fica na auditoria.';
  img.removeAttribute('src');
  dizer('Pedindo a imagem ao computador. Leva alguns segundos.');
  dlg.showModal();

  let vivo = true, url = null, temImagem = false;
  const parar = () => {
    if (!vivo) return;
    pararControle();
    vivo = false;
    api('DELETE', caminho).catch(() => {});
    if (url) URL.revokeObjectURL(url);
    img.removeAttribute('src');
  };
  dlg.addEventListener('close', parar, { once: true });

  // ---- Controle do mouse e do teclado (só para quem tem a permissão screen.control) ----
  // Enquanto o controle está ativo, o que o TI faz sobre a imagem vira comandos enviados ao Terminal,
  // que os aplica no Windows da atendente. Nada é gravado. A atendente vê uma plaquinha na tela dela.
  const controleCaminho = `/devices/${encodeURIComponent(d.id)}/control`;
  const btnAssumir = $('tela-assumir'), btnSoltar = $('tela-soltar'), avisoControle = $('tela-controle-aviso');
  // Captura os eventos no QUADRO (a moldura, que nunca troca de conteúdo), não na imagem: a imagem é
  // trocada ~8 vezes por segundo e isso faz o navegador perder os movimentos do mouse feitos em cima dela.
  const quadro = img.parentElement;
  const podeControlar = pode('screen.control');
  let controlando = false, fila = [], flushTimer = null, ultimoMove = 0, ultimoEnvio = 0;
  btnAssumir.hidden = !podeControlar;
  btnSoltar.hidden = true;
  avisoControle.hidden = true;

  // Fração de 0 a 1 sobre a imagem de verdade, descontando a borda preta de uma imagem que não preenche o quadro.
  const posicao = (ev) => {
    const r = img.getBoundingClientRect();
    if (!img.naturalWidth || !r.width) return { x: 0, y: 0 };
    const nat = img.naturalWidth / img.naturalHeight, cx = r.width / r.height;
    let w = r.width, h = r.height, ox = 0, oy = 0;
    if (nat > cx) { h = r.width / nat; oy = (r.height - h) / 2; } else { w = r.height * nat; ox = (r.width - w) / 2; }
    const x = (ev.clientX - r.left - ox) / w, y = (ev.clientY - r.top - oy) / h;
    return { x: Math.min(1, Math.max(0, x)), y: Math.min(1, Math.max(0, y)) };
  };

  let enviados = 0;
  const flush = async () => {
    if (!controlando) return;
    const agora = Date.now();
    if (!fila.length && agora - ultimoEnvio < 3000) return; // sinal de vida a cada 3 s para o controle não vencer
    const lote = fila; fila = []; ultimoEnvio = agora;
    try {
      await api('POST', `${controleCaminho}/input`, lote);
      enviados += lote.length;
      if (controlando) avisoControle.textContent = `Controlando a tela da atendente. Comandos enviados: ${enviados}. Clique e digite sobre a imagem.`;
    } catch (e) {
      if (e && e.status === 410) { pararControle('O controle foi encerrado. Clique em "Assumir o controle" de novo.'); return; }
      // Qualquer outro erro era engolido antes; agora aparece, para não falhar calado.
      if (controlando) avisoControle.textContent = `Erro ao enviar comando (${(e && e.status) || '?'}): ${(e && e.message) || 'desconhecido'}`;
    }
  };

  const onMove = (ev) => { const t = Date.now(); if (t - ultimoMove < 40) return; ultimoMove = t; const p = posicao(ev); fila.push({ type: 'move', x: p.x, y: p.y }); };
  const onDown = (ev) => { ev.preventDefault(); const p = posicao(ev); fila.push({ type: 'move', x: p.x, y: p.y }, { type: 'down', button: ev.button }); quadro.focus(); };
  const onUp = (ev) => { ev.preventDefault(); fila.push({ type: 'up', button: ev.button }); };
  const onWheel = (ev) => { ev.preventDefault(); fila.push({ type: 'wheel', delta: ev.deltaY < 0 ? 120 : -120 }); };
  const onMenu = (ev) => ev.preventDefault();
  const onKey = (ev) => {
    ev.preventDefault();
    if (ev.key && ev.key.length === 1 && !ev.ctrlKey && !ev.altKey && !ev.metaKey) fila.push({ type: 'text', text: ev.key });
    else fila.push({ type: 'key', key: ev.keyCode });
  };
  const onKeyUp = (ev) => { ev.preventDefault(); fila.push({ type: 'keyup', key: ev.keyCode }); };

  const ouvintes = (ligar) => {
    const m = ligar ? 'addEventListener' : 'removeEventListener';
    quadro[m]('mousemove', onMove); quadro[m]('mousedown', onDown); quadro[m]('mouseup', onUp);
    quadro[m]('wheel', onWheel, { passive: false }); quadro[m]('contextmenu', onMenu);
    quadro[m]('keydown', onKey); quadro[m]('keyup', onKeyUp);
  };

  async function assumirControle() {
    if (!vivo || controlando) return;
    try { await api('POST', controleCaminho); }
    catch (e) { recado(e && e.message ? e.message : 'Não foi possível assumir o controle.', true); return; }
    controlando = true; ultimoEnvio = Date.now();
    btnAssumir.hidden = true; btnSoltar.hidden = false;
    avisoControle.hidden = false;
    avisoControle.textContent = 'Você está mexendo no mouse e no teclado da atendente — o que fizer sai no nome dela. Clique na imagem e use o teclado. Uma plaquinha avisa a atendente na tela dela.';
    quadro.style.cursor = 'crosshair';
    quadro.tabIndex = 0; // para receber o teclado
    ouvintes(true); quadro.focus();
    flushTimer = setInterval(flush, 50);
  }

  function pararControle(msg) {
    if (!controlando) { if (podeControlar && vivo) btnAssumir.hidden = false; btnSoltar.hidden = true; return; }
    controlando = false;
    ouvintes(false);
    if (flushTimer) { clearInterval(flushTimer); flushTimer = null; }
    fila = [];
    quadro.style.cursor = '';
    btnSoltar.hidden = true; btnAssumir.hidden = !(podeControlar && vivo);
    avisoControle.hidden = true;
    api('DELETE', controleCaminho).catch(() => {});
    if (msg) recado(msg, true);
  }

  btnAssumir.onclick = assumirControle;
  btnSoltar.onclick = () => pararControle();

  // Troca a imagem só depois de o navegador terminar de decodificar a nova, para não piscar nem mostrar quadro pela metade.
  const trocar = (novoUrl) => new Promise((pronto) => {
    const prova = new Image();
    prova.onload = () => {
      if (!vivo) { URL.revokeObjectURL(novoUrl); pronto(); return; }
      img.src = novoUrl;
      if (url) URL.revokeObjectURL(url);
      url = novoUrl; temImagem = true;
      img.hidden = false; estado.hidden = true;
      pronto();
    };
    prova.onerror = () => { URL.revokeObjectURL(novoUrl); pronto(); };
    prova.src = novoUrl;
  });

  try {
    await api('POST', caminho);
  } catch (e) {
    dizer(e && e.message ? e.message : 'Não foi possível abrir a visualização.');
    vivo = false;
    return;
  }

  const inicio = Date.now();
  while (vivo) {
    let atraso = 450;
    try {
      const r = await fetch(`/api/v1${caminho}`, { credentials: 'same-origin', cache: 'no-store' });
      if (!vivo) break;
      if (r.status === 200) {
        // Diagnóstico do controle que o Terminal devolve: mostra ao TI sem precisar do log da máquina.
        const dbg = r.headers.get('X-Control-Debug');
        if (controlando && dbg) avisoControle.textContent = `Controlando. Na máquina da atendente: ${dbg}. (ok = comandos que o Windows aceitou)`;
        await trocar(URL.createObjectURL(await r.blob()));
        if (controlando) atraso = 120; // controlando: atualiza mais rápido para o TI ver o que faz
      } else if (r.status === 204) {
        // Ainda sem a primeira imagem: espera um pouco mais entre as tentativas.
        atraso = 900;
        if (!temImagem && Date.now() - inicio > 20000) dizer('O computador ainda não respondeu. Ele pode estar desligado, sem conexão ou com uma versão antiga do Terminal.');
      } else if (r.status === 401) {
        sessaoPerdida(); break;
      } else if (r.status === 410) {
        dizer('A visualização foi encerrada por ficar parada. Feche esta janela e clique em "Ver a tela" de novo.'); vivo = false; break;
      } else {
        dizer(ERRO_PADRAO[r.status] || `O servidor respondeu com o erro ${r.status}.`);
      }
    } catch {
      dizer('Sem conexão com o servidor. Tentando de novo.');
      atraso = 900;
    }
    if (vivo) await new Promise((ok) => setTimeout(ok, atraso));
  }
}

// Gravações da tela: o Terminal manda um vídeo por minuto; aqui se escolhe o dia e os trechos tocam em sequência.
// Abrir um dia fica na auditoria (no servidor). Os vídeos são apagados sozinhos depois de 3 meses.
const emGB = (b) => (b < 1073741824
  ? `${Math.round(Math.max(0, b) / 1048576).toLocaleString('pt-BR')} MB`
  : `${(b / 1073741824).toLocaleString('pt-BR', { maximumFractionDigits: 1 })} GB`);
function rotuloDia(iso) {
  const [a, m, d] = iso.split('-').map(Number);
  const data = new Date(a, m - 1, d), hoje = new Date();
  if (mesmoDia(data, hoje)) return 'Hoje';
  if (mesmoDia(data, new Date(hoje.getTime() - 86400000))) return 'Ontem';
  return data.toLocaleDateString('pt-BR', { weekday: 'short', day: '2-digit', month: '2-digit', year: 'numeric' });
}
async function desenharConfigGravacao() {
  const area = $('grav-config');
  area.replaceChildren();
  let r;
  try { r = await api('GET', '/recordings'); } catch { return; }
  if (!r) return;
  const ligado = r.enabled !== false;
  const chave = el('button', { type: 'button', className: 'interruptor', role: 'switch', 'aria-checked': String(ligado), 'aria-labelledby': 'grav-cfg-titulo', 'aria-describedby': 'grav-cfg-texto', disabled: !pode('config.publish') });
  chave.onclick = async () => {
    const feito = await agir(chave, () => api('PUT', '/recordings/settings', { enabled: !ligado }),
      { ok: ligado ? 'Gravação desligada. Os computadores param em até 2 minutos.' : 'Gravação ligada. Os computadores começam em até 2 minutos.' });
    if (feito) desenharConfigGravacao();
  };
  const espaco = `Guardadas por ${r.retentionMonths || 3} meses em ${texto(r.folder)}: ${emGB(r.usedBytes || 0)} usados${r.freeBytes >= 0 ? `, ${emGB(r.freeBytes)} livres no disco` : ''}. Se o disco ficar com menos de 15 GB livres, as mais antigas saem antes do prazo.`;
  area.replaceChildren(el('div', { className: 'obs' }, el('strong', { id: 'grav-cfg-titulo', textContent: 'Gravar a tela de todos os computadores' }), chave,
    el('p', { id: 'grav-cfg-texto', textContent: `${ligado ? 'Ligada: a barra do Terminal avisa a atendente que a tela é gravada.' : 'Desligada: nenhum computador grava.'} ${espaco}` })));
}
async function abrirGravacoes(d, nome) {
  // O Terminal manda UM vídeo do dia, com os intervalos de computador desligado dentro dele (a lista "parts" diz onde há gravação).
  // A barra vai do primeiro ao último minuto gravado e pula os intervalos. Gravações antigas, de 1 minuto cada, tocam emendadas.
  const dlg = $('dlg-grav'), video = $('grav-video'), estado = $('grav-estado'), dia = $('grav-dia');
  const barra = $('grav-barra'), faixa = $('grav-faixa'), hora = $('grav-hora'), botao = $('grav-tocar'), veloc = $('grav-veloc');
  const base = `/devices/${encodeURIComponent(d.id)}/recordings`;
  let trechos = [], atual = -1, carregado = null, aberto = true, arrastando = false, inicio = 0, fim = 0;
  const dizer = (m) => { estado.textContent = m; estado.hidden = false; video.hidden = true; };
  const limparVideo = () => { video.pause(); video.removeAttribute('src'); video.load(); atual = -1; carregado = null; };
  const relogio = (ms) => new Date(ms).toLocaleTimeString('pt-BR');
  const controles = (ligar) => { [barra, botao, veloc, $('grav-baixar')].forEach((c) => { c.disabled = !ligar; }); };
  $('t-grav').textContent = `Gravação da tela de ${texto(nome) || 'atendente'}`;
  $('grav-sub').textContent = 'Um vídeo por dia, das 7h às 18h (ou desde que o computador ligou). Arraste a barra para ir a qualquer horário. Os trechos em cinza são de computador desligado. Abrir um dia fica registrado na auditoria.';
  dia.replaceChildren(); $('grav-info').textContent = ''; hora.textContent = '--:--:--';
  faixa.style.background = ''; controles(false);
  limparVideo();
  dizer('Carregando os dias gravados.');
  dlg.showModal();
  dlg.addEventListener('close', () => { aberto = false; limparVideo(); }, { once: true });
  desenharConfigGravacao();

  const mostrarPosicao = (ms) => {
    hora.textContent = relogio(ms);
    if (!arrastando) barra.value = String(Math.round((ms - inicio) / 1000));
  };
  // Vai para um horário do dia: acha o pedaço que cobre esse momento (ou o próximo, se o computador estava desligado).
  const irPara = (ms, tocarDepois = true) => {
    if (!aberto || !trechos.length) return;
    let i = trechos.findIndex((t) => ms < t.fim);
    if (i < 0) i = trechos.length - 1;
    const t = trechos[i];
    const seg = Math.max((t.ini - t.base) / 1000, Math.min((ms - t.base) / 1000, (t.fim - t.base) / 1000 - 0.05));
    atual = i;
    video.hidden = false; estado.hidden = true;
    if (t.id !== carregado) {
      carregado = t.id;
      video.src = `/api/v1/recordings/${encodeURIComponent(t.id)}/video`;
      video.addEventListener('loadedmetadata', () => {
        video.currentTime = seg;
        video.playbackRate = Number(veloc.value);
        if (tocarDepois) video.play().catch(() => {});
      }, { once: true });
    } else {
      video.currentTime = seg;
      if (tocarDepois) video.play().catch(() => {});
    }
    mostrarPosicao(t.base + seg * 1000);
  };

  video.ontimeupdate = () => {
    if (atual < 0 || video.seeking) return;
    const t = trechos[atual], agora = t.base + video.currentTime * 1000;
    // Chegou ao fim do trecho gravado: pula o intervalo (computador desligado) até o próximo.
    if (agora >= t.fim - 50 && atual + 1 < trechos.length && !video.paused) { irPara(trechos[atual + 1].ini); return; }
    mostrarPosicao(Math.min(agora, t.fim));
  };
  video.onended = () => { if (aberto && atual + 1 < trechos.length) irPara(trechos[atual + 1].ini); };
  video.onplay = () => { botao.textContent = '❚❚ Pausar'; };
  video.onpause = () => { botao.textContent = '▶ Reproduzir'; };
  video.onerror = () => { if (aberto && video.getAttribute('src')) dizer('Não foi possível abrir este horário. Arraste a barra para outro ponto.'); };
  botao.onclick = () => {
    if (atual < 0) { irPara(inicio + Number(barra.value) * 1000); return; }
    if (video.paused) video.play().catch(() => {}); else video.pause();
  };
  veloc.onchange = () => { video.playbackRate = Number(veloc.value); };
  barra.oninput = () => { arrastando = true; hora.textContent = relogio(inicio + Number(barra.value) * 1000); };
  barra.onchange = () => { arrastando = false; irPara(inicio + Number(barra.value) * 1000, !video.paused || atual < 0); };
  $('grav-cheia').onclick = () => { video.requestFullscreen?.().catch(() => {}); };
  // Baixa o MP4 normal do vídeo que está tocando (o arquivo na pasta continua cifrado; o download fica na auditoria).
  $('grav-baixar').onclick = () => {
    const t = trechos[atual >= 0 ? atual : 0];
    if (!t) return;
    const a = el('a', { href: `/api/v1/recordings/${encodeURIComponent(t.id)}/video?download=true` });
    document.body.append(a); a.click(); a.remove();
  };

  const carregarDia = async () => {
    trechos = []; limparVideo(); controles(false); faixa.style.background = '';
    if (!dia.value) return;
    dizer('Carregando o vídeo do dia.');
    let lista;
    try {
      lista = (await api('GET', `${base}?date=${encodeURIComponent(dia.value)}`)) || [];
    } catch (e) {
      if (e.status !== 401) dizer(e.message);
      return;
    }
    if (!aberto) return;
    trechos = lista.flatMap((r) => {
      const base = dataDe(r.startedAt).getTime();
      const partes = Array.isArray(r.parts) && r.parts.length ? r.parts : [[0, r.seconds || 0]];
      return partes.map(([inicioSeg, dur]) => ({ id: r.id, base, ini: base + inicioSeg * 1000, fim: base + (inicioSeg + dur) * 1000 }));
    }).sort((a, b) => a.ini - b.ini);
    if (!trechos.length) { dizer('Nada gravado neste dia.'); return; }
    inicio = trechos[0].ini; fim = trechos[trechos.length - 1].fim;
    const total = Math.max(1, (fim - inicio) / 1000);
    barra.min = '0'; barra.max = String(Math.ceil(total)); barra.value = '0';
    // Faixa sob a barra: azul onde há gravação, cinza onde o computador estava desligado.
    const pct = (ms) => `${(((ms - inicio) / 1000 / total) * 100).toFixed(3)}%`;
    const partes = [];
    let ate = inicio;
    for (const t of trechos) {
      if (t.ini - ate > 5000) partes.push(`var(--linha) ${pct(ate)} ${pct(t.ini)}`);
      partes.push(`var(--azul-500) ${pct(Math.max(ate, t.ini))} ${pct(t.fim)}`);
      ate = Math.max(ate, t.fim);
    }
    faixa.style.background = `linear-gradient(to right, ${partes.join(', ')})`;
    const gravados = Math.round(trechos.reduce((s, t) => s + (t.fim - t.ini), 0) / 60000);
    const h = Math.floor(gravados / 60), m = gravados % 60;
    $('grav-info').textContent = `Das ${hhmm(new Date(inicio))} às ${hhmm(new Date(fim))}: ${gravados ? `${h ? `${h} h ` : ''}${m} min` : 'menos de 1 min'} gravados.`;
    controles(true);
    irPara(inicio, false);
  };
  dia.onchange = carregarDia;

  let dias;
  try {
    dias = (await api('GET', `${base}/days`)) || [];
  } catch (e) {
    if (e.status !== 401) dizer(e.message);
    return;
  }
  if (!aberto) return;
  if (!dias.length) {
    dizer('Ainda não há gravações deste computador. A gravação começa depois que a atendente clica em Atualizar no Terminal (das 7h às 18h), e o vídeo do dia chega aqui depois das 18h.');
    return;
  }
  dia.replaceChildren(...dias.map((x) => el('option', { value: x.date, textContent: rotuloDia(x.date) })));
  await carregarDia();
}

function abrirGaveta(id, aba = 'resumo') {
  const ativo = document.activeElement;
  S.focoAntes = ativo && ativo.dataset ? ativo.dataset.k || null : null;
  S.sel = id; S.aba = aba; delete S.assin['gaveta-topo'];
  esconderRecado();
  desenharGaveta();
  $('gaveta-corpo').scrollTop = 0;
  const fechar = $('gaveta-topo').querySelector('button');
  if (fechar) fechar.focus();
}
function fecharGaveta() {
  if (!S.sel) return;
  S.sel = null; $('gaveta').hidden = true; $('gaveta-veu').hidden = true; $('gaveta-recado').hidden = true;
  const chave = S.focoAntes; S.focoAntes = null;
  const volta2 = chave ? [...document.querySelectorAll('[data-k]')].find((n) => n.dataset.k === chave) : null;
  if (volta2) volta2.focus({ preventScroll: true });
}
$('gaveta-veu').onclick = fecharGaveta;
function mudarAba(aba) {
  S.aba = aba;
  if (aba === 'historico') carregarHistorico(S.sel).then(desenharGaveta);
  if (aba === 'acesso' && !S.items) carregar('items').then(desenharGaveta);
  if (aba === 'notas') carregarNotas(S.sel).then(desenharGaveta);
  desenharGaveta();
  $('gaveta-corpo').scrollTop = 0;
}
// Acesso por máquina: "audience" nulo significa todas; senão, a lista de ids que veem o item.
const temAcesso = (item, id) => !item.audience || item.audience.includes(id);
const podeEditar = (item) => (item.kind === 'program' ? pode('apps.executables.approve') : pode('apps.websites.manage'));
function novaAudiencia(item, id, ligado) {
  const todas = (S.devices || []).map((d) => d.id);
  const lista = new Set(item.audience || todas);
  if (ligado) lista.add(id); else lista.delete(id);
  return todas.every((t) => lista.has(t)) ? null : [...lista];
}
function quemUsa(item) {
  if (!item.audience) return 'Todas as atendentes';
  const nomes = item.audience.map(maquina).filter(Boolean).map((d) => primeiro(nomeDe(d)));
  if (nomes.length === 0) return 'Nenhuma atendente';
  return nomes.length <= 2 ? nomes.join(' e ') : `${nomes.length} atendentes`;
}

function desenharGaveta() {
  if (!S.sel) return;
  const d = maquina(S.sel);
  if (!d) { if (S.devices) fecharGaveta(); return; }
  const e = estadoDe(d), nome = nomeDe(d), apps = d.appsInUse || [];
  const guias = [['resumo', 'Resumo', true], ['acesso', 'Sites e programas', pode('apps.read')], ['historico', 'Histórico', pode('usage.read')],
    ['notas', 'Notas', pode('usage.read.individual') && d.state !== 'pending']].filter((g) => g[2]);
  if (!guias.some((g) => g[0] === S.aba)) S.aba = 'resumo';

  if (mudou('gaveta-topo', [d.id, nome, d.hostname, d.state, S.aba, guias.length])) {
    const fechar = el('button', { type: 'button', className: 'redondo', 'aria-label': 'Fechar detalhes', 'data-k': 'gaveta-fechar' }, ic('x', 20));
    fechar.onclick = fecharGaveta;
    trocar($('gaveta-topo'), [avatar(nome, 'g'), el('div', {}, el('h2', { id: 'gaveta-nome', textContent: nome }), el('p', {}, `${texto(d.hostname)} `, selo(e.selo, e.rotulo))), fechar]);
    trocar($('gaveta-guias'), guias.map(([id, rotulo]) => {
      const b = el('button', { type: 'button', textContent: rotulo, role: 'tab', 'aria-selected': String(S.aba === id), 'data-k': `guia:${id}` });
      b.onclick = () => mudarAba(id);
      return b;
    }));
  }

  const corpo = [];
  const dado = (rotulo, valor, larga) => el('div', { className: larga ? 'larga' : '' }, el('dt', { textContent: rotulo }), el('dd', {}, valor));

  if (S.aba === 'resumo') {
    const semSessao = d.state === 'offline' || d.state === 'maintenance' || d.state === 'pending' || !dataDe(d.sessionStartedAt);
    corpo.push(el('dl', { className: 'dados' },
      dado('Em uso agora', apps.length ? el('div', { className: 'tags' }, ...apps.map((a) => el('span', { className: 'selo s-neutro', textContent: texto(a) }))) : 'Nenhum aplicativo aberto', true),
      dado('Tempo de atividade', semSessao ? 'Sem sessão' : duracao(Date.now() - dataDe(d.sessionStartedAt).getTime())),
      dado('Última comunicação', el('span', { className: 'num', textContent: haQuanto(d.lastSeenAt) })),
      dado('Windows', texto(d.windows) || 'Não informado'), dado('Alertas abertos', String(d.openAlerts || 0)),
      dado('Versão do Terminal', d.terminalVersion ? texto(d.terminalVersion) : 'Antiga (não informa a versão)')));

    const meus = (S.alerts || []).filter((a) => a.deviceId === d.id);
    if (meus.length) {
      const ver = el('button', { type: 'button', className: 'btn claro p', textContent: 'Ver nos alertas', 'data-k': 'ver-alertas' });
      ver.onclick = () => { fecharGaveta(); irSecao('alertas'); };
      corpo.push(el('div', { style: 'display:grid;gap:10px;justify-items:start' },
        el('ul', { className: 'lista-alertas', 'aria-label': 'Alertas abertos desta máquina' }, ...meus.slice(0, 5).map((a) => el('li', {}, ic('alert', 16), el('span', { textContent: `${texto(a.text)} (${quando(a.at)})` })))),
        pode('alerts.read') ? ver : null));
    }
    if (d.maintenance) corpo.push(el('p', { className: 'aviso-linha' }, ic('wrench', 18),
      el('span', { textContent: `Em manutenção até ${quando(d.maintenance.until).toLowerCase()}. Motivo: ${texto(d.maintenance.reason)}. A atendente vê a tela de manutenção.` })));

    if (d.state === 'pending') {
      corpo.push(el('p', { className: 'aviso-linha' }, ic('clock', 18), 'Esta máquina ainda aguarda aprovação na Visão geral.'));
    } else {
      const acoes = el('div', { className: 'acoes junto' });
      if (pode('maintenance.manage')) {
        const man = el('button', { type: 'button', className: d.maintenance ? 'btn' : 'btn claro', 'data-k': 'manut' }, ic('wrench', 18), d.maintenance ? 'Encerrar manutenção' : 'Manutenção');
        man.onclick = () => (d.maintenance
          ? agir(man, () => api('DELETE', `/devices/${encodeURIComponent(d.id)}/maintenance`), { recarregar: ['devices'], ok: `Manutenção encerrada. ${primeiro(nome)} já pode voltar a usar o computador.` })
          : abrirManutencao(d));
        acoes.append(man);
      }
      if (pode('devices.manage')) {
        const ren = el('button', { type: 'button', className: 'btn claro', 'data-k': 'renomear' }, ic('edit', 18), 'Renomear atendente');
        ren.onclick = () => abrirRenomear(d);
        acoes.append(ren);
      }
      // Visualização ao vivo: só computadores (o aplicativo do celular não envia a tela).
      if (pode('usage.read.individual') && !ehCelular(d)) {
        const ver = el('button', { type: 'button', className: 'btn claro', 'data-k': 'ver-tela' }, ic('eye', 18), 'Ver a tela');
        ver.onclick = () => abrirTela(d, nome);
        const grav = el('button', { type: 'button', className: 'btn claro', 'data-k': 'gravacoes' }, ic('video', 18), 'Gravações');
        grav.onclick = () => abrirGravacoes(d, nome);
        acoes.append(ver, grav);
      }
      if (acoes.children.length) corpo.push(acoes);

      const ligado = d.observationMode !== false;
      const chave = el('button', { type: 'button', className: 'interruptor', role: 'switch', 'aria-checked': String(ligado), 'aria-labelledby': 'obs-titulo', 'aria-describedby': 'obs-texto', disabled: !pode('devices.manage'), 'data-k': 'obs' });
      chave.onclick = () => agir(chave, () => api('PATCH', `/devices/${encodeURIComponent(d.id)}`, { observationMode: !ligado }),
        { recarregar: ['devices'], ok: ligado ? 'Modo de observação desligado: endereços fora da lista passam a ser bloqueados.' : 'Modo de observação ligado: endereços fora da lista são permitidos e registrados.' });
      corpo.push(el('div', { className: 'obs' }, el('strong', { id: 'obs-titulo', textContent: 'Modo de observação' }), chave,
        el('p', { id: 'obs-texto', textContent: ligado
          ? 'Ligado: se a atendente entrar em um endereço fora da lista, a página abre e o domínio aparece em "Domínios observados" para você decidir. Use enquanto ainda está descobrindo os endereços que cada portal usa.'
          : 'Desligado: endereços fora da lista são bloqueados na hora, geram um alerta e um aviso urgente para o TI.' })));

      // Aplicativos da Microsoft Store: o Windows só os abre com o Explorer rodando como área de trabalho (Terminal 2.13.0 ou mais novo).
      const loja = d.storeApps === true;
      const chaveLoja = el('button', { type: 'button', className: 'interruptor', role: 'switch', 'aria-checked': String(loja), 'aria-labelledby': 'loja-titulo', 'aria-describedby': 'loja-texto', disabled: !pode('devices.manage'), 'data-k': 'loja' });
      chaveLoja.onclick = () => agir(chaveLoja, () => api('PATCH', `/devices/${encodeURIComponent(d.id)}`, { storeApps: !loja }),
        { recarregar: ['devices'], ok: loja ? 'Aplicativos da Microsoft Store desligados neste computador. Vale a partir da próxima entrada da atendente.' : 'Aplicativos da Microsoft Store ligados neste computador. Vale em até 15 segundos.' });
      corpo.push(el('div', { className: 'obs' }, el('strong', { id: 'loja-titulo', textContent: 'Aplicativos da Microsoft Store' }), chaveLoja,
        el('p', { id: 'loja-texto', textContent: loja
          ? 'Ligado: o Terminal mantém o Explorer do Windows rodando escondido (sem barra de tarefas e sem Iniciar), que é o que o Windows exige para abrir a Microsoft Store, as Notas Autoadesivas, a Calculadora e os outros aplicativos da Loja. O resultado de cada tentativa aparece no histórico do computador.'
          : 'Desligado: os aplicativos da Microsoft Store não abrem neste computador, porque o bloqueio troca a área de trabalho do Windows pelo Terminal. Precisa do Terminal 2.13.0 ou mais novo.' })));

      // Modo leve, para computador fraco (Terminal 2.16.1 ou mais novo; o celular não tem).
      if (!ehCelular(d)) {
        // Cofre de senhas do navegador interno (Terminal dedicado a uma atendente; Terminal 2.16.2 ou mais novo).
        const cofre = d.savePasswords === true;
        const chaveCofre = el('button', { type: 'button', className: 'interruptor', role: 'switch', 'aria-checked': String(cofre), 'aria-labelledby': 'cofre-titulo', 'aria-describedby': 'cofre-texto', disabled: !pode('devices.manage'), 'data-k': 'cofre' });
        chaveCofre.onclick = () => agir(chaveCofre, () => api('PATCH', `/devices/${encodeURIComponent(d.id)}`, { savePasswords: !cofre }),
          { recarregar: ['devices'], ok: cofre ? 'Cofre de senhas desligado neste computador.' : 'Cofre de senhas ligado neste computador. Vale na próxima vez que a atendente abrir um site.' });
        corpo.push(el('div', { className: 'obs' }, el('strong', { id: 'cofre-titulo', textContent: 'Cofre de senhas do navegador interno' }), chaveCofre,
          el('p', { id: 'cofre-texto', textContent: cofre
            ? 'Ligado: o navegador interno do Terminal passa a oferecer guardar a senha e a preencher sozinho nos sites, como o Chrome faz, só que no perfil próprio do Terminal. A atendente entra uma vez em cada site e manda salvar; nas próximas já vem preenchido. As senhas ficam só neste computador, no perfil do Terminal, e não vêm do Chrome dela.'
            : 'Desligado: o navegador interno não guarda senha nem preenche sozinho (padrão). Ligue só no computador de uma atendente que queira que o Terminal lembre as senhas dos sites. Precisa do Terminal 2.16.2 ou mais novo.' })));

        const leve = d.lightMode === true;
        const chaveLeve = el('button', { type: 'button', className: 'interruptor', role: 'switch', 'aria-checked': String(leve), 'aria-labelledby': 'leve-titulo', 'aria-describedby': 'leve-texto', disabled: !pode('devices.manage'), 'data-k': 'leve' });
        chaveLeve.onclick = () => agir(chaveLeve, () => api('PATCH', `/devices/${encodeURIComponent(d.id)}`, { lightMode: !leve }),
          { recarregar: ['devices'], ok: leve ? 'Modo leve desligado neste computador.' : 'Modo leve ligado neste computador. As abas e as vigias mudam em até 15 segundos; a gravação, em até 2 minutos.' });
        corpo.push(el('div', { className: 'obs' }, el('strong', { id: 'leve-titulo', textContent: 'Modo leve (computador fraco)' }), chaveLeve,
          el('p', { id: 'leve-texto', textContent: leve
            ? 'Ligado: a gravação fica menor (1280 pontos, um quadro a cada 2 segundos) e os sites parados há 10 minutos dormem e acordam no clique (um site que se atualiza sozinho pode precisar ser fechado e aberto de novo). WhatsApp e CRM nunca dormem: só liberam memória e continuam recebendo mensagens. Os navegadores são conferidos a cada 10 segundos, então um site bloqueado pode aparecer por alguns segundos a mais.'
            : 'Desligado: o Terminal trabalha normalmente. Ligue só em computador lento. Precisa do Terminal 2.16.1 ou mais novo.' })));

        // Papel de parede da tela inicial (pedido do dono, 26/11/2026). A tela inicial vem desta Central: vale em qualquer versão do Terminal.
        const papel = texto(d.wallpaper, 120);
        const caixaPapel = el('div', { className: 'obs papel' }, el('strong', { id: 'papel-titulo', textContent: 'Papel de parede da tela inicial' }));
        const acoesPapel = el('div', { className: 'acoes junto' });
        if (pode('devices.manage')) {
          const entrada = el('input', { type: 'file', accept: 'image/png,image/jpeg,image/webp', hidden: true, 'aria-hidden': 'true', tabIndex: -1 });
          const escolher = el('button', { type: 'button', className: 'btn claro p', 'data-k': 'papel-escolher', textContent: papel ? 'Trocar a imagem' : 'Escolher uma imagem' });
          escolher.onclick = () => { entrada.value = ''; entrada.click(); };
          entrada.onchange = async () => {
            const arquivo = entrada.files && entrada.files[0];
            if (!arquivo) return;
            if (arquivo.size > 8 * 1024 * 1024) { recado('A imagem passa de 8 MB. Escolha uma menor.', true); return; }
            await agir(escolher, () => enviarPapelDeParede(d.id, arquivo), { recarregar: ['devices'], ok: `Papel de parede enviado. A tela inicial de ${primeiro(nome)} muda em até 15 segundos.` });
          };
          acoesPapel.append(escolher, entrada);
          if (papel) {
            const tirar = el('button', { type: 'button', className: 'btn claro p', 'data-k': 'papel-tirar', textContent: 'Tirar' });
            tirar.onclick = () => agir(tirar, () => api('DELETE', `/devices/${encodeURIComponent(d.id)}/wallpaper`), { recarregar: ['devices'], ok: `Papel de parede tirado. A tela inicial de ${primeiro(nome)} volta ao normal em até 15 segundos.` });
            acoesPapel.append(tirar);
          }
        }
        caixaPapel.append(acoesPapel);
        if (papel) caixaPapel.append(el('img', { className: 'amostra', src: `/api/v1/devices/${encodeURIComponent(d.id)}/wallpaper?v=${encodeURIComponent(papel)}`, alt: `Papel de parede atual de ${primeiro(nome)}` }));
        if (papel) {
          const azulejo = d.wallpaperTile === true;
          const chaveAzulejo = el('button', { type: 'button', className: 'interruptor', role: 'switch', 'aria-checked': String(azulejo), 'aria-labelledby': 'azulejo-titulo', disabled: !pode('devices.manage'), 'data-k': 'papel-azulejo' });
          chaveAzulejo.onclick = () => agir(chaveAzulejo, () => api('PATCH', `/devices/${encodeURIComponent(d.id)}`, { wallpaperTile: !azulejo }),
            { recarregar: ['devices'], ok: azulejo ? 'A imagem passa a cobrir a tela inteira, uma vez só.' : 'A imagem passa a repetir como azulejo.' });
          caixaPapel.append(el('div', { className: 'linha-chave' }, el('span', { id: 'azulejo-titulo', textContent: 'Repetir como azulejo (para padrões pequenos)' }), chaveAzulejo));
        }
        caixaPapel.append(el('p', { id: 'papel-texto', textContent: papel
          ? 'A tela inicial do Terminal mostra esta imagem de fundo, uma vez só, cobrindo a tela. Ligue "Repetir como azulejo" só para um padrão pequeno que deva se repetir.'
          : 'A tela inicial do Terminal fica branca. Envie uma imagem PNG, JPG ou WEBP de até 8 MB para ficar de fundo neste computador.' }));
        corpo.push(caixaPapel);
      }
    }
    corpo.push(el('p', { className: 'aviso-linha' }, ic('lock', 18), 'Você vê o status e os aplicativos em uso. A tela pode ser vista ao vivo, em "Ver a tela", e fica gravada por 3 meses, em "Gravações". A barra do Terminal avisa a atendente, e cada abertura fica na auditoria. O que ela digita não é registrado.'));
    if (pode('devices.revoke')) {
      const rem = el('button', { type: 'button', className: 'btn perigo', 'data-k': 'remover' }, ic('trash', 18), 'Remover máquina');
      rem.onclick = async () => {
        const sim = await confirmar({ titulo: `Remover ${texto(d.hostname)}?`, texto: `A máquina de ${nome} sai da Central e o Terminal dela para de funcionar na hora. Para voltar, será preciso cadastrar de novo com um código novo.`, botao: 'Remover máquina' });
        if (!sim) return;
        const feito = await agir(rem, () => api('DELETE', `/devices/${encodeURIComponent(d.id)}`), { recarregar: ['devices', 'alerts'] });
        if (feito) { fecharGaveta(); recado(`${texto(d.hostname)} foi removida.`); }
      };
      corpo.push(el('div', { className: 'zona-risco' }, rem, el('p', { textContent: 'O acesso desta máquina ao servidor é cancelado imediatamente.' })));
    }
  }

  if (S.aba === 'acesso') {
    const espera = situacaoLista('items');
    if (espera) corpo.push(el('p', { className: 'vazio', textContent: espera }));
    else {
      const itens = S.items.filter((s) => s.status !== 'pending' && s.enabled !== false), liberados = itens.filter((s) => temAcesso(s, d.id)).length;
      const maisSite = el('button', { type: 'button', className: 'btn p', 'data-k': 'mais-site' }, ic('plus', 16), 'Adicionar site');
      maisSite.onclick = () => novoSite([d.id]);
      const maisProg = el('button', { type: 'button', className: 'btn claro p', 'data-k': 'mais-prog' }, ic('plus', 16), 'Adicionar programa');
      maisProg.onclick = () => novoPrograma([d.id]);
      const botoes = [pode('apps.websites.manage') ? maisSite : null, pode('apps.executables.propose') ? maisProg : null].filter(Boolean);
      corpo.push(el('div', {}, el('p', {}, el('strong', { className: 'num forte', textContent: `${liberados} de ${itens.length}` }), ` liberados para ${primeiro(nome)}.`),
        botoes.length ? el('div', { className: 'acoes folga' }, ...botoes) : null));
      if (!itens.length) corpo.push(el('p', { className: 'vazio', textContent: 'Nenhum site ou programa liberado ainda.' }));
      else corpo.push(el('ul', { className: 'lista-acesso' }, ...itens.map((s) => {
        const tem = temAcesso(s, d.id);
        const chave = el('button', { type: 'button', className: 'interruptor', role: 'switch', 'aria-checked': String(tem), 'aria-label': `${texto(s.name)} para ${nome}`, disabled: !podeEditar(s), 'data-k': `acesso:${s.id}` });
        chave.onclick = () => agir(chave, () => api('PATCH', `/items/${encodeURIComponent(s.id)}`, { audience: novaAudiencia(s, d.id, !tem) }), { recarregar: ['items'] });
        return el('li', {}, avatar(s.name, 'q'), el('span', { className: 'n', textContent: texto(s.name) }), s.kind === 'program' ? selo('neutro', 'Programa') : null, chave);
      })));
    }
  }

  if (S.aba === 'historico') {
    const h = S.hist.id === d.id ? S.hist : { linhas: null, erro: null };
    if (!h.linhas) corpo.push(el('p', { className: 'vazio', textContent: h.erro ? `Não foi possível carregar o histórico. ${h.erro}` : 'Carregando…' }));
    else if (!h.linhas.length) corpo.push(el('p', { className: 'vazio', textContent: 'Nada registrado para esta máquina ainda.' }));
    else {
      const longo = h.linhas.some((l) => { const dt = dataDe(l.at); return dt && !mesmoDia(dt, new Date()); });
      corpo.push(el('ul', { className: `tempo${longo ? ' longo' : ''}` }, ...h.linhas.map((l) => el('li', {}, el('time', { dateTime: texto(l.at), textContent: quandoCurto(l.at) }), el('span', { textContent: texto(l.text) })))),
        el('p', { className: 'aviso-linha' }, ic('info', 18), 'Os 100 registros mais recentes desta máquina.'));
    }
  }

  if (S.aba === 'notas') {
    const n = S.notas.id === d.id ? S.notas : { linhas: null, erro: null, cor: 'yellow' };
    if (pode('devices.manage')) {
      const chave = `recado:${d.id}`;
      const campo = el('textarea', { className: 'campo', rows: 3, maxLength: 2000, placeholder: `Escreva um recado para ${primeiro(nome)}`, 'aria-label': `Recado para ${nome}`, 'data-k': 'recado-texto', value: S.rascunho.get(chave) || '' });
      campo.oninput = () => S.rascunho.set(chave, campo.value);
      const cores = el('div', { className: 'nota-cores', role: 'radiogroup', 'aria-label': 'Cor do recado' }, ...CORES_NOTA.map(([cor, rotulo]) => {
        const b = el('button', { type: 'button', className: `nota-${cor}`, role: 'radio', 'aria-checked': String(n.cor === cor), 'aria-label': rotulo, title: rotulo, 'data-k': `recado-cor:${cor}` });
        b.onclick = () => { S.notas.cor = cor; desenharGaveta(); };
        return b;
      }));
      const enviar = el('button', { type: 'button', className: 'btn', 'data-k': 'recado-enviar' }, 'Colar na tela');
      enviar.onclick = async () => {
        const recadoTexto = campo.value.trim();
        if (!recadoTexto) { recado('Escreva o recado antes de colar.', true); campo.focus(); return; }
        const feito = await agir(enviar, () => api('POST', `/devices/${encodeURIComponent(d.id)}/notes`, { text: recadoTexto, color: S.notas.cor }),
          { ok: `Recado colado na tela de ${primeiro(nome)}. Aparece em até 20 segundos, se o computador estiver ligado.` });
        if (feito) { S.rascunho.delete(chave); await carregarNotas(d.id); desenharGaveta(); }
      };
      corpo.push(el('div', { className: 'nota-enviar' }, el('strong', { textContent: 'Colar um recado na tela' }), campo, el('div', { className: 'nota-enviar-fim' }, cores, enviar)));
    }
    if (!n.linhas) corpo.push(el('p', { className: 'vazio', textContent: n.erro ? `Não foi possível carregar as notas. ${n.erro}` : 'Carregando…' }));
    else if (!n.linhas.length) corpo.push(el('p', { className: 'vazio', textContent: `${primeiro(nome)} ainda não tem notas adesivas.` }));
    else corpo.push(el('div', { className: 'notas-lista' }, ...n.linhas.map((nota) => {
      const cor = CORES_NOTA.some(([c]) => c === nota.color) ? nota.color : 'yellow';
      const topo = el('div', { className: 'nota-topo' }, el('span', { textContent: nota.from ? `Recado de ${texto(nota.from)}` : 'Nota da atendente' }),
        el('span', { textContent: `${nota.open ? 'Aberta na tela' : 'Só na lista'} · ${quando(nota.updatedAt)}` }));
      if (nota.from && pode('devices.manage')) {
        const tirar = el('button', { type: 'button', className: 'redondo', 'aria-label': 'Retirar este recado', title: 'Retirar este recado', 'data-k': `nota-tirar:${nota.id}` }, ic('trash', 16));
        tirar.onclick = async () => {
          if (!await confirmar({ titulo: 'Retirar este recado?', texto: `O recado some da tela e da lista de notas de ${primeiro(nome)}.`, botao: 'Retirar recado' })) return;
          const feito = await agir(tirar, () => api('DELETE', `/devices/${encodeURIComponent(d.id)}/notes/${encodeURIComponent(nota.id)}`), { ok: 'Recado retirado.' });
          if (feito) { await carregarNotas(d.id); desenharGaveta(); }
        };
        topo.append(tirar);
      }
      const partes = textoDaNota(nota.content);
      return el('div', { className: `nota-cartao nota-${cor}` }, topo, el('div', { className: 'nota-corpo' }, ...(partes.length ? partes : [el('em', { textContent: 'Nota vazia' })])));
    })));
    corpo.push(el('p', { className: 'aviso-linha' }, ic('lock', 18), 'A atendente é avisada, na lista de notas dela, de que o TI pode ler as notas. Cada vez que esta aba é aberta fica registrado na auditoria. Pela Central só dá para retirar os recados enviados pelo TI.'));
  }

  const alvo = $('gaveta-corpo'), rolagem = alvo.scrollTop;
  trocar(alvo, corpo);
  alvo.scrollTop = rolagem;
  $('gaveta').hidden = false; $('gaveta-veu').hidden = false;
}

// ------------------------------------------------------- sites e programas
function desenharPropostas() {
  const propostas = (S.items || []).filter((s) => s.status === 'pending');
  const aprova = pode('apps.executables.approve');
  if (!mudou('propostas', [propostas, [...S.erroLinha], aprova, (S.devices || []).map((d) => [d.id, d.attendantName])])) return;
  trocar($('pendencias'), propostas.map((prog) => {
    const chave = `proposta:${prog.id}`, p = prog.proposal || {};
    const aprovar = el('button', { type: 'button', className: 'btn verde', 'data-k': `ok:${prog.id}` }, ic('check', 18), 'Aprovar');
    const recusar = el('button', { type: 'button', className: 'btn claro', textContent: 'Recusar', 'data-k': `nao:${prog.id}` });
    const tentar = async (botao, caminho, ok) => {
      botao.disabled = true;
      try {
        await api('POST', `/items/${encodeURIComponent(prog.id)}/${caminho}`);
        S.mut += 1; S.erroLinha.delete(chave);
        await carregar('items'); desenhar(); recado(ok);
      } catch (e) {
        if (e.status === 401) return;
        // O 403 de "quem propôs não pode aprovar" aparece aqui, junto da proposta.
        S.erroLinha.set(chave, e.message); botao.disabled = false; desenharPropostas();
      }
    };
    aprovar.onclick = () => tentar(aprovar, 'approve', `${texto(prog.name)} aprovado por duas pessoas, para ${noMeio(quemUsa(prog))}.`);
    recusar.onclick = async () => {
      if (await confirmar({ titulo: `Recusar ${texto(prog.name)}?`, texto: 'A proposta é removida. Para liberar o programa depois, será preciso propor de novo.', botao: 'Recusar proposta' })) tentar(recusar, 'reject', `A proposta de ${texto(prog.name)} foi recusada.`);
    };
    const erro = S.erroLinha.get(chave);
    return el('div', { className: 'pendencia' }, el('i', {}, ic('clock', 24)),
      el('div', {}, el('h3', { textContent: `${texto(prog.name)} aguarda a segunda aprovação` }),
        el('p', { textContent: `Proposto por ${texto(p.by) || 'outro administrador'} (${quando(p.at).toLowerCase()}), para ${noMeio(quemUsa(prog))}. Motivo: ${texto(p.reason) || 'não informado'}. Quem propôs não pode aprovar.` }),
        el('p', { className: 'dica', textContent: texto(prog.target) })),
      aprova ? aprovar : null, aprova ? recusar : null,
      erro ? el('p', { className: 'erro', role: 'alert', textContent: erro }) : null);
  }));
}

function desenharApps() {
  const termo = $('f-app').value.trim().toLowerCase();
  const nomes = (S.devices || []).map((d) => [d.id, d.attendantName, d.hostname, d.state]);
  if (!mudou('apps', [S.items, S.erro.items, S.fTipo, termo, nomes])) return;

  trocar($('f-tipo'), ['Todos', 'Sites', 'Programas'].map((t) => {
    const b = el('button', { type: 'button', textContent: t, 'aria-pressed': String(S.fTipo === t), 'data-k': `tipo:${t}` });
    b.onclick = () => { S.fTipo = t; desenharApps(); };
    return b;
  }));

  const colunas = ['Nome', 'Tipo', 'Quem usa', 'Situação', 'Liberado', ''];
  const cab = el('thead', {}, el('tr', {}, ...colunas.map((t) => (t ? el('th', { textContent: t, scope: 'col' }) : el('th', { scope: 'col', className: 'estreita' }, el('span', { className: 'so-leitor', textContent: 'Ações' }))))));
  const linhaUnica = (mensagem) => el('tbody', {}, el('tr', {}, el('td', { colSpan: colunas.length, className: 'vazio', textContent: mensagem })));
  const espera = situacaoLista('items');
  if (espera) { trocar($('tb-apps'), [cab, linhaUnica(espera)]); return; }

  const linhas = S.items.filter((s) => (S.fTipo === 'Todos' || (S.fTipo === 'Programas') === (s.kind === 'program'))
    && (!termo || texto(s.name).toLowerCase().includes(termo) || texto(s.target).toLowerCase().includes(termo) || (s.extraHosts || []).some((h) => texto(h).toLowerCase().includes(termo))));
  const corpo = el('tbody', {}, ...linhas.map((s) => {
    const edita = podeEditar(s), pendente = s.status === 'pending', programa = s.kind === 'program', liberado = s.enabled !== false && !pendente;
    const pessoas = (s.audience ? s.audience.map(maquina).filter(Boolean) : aprovadas()).map(nomeDe);
    const quem = el('button', { type: 'button', className: 'elo-quem', disabled: !edita || pendente, 'data-k': `quem:${s.id}` }, pessoas.length ? el('span', { className: 'pilha' }, ...pessoas.slice(0, 3).map((p) => avatar(p, 'm'))) : null, quemUsa(s));
    quem.setAttribute('aria-label', edita && !pendente ? `Alterar quem usa ${texto(s.name)}: ${quemUsa(s)}` : `Quem usa ${texto(s.name)}: ${quemUsa(s)}`);
    quem.onclick = () => editarAcesso(s);
    const chave = el('button', { type: 'button', className: 'interruptor', role: 'switch', 'aria-checked': String(liberado), 'aria-label': `${liberado ? 'Bloquear' : 'Liberar'} ${texto(s.name)}`, disabled: pendente || !edita, 'data-k': `liberado:${s.id}` });
    chave.onclick = () => agir(chave, () => api('PATCH', `/items/${encodeURIComponent(s.id)}`, { enabled: !liberado }), { recarregar: ['items'], ok: `${texto(s.name)} foi ${liberado ? 'bloqueado' : 'liberado'}.` });

    const acoes = el('div', { className: 'acoes-linha' });
    if (edita && !programa) {
      const editar = el('button', { type: 'button', className: 'redondo', 'aria-label': `Editar ${texto(s.name)} e os domínios adicionais`, title: 'Editar e domínios adicionais', 'data-k': `editar:${s.id}` }, ic('edit', 18));
      editar.onclick = () => editarSite(s);
      acoes.append(editar);
    }
    if (edita && !pendente) {
      const excluir = el('button', { type: 'button', className: 'redondo rubi', 'aria-label': `Excluir ${texto(s.name)}`, title: 'Excluir', 'data-k': `excluir:${s.id}` }, ic('trash', 18));
      excluir.onclick = async () => {
        const sim = await confirmar({ titulo: `Excluir ${texto(s.name)}?`, texto: `${programa ? 'O programa' : 'O site'} some da lista de todas as atendentes. Se for só por um tempo, prefira desligar o interruptor "Liberado".`, botao: 'Excluir' });
        if (sim) agir(excluir, () => api('DELETE', `/items/${encodeURIComponent(s.id)}`), { recarregar: ['items', 'observed'], ok: `${texto(s.name)} foi excluído.` });
      };
      acoes.append(excluir);
    }
    const extras = (s.extraHosts || []).length;
    return el('tr', {},
      el('td', {}, el('div', { className: 'celula' }, avatar(s.name, 'q'), el('div', { style: 'min-width:0' }, el('b', { textContent: texto(s.name) }),
        el('small', { textContent: texto(s.target), title: texto(s.target) }),
        extras ? el('small', { className: 'extras', textContent: `+ ${plural(extras, 'domínio adicional', 'domínios adicionais')}`, title: s.extraHosts.join('\n') }) : null))),
      el('td', { textContent: programa ? 'Programa' : 'Site' }), el('td', {}, quem),
      el('td', {}, pendente ? selo('pendente', 'Aguardando aprovação') : liberado ? selo('online', 'Liberado') : selo('bloqueado', 'Bloqueado')),
      el('td', {}, chave), el('td', { className: 'estreita' }, acoes));
  }));
  trocar($('tb-apps'), [cab, linhas.length ? corpo : linhaUnica(S.items.length ? 'Nada encontrado com esse filtro.' : 'Nenhum site ou programa cadastrado. Use "Adicionar site" para cadastrar o primeiro.')]);
}
$('f-app').oninput = desenharApps;

function desenharObservados() {
  const permite = pode('apps.websites.manage');
  const sites = (S.items || []).filter((s) => s.kind === 'site').map((s) => [s.id, s.name]);
  if (!mudou('observados', [S.observed, S.erro.observed, sites, permite])) return;
  const colunas = ['Domínio', 'Aberto a partir de', 'Máquina', 'Vezes', 'Última vez', ''];
  const cab = el('thead', {}, el('tr', {}, ...colunas.map((t) => (t ? el('th', { textContent: t, scope: 'col' }) : el('th', { scope: 'col', className: 'estreita' }, el('span', { className: 'so-leitor', textContent: 'Ações' }))))));
  const linhaUnica = (mensagem) => el('tbody', {}, el('tr', {}, el('td', { colSpan: colunas.length, className: 'vazio', textContent: mensagem })));
  const espera = situacaoLista('observed');
  if (espera) { trocar($('tb-observados'), [cab, linhaUnica(espera)]); return; }
  if (!S.observed.length) { trocar($('tb-observados'), [cab, linhaUnica('Nenhum domínio novo observado. Quando uma atendente entrar em um endereço fora da lista, ele aparece aqui.')]); return; }

  trocar($('tb-observados'), [cab, el('tbody', {}, ...S.observed.map((o) => {
    const chave = `obs:${o.host}:${o.itemId || ''}`;
    let escolha = null;
    if (!o.itemId && permite) {
      escolha = el('select', { className: 'campo p', 'aria-label': `Site que usa ${texto(o.host)}`, 'data-k': `sel:${chave}` }, el('option', { value: '', textContent: 'Escolha o site…' }), ...sites.map(([id, nome]) => el('option', { value: id, textContent: texto(nome) })));
      escolha.value = S.rascunho.get(chave) || '';
      escolha.onchange = () => S.rascunho.set(chave, escolha.value);
    }
    const permitir = el('button', { type: 'button', className: 'btn p', 'data-k': `permitir:${chave}` }, ic('check', 16), 'Permitir');
    permitir.setAttribute('aria-label', o.itemName ? `Permitir ${texto(o.host)} em ${texto(o.itemName)}` : `Permitir ${texto(o.host)}`);
    permitir.onclick = () => {
      const itemId = o.itemId || (escolha && escolha.value);
      if (!itemId) { recado('Escolha em qual site este domínio deve ser permitido.', true); if (escolha) escolha.focus(); return; }
      const destino = (sites.find(([id]) => id === itemId) || [])[1] || o.itemName || 'site';
      agir(permitir, () => api('POST', '/observed-hosts/allow', { host: o.host, itemId }), { recarregar: ['observed', 'items'], ok: `${texto(o.host)} agora é permitido em ${texto(destino)}.` }).then((feito) => { if (feito) S.rascunho.delete(chave); });
    };
    return el('tr', {},
      el('td', {}, el('span', { className: 'dominio', textContent: texto(o.host) })),
      el('td', {}, o.itemId ? texto(o.itemName) : escolha || texto(o.itemName) || 'Site não identificado',
        !o.itemId && escolha && o.itemName ? el('small', { className: 'dica', style: 'display:block;margin-top:4px', textContent: `Veio de ${texto(o.itemName)}, que não existe mais.` }) : null),
      el('td', { textContent: texto(o.deviceLabel) }),
      el('td', { className: 'num', textContent: texto(o.count) }),
      el('td', { textContent: quando(o.lastAt) }),
      el('td', { className: 'estreita' }, permite ? permitir : null));
  }))]);
}

// --------------------------------------------- alertas, notificações, auditoria
// Para quem vale a decisão: todas ou uma ou mais atendentes. A escolha (ids; lista vazia = todas) fica guardada por
// chave para sobreviver ao redesenho da tabela; depois da decisão volta para o padrão da linha.
const quemEscolhido = {};
function seletorQuem(k, item, padrao = []) {
  if (quemEscolhido[k] && !quemEscolhido[k].every((id) => padrao.includes(id) || aprovadas().some((d) => d.id === id))) delete quemEscolhido[k];
  const b = el('button', { type: 'button', className: 'campo quem', 'data-k': k, 'aria-haspopup': 'dialog' });
  b.ler = () => quemEscolhido[k] || padrao;
  b.mostrar = () => {
    const nomes = b.ler().map((id) => { const d = maquina(id); return d ? nomeDe(d) : 'a atendente'; });
    b.textContent = !nomes.length ? 'Para todas' : nomes.length === 1 ? `Só ${nomes[0]}` : `${nomes.length} selecionadas`;
    b.title = nomes.length ? nomes.join(', ') : 'Todas as atendentes';
    b.setAttribute('aria-label', `Para quem vale a decisão sobre ${item}: ${b.title}. Mudar`);
  };
  b.onclick = async () => {
    const ids = await escolherQuem(b.ler(), item);
    if (!ids) return;
    quemEscolhido[k] = ids;
    // A tabela pode ter sido redesenhada com a janela aberta: atualiza o botão que está na tela agora.
    const atual = document.querySelector(`[data-k="${CSS.escape(k)}"]`);
    if (atual) { atual.mostrar(); atual.focus(); }
  };
  b.mostrar();
  return b;
}
function limparQuem(k) {
  delete quemEscolhido[k];
  const b = document.querySelector(`[data-k="${CSS.escape(k)}"]`);
  if (b) b.mostrar();
}
// Janela com uma caixa por atendente. Devolve os ids marcados, [] para todas ou null se cancelou.
function escolherQuem(atuais, item) {
  return new Promise((resolver) => {
    const dlg = $('dlg-quem');
    $('quem-texto').textContent = `A decisão sobre ${item} vale para:`;
    const lista = aprovadas(), nomes = lista.map(nomeDe);
    const caixa = (marcada, nome, detalhe) => {
      const c = el('input', { type: 'checkbox' });
      c.checked = marcada;
      return [c, el('label', {}, c, el('span', {}, nome, detalhe ? el('small', { textContent: detalhe }) : null))];
    };
    const [todas, linhaTodas] = caixa(!atuais.length, 'Todas as atendentes');
    const linhas = lista.map((d) => {
      // Nome repetido (mais de um aparelho): mostra qual é o aparelho.
      const nome = nomeDe(d), repetido = nomes.filter((n) => n === nome).length > 1;
      const [c, linha] = caixa(atuais.includes(d.id), nome, repetido ? texto(d.hostname) : '');
      return { id: d.id, nome, c, linha };
    }).sort((x, y) => x.nome.localeCompare(y.nome, 'pt-BR'));
    const marcadas = () => linhas.filter((l) => l.c.checked).map((l) => l.id);
    const conferir = () => { $('quem-ok').disabled = !todas.checked && !marcadas().length; };
    todas.onchange = () => { if (todas.checked) for (const l of linhas) l.c.checked = false; conferir(); };
    for (const l of linhas) l.c.onchange = () => { if (l.c.checked) todas.checked = false; conferir(); };
    trocar($('quem-lista'), [linhaTodas, ...linhas.map((l) => l.linha)]);
    conferir();
    let resposta = null;
    dlg.querySelector('form').onsubmit = (e) => { e.preventDefault(); resposta = todas.checked ? [] : marcadas(); dlg.close(); };
    dlg.addEventListener('close', () => resolver(resposta), { once: true });
    dlg.showModal();
  });
}
// Manda a decisão uma vez por atendente (ou uma só, para todas). Se uma falhar, diz em quais já valeu.
async function enviarDecisao(caminho, corpo, ids, recarregar) {
  if (!ids.length) { await api('POST', caminho, corpo); return; }
  const feitas = [];
  for (const deviceId of ids) {
    try { await api('POST', caminho, { ...corpo, deviceId }); } catch (e) {
      if (!feitas.length || e.status === 401) throw e;
      await carregar(...recarregar);
      desenhar();
      throw new ErroApi(e.status, `${e.message} A decisão já valeu para: ${feitas.join(', ')}.`);
    }
    feitas.push(nomesDe([deviceId]));
  }
}
const nomesDe = (ids, reserva) => ids.map((id) => { const d = maquina(id); return d ? nomeDe(d) : reserva || 'a atendente'; }).join(', ');

// ======================================================= aplicativos do computador
// O Terminal deixa a atendente abrir os aplicativos do computador; na primeira vez o pedido chega aqui. O TI libera ou
// bloqueia só para aquela atendente ou para todas; a decisão de uma atendente vale mais que a decisão para todas.
const nomeApp = (a) => { const d = a.deviceId && maquina(a.deviceId); return d ? nomeDe(d) : texto(a.deviceLabel) || 'a atendente'; };
function decidirAplicativo(botao, exe, decisao, ids = [], reserva = '', nome = '') {
  const corpo = { exe, decision: decisao };
  const quem = nomesDe(ids, reserva);
  if (nome) corpo.name = nome;
  const para = ids.length ? `só para ${quem}` : 'para todas as atendentes';
  const rotulo = nome ? `${texto(nome)} (${texto(exe)})` : texto(exe);
  const ok = decisao === 'reset' ? `${rotulo}: ${quem} volta a seguir a decisão para todas.`
    : decisao === 'allow' ? `${rotulo} foi liberado ${para}.` : `${rotulo} foi bloqueado ${para}.`;
  return agir(botao, () => enviarDecisao('/device-apps/decide', corpo, ids, ['aplicativos', 'alerts']), { recarregar: ['aplicativos', 'alerts'], ok });
}
function desenharAplicativos() {
  const permite = pode('apps.executables.approve');
  const lista = S.aplicativos || [];
  const pendentes = lista.filter((a) => a.status === 'pending'), decididos = lista.filter((a) => a.status !== 'pending');
  const espera = situacaoLista('aplicativos');
  $('aplicativos-frase').textContent = espera || (pendentes.length
    ? `${plural(pendentes.length, 'pedido espera', 'pedidos esperam')} a sua decisão. Enquanto você não decide, o aplicativo continua como está: abrindo, ou bloqueado se já estava bloqueado para todas.`
    : 'Nenhum aplicativo esperando decisão. Quando uma atendente abrir pela primeira vez um aplicativo que não é programa cadastrado, ele aparece aqui com o nome dela.');
  $('aplicativos-novo').hidden = !permite;

  // Atendentes do formulário "Decidir um aplicativo" (mantém a escolha atual).
  const maquinas = aprovadas().map((d) => [d.id, nomeDe(d)]).sort((a, b) => a[1].localeCompare(b[1], 'pt-BR'));
  if (mudou('aplicativos-quem', maquinas)) trocar($('aplicativos-quem'), [seletorQuem('aplicativos-form', 'o aplicativo')]);

  if (!mudou('aplicativos', [S.aplicativos, S.erro.aplicativos, permite, maquinas, new Date().toDateString()])) return;
  desenharTabelasAplicativos(pendentes, decididos, espera, permite);
}
$('aplicativos-novo').addEventListener('submit', (e) => {
  e.preventDefault();
  const decisao = e.submitter && e.submitter.dataset.decisao;
  const campo = $('aplicativos-exe'), exe = campo.value.trim();
  const ids = quemEscolhido['aplicativos-form'] || [];
  if (!decisao) return;
  if (!exe) { recado('Escreva o nome do aplicativo, por exemplo spotify.exe.', true); campo.focus(); return; }
  decidirAplicativo(e.submitter, exe, decisao, ids).then((feito) => { if (feito) { campo.value = ''; limparQuem('aplicativos-form'); } });
});

// As duas tabelas da aba Aplicativos: esperando decisão e já decididos.
function desenharTabelasAplicativos(pendentes, decididos, espera, permite) {
  const cabecalho = (colunas) => el('thead', {}, el('tr', {}, ...colunas.map((t) => (t ? el('th', { textContent: t, scope: 'col' }) : el('th', { scope: 'col', className: 'estreita' }, el('span', { className: 'so-leitor', textContent: 'Ações' }))))));
  const linhaUnica = (n, mensagem) => el('tbody', {}, el('tr', {}, el('td', { colSpan: n, className: 'vazio', textContent: mensagem })));
  const chave = (a) => `${a.scope}:${a.deviceId || ''}:${a.exe}`;
  // escopo(): devolve os ids das atendentes ([] = todas) no momento do clique.
  const botao = (a, decisao, escopo, quem) => {
    const liberar = decisao === 'allow', voltar = decisao === 'reset';
    const b = el('button', { type: 'button', className: voltar || liberar ? 'btn claro p' : 'btn perigo p', 'data-k': `aplicativos:${decisao}:${chave(a)}` },
      ic(voltar ? 'x' : liberar ? 'check' : 'lock', 16), voltar ? 'Tirar' : liberar ? 'Liberar' : 'Bloquear');
    b.setAttribute('aria-label', voltar ? `Tirar a decisão de ${texto(a.exe)} só para ${quem}` : `${liberar ? 'Liberar' : 'Bloquear'} ${texto(a.exe)}`);
    if (voltar) b.title = `Tira a decisão só para ${quem}: volta a valer a decisão para todas.`;
    b.onclick = () => {
      decidirAplicativo(b, a.exe, decisao, escopo(), quem, a.name).then((feito) => { if (feito) { limparQuem(`aplicativos-decidido:${chave(a)}`); limparQuem(`aplicativos-vale:${chave(a)}`); } });
    };
    return b;
  };
  const acoes = (...botoes) => el('td', { className: 'estreita' }, permite ? el('div', { style: 'display:flex;gap:8px' }, ...botoes) : null);
  const nada = '—';
  const arquivo = (a) => { const t = el('span', { className: 'dominio', textContent: texto(a.exe) }); if (a.path) t.title = texto(a.path, 300); return t; };
  const nome = (a) => el('b', { textContent: texto(a.name) || texto(a.exe) });

  const colP = ['Aplicativo', 'Arquivo', 'Atendente', 'Vezes', 'Última vez', 'Vale para', ''];
  trocar($('tb-aplicativos-pendentes'), [cabecalho(colP), espera ? linhaUnica(colP.length, espera) : !pendentes.length ? linhaUnica(colP.length, 'Tudo decidido.') : el('tbody', {}, ...pendentes.map((a) => {
    const quem = nomeApp(a), k = chave(a);
    const ela = a.scope === 'device' && a.deviceId;
    const vale = ela ? seletorQuem(`aplicativos-vale:${k}`, texto(a.exe), [a.deviceId]) : null;
    if (vale) vale.disabled = !permite;
    const escopo = () => (vale ? vale.ler() : []);
    return el('tr', {},
      el('td', {}, nome(a), a.blockedForAll ? el('div', { style: 'margin-top:4px' }, selo('bloqueado', 'Bloqueado para todas: ela pediu')) : null),
      el('td', {}, arquivo(a)),
      el('td', { textContent: a.deviceLabel ? quem : nada }),
      el('td', { className: 'num', textContent: String(a.opens || 0) }),
      el('td', { textContent: a.lastAt ? quando(a.lastAt) : nada }),
      el('td', {}, vale || 'Todas as atendentes'),
      acoes(botao(a, 'block', escopo, quem), botao(a, 'allow', escopo, quem)));
  }))]);

  const colD = ['Aplicativo', 'Arquivo', 'Vale para', 'Situação', 'Decidido por', 'Quando', ''];
  trocar($('tb-aplicativos-decididos'), [cabecalho(colD), espera ? linhaUnica(colD.length, espera) : !decididos.length ? linhaUnica(colD.length, 'Nenhum aplicativo decidido ainda.') : el('tbody', {}, ...decididos.map((a) => {
    const bloqueado = a.status === 'blocked', ela = a.scope === 'device' && a.deviceId, quem = nomeApp(a);
    const seletor = permite && !ela ? seletorQuem(`aplicativos-decidido:${chave(a)}`, texto(a.exe)) : null;
    const escopo = () => (ela ? [a.deviceId] : seletor ? seletor.ler() : []);
    return el('tr', {},
      el('td', {}, nome(a)),
      el('td', {}, arquivo(a)),
      el('td', { textContent: ela ? `Só ${quem}` : 'Todas as atendentes' }),
      el('td', {}, bloqueado ? selo('bloqueado', 'Bloqueado') : selo('online', 'Liberado')),
      el('td', { textContent: texto(a.decidedBy) || nada }),
      el('td', { textContent: a.decidedAt ? quando(a.decidedAt) : nada }),
      ela ? acoes(botao(a, bloqueado ? 'allow' : 'block', escopo, quem), botao(a, 'reset', escopo, quem))
        : acoes(seletor, botao(a, bloqueado ? 'allow' : 'block', escopo, quem)));
  }))]);
}

// ======================================================= sites nos navegadores
// O Terminal avisa quando a atendente abre num navegador um site que não é operacional. O TI libera ou bloqueia
// só para aquela atendente ou para todas; a decisão de uma atendente vale mais que a decisão para todas.
const nomeChrome = (c) => { const d = c.deviceId && maquina(c.deviceId); return d ? nomeDe(d) : texto(c.deviceLabel) || 'a atendente'; };
function decidirChrome(botao, host, decisao, ids = [], reserva = '') {
  const corpo = { host, decision: decisao };
  const quem = nomesDe(ids, reserva);
  const para = ids.length ? `só para ${quem}` : 'para todas as atendentes';
  const ok = decisao === 'reset' ? `${texto(host)}: ${quem} volta a seguir a decisão para todas.`
    : decisao === 'allow' ? `${texto(host)} foi liberado ${para}.` : `${texto(host)} foi bloqueado ${para}.`;
  return agir(botao, () => enviarDecisao('/chrome-sites/decide', corpo, ids, ['chrome', 'alerts']), { recarregar: ['chrome', 'alerts'], ok });
}
function desenharChrome() {
  const permite = pode('apps.websites.manage');
  const lista = S.chrome || [];
  const pendentes = lista.filter((c) => c.status === 'pending'), decididos = lista.filter((c) => c.status !== 'pending');
  const espera = situacaoLista('chrome');
  $('chrome-frase').textContent = espera || (pendentes.length
    ? `${plural(pendentes.length, 'pedido espera', 'pedidos esperam')} a sua decisão. Enquanto você não decide, o site continua como está: abrindo, ou bloqueado se já estava bloqueado para todas.`
    : 'Nenhum site esperando decisão. Quando uma atendente abrir num navegador um site fora da lista, ele aparece aqui com o nome dela.');
  $('chrome-novo').hidden = !permite;

  // Atendentes do formulário "Decidir um domínio" (mantém a escolha atual).
  const maquinas = aprovadas().map((d) => [d.id, nomeDe(d)]).sort((a, b) => a[1].localeCompare(b[1], 'pt-BR'));
  if (mudou('chrome-quem', maquinas)) trocar($('chrome-quem'), [seletorQuem('chrome-form', 'o domínio')]);

  const semAcento = (t) => t.normalize('NFD').replace(/[̀-ͯ]/g, '').toLowerCase();
  const filtro = { busca: semAcento($('chrome-busca').value.trim()), situacao: $('chrome-situacao').value };
  if (!mudou('chrome', [S.chrome, S.erro.chrome, permite, maquinas, filtro, new Date().toDateString()])) return;

  const cabecalho = (colunas) => el('thead', {}, el('tr', {}, ...colunas.map((t) => (t ? el('th', { textContent: t, scope: 'col' }) : el('th', { scope: 'col', className: 'estreita' }, el('span', { className: 'so-leitor', textContent: 'Ações' }))))));
  const linhaUnica = (n, mensagem) => el('tbody', {}, el('tr', {}, el('td', { colSpan: n, className: 'vazio', textContent: mensagem })));
  const tempo = (min) => (!min ? 'menos de 1 min' : min < 60 ? `${min} min` : `${Math.floor(min / 60)} h ${min % 60} min`);
  const chave = (c) => `${c.scope}:${c.deviceId || ''}:${c.host}`;
  // escopo(): devolve os ids das atendentes ([] = todas) no momento do clique.
  const botao = (c, decisao, escopo, quem) => {
    const liberar = decisao === 'allow', voltar = decisao === 'reset';
    const b = el('button', { type: 'button', className: voltar || liberar ? 'btn claro p' : 'btn perigo p', 'data-k': `chrome:${decisao}:${chave(c)}` },
      ic(voltar ? 'x' : liberar ? 'check' : 'lock', 16), voltar ? 'Tirar' : liberar ? 'Liberar' : 'Bloquear');
    b.setAttribute('aria-label', voltar ? `Tirar a decisão de ${texto(c.host)} só para ${quem}` : `${liberar ? 'Liberar' : 'Bloquear'} ${texto(c.host)}`);
    if (voltar) b.title = `Tira a decisão só para ${quem}: volta a valer a decisão para todas.`;
    b.onclick = () => {
      decidirChrome(b, c.host, decisao, escopo(), quem).then((feito) => { if (feito) { limparQuem(`chrome-decidido:${chave(c)}`); limparQuem(`chrome-vale:${chave(c)}`); } });
    };
    return b;
  };
  const acoes = (...botoes) => el('td', { className: 'estreita' }, permite ? el('div', { style: 'display:flex;gap:8px' }, ...botoes) : null);
  const nada = '—';

  const colP = ['Domínio', 'Atendente', 'Navegador', 'Vezes', 'Tempo aberto', 'Última vez', 'Vale para', ''];
  trocar($('tb-chrome-pendentes'), [cabecalho(colP), espera ? linhaUnica(colP.length, espera) : !pendentes.length ? linhaUnica(colP.length, 'Tudo decidido.') : el('tbody', {}, ...pendentes.map((c) => {
    const quem = nomeChrome(c), k = chave(c);
    const ela = c.scope === 'device' && c.deviceId;
    const vale = ela ? seletorQuem(`chrome-vale:${k}`, texto(c.host), [c.deviceId]) : null;
    if (vale) vale.disabled = !permite;
    const escopo = () => (vale ? vale.ler() : []);
    return el('tr', {},
      el('td', {}, el('span', { className: 'dominio', textContent: texto(c.host) }),
        c.blockedForAll ? el('div', { style: 'margin-top:4px' }, selo('bloqueado', 'Bloqueado para todas: ela pediu')) : null),
      el('td', { textContent: c.deviceLabel ? quem : nada }),
      el('td', { textContent: texto(c.browser) || nada }),
      el('td', { className: 'num', textContent: texto(c.visits) }),
      el('td', { className: 'num', textContent: tempo(c.minutes) }),
      el('td', { textContent: c.lastAt ? quando(c.lastAt) : nada }),
      el('td', {}, vale || 'Todas as atendentes'),
      acoes(botao(c, 'block', escopo, quem), botao(c, 'allow', escopo, quem)));
  }))]);

  // Já decididos: uma linha por site, com a regra de todas e as exceções de cada atendente.
  const sites = new Map();
  for (const c of decididos) {
    if (!sites.has(c.host)) sites.set(c.host, { host: c.host, geral: null, excecoes: [] });
    const s = sites.get(c.host);
    if (c.scope === 'device' && c.deviceId) s.excecoes.push(c); else s.geral = c;
  }
  const semWww = (h) => texto(h).replace(/^www\./, '');
  const passa = (s) => (filtro.situacao === 'todos' || (filtro.situacao === 'excecao' ? s.excecoes.length > 0 : s.geral && s.geral.status === filtro.situacao))
    && (!filtro.busca || semAcento([s.host, ...s.excecoes.map(nomeChrome)].join(' ')).includes(filtro.busca));
  const todosSites = [...sites.values()];
  const visiveis = todosSites.filter(passa).sort((a, b) => semWww(a.host).localeCompare(semWww(b.host), 'pt-BR'));
  const nGeral = (st) => todosSites.filter((s) => s.geral && s.geral.status === st).length;
  $('chrome-resumo').textContent = espera ? '' : `${plural(todosSites.length, 'site', 'sites')}: ${plural(nGeral('allowed'), 'liberado', 'liberados')} e ${plural(nGeral('blocked'), 'bloqueado', 'bloqueados')} para todas; ${todosSites.filter((s) => s.excecoes.length).length} com exceção.`;

  const autoria = (c) => [texto(c.decidedBy), c.decidedAt ? quando(c.decidedAt) : ''].filter(Boolean).join(' · ');
  const excecao = (c) => {
    const quem = nomeChrome(c);
    const tirar = permite ? el('button', { type: 'button', 'data-k': `chrome:reset:${chave(c)}`, title: `Tirar a exceção: ${quem} volta a seguir a regra de todas.` }, ic('x', 14)) : null;
    if (tirar) {
      tirar.setAttribute('aria-label', `Tirar a exceção de ${quem} em ${texto(c.host)}`);
      tirar.onclick = () => decidirChrome(tirar, c.host, 'reset', [c.deviceId], quem);
    }
    return el('span', { className: 'excecao', title: autoria(c) }, quem, tirar);
  };
  const grupo = (s, status, rotulo) => {
    const dela = s.excecoes.filter((c) => c.status === status).sort((a, b) => nomeChrome(a).localeCompare(nomeChrome(b), 'pt-BR'));
    return dela.length ? el('div', { className: 'excecoes' }, selo(status === 'blocked' ? 'bloqueado' : 'online', rotulo), ...dela.map(excecao)) : null;
  };
  const colD = ['Site', 'Todas as atendentes', 'Exceções', ''];
  trocar($('tb-chrome-decididos'), [cabecalho(colD), espera ? linhaUnica(colD.length, espera)
    : !todosSites.length ? linhaUnica(colD.length, 'Nenhum domínio decidido ainda.')
      : !visiveis.length ? linhaUnica(colD.length, 'Nenhum site com esse filtro.') : el('tbody', {}, ...visiveis.map((s) => {
        const alvo = { scope: 'all', host: s.host };
        const seletor = permite ? seletorQuem(`chrome-decidido:${chave(alvo)}`, texto(s.host)) : null;
        const escopo = () => seletor.ler();
        const bloqueado = s.geral && s.geral.status === 'blocked';
        return el('tr', {},
          el('td', {}, el('span', { className: 'dominio', textContent: texto(s.host) })),
          el('td', {}, s.geral ? selo(bloqueado ? 'bloqueado' : 'online', bloqueado ? 'Bloqueado' : 'Liberado') : el('span', { textContent: 'Sem regra', title: 'Nada foi decidido para todas neste endereço.' }),
            s.geral ? el('small', { className: 'autoria', textContent: autoria(s.geral) }) : null),
          el('td', {}, ...(s.excecoes.length ? [grupo(s, 'allowed', 'Liberado só para'), grupo(s, 'blocked', 'Bloqueado só para')].filter(Boolean) : [nada])),
          acoes(seletor, botao(alvo, 'allow', escopo, ''), botao(alvo, 'block', escopo, '')));
      }))]);
}
$('chrome-busca').oninput = desenharChrome;
$('chrome-situacao').onchange = desenharChrome;
$('chrome-novo').addEventListener('submit', (e) => {
  e.preventDefault();
  const decisao = e.submitter && e.submitter.dataset.decisao;
  const campo = $('chrome-dominio'), host = campo.value.trim();
  const ids = quemEscolhido['chrome-form'] || [];
  if (!decisao) return;
  if (!host) { recado('Escreva o domínio, por exemplo jogos.com.', true); campo.focus(); return; }
  decidirChrome(e.submitter, host, decisao, ids).then((feito) => { if (feito) { campo.value = ''; limparQuem('chrome-form'); } });
});

function desenharAlertas() {
  const espera = situacaoLista('alerts'), lista = S.alerts || [], n = lista.length;
  $('alertas-frase').textContent = espera || (n ? `${plural(n, 'alerta aberto', 'alertas abertos')}. Resolva cada um depois de verificar.` : 'Nenhum alerta aberto no momento.');
  if (!mudou('alertas', [S.alerts, S.erro.alerts, new Date().toDateString()])) return;
  trocar($('ls-alertas'), espera || !n ? [el('li', { className: 'vazio', textContent: espera || 'Tudo em ordem. Quando algo precisar de atenção, aparece aqui.' })] : lista.map((a) => {
    const ok = el('button', { type: 'button', className: 'btn claro p', textContent: 'Resolver', 'data-k': `resolver:${a.id}` });
    ok.setAttribute('aria-label', `Resolver o alerta de ${texto(a.deviceLabel)}`);
    ok.onclick = () => agir(ok, () => api('POST', `/alerts/${encodeURIComponent(a.id)}/resolve`), { recarregar: ['alerts', 'devices'], ok: 'Alerta resolvido.' });
    const ver = el('button', { type: 'button', className: 'btn claro p', textContent: 'Ver máquina', 'data-k': `ver:${a.id}` });
    ver.onclick = () => { irSecao('visao'); abrirGaveta(a.deviceId); };
    const i = el('i', { style: 'background:var(--ambar-100);color:var(--ambar-700)' }, ic('alert', 20));
    return el('li', {}, i, el('div', {}, el('strong', { textContent: texto(a.deviceLabel) || 'Máquina' }), el('div', { textContent: texto(a.text), style: 'color:var(--texto)' }), el('time', { dateTime: texto(a.at), textContent: quando(a.at) })),
      maquina(a.deviceId) ? ver : null, pode('alerts.handle') ? ok : null);
  }));
}
function desenharNotificacoes() {
  if (!mudou('notif', [S.notifs, S.erro.notifs, [...S.novas], new Date().toDateString()])) return;
  const espera = situacaoLista('notifs'), lista = S.notifs || [];
  trocar($('ls-notif'), espera || !lista.length ? [el('li', { className: 'vazio', textContent: espera || 'Nenhuma notificação ainda. Elas aparecem aqui conforme as atendentes usam os computadores.' })] : lista.map((n) => {
    const nova = !n.read || S.novas.has(n.id);
    const i = el('i', { style: n.urgent ? 'background:var(--rubi-100);color:var(--rubi-700)' : 'background:var(--azul-50);color:var(--elo)' }, ic(n.urgent ? 'alert' : 'bell', 20));
    return el('li', {}, i, el('div', { style: nova ? 'font-weight:600' : '' }, texto(n.text), el('time', { dateTime: texto(n.at), textContent: quando(n.at), style: 'font-weight:400' })),
      n.urgent ? selo('bloqueado', 'Urgente') : null, nova ? selo('suporte', 'Nova') : null);
  }));
}
function desenharAuditoria() {
  if (!mudou('auditoria', [S.audit, S.erro.audit, S.verificacao, new Date().toDateString()])) return;
  const v = S.verificacao;
  $('aud-resultado').replaceChildren(...(!v ? [] : [el('p', { className: `resultado ${v.bom ? 'bom' : 'ruim'}` }, ic(v.bom ? 'shield' : 'alert', 18), el('span', { textContent: v.texto }))]));
  const espera = situacaoLista('audit'), lista = S.audit || [];
  trocar($('ls-auditoria'), espera || !lista.length ? [el('li', { className: 'vazio', textContent: espera || 'Nenhuma ação registrada ainda.' })] : lista.map((a) => {
    const i = el('i', { style: 'background:var(--azul-50);color:var(--elo)' }, ic('history', 20));
    return el('li', {}, i, el('div', {}, texto(a.text), a.justification ? el('small', { className: 'motivo', textContent: `Motivo: ${texto(a.justification)}` }) : null, el('time', { dateTime: texto(a.at), textContent: [quando(a.at), texto(a.actor), `registro nº ${texto(a.sequence)}`].filter(Boolean).join(' · ') })));
  }));
}
// O servidor informa o tipo da falha por um código; aqui ele vira uma frase.
const FALHA_AUDITORIA = {
  hashMismatch: 'O conteúdo deste registro não confere com a assinatura dele: ele foi alterado depois de gravado.',
  previousHashMismatch: 'Este registro não se encaixa no anterior: algum registro foi alterado ou removido.',
  sequenceGap: 'Falta um registro na sequência: algum foi removido.',
};
$('aud-verificar').onclick = async () => {
  const botao = $('aud-verificar');
  botao.disabled = true;
  try {
    const [r] = await Promise.all([api('GET', '/audit/verify'), carregar('audit')]);
    S.verificacao = r && r.intact
      ? { bom: true, texto: `Registro íntegro. Nenhuma alteração encontrada na cadeia (verificado às ${hhmm(new Date())}).` }
      : { bom: false, texto: `Falha de integridade${r && r.failedSequence !== null && r.failedSequence !== undefined ? ` no registro nº ${r.failedSequence}` : ''}. ${FALHA_AUDITORIA[r && r.failure] || texto(r && r.failure) || 'O registro pode ter sido alterado fora do sistema.'}` };
  } catch (e) {
    if (e.status === 401) return;
    S.verificacao = { bom: false, texto: `Não foi possível verificar. ${e.message}` };
  } finally { botao.disabled = false; }
  desenharAuditoria();
};

// ---------------------------------------------------------- administradores
function desenharAdmins() {
  const lista = S.admins || [];
  $('adm-frase').textContent = situacaoLista('admins') || `${plural(lista.length, 'conta', 'contas')}. Só o superadministrador cria, apaga, muda o cargo e troca a senha de contas.`;
  if (!mudou('admins', [S.admins, S.erro.admins])) return;
  const colunas = ['Nome', 'E-mail', 'Função', 'Situação', ''];
  const cab = el('thead', {}, el('tr', {}, ...colunas.map((t) => (t ? el('th', { textContent: t, scope: 'col' }) : el('th', { scope: 'col', className: 'estreita' }, el('span', { className: 'so-leitor', textContent: 'Ações' }))))));
  const espera = situacaoLista('admins');
  trocar($('tb-admins'), [cab, el('tbody', {}, ...(espera ? [el('tr', {}, el('td', { colSpan: 5, className: 'vazio', textContent: espera }))] : lista.map((a) => el('tr', {},
    el('td', {}, el('div', { className: 'celula' }, avatar(a.name), el('div', {}, el('b', { textContent: texto(a.name) }), a.id === S.me.id ? el('small', { textContent: 'Você' }) : null))),
    el('td', { textContent: texto(a.email) }),
    el('td', {}, el('span', { textContent: FUNCOES[a.role] || texto(a.role), title: FUNCAO_DICA[a.role] || '' })),
    el('td', {}, a.active === false ? selo('offline', 'Inativo') : selo('online', 'Ativo')),
    el('td', { className: 'estreita' }, acoesAdmin(a))))))]);
}
// Mudar o cargo, trocar a senha e apagar: a tela só aparece para o superadministrador, e o servidor confere de novo.
function acoesAdmin(a) {
  const nome = texto(a.name), eu = a.id === S.me.id;
  const senha = el('button', { type: 'button', className: 'redondo', 'aria-label': `Trocar a senha de ${nome}`, title: 'Trocar a senha', 'data-k': `senha:${a.id}` }, ic('lock', 18));
  senha.onclick = () => trocarSenha(a);
  if (eu) return el('div', { className: 'acoes-linha' }, senha);
  const cargo = el('button', { type: 'button', className: 'redondo', 'aria-label': `Mudar o cargo de ${nome}`, title: 'Mudar o cargo', 'data-k': `cargo:${a.id}` }, ic('edit', 18));
  cargo.onclick = () => mudarCargo(a);
  const apagar = el('button', { type: 'button', className: 'redondo rubi', 'aria-label': `Apagar a conta de ${nome}`, title: 'Apagar a conta', 'data-k': `apagar:${a.id}` }, ic('trash', 18));
  apagar.onclick = async () => {
    const sim = await confirmar({ titulo: `Apagar a conta de ${nome}?`, texto: `${nome} (${texto(a.email)}) não consegue mais entrar na Central e, se estiver logado agora, sai na hora. Isso não pode ser desfeito; para voltar, será preciso criar a conta de novo.`, botao: 'Apagar conta' });
    if (sim) agir(apagar, () => api('DELETE', `/admins/${encodeURIComponent(a.id)}`), { recarregar: ['admins'], ok: `A conta de ${nome} foi apagada.` });
  };
  return el('div', { className: 'acoes-linha' }, cargo, senha, apagar);
}
let alvoCargo = null;
function mudarCargo(a) {
  alvoCargo = a;
  $('cargo-texto').textContent = `Escolha o cargo de ${texto(a.name)} (${texto(a.email)}). Se a pessoa estiver logada, ela sai e precisa entrar de novo.`;
  abrirFormulario('dlg-cargo', ['cargo-funcao'], 'cargo-erro');
  $('cargo-funcao').value = a.role;
  $('cargo-dica').textContent = FUNCAO_DICA[a.role] || '';
}
$('cargo-funcao').onchange = () => { $('cargo-dica').textContent = FUNCAO_DICA[$('cargo-funcao').value] || ''; };
aoEnviar('dlg-cargo', 'cargo-erro', async () => {
  const a = alvoCargo, funcao = $('cargo-funcao').value;
  exigir(funcao !== a.role, 'Escolha um cargo diferente do atual.');
  await api('POST', `/admins/${encodeURIComponent(a.id)}/role`, { role: funcao });
  S.mut += 1;
  await carregar('admins');
  return `${texto(a.name)} agora é ${FUNCOES[funcao].toLowerCase()}.`;
});
let alvoSenha = null;
function trocarSenha(a) {
  alvoSenha = a;
  $('senha-texto').textContent = a.id === S.me.id
    ? 'Defina a sua senha nova. Você continua logado aqui; outras sessões suas são encerradas.'
    : `Defina a senha nova de ${texto(a.name)} (${texto(a.email)}). Se a pessoa estiver logada, ela sai e precisa entrar com a senha nova.`;
  abrirFormulario('dlg-senha', ['senha-nova', 'senha-nova2'], 'senha-erro');
}
aoEnviar('dlg-senha', 'senha-erro', async () => {
  const senha = $('senha-nova').value;
  exigir(senha.length >= 10, 'A senha precisa ter no mínimo 10 caracteres.');
  exigir(senha === $('senha-nova2').value, 'As duas senhas não são iguais.');
  await api('POST', `/admins/${encodeURIComponent(alvoSenha.id)}/password`, { password: senha });
  $('senha-nova').value = ''; $('senha-nova2').value = '';
  return alvoSenha.id === S.me.id ? 'Sua senha foi trocada.' : `A senha de ${texto(alvoSenha.name)} foi trocada.`;
});

// ====================================================== diálogos e formulários
// Pergunta o que o servidor pediu ("senha", "justificativa") e devolve os cabeçalhos para reenviar,
// ou null se a pessoa cancelar. O motivo já digitado é mantido quando só a senha estava errada.
function pedirPasso(precisa, erro, anteriores) {
  return new Promise((resolver) => {
    const dlg = $('dlg-passo'), form = dlg.querySelector('form');
    const querSenha = precisa.includes('senha');
    const motivoAnterior = anteriores && anteriores['X-Pontual-Justificativa'];
    const querMotivo = precisa.includes('justificativa') || !!motivoAnterior;
    $('passo-senha-campo').hidden = !querSenha; $('passo-motivo-campo').hidden = !querMotivo;
    $('passo-senha').value = '';
    $('passo-motivo').value = motivoAnterior ? decodeURIComponent(motivoAnterior) : '';
    if (erro) falharEm('passo-erro', erro); else $('passo-erro').hidden = true;
    let resposta = null;
    form.onsubmit = (e) => {
      e.preventDefault();
      const senha = $('passo-senha').value, motivo = $('passo-motivo').value.trim();
      if (querSenha && !senha) return falharEm('passo-erro', 'Digite a sua senha.');
      if (querMotivo && motivo.length < 5) return falharEm('passo-erro', 'Escreva o motivo (pelo menos 5 letras).');
      resposta = {};
      if (querSenha) resposta['X-Pontual-Senha'] = encodeURIComponent(senha);
      if (querMotivo) resposta['X-Pontual-Justificativa'] = encodeURIComponent(motivo);
      dlg.close();
    };
    dlg.addEventListener('close', () => { $('passo-senha').value = ''; resolver(resposta); }, { once: true });
    dlg.showModal();
    (querSenha ? $('passo-senha') : $('passo-motivo')).focus();
  });
}
function confirmar({ titulo, texto: mensagem, botao }) {
  return new Promise((resolver) => {
    const dlg = $('dlg-confirmar');
    $('conf-titulo').textContent = titulo; $('conf-texto').textContent = mensagem; $('conf-ok').textContent = botao;
    let resposta = false;
    dlg.querySelector('form').onsubmit = (e) => { e.preventDefault(); resposta = true; dlg.close(); };
    dlg.addEventListener('close', () => resolver(resposta), { once: true });
    dlg.showModal();
    dlg.querySelector('[data-fechar]').focus();   // o padrão de uma ação destrutiva é cancelar
  });
}
// Liga o envio de um formulário de diálogo: valida, chama a API, mostra o erro do servidor
// dentro do próprio diálogo e só fecha quando deu certo.
function aoEnviar(idDialogo, idErro, enviar) {
  const dlg = $(idDialogo), form = dlg.querySelector('form'), botao = form.querySelector('[type="submit"]');
  form.addEventListener('submit', async (e) => {
    e.preventDefault();
    $(idErro).hidden = true;
    botao.disabled = true;
    try {
      const mensagem = await enviar();
      S.pendente = true;
      dlg.close();
      if (mensagem) recado(mensagem);
    } catch (erro) {
      if (erro.status !== 401) falharEm(idErro, erro.message);
    } finally { botao.disabled = false; }
  });
}
const exigir = (condicao, mensagem) => { if (!condicao) throw new Error(mensagem); };

// "Para quem": todas as atendentes ou só as escolhidas.
function montarQuem(id, escolhidas) {
  const lista = aprovadas();
  const radio = (valor, marcado, rotulo) => el('label', {}, el('input', { type: 'radio', name: id, value: valor, checked: marcado }), rotulo);
  const pessoas = el('div', { className: 'pessoas' }, ...(lista.length ? lista.map((d) => {
    const caixa = el('input', { type: 'checkbox', value: d.id, checked: Boolean(escolhidas && escolhidas.includes(d.id)) });
    caixa.onchange = () => { $(id).querySelector('input[value="algumas"]').checked = true; };
    return el('label', { title: `${nomeDe(d)} (${texto(d.hostname)})` }, caixa, avatar(nomeDe(d), 'm'), el('span', { className: 'n', textContent: nomeDe(d) }));
  }) : [el('p', { className: 'nada', textContent: 'Nenhuma máquina aprovada ainda.' })]));
  $(id).replaceChildren(el('strong', { id: `${id}-rotulo`, textContent: 'Para quem' }),
    el('div', { className: 'opcoes', role: 'radiogroup', 'aria-labelledby': `${id}-rotulo` }, radio('todas', !escolhidas, 'Todas as atendentes'), radio('algumas', Boolean(escolhidas), 'Só as escolhidas')), pessoas);
  // Ids que não aparecem na lista (máquina ainda pendente, por exemplo) são mantidos ao salvar.
  $(id).dataset.ocultos = JSON.stringify((escolhidas || []).filter((x) => !lista.some((d) => d.id === x)));
}
function lerQuem(id) {
  if ($(id).querySelector('input[value="todas"]').checked) return null;
  const marcadas = [...$(id).querySelectorAll('input[type="checkbox"]:checked')].map((c) => c.value);
  exigir(marcadas.length > 0, 'Escolha pelo menos uma atendente.');
  if (marcadas.length === aprovadas().length) return null;   // todas marcadas é o mesmo que "todas"
  let ocultos = [];
  try { ocultos = JSON.parse($(id).dataset.ocultos || '[]'); } catch { ocultos = []; }
  return [...marcadas, ...ocultos];
}
function limparDominios(bruto) {
  return [...new Set(bruto.split(/[\n,;]+/).map((l) => l.trim()).filter(Boolean).map((linha) => {
    let host = '';
    try { host = new URL(/^[a-z][a-z0-9+.-]*:\/\//i.test(linha) ? linha : `https://${linha}`).hostname.toLowerCase(); } catch { host = ''; }
    exigir(host && !/\s/.test(linha), `"${linha}" não é um domínio válido. Escreva só o endereço, como login.banco.com.br.`);
    return host;
  }))];
}
function abrirFormulario(id, campos, erro) {
  for (const c of campos) $(c).value = '';
  $(erro).hidden = true;
  $(id).showModal(); $(campos[0]).focus();
}
function novoSite(escolhidas = null) { montarQuem('site-quem', escolhidas); $('site-grupo').selectedIndex = 0; abrirFormulario('dlg-site', ['site-nome', 'site-end', 'site-extras'], 'site-erro'); }
function novoPrograma(escolhidas = null) { montarQuem('prog-quem', escolhidas); abrirFormulario('dlg-prog', ['prog-nome', 'prog-caminho', 'prog-motivo'], 'prog-erro'); }
$('novo-site').onclick = () => novoSite();
$('novo-prog').onclick = () => novoPrograma();

aoEnviar('dlg-site', 'site-erro', async () => {
  const nome = $('site-nome').value.trim(), endereco = $('site-end').value.trim();
  exigir(nome, 'Informe o nome que a atendente vai ver.');
  let url = null;
  try { url = new URL(/^[a-z][a-z0-9+.-]*:\/\//i.test(endereco) ? endereco : `https://${endereco}`); } catch { url = null; }
  exigir(endereco && url && /^https?:$/.test(url.protocol) && url.hostname && !/\s/.test(endereco), 'Informe um endereço válido, como portal.banco.com.br/login.');
  const extraHosts = limparDominios($('site-extras').value), audience = lerQuem('site-quem');
  const novo = await api('POST', '/items/sites', { name: nome, url: url.href, group: $('site-grupo').value, audience, extraHosts });
  S.mut += 1;
  await carregar('items');
  return `${nome} foi adicionado para ${noMeio(quemUsa(novo || { audience }))} e já aparece no Terminal.`;
});
aoEnviar('dlg-prog', 'prog-erro', async () => {
  const nome = $('prog-nome').value.trim(), caminho = $('prog-caminho').value.trim(), motivo = $('prog-motivo').value.trim();
  exigir(nome, 'Informe o nome do programa.');
  exigir(/\.exe$/i.test(caminho), 'Informe o caminho completo do executável, terminando em .exe.');
  exigir(!/(^|[\\/])(cmd|powershell|pwsh|wscript|cscript|mshta|regedit|rundll32|msiexec|bash|wsl|wt)\.exe$/i.test(caminho), 'Este programa está na lista fixa de bloqueio e não pode ser liberado.');
  exigir(motivo, 'A justificativa é obrigatória.');
  const audience = lerQuem('prog-quem');
  const criado = await api('POST', '/items/programs', { name: nome, path: caminho, reason: motivo, audience });
  S.mut += 1;
  await carregar('items');
  if (S.secao !== 'apps') { fecharGaveta(); irSecao('apps'); }
  if (criado && criado.status === 'active') return `${nome} foi liberado direto (superadmin) e já aparece no Terminal.`;
  return `Proposta enviada. ${nome} só fica disponível depois que outro administrador aprovar.`;
});

let editando = null;
function editarAcesso(item) {
  editando = item;
  $('acesso-titulo').textContent = `Quem usa ${texto(item.name)}`; $('acesso-erro').hidden = true;
  montarQuem('acesso-quem', item.audience || null);
  $('dlg-acesso').showModal();
}
aoEnviar('dlg-acesso', 'acesso-erro', async () => {
  const audience = lerQuem('acesso-quem');
  const salvo = await api('PATCH', `/items/${encodeURIComponent(editando.id)}`, { audience });
  S.mut += 1;
  await carregar('items');
  return `Acesso a ${texto(editando.name)} atualizado: ${noMeio(quemUsa(salvo || { audience }))}.`;
});
function editarSite(item) {
  editando = item;
  $('editar-texto').textContent = texto(item.target); $('editar-erro').hidden = true;
  $('editar-nome').value = texto(item.name);
  $('editar-grupo').value = GRUPOS.includes(item.group) ? item.group : GRUPOS[0];
  $('editar-extras').value = (item.extraHosts || []).join('\n');
  $('dlg-editar').showModal(); $('editar-extras').focus();
}
aoEnviar('dlg-editar', 'editar-erro', async () => {
  const nome = $('editar-nome').value.trim();
  exigir(nome, 'Informe o nome que a atendente vai ver.');
  const extraHosts = limparDominios($('editar-extras').value);
  await api('PATCH', `/items/${encodeURIComponent(editando.id)}`, { name: nome, group: $('editar-grupo').value, extraHosts });
  S.mut += 1;
  await carregar('items');
  return `${nome} foi atualizado. ${extraHosts.length ? plural(extraHosts.length, 'domínio adicional permitido', 'domínios adicionais permitidos') : 'Nenhum domínio adicional'}.`;
});

let alvoMaquina = null;
function abrirManutencao(d) {
  alvoMaquina = d;
  $('man-texto').textContent = `${primeiro(nomeDe(d))} vê uma tela de manutenção em ${texto(d.hostname)} até o prazo terminar. Você pode encerrar antes.`;
  $('man-prazo').value = '60';
  abrirFormulario('dlg-manut', ['man-motivo'], 'man-erro');
}
aoEnviar('dlg-manut', 'man-erro', async () => {
  const motivo = $('man-motivo').value.trim();
  exigir(motivo, 'Informe o motivo da manutenção.');
  const salvo = await api('POST', `/devices/${encodeURIComponent(alvoMaquina.id)}/maintenance`, { reason: motivo, minutes: Number($('man-prazo').value) });
  S.mut += 1;
  await carregar('devices');
  const ate = salvo && salvo.maintenance ? ` até ${quando(salvo.maintenance.until).toLowerCase()}` : '';
  return `${texto(alvoMaquina.hostname)} está em manutenção${ate}.`;
});
function abrirRenomear(d) {
  alvoMaquina = d;
  $('ren-texto').textContent = `É o nome que aparece na Central e no Terminal de ${texto(d.hostname)}.`;
  $('ren-erro').hidden = true; $('ren-nome').value = texto(d.attendantName);
  $('dlg-renomear').showModal(); $('ren-nome').select();
}
aoEnviar('dlg-renomear', 'ren-erro', async () => {
  const nome = $('ren-nome').value.trim();
  exigir(nome, 'Informe o nome da atendente.');
  await api('PATCH', `/devices/${encodeURIComponent(alvoMaquina.id)}`, { attendantName: nome });
  S.mut += 1;
  await carregar('devices');
  return `Atendente de ${texto(alvoMaquina.hostname)} renomeada para ${nome}.`;
});

$('novo-admin').onclick = () => { $('adm-funcao').value = 'admin'; $('adm-funcao-dica').textContent = FUNCAO_DICA.admin; abrirFormulario('dlg-admin', ['adm-nome', 'adm-email', 'adm-senha'], 'adm-erro'); };
$('adm-funcao').onchange = () => { $('adm-funcao-dica').textContent = FUNCAO_DICA[$('adm-funcao').value] || ''; };
aoEnviar('dlg-admin', 'adm-erro', async () => {
  const nome = $('adm-nome').value.trim(), email = $('adm-email').value.trim(), senha = $('adm-senha').value, funcao = $('adm-funcao').value;
  exigir(nome, 'Informe o nome.');
  exigir(/^\S+@\S+\.\S+$/.test(email), 'Informe um e-mail válido.');
  exigir(senha.length >= 10, 'A senha precisa ter no mínimo 10 caracteres.');
  await api('POST', '/admins', { name: nome, email, password: senha, role: funcao });
  $('adm-senha').value = '';
  S.mut += 1;
  await carregar('admins');
  return `Conta de ${nome} criada, com a função ${FUNCOES[funcao].toLowerCase()}.`;
});

// =================================================================== início
iniciar();
