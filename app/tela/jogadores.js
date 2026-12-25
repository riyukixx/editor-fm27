'use strict';
// A ficha do jogador: a lista ao lado, as abas dos que estao abertos e cada parte da ficha.
let P = null;            // o jogador na tela: { pessoa, uid, nome, aba, fixa, funcao }
const abertas = [];      // os que tem aba em cima; um por vez pode ser provisorio (em italico) e da lugar ao proximo

const PARTES = { perfil: 'Perfil', estatisticas: 'Estatísticas', evolucao: 'Evolução', caracteristicas: 'Características', ocultos: 'Ocultos', fisico: 'Físico', contrato: 'Contrato', goleiro: 'Goleiro' };

/** l: alguem com pessoa, uid e nome. aba: a parte que abre. */
function abrirPessoa(l, aba) {
  let p = abertas.find(x => x.pessoa === l.pessoa);
  if (!p) {
    p = { pessoa: l.pessoa, uid: l.uid, nome: l.nome, aba: tela === 'jogadores' && P && P.aba === 'estatisticas' ? P.aba : 'perfil', fixa: false }; // para olhar os numeros de um depois do outro
    const solta = abertas.findIndex(x => !x.fixa && !mexida(fichaDe('jogador', x.pessoa)));
    if (solta >= 0) abertas[solta] = p; else abertas.push(p);
  }
  if (aba) p.aba = aba;
  P = p;
  tela = 'jogadores';
  abrirFicha('jogador', p.pessoa, p.uid, () => refazer('jogadores'));
  mostrar();
}

async function fecharAba(p) {
  const f = fichaDe('jogador', p.pessoa);
  if (f && f.gravando) return;
  if (mexida(f) && !await perguntar(p.nome + ' tem mudanças que não foram gravadas. Fechar e perder?', 'Fechar', 'Voltar')) return;
  fichas.delete('jogador:' + p.pessoa);
  const i = abertas.indexOf(p);
  abertas.splice(i, 1);
  if (P !== p) { desenharAbas(); marcar(); return; }
  P = abertas[Math.min(i, abertas.length - 1)] || null;
  F = null;
  if (tela === 'jogadores' && P) abrirPessoa(P); else mostrar();
}

function desenharAbas() {
  $('abas').hidden = abertas.length === 0;
  encher($('abas'), abertas.map(p => {
    const suja = mexida(fichaDe('jogador', p.pessoa));
    if (suja) p.fixa = true;
    return el('div', { class: 'aba' + (tela === 'jogadores' && p === P ? ' aqui' : '') + (p.fixa ? '' : ' solta') },
      el('button', { title: p.fixa ? p.nome : p.nome + '. Dois cliques para manter aberto', clique: e => { if (e.detail > 1) p.fixa = true; abrirPessoa(p); } }, suja ? PONTO() : null, p.nome), el('button', { class: 'xis', 'aria-label': 'Fechar ' + p.nome, clique: () => fecharAba(p) }, '×'));
  }));
}

// ---------- a lista ao lado ----------

const lateral = { onde: 'elenco', grupo: -1, texto: '', achados: null, vez: 0, relogio: 0 };

