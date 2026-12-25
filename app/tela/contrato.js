'use strict';
// A parte Contrato da ficha do jogador: salario e fim, camisa, tempo de jogo, felicidade, bonus, clausulas, premios, a situacao no mercado e a transferencia.
// Os bonus e as clausulas sao uma lista so na memoria (mod\Contrato.cs): Itens diz quantos, Lugares quantos cabem, e cada um tem
// ItemNTipo, ItemNValor (em libras) e ItemNExtra (percentual, jogos, anos ou os dias ate vencer).

const SEM_EXTRA = 65535, SEM_CAMISA = 255, TEMPORADAS = 4, MAXIMO_EM_LIBRAS = { rescisao: 500000000, bonus: 50000000 };
/** Os valores destes tipos sao por semana na memoria; na tela, por mes, como o salario. */
const POR_SEMANA = [13, 19];
const UNIDADES = { jogos: ' jogos', gols: ' gols', assistencias: ' assistências', 'gols e assistencias': ' gols e assistências' };

function contrato() {
  const i = F.infos, temContrato = tem('Salario'), ids = [], linhas = c => { ids.push(c); return linha(c); };
  const corpoDele = [];
  if (temContrato) {
    const inicio = Number(i.inicioDoContrato), detalhes = tem('Itens');
    grana('Salario', 'Salário por mês', 'contrato', true, [0, 2000000], [5000, 50000, 500000]);
    definir('FimAno', { nome: 'Contrato até', ler: () => valor('FimAno'), antes: () => F.valores.FimAno, por: v => {
      guardar('FimDia', v === F.valores.FimAno ? F.valores.FimDia : diaEmOutroAno(valor('FimDia'), valor('FimAno'), v));
      guardar('FimAno', v);
    }, min: Math.min(inicio + 1, F.valores.FimAno), max: Math.max(inicio + 15, F.valores.FimAno), campos: ['FimAno', 'FimDia'], parte: 'contrato', passos: [1, 3], unidade: ' ano', texto: v => v === F.valores.FimAno ? escrita(data(v, F.valores.FimDia)) : escrita(data(v, diaEmOutroAno(F.valores.FimDia, F.valores.FimAno, v))) });
    const cartoes = ['Salario', 'FimAno'].map(c => { ids.push(c); return cartao(c); });
    corpoDele.push(cartoes, motivo('contrato') && el('p', { class: 'nota ruim toda', estilo: { margin: '0' } }, F.bloqueios.contrato));
    const dia = t => t ? escrita(new Date(t + 'T00:00:00Z')) : '-';
    if (detalhes) {
      seguirAForma();
      grana('Lealdade', 'Prêmio de lealdade por mês', 'acordo', true, [0, 10000000], [1000, 10000, 100000]);
      definir('Camisa', { nome: 'Camisa', ler: () => valor('Camisa') % SEM_CAMISA, antes: () => F.valores.Camisa % SEM_CAMISA, por: v => guardar('Camisa', v), min: 1, max: 99, campos: ['Camisa'], parte: 'camisa', passos: [1, 10], texto: v => v ? String(v) : 'sem número' });
      corpoDele.push(el('div', { class: 'pilha' }, secao('Acordo', linhas('Lealdade'), linhas('Camisa'), i.tipoDeContrato ? dado('Tipo de contrato', i.tipoDeContrato) : null, tem('DataInicio') ? linhas(definirInicio()) : dado('Começou em', dia(i.inicio)), dado('No clube desde', dia(i.entrou)), motivo('camisa'), motivo('inicio')), listaDeItens(true, linhas), premios(linhas)),
        el('div', { class: 'pilha' }, mercado(linhas), tempoEFelicidade(linhas), listaDeItens(false, linhas)));
    } else corpoDele.push(el('p', { class: 'nota toda' }, F.bloqueios.acordo || 'Instale a versão nova do mod para mexer nos bônus, nas cláusulas e na camisa.'));
  } else corpoDele.push(el('p', { class: 'nota toda' }, F.bloqueios.contrato && !/não (informou|encontrado)/.test(F.bloqueios.contrato) ? F.bloqueios.contrato : 'Ele não tem contrato.'));
  return { classe: 'dupla', ids, corpo: [corpoDele, tem('Itens') ? null : mercado(linhas), transferencia()] };
}

