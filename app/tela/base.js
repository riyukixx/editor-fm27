'use strict';
// O que todas as telas usam: pedidos ao app, montagem dos elementos, janelas de pergunta e a troca de tela.
// A chave chega depois do # e fica so nesta janela, para o F5 continuar funcionando.
if (location.hash.length > 1) {
  sessionStorage.chave = location.hash.slice(1);
  history.replaceState(null, '', '/');
}
const $ = id => document.getElementById(id), corpo = $('corpo');
let dados = null, tela = 'inicio';
/** Cada tela e uma funcao que devolve o que ela tem: { chave, topo, sub, classe, corpo, lista, edicao, rodape }. */
const telas = {};
const T = () => dados.tabelas;

/** Devolve a resposta, ou lanca um Error com a frase para a tela. Com "envio", e um pedido que muda alguma coisa. */
async function pedir(caminho, envio) {
  let r;
  try {
    r = await fetch(caminho, { method: envio ? 'POST' : 'GET', headers: { 'X-Chave': sessionStorage.chave || '' }, body: envio ? JSON.stringify(envio) : undefined });
  } catch (e) { throw new Error('O app parou de responder. Feche e abra de novo.'); }
  if (!r.ok) throw new Error('Não achei isso no jogo. Clique em Atualizar números e tente de novo.');
  const j = await r.json();
  if (j.erro) throw new Error(j.erro);
  guardarNomes(j);
  return j;
}

// ---------- elementos ----------

const SVG = 'http://www.w3.org/2000/svg', DO_SVG = new Set(['svg', 'path', 'circle', 'rect', 'text', 'title']);

const DITOS = ['title', 'placeholder', 'aria-label', 'alt'];
// Todo texto entra por textContent: nome de jogador nunca vira HTML.
function el(tag, props, ...filhos) {
  const e = DO_SVG.has(tag) ? document.createElementNS(SVG, tag) : document.createElement(tag);
  for (const [k, v] of Object.entries(props || {})) {
    if (k === 'clique') e.addEventListener('click', v);
    else if (k === 'duplo') e.addEventListener('dblclick', v);
    else if (k === 'muda') e.addEventListener('change', v);
    else if (k === 'estilo') Object.assign(e.style, v);
    else if (v !== null && v !== undefined && (v !== false || k.startsWith('aria-'))) e.setAttribute(k, v === true && !k.startsWith('aria-') ? '' : DITOS.includes(k) ? tr(v) : v);
  }
  e.append(...filhos.flat(Infinity).filter(f => f !== null && f !== undefined && f !== false).map(tr));
  return e;
}

const encher = (e, nos) => e.replaceChildren(...[nos].flat(Infinity).filter(n => n !== null && n !== undefined && n !== false).map(tr));
const secao = (titulo, ...filhos) => el('section', {}, el('h2', {}, titulo), ...filhos);
const suave = (...t) => el('span', { class: 'suave' }, ...t);
const aviso = (texto, classe = '') => el('p', { class: 'nota ' + classe, role: 'status' }, texto);
const quem = (titulo, detalhe) => el('div', { class: 'quem' }, el('b', {}, titulo), suave(detalhe));
const dado = (nome, valor, classe = '') => el('div', { class: 'dado' }, el('span', {}, nome), el('b', { class: classe }, valor));
const chip = (texto, clique, mais = {}) => el('button', { class: 'chip', clique, ...mais }, texto);
/** Botoes em que so um fica aceso. itens: [nome, valor]. */
const opcoes = (itens, atual, clique, f = '') => itens.map(([n, v]) => el('button', { class: 'chip', 'aria-pressed': v === atual, 'data-f': f + n, clique: () => clique(v) }, n));
const vazio = (titulo, texto, ...mais) => [el('b', {}, titulo), el('p', {}, texto), ...mais];

const numero = (v, casas = 0) => v === null || v === undefined ? '-' : v.toLocaleString('pt-BR', { minimumFractionDigits: casas, maximumFractionDigits: casas, useGrouping: casas === 0 && Math.abs(v) >= 10000 });
const s = (n, um, varios) => n + ' ' + (n === 1 ? um : varios);
const limpo = t => t.trim().toLowerCase().normalize('NFD').replace(/[\u0300-\u036f]/g, '');
const porNome = (a, b) => a.nome.localeCompare(b.nome, 'pt-BR');