function desenharLista() {
  if ($('lista').hidden || !dados) return;
  const l = lateral, b = $('busca');
  encher($('onde'), [['Elenco', 'elenco'], ['Favoritos', 'favoritos'], ['Save', 'save']].map(([n, v]) => el('button', { 'aria-pressed': l.onde === v, clique: () => { l.onde = v; l.achados = null; procurarNaLista(); } }, n)));
  b.placeholder = tr(l.onde === 'save' ? 'Digite 3 letras do nome' : l.onde === 'elenco' ? 'Buscar no elenco' : 'Buscar nos favoritos');
  b.setAttribute('aria-label', b.placeholder);
  $('grupos').hidden = l.onde !== 'elenco';
  encher($('grupos'), GRUPOS.map(([n, g]) => el('button', { 'aria-pressed': l.grupo === g, clique: () => { l.grupo = g; desenharLista(); } }, n)));
  const texto = limpo(l.texto), acha = x => limpo(x.nome).includes(texto);
  const item = (x, detalhe, n, ruim) => el('button', { class: 'item' + (P && P.pessoa === x.pessoa ? ' sel' : ''), clique: () => abrirPessoa(x) }, rosto(x), el('span', {}, x.nome, el('small', { class: ruim ? 'ruim' : '' }, detalhe)),
    dados.favoritos.includes(x.uid) ? el('s', { title: 'Favorito' }, '★') : null, mexida(fichaDe('jogador', x.pessoa)) ? PONTO() : null, n === undefined ? null : el('b', { title: legit() ? 'Nota média' : 'CA' }, n === null ? '-' : n));
  const y = $('nomes').scrollTop;
  if (l.onde === 'elenco') encher($('nomes'), dados.elenco.filter(x => acha(x) && (l.grupo < 0 || x.grupo === l.grupo)).sort(porNome).map(x =>
    item(x, x.lesionado ? 'Lesionado' : (x.emprestado ? 'Emprestado, ' : '') + [posicoesDe(x), x.idade].filter(Boolean).join(', '), legit() ? numero(x.nota, 2) : caNaLista(x), x.lesionado)));
  else {
    const r = l.achados;
    encher($('nomes'), !r ? aviso(l.onde === 'save' && texto.length < 3 ? 'Procura em todos os jogadores do save, de qualquer clube.' : 'Procurando...') : typeof r === 'string' ? aviso(r) : r.filter(x => l.onde === 'save' || acha(x)).map(x => item(x, [x.clube === '-' ? 'sem clube' : x.clube, x.idade].join(', '), legit() ? undefined : x.ca)));
  }
  $('nomes').scrollTop = y;
}
const caNaLista = x => { const f = fichaDe('jogador', x.pessoa); return mexida(f) && 'CA' in f.novos ? f.novos.CA : x.ca; };

async function procurarNaLista() {
  const l = lateral, vez = ++l.vez;
  desenharLista();
  if (l.onde === 'elenco' || (l.onde === 'save' && limpo(l.texto).length < 3)) { l.achados = null; desenharLista(); return; }
  let r;
  try {
    r = (await pedir(l.onde === 'save' ? '/api/buscar?nome=' + encodeURIComponent(l.texto) : '/api/favoritos')).linhas.sort(l.onde === 'save' ? () => 0 : porNome);
    if (!r.length) r = l.onde === 'save' ? 'Ninguém com esse nome.' : 'Clique na estrela ao lado do nome de um jogador para ele aparecer aqui.';
  } catch (e) { r = e.message; }
  if (vez !== l.vez) return;
  l.achados = r;
  desenharLista();
}

$('busca').addEventListener('input', () => {
  lateral.texto = $('busca').value;
  if (lateral.onde !== 'save') { desenharLista(); return; }
  clearTimeout(lateral.relogio);
  lateral.relogio = setTimeout(() => { lateral.achados = null; procurarNaLista(); }, 250);
});

function estrela(l) {
  const sim = dados.favoritos.includes(l.uid);
  return el('button', { class: 'estrela' + (sim ? ' sim' : ''), 'data-f': 'estrela' + l.uid, 'aria-pressed': sim, 'aria-label': (sim ? 'Tirar dos favoritos: ' : 'Pôr nos favoritos: ') + l.nome, title: sim ? 'Tirar dos favoritos' : 'Pôr nos favoritos',
    clique: async () => {
      try { dados.favoritos = (await pedir('/api/favorito', { uid: l.uid, sim: !sim })).uids; } catch (e) { return; }
      if (lateral.onde === 'favoritos') { lateral.achados = null; procurarNaLista(); }
      mostrar();
    } }, sim ? '★' : '☆');
}

// ---------- a ficha ----------

const ehGoleiro = () => pronta() && tem('PosGK') && valor('PosGK') >= 15;

