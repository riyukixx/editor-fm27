'use strict';
// As escolhas da pessoa, guardadas num arquivo ao lado do app; e o modo legit, que esconde o que o jogo nao mostra: CA, PA e ocultos.
const prefs = { legit: false, buscas: [], modelos: [] };
const legit = () => prefs.legit;

const lerPrefs = () => pedir('/api/preferencias').then(r => { Object.assign(prefs, r); usarIdioma(prefs.idioma); }, () => {});
async function guardarPrefs(mudou) {
  try { Object.assign(prefs, await pedir('/api/preferencias', mudou)); return true; }
  catch (e) { await perguntar(e.message, 'Entendi'); return false; }
}

async function trocarLegit() {
  if (prefs.legit && !await perguntar('Desligar o modo legit mostra o CA, o PA e os atributos ocultos dos jogadores.', 'Desligar', 'Continuar no legit')) return;
  if (!await guardarPrefs({ legit: !prefs.legit })) return;
  // O que foi pedido ao app dependia do modo: a ordem da busca e a media da liga.
  setores = null;
  achados.r = null; achados.de = null;
  lateral.achados = null;
  if (dados && lateral.onde !== 'elenco') procurarNaLista();
  mostrar();
}

const botaoLegit = () => el('button', { class: 'legit', role: 'switch', 'aria-checked': prefs.legit, 'data-f': 'legit', title: prefs.legit ? 'CA, PA e ocultos estão escondidos' : 'Esconde o CA, o PA e os atributos ocultos', clique: trocarLegit }, 'Modo legit', el('i', {}));

async function trocarIdioma(qual) {
  if (prefs.idioma === qual || !await guardarPrefs({ idioma: qual })) return;
  usarIdioma(qual);
  if (dados) { mostrar(); desenharAbas(); } else marcar(true);
}

const botaoIdioma = () => el('div', { class: 'idioma', role: 'group', 'aria-label': 'Idioma' }, [['pt', 'Português'], ['en', 'English']].map(([q, n]) => el('button', { 'aria-pressed': (ingles ? 'en' : 'pt') === q, 'data-f': 'idioma' + q, lang: q, clique: () => trocarIdioma(q) }, n)));

// ---------- o encaixe: quanto os atributos combinam com uma posicao ----------

/** Quanto perde quem nao e da posicao: [familiaridade minima, pontos]. */
const FORA_DA_POSICAO = [[18, 0], [15, 0.5], [10, 2.5], [0, 6]];
let daPosicao = null;
/** As funcoes da posicao i de T().siglas, com o lugar de cada atributo na linha do elenco: [{ funcao, e, a }]. */
function funcoesDaPosicao(i) {
  if (!daPosicao || daPosicao.de !== dados) daPosicao = { de: dados, v: [], lugar: Object.fromEntries([...T().campos.flatMap(g => g.itens), ...T().goleiro].map(([c, n]) => [n, dados.buscaveis.indexOf(c)])) };
  const nome = nomeDaPosicao(i), lugares = ns => ns.map(n => daPosicao.lugar[n]).filter(x => x >= 0);
  return daPosicao.v[i] ??= Object.entries(FUNCOES).filter(([, f]) => f[0].some(p => p === nome || nome.startsWith(p + ' '))).map(([funcao, f]) => ({ funcao, e: lugares(f[1]), a: lugares(f[2]) }));
}

/** { nota de 0 a 20, funcao em que rende mais, improvisado }. Os essenciais contam em dobro. Null sem os atributos dele. */
function encaixe(l, i) {
  if (!l.atributos) return null;
  let melhor = null;
  for (const { funcao, e, a } of funcoesDaPosicao(i)) {
    let soma = 0, peso = 0;
    for (const [quais, vale] of [[e, 2], [a, 1]]) for (const k of quais) if (l.atributos[k]) { soma += vale * exibido(l.atributos[k]); peso += vale; }
    if (peso && (!melhor || soma / peso > melhor.nota)) melhor = { nota: soma / peso, funcao };
  }
  if (!melhor) return null;
  const f = l.familiar[i];
  return { nota: Math.max(0, melhor.nota - FORA_DA_POSICAO.find(x => f >= x[0])[1]), funcao: melhor.funcao, improvisado: f < 15 };
}

/** O melhor encaixe dele entre as posicoes em que joga. */
function melhorEncaixe(l) {
  const n = l.familiar.map((f, i) => l.jogaEm >> i & 1 ? encaixe(l, i) : null).filter(Boolean).map(x => x.nota);
  return n.length ? Math.max(...n) : null;
}

/** O que diz se ele e bom: o CA ou, no modo legit, o encaixe dos atributos. */
const forca = l => legit() ? melhorEncaixe(l) : l.ca;
const forcaEm = (l, i) => { if (!legit()) return l.ca; const e = encaixe(l, i); return e && e.nota; };
const textoDaForca = v => v === null ? '-' : legit() ? numero(v, 1) : 'CA ' + numero(v);
const maisForte = (a, b) => (forca(b) || 0) - (forca(a) || 0);