const TRACOS = {
  inicio: 'M4 11l8-7 8 7v9h-5v-6H9v6H4z', jogadores: 'M12 4a4 4 0 110 8 4 4 0 010-8M4 21c0-4 3.5-6 8-6s8 2 8 6', elenco: 'M4 5h16v14H4zM4 10h16M4 14.5h16M10 10v9',
  buscar: 'M10.5 4a6.5 6.5 0 110 13 6.5 6.5 0 010-13M15.5 15.5L21 21', comparar: 'M4 8h14l-4-4M20 16H6l4 4', clube: 'M12 3l8 3v6c0 5-3.500 8-8 9-4.500-1-8-4-8-9V6z',
  analise: 'M5 20v-7M12 20V4M19 20v-11', historico: 'M12 4a8 8 0 110 16 8 8 0 010-16M12 8v4.500l3 2', conexao: 'M9 3v5M15 3v5M6 8h12v3a6 6 0 01-12 0zM12 17v4',
  gente: 'M9 5a3.500 3.500 0 110 7 3.500 3.500 0 010-7M2.500 20c0-3.500 3-5 6.500-5s6.500 1.500 6.500 5M16 5.500a3.200 3.200 0 010 6M18 15.200c2.200.6 3.500 2 3.500 4.800', data: 'M4 6h16v14H4zM4 10.500h16M8 3v5M16 3v5',
  estrela: 'M12 4l2.500 5.200 5.500.7-4 3.900 1 5.600-5-2.800-5 2.800 1-5.600-4-3.900 5.500-.7z', carteira: 'M4 7h15v12H4zM4 7l11-3v3M15 13h4', sino: 'M6 17V11a6 6 0 0112 0v6l1.500 1.500h-15zM10 21h4',
  fornada: 'M12 21V11M12 11c0-4-3-6-7-6 0 4 3 6 7 6M12 14c0-4 3-6 7-6 0 4-3 6-7 6',
  treino: 'M3 9v6M6 6.500v11M18 6.500v11M21 9v6M6 12h12',
  onze: 'M4 4h16v16H4zM4 12h16M12 9a3 3 0 110 6 3 3 0 010-6',
  album: 'M8 4h8v6a4 4 0 01-8 0zM8 6H4c0 3 1.500 5 4 5M16 6h4c0 3-1.500 5-4 5M12 14v4M8 20h8',
  alvo: 'M12 4a8 8 0 110 16 8 8 0 010-16M12 8.500a3.500 3.500 0 110 7 3.500 3.500 0 010-7'
};
const icone = (n, classe = 'ic') => el('svg', { class: classe, viewBox: '0 0 24 24', 'aria-hidden': 'true' }, el('path', { d: TRACOS[n] }));

/** Uma barra de 0 a 100, com um risco branco em "marca". A cor vem da classe. */
const trilho = (q, classe, marca) => el('div', { class: 'trilho ' + classe }, el('i', { estilo: { width: Math.max(0, Math.min(100, q)) + '%' } }),
  marca === null || marca === undefined ? null : el('u', { estilo: { left: Math.max(0, Math.min(100, marca)) + '%' } }));

/** Um espaco que mostra "texto" ate a promessa responder. */
function espera(texto, promessa, pronto) {
  const d = el('div', {}, aviso(texto));
  promessa.then(r => d.replaceWith(...[pronto(r)].flat(Infinity).filter(Boolean)), e => encher(d, el('p', { class: 'nota ruim', role: 'alert' }, e.message)));
  return d;
}

// ---------- a foto ----------

const fotos = new Map();
/** A foto dele em um quadrado; enquanto nao chega, ou se ele nao tem, as iniciais. Nas listas vem a reduzida. */
function rosto(l, classe = '') {
  const e = el('i', { class: 'rosto ' + classe, 'aria-hidden': true });
  e.textContent = l.nome.split(' ').map(x => x[0]).slice(0, 2).join('').toUpperCase(); // sem tr: as iniciais MC nao sao a posicao
  const qual = l.uid + (classe ? '' : '&pequena=1');
  if (!fotos.has(qual)) fotos.set(qual, pedir('/api/foto?uid=' + qual).then(r => r.foto, () => null));
  fotos.get(qual).then(f => { if (f) encher(e, el('img', { src: f, alt: '', decoding: 'sync' })); });
  return e;
}

// ---------- janelas ----------