// ---------- mercado: a situacao, o valor, o preco pedido, o comeco do contrato e os premios ----------

/** As datas do mapa do mercado: o dia do ano embaixo e o ano em cima; o jogo guarda a hora no meio. */
const codigoDaData = d => diaDoAno(d) + d.getUTCFullYear() * 65536, dataDoCodigo = v => data(v >> 16, v & 511), semHora = v => (v & ~65535) + (v & 511);
const SEM_DATA = 1 + 1900 * 65536, NA_VENDA = 9, PARA_EMPRESTIMO = 2, SEM_EMPRESTIMO = 64, SEM_PRECO = -1;
const VENDA = [[0, 'Não está à venda'], [1, 'À venda']], EMPRESTIMO = [[0, 'Sem decisão'], [PARA_EMPRESTIMO, 'Para empréstimo'], [SEM_EMPRESTIMO, 'Não sai por empréstimo']];
const textoDaVenda = v => v & NA_VENDA ? (v & 8 ? 'À venda, a pedido dele' : 'À venda') : 'Não está à venda';
const textoDoEmprestimo = v => (EMPRESTIMO.find(x => x[0] === (v & 66)) || [0, 'Sem decisão'])[1];
/** O que dizer do mercado ao lado do nome, na busca e no elenco. */
const noMercado = v => [v & NA_VENDA ? 'à venda' : '', v & PARA_EMPRESTIMO ? 'para empréstimo' : ''].filter(Boolean).join(' e ');

/** Os quatro campos da situacao mudam juntos; voltar ao que era devolve todos. */
function porSituacao(bits, novo) {
  const antes = F.valores, v = (valor('Situacao') & ~bits) | novo, volta = (antes.Situacao & bits) === novo;
  guardar('Situacao', v);
  if (bits === NA_VENDA) {
    const fica = volta || (novo && antes.Situacao & NA_VENDA);
    guardar('Lista', fica ? antes.Lista : novo ? codigoDaData(new Date((F.infos.hoje || dados.hoje) + 'T00:00:00Z')) : SEM_DATA);
    guardar('MotivoLista', fica ? antes.MotivoLista : novo ? 2 : 0);
  } else guardar('MotivoEmprestimo', volta ? antes.MotivoEmprestimo : novo === PARA_EMPRESTIMO ? 2 : 0);
}

function definirSituacao(id, nome, bits, lista, texto) {
  const antes = F.valores.Situacao & bits;
  return definir(id, { nome, ler: () => valor('Situacao') & bits, antes: () => antes, por: v => porSituacao(bits, v), min: 0, max: 255, campos: ['Situacao'], mudou: () => (valor('Situacao') & bits) !== antes, parte: 'situacao', texto,
    opcoes: lista.some(x => x[0] === antes) ? lista : [...lista, [antes, texto(antes)]] });
}

const valorDele = () => { const i = F.infos; return legit() ? faixaLida(i.faixaDeValor || '') : i.valor === 'fora' ? 'o clube não vende' : i.valor ? dinheiro(Number(i.valor)) : ''; };