telas.jogadores = () => {
  if (!P) return { lista: true, classe: 'vazio', corpo: vazio('Escolha um jogador', 'Clique em alguém da lista, ou vá em "Save" para achar qualquer jogador do jogo.') };
  if (!F || F.tipo !== 'jogador' || F.id !== P.pessoa) abrirFicha('jogador', P.pessoa, P.uid, () => refazer('jogadores'));
  const minha = doMeuClube(P.pessoa), i = pronta() ? F.infos : {};
  if (pronta()) { F.vistas = []; F.campos = {}; }
  const topo = [rosto(P, 'grande'), quem(i.nome || P.nome, [i.idade && i.idade + ' anos', minha ? posicoesDe(minha) : i.posicao, pronta() ? i.clube || 'sem clube' : '', pronta() && valorDele() ? 'valor: ' + valorDele() : ''].filter(Boolean).join(', ')), estrela(P), chip('Comparar', () => comparar(P)), pronta() && tem('PosST') ? chip('Parecidos', buscarParecidos, { 'data-f': 'parecidos', title: 'Achar no save quem tem os atributos parecidos com os dele' }) : null, pronta() ? habilidades() : null];
  // As estatisticas nao dependem da edicao: aparecem mesmo com ela bloqueada.
  if (!pronta() && P.aba !== 'estatisticas') return { chave: P.pessoa + 'lendo', lista: true, topo, classe: 'vazio', corpo: semFicha() };
  // O goleiro tem a parte dele logo no comeco; nos outros ela fica por ultimo.
  if (legit() && P.aba === 'ocultos') P.aba = 'perfil';
  const ordem = Object.keys(PARTES).filter(k => k !== 'goleiro' && !(legit() && k === 'ocultos'));
  ordem.splice(ehGoleiro() ? 1 : ordem.length, 0, 'goleiro');
  const f = F, r = partes[P.aba](), sub = partesDaTela(ordem.map(k => [PARTES[k], k, pronta() && Object.keys(f.novos).some(c => parteDoCampo(c) === k)]), P.aba, k => { P.aba = k; mostrar(); });
  if (!pronta()) return { chave: P.pessoa + P.aba, lista: true, topo, classe: r.classe, corpo: r.corpo, sub };
  escolherPrimeiro([...r.ids, ...doTopo()].includes(F.sel) ? [F.sel] : r.ids);
  return { chave: P.pessoa + P.aba, lista: true, topo, edita: true, classe: r.classe, corpo: [avisoGeral(), r.corpo], edicao: [], rodape: [], sub };
};

const DO_CONTRATO = /^(Salario|FimAno|FimDia|Lealdade|Camisa|Tempo|Futuro\d|Felicidade|Satisfacao|Itens|Item\d.*|Situacao|Lista|Motivo\w+|Preco|DataInicio|Premio\d+)$/;
/** Em que parte da ficha fica um campo da memoria. */
function parteDoCampo(c) {
  if (c.startsWith('Carac')) return 'caracteristicas';
  if (T().ocultos.some(x => x[0] === c)) return 'ocultos';
  if (T().goleiro.some(x => x[0] === c)) return 'goleiro';
  if (DO_CONTRATO.test(c)) return 'contrato';
  return /^(Altura|Condicao|Ritmo|Cansaco|Moral|Nasc|Lesao)/.test(c) ? 'fisico' : c === 'CA' || c === 'PA' ? '' : 'perfil';
}

const avisoDoVisto = () => escondido() ? el('p', { class: 'nota toda' }, 'Modo legit: os atributos dele aparecem como o jogo mostra. Os que têm faixa ou traço não dá para editar; mande um olheiro para saber mais.') : null;
const falta = (o, texto) => ({ classe: 'uma', ids: [], corpo: secao(o, aviso(texto)) });