/** Abre uma janela com os nos e resolve com o que foi passado para fechar(). */
function janela(montar) {
  return new Promise(ok => {
    let resposta = null;
    const d = el('dialog', {});
    d.append(...montar(r => { resposta = r; d.close(); }).flat(Infinity).filter(Boolean));
    d.addEventListener('close', () => { d.remove(); ok(resposta); });
    document.body.append(d);
    d.showModal();
  });
}

/** Pergunta com dois botoes. Resolve true se a pessoa confirmou. */
const perguntar = (texto, sim, nao) => janela(fechar => [el('p', {}, texto), el('div', { class: 'fim' }, nao ? chip(nao, () => fechar(false)) : null, chip(sim, () => fechar(true), { class: 'chip grava' }))]).then(r => r === true);

/** Janela com uma busca. buscar(texto) devolve [{ nome, detalhe, ... }]; resolve o escolhido, ou null. */
function escolher(titulo, dica, buscar) {
  return janela(fechar => {
    let vez = 0, relogio;
    const lista = el('div', { class: 'achados' }), campo = el('input', { class: 'cx', type: 'search', placeholder: dica, 'aria-label': dica, autocomplete: 'off', spellcheck: 'false' });
    const procurar = async () => {
      const minha = ++vez;
      let nos;
      try {
        const achados = await buscar(campo.value.trim());
        nos = typeof achados === 'string' ? aviso(achados) : achados.length === 0 ? aviso('Ninguém com esse nome.')
          : achados.map(a => el('button', { class: 'item', clique: () => fechar(a) }, a.pessoa === undefined ? null : rosto(a), el('span', {}, a.nome, a.detalhe ? el('small', {}, a.detalhe) : null)));
      } catch (e) { nos = aviso(e.message, 'ruim'); }
      if (minha === vez) encher(lista, nos);
    };
    campo.addEventListener('input', () => { clearTimeout(relogio); relogio = setTimeout(procurar, 250); });
    encher(lista, aviso('Procurando...'));
    procurar();
    return [el('h2', {}, titulo), campo, lista, el('div', { class: 'fim' }, chip('Cancelar', () => fechar(null)))];
  });
}

const escolherClube = titulo => escolher(titulo, 'Nome do clube', async t => {
  const r = await pedir('/api/clubes?nome=' + encodeURIComponent(t));
  return r.curto ? 'Digite pelo menos 3 letras. Aparecem os clubes que têm finanças próprias neste save.' : r.linhas;
});

const escolherPessoa = titulo => escolher(titulo, 'Nome do jogador', async t => {
  if (t === '') return [...dados.elenco].sort(porNome).map(l => ({ nome: l.nome, detalhe: [posicoesDe(l), l.idade && l.idade + ' anos'].filter(Boolean).join(', '), pessoa: l.pessoa, uid: l.uid }));
  const r = await pedir('/api/buscar?nome=' + encodeURIComponent(t));
  return r.curto ? 'Digite pelo menos 3 letras.' : r.linhas.map(l => ({ ...l, detalhe: [l.idade + ' anos', l.posicoes, l.clube].join(', ') }));
});

// ---------- dinheiro, datas e posicoes ----------

const SEMANAS = 52 / 12;

/** Libras viram o dinheiro escolhido no FM. O simbolo vem de como o jogo escreve 50 libras. */
function dinheiro(libras) {
  const v = libras * dados.cambio, a = Math.abs(v), simbolo = dados.moeda.replace(/[\d.,\s]/g, '') || '£';
  const n = a >= 1e9 ? numero(v / 1e9, 2) + ' bi' : a >= 1e6 ? numero(v / 1e6, 1) + ' mi' : a >= 1e4 ? numero(v / 1e3, 1) + ' mil' : numero(Math.round(v));
  return simbolo + ' ' + n.replace(/,0(?= )/, '');
}

/** O jogo escreve 210m € e 24M €; o m pequeno e de mil, e parece milhao. */
const faixaLida = t => t.replace(/([\d.,]+)\s*([mM]?)\s*([€£$]|R\$)/g, (_, n, q, moeda) => moeda + ' ' + n + (q === 'm' ? ' mil' : q ? ' mi' : '')).replace(' - ', ' a ');