function mercado(linhas) {
  const i = F.infos, vale = valorDele();
  if (!tem('Situacao') && !vale) return null;
  const r = [];
  if (tem('Situacao')) r.push(linhas(definirSituacao('Venda', 'Venda', NA_VENDA, VENDA, textoDaVenda)), linhas(definirSituacao('Emprestimo', 'Empréstimo', PARA_EMPRESTIMO | SEM_EMPRESTIMO, EMPRESTIMO, textoDoEmprestimo)), motivo('situacao'));
  if (i.daqui) {
    const naMoeda = v => v < 0 ? 0 : Math.round(v * dados.cambio), teto = Math.max(500000000, F.valores.Preco), atalhos = [['Sem preço', () => guardar('Preco', SEM_PRECO)]];
    if (Number(i.valor) > 0 && !legit()) atalhos.push(['Igual ao valor', () => guardar('Preco', Math.min(teto, Number(i.valor)))]);
    r.push(linhas(definir('Preco', { nome: 'Preço pedido', ler: () => naMoeda(valor('Preco')), antes: () => naMoeda(F.valores.Preco), por: v => guardar('Preco', v === naMoeda(F.valores.Preco) ? F.valores.Preco : v < 1 ? SEM_PRECO : Math.max(1, Math.min(teto, Math.round(v / dados.cambio)))),
      min: 0, max: naMoeda(teto), campos: ['Preco'], parte: 'preco', passos: [1000000, 10000000], atalhos, texto: v => v ? dinheiro(v / dados.cambio) : 'nenhum' })), motivo('preco'));
  }
  return secao('Mercado', vale ? dado('Valor de mercado', vale) : null, !legit() && i.faixaDeValor && i.valor !== 'fora' ? dado('O jogo mostra', faixaLida(i.faixaDeValor)) : null, r, vale ? aviso('O valor é só para ver: o jogo faz essa conta de novo todos os dias.') : null);
}

const iso = d => d.toISOString().slice(0, 10);
function definirInicio() {
  const lido = F.valores.DataInicio, dia = v => iso(dataDoCodigo(v)), fim = () => data(valor('FimAno'), valor('FimDia')), hoje = F.infos.hoje || dados.hoje;
  return definir('DataInicio', { nome: 'Começou em', ler: () => dia(valor('DataInicio')), antes: () => dia(lido), por: v => guardar('DataInicio', v === dia(lido) ? lido : codigoDaData(new Date(v + 'T00:00:00Z'))), data: true,
    min: () => { const f = fim(); return iso(new Date(Date.UTC(f.getUTCFullYear() - 15, f.getUTCMonth(), f.getUTCDate() + 1))); }, max: () => { const v = iso(new Date(fim() - 864e5)); return v < hoje ? v : hoje; }, campos: ['DataInicio'], parte: 'inicio',
    texto: v => escrita(new Date(v + 'T00:00:00Z')), nota: () => itensDele().some(x => x.extra !== SEM_EXTRA && (tipoDoItem(x.tipo) || {}).vence) ? 'Os prazos das cláusulas contam daqui e andam junto.' : '' });
}

/** O jogo so diz os premios de quem voce observou. O editor muda o valor, e nao cria premio. */
function premios(linhas) {
  if (!tem('Situacao')) return null;
  const quais = Object.keys(F.valores).filter(c => /^Premio\d+$/.test(c)).sort((a, b) => a.slice(6) - b.slice(6));
  return secao('Prêmios por título', quais.length && F.bloqueios.premios ? null : quais.map(c => {
    const agora = Math.max(1, Math.round(F.valores[c] * dados.cambio)), degrau = Math.max(1, 10 ** (Math.floor(Math.log10(agora)) - 1));
    grana(c, F.infos['premio' + c.slice(6)] || 'Prêmio', 'premios', false, [1, MAXIMO_EM_LIBRAS.bonus], [degrau, degrau * 10]);
    return linhas(c);
  }), quais.length ? motivo('premios') : aviso('Nenhum. O editor muda o valor de um prêmio, mas não cria um novo.'));
}

// ---------- tempo de jogo e felicidade ----------

const nomeDoTempo = c => c ? (T().tempos.find(t => t[0] === c) || [0, 'desconhecido'])[1] : 'nenhum';

/** Os tempos de jogo que servem para ele, do maior para o menor, e o que ele ja tem. */
const temposDele = atual => T().tempos.filter(t => t[0] === atual || t[ehGoleiro() ? 3 : 2]).map(t => [t[0], t[1]]);