/** Cada parte devolve o que mostrar, os campos que ela tem e a classe da grade. */
const partes = {
  perfil: () => {
    const grupos = T().campos.map(g => ({ titulo: g.titulo, ids: g.itens.map(([c, n]) => nota(c, n, 'geral', true)) })), pes = tem('PeEsquerdo') ? T().pes.map(definirPe) : [];
    const temPosicoes = tem('PosST'), posicoes = temPosicoes ? T().posicoes.map(([c, n]) => { nota(c, n, 'posicoes', false); F.campos[c].atalhos = null; return c; }) : [];
    const destaque = barraDaFuncao();
    return { classe: 'perfil', ids: [...grupos.flatMap(g => g.ids), ...pes, ...posicoes], corpo: [destaque.barra, avisoDoVisto(),
      grupos.map((g, i) => secao(g.titulo, g.ids.map(destaque.linha), i === 2 && pes.length ? [el('h2', {}, 'Pés'), pes.map(c => linha(c)), motivo('pes')] : null)),
      el('section', { class: 'posicoes' }, el('h2', {}, 'Posições'), temPosicoes ? [el('div', { class: 'campo' }, T().posicoes.map(circulo)), motivo('posicoes') || aviso('Verde: natural. Claro: joga bem.')] : aviso('Falta o mapa das posições para esta versão do FM.'))] };
  },

  ocultos: () => {
    if (!tem(T().ocultos[0][0])) return falta('Ocultos', 'Falta o mapa dos ocultos para esta versão do FM.');
    const k = T().primeiroDaPersonalidade, ids = T().ocultos.map(([c, n], i) => nota(c, n, 'geral', i < k));
    return { classe: 'dupla', ids, corpo: [secao('Ocultos', ids.slice(0, k).map(c => linha(c))), secao('Personalidade', ids.slice(k).map(c => linha(c))),
      el('p', { class: 'nota toda' }, 'O jogo não mostra estes números em nenhuma tela. Depois que você passar o dia, parte deles muda o texto de personalidade e o relatório do treinador.')] };
  },

  goleiro: () => {
    if (!tem('Reflexes') && !visto('Reflexes')) return falta('Goleiro', 'Falta o mapa dos atributos de goleiro para esta versão do FM.');
    const k = T().primeiroDoEstilo, ids = T().goleiro.map(([c, n]) => nota(c, n, 'goleiro', true));
    for (const c of ids.slice(k)) F.campos[c].neutro = true;
    const destaque = ehGoleiro() ? barraDaFuncao() : { barra: null, linha: c => linha(c) };
    return { classe: 'dupla', ids, corpo: [destaque.barra, avisoDoVisto(), motivo('goleiro') && el('p', { class: 'faixa-aviso toda' }, F.bloqueios.goleiro), secao('Goleiro', ids.slice(0, k).map(destaque.linha)),
      secao('Estilo', ids.slice(k).map(c => linha(c)), aviso('Estilo não é qualidade: mais alto quer dizer que ele faz isso com mais frequência.'))] };
  },

  evolucao: () => evolucaoDele(), // fica em evolucao.js
  estatisticas: () => estatisticas(), // fica em analise.js, que carrega depois
  fisico, caracteristicas, contrato // o ultimo fica em contrato.js, que carrega antes
};

/** Uma posicao no campinho. */
function circulo([c, nome, y, x]) {
  const n = el('i', {}), sigla = T().siglas.find(z => z[2] === c), b = escolhe(c, 'pos', [n, el('span', {}, sigla ? sigla[0] : nome)], (no, o) => {
    const v = o.ler();
    n.textContent = tr(v);
    n.className = alterado(o) ? 'troca' : v >= 18 ? 'natural' : v >= 15 ? 'bem' : '';
  });
  b.title = tr(nome);
  Object.assign(b.style, { gridRow: y + 1, gridColumn: x + 1 });
  return b;
}

// No jogo todo jogador tem um pe no maximo: so deixa baixar este se o outro estiver em 20.
function definirPe([c, nome], i) {
  const outro = T().pes[1 - i][0];
  nota(c, nome, 'pes', true);
  F.campos[c].min = () => exibido(valor(outro)) === 20 ? 1 : exibido(valor(c));
  return c;
}

// ---------- destaque por funcao ----------