const data = (ano, dia) => new Date(Date.UTC(ano, 0, dia));
const escrita = d => d.toLocaleDateString('pt-BR', { timeZone: 'UTC' });
const diaDoAno = d => Math.round((d - Date.UTC(d.getUTCFullYear(), 0, 1)) / 864e5) + 1;
/** O mesmo dia do calendario em outro ano. 29 de fevereiro vira 28 nos anos comuns. */
function diaEmOutroAno(dia, de, para) {
  const d = data(de, dia), r = new Date(Date.UTC(para, d.getUTCMonth(), d.getUTCDate()));
  return diaDoAno(r.getUTCMonth() === d.getUTCMonth() ? r : new Date(Date.UTC(para, d.getUTCMonth() + 1, 0)));
}
const hojeNoJogo = () => new Date(dados.hoje + 'T00:00:00Z');
const diasAte = l => l.fimAno && dados.hoje ? Math.round((data(l.fimAno, l.fimDia) - hojeNoJogo()) / 864e5) : null;

/** O nome inteiro da posicao i de T().siglas. */
const nomeDaPosicao = i => (T().posicoes.find(p => p[0] === T().siglas[i][2]) || [0, 'Goleiro'])[1];
/** As siglas em que ele e natural; sem nenhuma, as em que joga bem. */
function posicoesDe(l) {
  const bits = l.natural || l.jogaEm, r = T().siglas.map(x => x[0]).filter((x, i) => bits >> i & 1);
  return r.length ? r.slice(0, 3).join(', ') : l.posicao;
}
const GRUPOS = [['Todos', -1], ['Gol', 0], ['Def', 1], ['Mei', 2], ['Ata', 3]];
const doElenco = pessoa => dados.elenco.find(l => l.pessoa === pessoa);
/** O time principal e os outros times do clube que ja foram lidos. So a tela Elenco e as fichas usam: as medias e a escalacao sao do principal. */
const doClubeTodo = () => [...dados.elenco, ...dados.times.flatMap(t => t.linhas || [])];
const doMeuClube = pessoa => doElenco(pessoa) || doClubeTodo().find(l => l.pessoa === pessoa);

// ---------- troca de tela ----------

let naTela = '';

function ir(nome) { if (nome === 'conexao') copias = null; tela = nome; mostrar(); }
/** Redesenha se a pessoa ainda estiver nesta tela. */
const refazer = nome => { if (tela === nome) mostrar(); };

function mostrar() {
  if (!dados) { marcar(true); return; }
  const t = telas[tela](), mesma = naTela === tela + '|' + (t.chave || '');
  // Ao redesenhar a mesma tela, a rolagem e o botao em uso ficam onde estavam.
  const rolagens = mesma ? [corpo, ...corpo.querySelectorAll('[data-rola]')].map(e => [e.dataset.rola, e.scrollTop, e.scrollLeft]) : [], foco = mesma && document.activeElement ? document.activeElement.dataset.f : null;
  naTela = tela + '|' + (t.chave || '');
  $('lista').hidden = !t.lista;
  $('meio').classList.toggle('sem', !t.lista);
  $('topo').hidden = !t.topo;
  $('sub').hidden = !t.sub;
  encher($('topo'), t.topo || []);
  encher($('sub'), t.sub || []);
  corpo.className = t.classe || 'uma';
  encher(corpo, t.corpo);
  $('edicao').hidden = !t.edicao;
  $('rodape').hidden = !t.rodape;
  if (t.edicao) encher($('edicao'), t.edicao);
  if (t.rodape) encher($('rodape'), t.rodape);
  corpo.scrollTop = corpo.scrollLeft = 0;
  for (const [qual, y, x] of rolagens) { const e = qual ? corpo.querySelector('[data-rola="' + qual + '"]') : corpo; if (e) { e.scrollTop = y; e.scrollLeft = x; } }
  if (t.lista) desenharLista();
  if (t.edita) mudou();
  if (foco) { const e = [...document.querySelectorAll('[data-f]')].find(x => x.dataset.f === foco); if (e) e.focus({ preventScroll: true }); }
  marcar();
}

/** As partes de uma tela, na faixa debaixo do titulo. itens: [nome, valor, tem mudanca por gravar]. */
const partesDaTela = (itens, atual, clique) => itens.map(([n, v, ponto]) => el('button', { 'aria-pressed': v === atual, 'data-f': 'sub' + v, clique: () => clique(v) }, n, ponto ? PONTO() : null));
const PONTO = () => el('span', { class: 'ponto', title: 'Tem mudança não gravada' });