function tempoEFelicidade(linhas) {
  const i = F.infos, escolhaDoTempo = (c, nome, nenhum) => definir(c, { nome, ler: () => valor(c), antes: () => F.valores[c], por: v => guardar(c, v), min: 0, max: 255, campos: [c], parte: 'tempo', texto: nomeDoTempo,
    opcoes: [...(nenhum ? [[0, 'Nenhum']] : []), ...temposDele(F.valores[c])] });
  escolhaDoTempo('Tempo', 'Tempo de jogo combinado');
  // Sao quatro temporadas a partir de um ano. A primeira que ainda nao comecou e a que o jogo mostra.
  const ano = Number((i.hoje || dados.hoje).slice(0, 4)), primeira = Math.max(0, ano - F.valores.AnoDoFuturo), futuros = [];
  for (let k = primeira; k < TEMPORADAS; k++) if (k === primeira || valor('Futuro' + k)) futuros.push(escolhaDoTempo('Futuro' + k, 'A partir de ' + (F.valores.AnoDoFuturo + k), true));
  const humor = (c, nome) => definir(c, { nome, ler: () => valor(c), antes: () => F.valores[c], por: v => guardar(c, v), min: -100, max: 100, campos: [c], parte: 'felicidade', passos: [10, 50], texto: v => String(v),
    classe: () => valor(c) >= 50 ? 'alto' : valor(c) < 0 ? 'ruim' : '', atalhos: [['Máxima', () => guardar(c, 100)]] });
  humor('Felicidade', 'Felicidade');
  humor('Satisfacao', 'Satisfação com o tempo de jogo');
  return secao('Tempo de jogo e felicidade', linhas('Tempo'), futuros.map(linhas), F.valores.TempoAntes ? dado('Combinado antes', nomeDoTempo(F.valores.TempoAntes)) : null, i.tempoReal ? dado('O que ele vem jogando', i.tempoReal) : null, motivo('tempo'),
    linhas('Felicidade'), linhas('Satisfacao'), motivo('felicidade') || aviso('A felicidade vai de -100 a 100, mas mudar dura pouco: em poucos dias o jogo calcula de novo.'));
}

// ---------- bonus e clausulas ----------

const lerItem = k => ({ tipo: valor('Item' + k + 'Tipo'), valor: valor('Item' + k + 'Valor'), extra: valor('Item' + k + 'Extra') });
const porItem = (k, t) => { guardar('Item' + k + 'Tipo', t.tipo); guardar('Item' + k + 'Valor', t.valor); guardar('Item' + k + 'Extra', t.extra); };
const itensDele = () => Array.from({ length: valor('Itens') }, (_, k) => lerItem(k));
const tipoDoItem = codigo => T().itensDoContrato.find(t => t.tipo === codigo);
const comDois = t => t.forma.startsWith('valor+'), temValor = t => t.forma === 'dinheiro' || comDois(t);

/** Tira o item k: os outros descem um lugar, e o ultimo volta ao que estava na memoria. */
function tirarItem(k) {
  const n = valor('Itens');
  for (let j = k; j < n - 1; j++) porItem(j, lerItem(j + 1));
  for (const p of ['Tipo', 'Valor', 'Extra']) delete F.novos['Item' + (n - 1) + p];
  guardar('Itens', n - 1);
}

/** Um valor de partida que faz sentido para o salario dele. */
function itemNovo(t) {
  const salario = Math.max(10, valor('Salario'));
  return { tipo: t.tipo, valor: !temValor(t) ? -1 : t.vence ? Math.min(MAXIMO_EM_LIBRAS.rescisao, salario * 260) : POR_SEMANA.includes(t.tipo) ? Math.round(salario * 1.1) : comDois(t) ? salario : Math.max(1, Math.round(salario / 10)), extra: t.forma === 'dinheiro' ? SEM_EXTRA : t.forma === 'anos' ? 1 : /jogos/.test(t.forma) ? 20 : 10 };
}

/** Os tipos que ainda da para pôr. "menos": o que vai sair, e por isso nao conta. */
function tiposLivres(bonus, menos) {
  const ja = itensDele().filter((_, k) => k !== menos).map(x => x.tipo);
  return T().itensDoContrato.filter(t => t.bonus === bonus && t.forma !== 'fixo' && (comDois(t) ? ja.filter(x => x === t.tipo).length < 6 : !ja.includes(t.tipo)));
}