// Nome: [posicoes em que aparece primeiro, essenciais, ajudam]. Lista feita a mao; nao veio do jogo.
const L = t => t.split(', ');
const FUNCOES = {
  'Finalizador': [L('Atacante'), L('Finalização, Antecipação, Compostura, Sem bola'), L('Cabeceio, Primeiro toque, Técnica, Decisões, Aceleração')],
  'Atacante móvel': [L('Atacante'), L('Drible, Finalização, Primeiro toque, Técnica, Compostura, Sem bola, Aceleração'), L('Passe, Antecipação, Decisões, Índice de trabalho, Agilidade, Equilíbrio, Velocidade, Resistência')],
  'Pivô': [L('Atacante'), L('Cabeceio, Finalização, Bravura, Compostura, Sem bola, Equilíbrio, Impulsão, Força'), L('Primeiro toque, Agressividade, Antecipação, Decisões, Trabalho em equipe')],
  'Ponta aberto': [L('Ponta, Meia esquerda, Meia direita'), L('Cruzamento, Drible, Técnica, Aceleração, Agilidade'), L('Primeiro toque, Passe, Sem bola, Índice de trabalho, Equilíbrio, Velocidade, Resistência')],
  'Ponta que corta para dentro': [L('Ponta, Meia esquerda, Meia direita'), L('Drible, Finalização, Primeiro toque, Técnica, Antecipação, Sem bola, Aceleração, Agilidade'), L('Chutes de longe, Passe, Compostura, Imprevisibilidade, Equilíbrio, Velocidade')],
  'Armador': [L('Meia-atacante, Meio-campo'), L('Primeiro toque, Passe, Técnica, Compostura, Decisões, Sem bola, Trabalho em equipe, Visão de jogo'), L('Drible, Antecipação, Imprevisibilidade, Agilidade')],
  'Meia que entra na área': [L('Meia-atacante'), L('Drible, Finalização, Primeiro toque, Antecipação, Compostura, Sem bola, Aceleração'), L('Passe, Técnica, Concentração, Decisões, Índice de trabalho, Agilidade, Velocidade, Resistência')],
  'Meio-campo de área a área': [L('Meio-campo'), L('Passe, Desarme, Sem bola, Trabalho em equipe, Índice de trabalho, Resistência'), L('Finalização, Primeiro toque, Chutes de longe, Técnica, Agressividade, Antecipação, Compostura, Decisões, Posicionamento, Aceleração, Força')],
  'Volante marcador': [L('Volante'), L('Desarme, Antecipação, Concentração, Posicionamento, Trabalho em equipe'), L('Marcação, Passe, Agressividade, Compostura, Decisões, Índice de trabalho, Resistência, Força')],
  'Armador recuado': [L('Volante, Meio-campo'), L('Primeiro toque, Passe, Técnica, Compostura, Decisões, Trabalho em equipe, Visão de jogo'), L('Antecipação, Sem bola, Posicionamento, Equilíbrio')],
  'Lateral defensivo': [L('Lateral, Ala'), L('Marcação, Desarme, Antecipação, Concentração, Posicionamento'), L('Cruzamento, Passe, Decisões, Trabalho em equipe, Índice de trabalho, Velocidade, Resistência')],
  'Ala ofensivo': [L('Lateral, Ala'), L('Cruzamento, Drible, Sem bola, Trabalho em equipe, Índice de trabalho, Aceleração, Resistência'), L('Primeiro toque, Passe, Desarme, Técnica, Decisões, Posicionamento, Agilidade, Velocidade')],
  'Zagueiro marcador': [L('Zagueiro'), L('Cabeceio, Marcação, Desarme, Posicionamento, Impulsão, Força'), L('Agressividade, Antecipação, Bravura, Compostura, Concentração, Decisões, Velocidade')],
  'Zagueiro que sai jogando': [L('Zagueiro'), L('Cabeceio, Marcação, Passe, Desarme, Compostura, Posicionamento, Impulsão, Força'), L('Primeiro toque, Técnica, Antecipação, Concentração, Decisões, Visão de jogo, Velocidade')],
  'Goleiro clássico': [L('Goleiro'), L('Reflexos, Jogo de mãos, Alcance aéreo, Comando de área, Comunicação, Concentração, Posicionamento, Agilidade'), L('Um contra um, Chute de reposição, Lançamento com a mão, Antecipação, Decisões')],
  'Goleiro que joga com os pés': [L('Goleiro'), L('Reflexos, Um contra um, Chute de reposição, Antecipação, Compostura, Concentração, Posicionamento, Agilidade'), L('Comando de área, Primeiro toque, Passe, Decisões, Aceleração')]
};