async function escolherTipo(titulo, bonus, menos, faz) {
  const f = F, livres = tiposLivres(bonus, menos).map(t => ({ nome: t.nome, detalhe: '', t }));
  const c = await escolher(titulo, 'Procurar', async x => { const r = livres.filter(l => limpo(tr(l.nome)).includes(limpo(x))); return r.length ? r : 'Nada com esse nome.'; });
  if (c && F === f) mexer(() => faz(itemNovo(c.t)));
}

/** A tela tem uma linha para cada item: se a lista muda de forma, desenha de novo. */
function seguirAForma() {
  const forma = () => itensDele().map(x => x.tipo + (x.extra === SEM_EXTRA ? '' : '+')).join() + TEMPOS_FUTUROS.map(c => valor(c) ? 1 : 0).join('');
  const antes = forma();
  F.vistas.push(() => { if (forma() !== antes) queueMicrotask(() => { if (P && P.aba === 'contrato') refazer('jogadores'); }); });
}
const TEMPOS_FUTUROS = Array.from({ length: TEMPORADAS }, (_, k) => 'Futuro' + k);

function listaDeItens(bonus, linhas) {
  const itens = itensDele().map((x, k) => ({ ...x, k, t: tipoDoItem(x.tipo) })).filter(x => (x.t ? x.t.bonus : false) === bonus), nome = bonus ? 'bônus' : 'cláusula';
  const cheia = () => valor('Itens') >= F.valores.Lugares, preso = () => !!trava('acordo') || !!F.gravando;
  const mais = chip('Acrescentar ' + nome, () => escolherTipo('Qual ' + nome + '?', bonus, -1, novo => { const k = valor('Itens'); porItem(k, novo); guardar('Itens', k + 1); F.sel = 'Item' + k; }), { 'data-f': 'mais' + nome });
  F.vistas.push(() => { mais.disabled = preso() || cheia(); });
  return secao(bonus ? 'Bônus' : 'Cláusulas', itens.map(x => linhaDoItem(x, linhas, preso)), itens.length ? null : aviso(bonus ? 'Nenhum.' : 'Nenhuma.'), el('div', { class: 'chips' }, mais),
    motivo('acordo') || (cheia() ? aviso(F.valores.Lugares ? 'A lista de bônus e cláusulas dele está cheia. Para pôr outro, tire um ou troque o tipo.' : 'O contrato dele não tem lista de bônus e cláusulas, e o editor não cria uma.') : null));
}