/** As funcoes das posicoes em que ele e natural (ou, sem nenhuma, da melhor dele). */
function funcoesDele() {
  if (ehGoleiro()) return Object.keys(FUNCOES).filter(f => FUNCOES[f][0][0] === 'Goleiro');
  if (!tem('PosST')) return [];
  const maior = Math.max(...T().posicoes.map(([c]) => F.valores[c])), dele = T().posicoes.filter(([c]) => F.valores[c] >= Math.min(18, maior)).map(p => p[1]);
  return Object.keys(FUNCOES).filter(f => FUNCOES[f][0].some(p => dele.some(d => d === p || d.startsWith(p + ' '))));
}

/** A faixa com a funcao escolhida, e como desenhar cada linha com a marca dela. */
function barraDaFuncao() {
  const dele = funcoesDele(), gol = ehGoleiro(), todas = Object.keys(FUNCOES).filter(f => (FUNCOES[f][0][0] === 'Goleiro') === gol), p = P;
  if (p.funcao === undefined) p.funcao = dele[0] || '';
  const fn = p.funcao, op = f => el('option', { selected: f === fn }, f), outras = todas.filter(f => !dele.includes(f));
  const escolha = el('select', { 'aria-label': 'Função', 'data-f': 'funcao', muda: () => { p.funcao = escolha.selectedOptions[0].value; mostrar(); } }, dele.length ? el('optgroup', { label: 'Da posição dele' }, dele.map(op)) : null, outras.length ? el('optgroup', { label: 'Outras' }, outras.map(op)) : null, el('option', { value: '', selected: !fn }, 'Sem destaque'));
  const usarModelo = () => { if (escondido()) return null; const b = chip('Usar um modelo...', modeloNaFicha, { 'data-f': 'modelo', title: 'Atacante rápido, zagueiro forte e outros, já cabendo no CA' }); if (legit()) b.title = tr('Atacante rápido, zagueiro forte e outros'); F.vistas.push(() => { b.disabled = !!trava('geral') || !!F.gravando; }); return [b, chip('Copiar como modelo...', virarModelo, { 'data-f': 'copiar', title: 'Guarda os atributos dele para usar em outro jogador' })]; };
  if (!fn) return { barra: el('div', { class: 'funcao' }, suave('Função'), escolha, usarModelo()), linha: c => linha(c) };
  const nomeDe = Object.fromEntries([...T().campos.flatMap(g => g.itens), ...T().goleiro].map(([c, n]) => [n, c])), [, essenciais, ajudam] = FUNCOES[fn];
  const e = essenciais.map(n => nomeDe[n]).filter(c => c && (tem(c) || visto(c))), a = ajudam.map(n => nomeDe[n]).filter(c => c && (tem(c) || visto(c)));
  const media = ler => (e.reduce((t, c) => t + 2 * exibido(ler(c)), 0) + a.reduce((t, c) => t + exibido(ler(c)), 0)) / (2 * e.length + a.length);
  const encaixe = el('b', {}), subir = el('span', { class: 'chips' });
  if (!escondido()) F.vistas.push(() => {
    const antes = numero(media(c => F.valores[c]), 1), agora = numero(media(valor), 1), fracos = e.filter(c => exibido(valor(c)) < 15).sort((x, y) => valor(x) - valor(y)).slice(0, 3);
    encaixe.textContent = tr(antes === agora ? agora : antes + ' → ' + agora);
    encaixe.className = antes === agora ? '' : 'mudou';
    encher(subir, [suave(fracos.length ? 'Vale subir' : 'Essenciais todos em 15 ou mais'), fracos.map(c => chip([nomeDoCampo(c), el('b', {}, exibido(valor(c)))], () => irPara(c), { class: 'chip menor' }))]);
  });
  return {
    barra: el('div', { class: 'funcao' }, suave('Função'), escolha, escondido() ? null : el('span', { class: 'encaixe', title: 'Média dos atributos marcados; os essenciais contam em dobro' }, suave('Encaixe '), encaixe, suave(' de 20')), subir, usarModelo(),
      el('span', { class: 'chave' }, el('span', {}, el('i', { class: 'marca cheia' }), 'Essencial'), el('span', {}, el('i', { class: 'marca vazia' }), 'Ajuda'))),
    linha: c => { const q = e.includes(c) ? 'cheia' : a.includes(c) ? 'vazia' : '', l = linha(c, el('i', { class: 'marca ' + q })); if (!q) l.classList.add('resto'); else l.title = tr((q === 'cheia' ? 'Essencial' : 'Ajuda') + ' para ' + fn); return l; }
  };
}

function irPara(c) {
  F.sel = c;
  const k = parteDoCampo(c);
  if (k && k !== P.aba) { P.aba = k; mostrar(); } else mudou();
}

// ---------- fisico ----------

function idadeEm(ano, dia) {
  const h = new Date((F.infos.hoje || dados.hoje) + 'T00:00:00Z'), n = data(ano, dia);
  return h.getUTCFullYear() - ano - (h.getUTCMonth() < n.getUTCMonth() || (h.getUTCMonth() === n.getUTCMonth() && h.getUTCDate() < n.getUTCDate()) ? 1 : 0);
}

const DESCANSADO = -300;

function fisico() {
  if (!tem('Altura')) return falta('Físico', 'Falta o mapa dos dados físicos para esta versão do FM.');
  const lesionado = F.infos.semCondicao === '1', lim = T().limites, semLesao = () => lesionado ? 'Com lesão, o jogo não informa a condição. Cure a lesão primeiro.' : '';
  const forma = [medida('Condicao', 'Condição física', 'fisico', 100, lim.Condicao, [1, 5, 10], v => lesionado ? 'lesionado' : v + '%', { preso: semLesao, classe: () => lesionado ? 'ruim' : '' }),
    medida('Ritmo', 'Ritmo de jogo', 'fisico', 100, lim.Ritmo, [1, 5, 10], v => v + '%'),
    definir('Cansaco', { nome: 'Cansaço acumulado', ler: () => valor('Cansaco'), antes: () => F.valores.Cansaco, por: v => guardar('Cansaco', v), min: -1e9, max: 1e9, campos: ['Cansaco'], parte: 'fisico', passos: [], texto: cansaco, atalhos: [['Deixar descansado', descansar]] })];
  if (tem('Moral')) forma.push(nota('Moral', 'Moral', 'fisico', false));
  const corpoDele = [medida('Altura', 'Altura', 'fisico', 1, lim.Altura, [1, 5], v => numero(v / 100, 2) + ' m', { unidade: ' cm' })];
  if (tem('NascAno') && F.infos.hoje) corpoDele.push(definirIdade());
  const nasceu = el('b', {}), pronto = chip('Deixar pronto para jogar', () => mexer(() => { if (!lesionado) guardar('Condicao', 10000); guardar('Ritmo', 10000); descansar(); }));
  F.vistas.push(() => { if (tem('NascAno')) nasceu.textContent = tr(escrita(data(valor('NascAno'), valor('NascDia')))); nasceu.className = 'NascAno' in F.novos ? 'mudou' : ''; pronto.disabled = !!trava('fisico') || !!F.gravando; });
  return { classe: 'dupla', ids: [...forma, ...corpoDele], corpo: [
    secao('Forma', forma.map(c => linha(c)), el('div', { class: 'chips' }, pronto), motivo('fisico') || aviso('Muda sozinha com treino, jogos e descanso.')),
    el('div', { estilo: { display: 'grid', gap: '12px' } }, secao('Corpo e idade', corpoDele.map(c => linha(c)), tem('NascAno') ? dado('Nascimento', nasceu) : null, aviso('Ao mudar a idade, muda o ano; o dia e o mês ficam.')), secao('Lesão', lesao()))] };
}

function descansar() { guardar('Cansaco', Math.min(F.valores.Cansaco, DESCANSADO)); }

function definirIdade() {
  const [novo, velho] = T().idade, lida = idadeEm(F.valores.NascAno, F.valores.NascDia);
  return definir('Idade', { nome: 'Idade', ler: () => idadeEm(valor('NascAno'), valor('NascDia')), antes: () => lida, por: v => {
    const ano = valor('NascAno') - (v - idadeEm(valor('NascAno'), valor('NascDia')));
    guardar('NascDia', ano === F.valores.NascAno ? F.valores.NascDia : diaEmOutroAno(valor('NascDia'), valor('NascAno'), ano));
    guardar('NascAno', ano);
  }, min: Math.min(novo, lida), max: Math.max(velho, lida), campos: ['NascAno', 'NascDia'], parte: 'fisico', passos: [1, 5], texto: v => v + ' anos' });
}