function linhaDoItem({ k, t }, linhas, preso) {
  const c = 'Item' + k, nome = t ? t.nome : 'Outra cláusula';
  if (!t || t.forma === 'fixo') {
    const tirar = t ? el('button', { class: 'chip menor', clique: () => mexer(() => tirarItem(k)) }, 'Tirar') : suave('só para ver');
    if (t) F.vistas.push(() => { tirar.disabled = preso() || valor('Itens') < 2; });
    return el('div', { class: 'dado' }, el('span', {}, nome), tirar);
  }
  // "igual": o mesmo tipo ja estava neste lugar. So assim o valor de antes quer dizer alguma coisa.
  const igual = k < F.valores.Itens && F.valores[c + 'Tipo'] === t.tipo, campos = [c + 'Tipo', c + 'Valor', c + 'Extra'];
  const atalhos = [['Trocar por outro', () => { escolherTipo('Trocar por qual?', t.bonus, k, novo => porItem(k, novo)); }]];
  if (valor('Itens') > 1) atalhos.push(['Tirar', () => tirarItem(k)]);
  const base = { parte: 'acordo', novo: !igual, atalhos }, r = [];
  if (temValor(t)) {
    const fator = dados.cambio * (POR_SEMANA.includes(t.tipo) ? SEMANAS : 1), naMoeda = v => Math.round(v * fator), agora = Math.max(1, naMoeda(valor(c + 'Valor'))), teto = t.vence ? MAXIMO_EM_LIBRAS.rescisao : MAXIMO_EM_LIBRAS.bonus, degrau = Math.max(1, 10 ** (Math.floor(Math.log10(agora)) - 1));
    definir(c, { ...base, nome: nome + (POR_SEMANA.includes(t.tipo) ? ', por mês' : ''), ler: () => naMoeda(valor(c + 'Valor')), antes: () => naMoeda(F.valores[c + 'Valor']), min: naMoeda(1), max: naMoeda(teto), campos: [c + 'Tipo', c + 'Valor'], passos: [degrau, degrau * 10],
      por: v => guardar(c + 'Valor', igual && v === naMoeda(F.valores[c + 'Valor']) ? F.valores[c + 'Valor'] : Math.max(1, Math.min(teto, Math.round(v / fator)))), texto: v => dinheiro(v / dados.cambio) });
    r.push(linhas(c));
    const e = c + 'Extra', segundo = (nomeDele, mais) => { definir(e, { ...base, atalhos: [], nome: nomeDele, ler: () => valor(e), antes: () => F.valores[e], por: v => guardar(e, v), campos: [e], ...mais }); const l = linhas(e); l.classList.add('segundo'); r.push(l); };
    if (comDois(t)) segundo('a partir de', { min: 1, max: 100, passos: [1, 5], texto: v => v + UNIDADES[t.forma.slice(6)] });
    else if (t.vence && valor(e) !== SEM_EXTRA) segundo('vale até', { min: 1, max: 7300, passos: [30, 365], unidade: ' dias', texto: v => v === SEM_EXTRA ? 'sem prazo' : escrita(diaDoContrato(v)), atalhos: [['Sem prazo', () => guardar(e, SEM_EXTRA)]] });
    else if (t.vence && F.infos.inicio) atalhos.push(['Pôr um prazo', () => guardar(e, Math.max(1, Math.min(7300, Math.round((data(valor('FimAno'), valor('FimDia')) - diaDoContrato(0)) / 864e5))))]);
    return r;
  }
  const e = c + 'Extra';
  definir(c, { ...base, nome, ler: () => valor(e), antes: () => F.valores[e], por: v => guardar(e, v), min: 1, max: t.forma === 'anos' ? 5 : 100, campos, passos: t.forma === 'anos' ? [1] : [1, 5], texto: v => t.forma === 'porcento' ? v + '%' : t.forma === 'anos' ? s(v, 'ano', 'anos') : s(v, 'jogo', 'jogos') });
  return linhas(c);
}

/** O prazo de uma clausula e contado em dias a partir do comeco do contrato. */
const diaDoContrato = dias => new Date((tem('DataInicio') ? dataDoCodigo(valor('DataInicio')).getTime() : Date.parse(F.infos.inicio + 'T00:00:00Z')) + dias * 864e5);

// ---------- transferencia ----------

function transferencia() {
  const i = F.infos, preso = trava('transferencia');
  return el('section', { class: 'toda' }, el('h2', {}, 'Transferência direta'), preso ? aviso('Não dá para transferir: ' + preso.replace(/\.$/, '') + '.') : [
    el('p', { class: 'nota' }, 'Vai na hora, sem negociar e sem pagar. O contrato continua o mesmo.'),
    el('div', { class: 'chips' }, i.meuClube && i.meuClube !== i.clubeUid ? chip('Trazer para o meu clube', () => transferir(Number(i.meuClube), 'o seu clube')) : null,
      chip('Mandar para outro clube', async () => { const c = await escolherClube('Para onde vai ' + i.nome + '?'); if (c) transferir(c.uid, c.nome); }),
      i.clubeDeAntes ? chip('Voltar ao clube de antes', () => transferir(Number(i.clubeDeAntes), 'o clube de antes')) : null)]);
}

async function transferir(clube, nome) {
  const f = F;
  if (mexida(f)) { await perguntar('Grave ou descarte as outras mudanças antes de transferir.', 'Entendi'); return; }
  if (await perguntar(f.infos.nome + ' vai para: ' + nome + '. A troca é feita na hora. Confirmar?', 'Transferir', 'Cancelar')) mandar(f, '/api/transferir', { id: f.id, uid: f.uid, clube });
}