function lesao() {
  const i = F.infos, m = F.bloqueios.lesao;
  if (m) return aviso(m);
  if (!Object.keys(F.valores).some(c => c.startsWith('Lesao'))) return aviso('Nenhuma.');
  const min = Number(i.lesaoMin), max = Number(i.lesaoMax), nome = i.lesao || 'lesionado', texto = aviso('');
  const curar = chip('Curar', () => mexer(() => { for (const [c, v] of Object.entries(F.curada)) guardar(c, v); }));
  F.vistas.push(() => {
    const pedida = Object.keys(F.novos).some(c => c.startsWith('Lesao'));
    curar.disabled = !!trava('lesao') || !!F.gravando || pedida;
    texto.textContent = tr(pedida ? 'Vai ser curado quando você gravar.' : 'O editor antecipa o prazo; quem dá a alta é o jogo, em até duas semanas.');
    texto.className = 'nota' + (pedida ? ' mudou' : '');
  });
  return [dado(nome[0].toUpperCase() + nome.slice(1), max <= 0 ? 'esperando a alta' : 'volta em ' + (min > 0 ? min + ' a ' : 'até ') + s(max, 'dia', 'dias'), 'ruim'), Object.keys(F.curada).length ? el('div', { class: 'chips' }, curar) : null, texto];
}

// ---------- caracteristicas ----------

const ligada = (bit, ler) => (ler('Carac' + (bit >> 3)) >> (bit & 7) & 1) === 1;
const virar = bit => guardar('Carac' + (bit >> 3), valor('Carac' + (bit >> 3)) ^ 1 << (bit & 7));

function caracteristicas() {
  if (!tem('Carac0') || !T().temas.length) return falta('Características', 'Falta o mapa das características para esta versão do FM.');
  const itens = T().temas.flatMap(t => t.itens), nomeDe = Object.fromEntries(itens), dica = aviso('Clique para pôr ou tirar. Quem tem as opostas troca uma pela outra.'), dele = el('div', { class: 'chips' });
  const trocar = bit => mexer(() => {
    const tirei = [];
    virar(bit);
    if (ligada(bit, valor)) for (const [a, b] of T().opostas) {
      const outra = a === bit ? b : b === bit ? a : -1;
      if (outra >= 0 && ligada(outra, valor)) { virar(outra); tirei.push('"' + nomeDe[outra] + '"'); }
    }
    dica.textContent = tr(tirei.length ? 'Tirei ' + tirei.join(' e ') + ': não combina com esta.' : 'Clique para pôr ou tirar. Quem tem as opostas troca uma pela outra.');
  });
  const preso = () => !!trava('caracteristicas') || !!F.gravando, mudouEsta = bit => ligada(bit, valor) !== ligada(bit, c => F.valores[c]);
  F.vistas.push(() => {
    const tem = itens.filter(([b]) => ligada(b, valor));
    encher(dele, tem.length ? tem.map(([b, n]) => el('button', { class: 'chip menor' + (mudouEsta(b) ? ' mudou' : ''), disabled: preso(), title: 'Tirar', clique: () => trocar(b) }, n, el('i', {}, '×'))) : suave('Nenhuma.'));
  });
  return { classe: 'uma', ids: [], corpo: [secao('As que ele tem', dele, motivo('caracteristicas') || dica),
    el('div', { class: 'temas' }, T().temas.map(t => secao(t.titulo, t.itens.map(([bit, n]) => {
      const caixa = el('i', {}), b = el('button', { class: 'traco', clique: () => trocar(bit) }, caixa, el('span', {}, n));
      F.vistas.push(() => {
        const agora = ligada(bit, valor);
        caixa.textContent = tr(agora ? '✓' : '');
        b.setAttribute('aria-pressed', agora);
        b.classList.toggle('tem', agora);
        b.classList.toggle('mudou', mudouEsta(bit));
        b.disabled = preso();
      });
      return b;
    }))))] };
}
