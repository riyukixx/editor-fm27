'use strict';
// A troca de idioma. O app inteiro escreve em portugues; em ingles, cada texto passa por tr() na hora de aparecer.
// O que nao esta em ingles.js fica como veio: nome de jogador, de clube, de save e os textos que o proprio FM manda.
let ingles = false;
const FRASES = new Map(), MOLDES = [], traduzidas = new Map(), intocaveis = new Set();

const PONTAS = /^([\s.,;:!?…]*)([\s\S]*?)([\s.,;:!?…]*)$/;
const miolo = t => PONTAS.exec(t)[2];
const comPrimeira = (t, f) => f(t.slice(0, 1)) + t.slice(1), alta = t => comPrimeira(t, x => x.toUpperCase()), baixa = t => comPrimeira(t, x => x.toLowerCase());

for (const linha of EM_INGLES.split('\n')) {
  const [pt, en] = linha.split(' => ').map(x => miolo(x));
  if (linha.startsWith('#') || !en) continue;
  if (!/\{n?\}/.test(pt)) { FRASES.set(pt, en); continue; }
  const partes = pt.split(/\{n?\}/), vagas = pt.match(/\{n?\}/g).map(v => v === '{n}' ? '([-+−]?[\\d.,/:%]+)' : '([\\s\\S]*?)');
  MOLDES.push({ en, chave: [...partes].sort((a, b) => b.length - a.length)[0].toLowerCase(), peso: partes.join('').length,
    regra: new RegExp('^' + partes.map((p, i) => p.replace(/[.*+?^${}()|[\]\\]/g, '\\$&') + (vagas[i] || '')).join('') + '$', 'i') });
}
// O mais comprido primeiro: e o que diz mais sobre a frase.
MOLDES.sort((a, b) => b.peso - a.peso);

const MESES = 'Jan Feb Mar Apr May Jun Jul Aug Sep Oct Nov Dec'.split(' ');
const ordinal = n => n + (n % 100 >= 11 && n % 100 <= 13 ? 'th' : ['th', 'st', 'nd', 'rd'][n % 10] || 'th');
/** 1,5 mi vira 1.5M; 10.000 vira 10,000; 09/03/2036 vira 9 Mar 2036, que ninguem le trocado; 2º vira 2nd. */
const numeros = t => !/\d/.test(t) ? t : t.replace(/\b(\d\d)\/(\d\d)\/(\d{4})\b/g, (tudo, d, m, a) => MESES[m - 1] ? Number(d) + ' ' + MESES[m - 1] + ' ' + a : tudo)
  .replace(/\b(\d\d)\/(\d\d) at /g, (tudo, d, m) => MESES[m - 1] ? Number(d) + ' ' + MESES[m - 1] + ' at ' : tudo)
  .replace(/(\d)\s(bi|mi|mil)\b/g, (_, n, q) => n + { bi: 'B', mi: 'M', mil: 'K' }[q]).replace(/\b\d{1,3}(?:\.\d{3})+(?![\d.])/g, n => n.replace(/\./g, ',')).replace(/(\d),(\d{1,2})(?!\d)/g, '$1.$2')
  .replace(/(\d+)[ºª]/g, (_, n) => ordinal(Number(n))).replace(/(\d[MKB%]?) a (?=[€£$\d]|R\$)/g, '$1 to ');

// "From" vira "from" no meio da frase; "I", "CA" e "FM" ficam.
const descer = t => /^[A-Z][a-z]/.test(t) ? baixa(t) : t;

/** A frase em ingles, ou null se ninguem conhece. */
function daLista(t) {
  const certa = FRASES.get(t);
  if (certa) return certa;
  // No comeco da frase a primeira letra muda; numa sigla, nao.
  if (t.length > 3 && FRASES.has(alta(t))) return descer(FRASES.get(alta(t)));
  if (t.length > 3 && FRASES.has(baixa(t))) return alta(FRASES.get(baixa(t)));
  const baixo = t.toLowerCase();
  for (const m of MOLDES) {
    if (!baixo.includes(m.chave)) continue;
    const r = m.regra.exec(t);
    if (!r) continue;
    let i = 1;
    const en = m.en.replace(/\{\}/g, () => frase(r[i++]));
    return m.en.startsWith('{') ? en : /^[a-zà-ú]/.test(t) ? descer(en) : alta(en);
  }
  return null;
}

const CORTES = [/(?<=[.!?])(\s+)/, /(;\s+)/, /(:\s+)/, /(,\s+)/, /(\s→\s)/, /(\s[-+]?\d+(?:,\d+)?%?$)/, /(\s?[()]\s?)/, /(\se\s)/];
/** Traduz a frase inteira ou, se nao der, pedaco por pedaco. */
function frase(t) {
  if (!/[A-Za-zÀ-ú]/.test(t) || intocaveis.has(t.trim())) return t;
  const [, antes, meio, depois] = PONTAS.exec(t), r = intocaveis.has(meio) ? meio : daLista(meio);
  if (r !== null) return antes + r + (/^(Assist|Recup|Intercep)\.$/.test(t) ? '' : depois); // abreviadas so em portugues
  for (const corte of CORTES) {
    const partes = meio.split(corte);
    if (partes.length < 2) continue;
    // O "e" pode ser de um nome: so conta se os dois lados forem conhecidos.
    if (corte === CORTES[CORTES.length - 1]) {
      const lados = partes.map((p, i) => i % 2 ? ' and ' : intocaveis.has(p) ? p : daLista(p) || (/^[\d\s.,%]+$/.test(p) ? p : null));
      return lados.includes(null) ? t : antes + lados.join('') + depois;
    }
    return antes + partes.map((p, i) => i % 2 ? p : frase(p)).join('') + depois;
  }
  return t;
}

/** O texto como deve aparecer. Em portugues, ele mesmo. */
function tr(t) {
  if (!ingles || typeof t !== 'string' || t === '') return t;
  let r = traduzidas.get(t);
  if (r === undefined) {
    if (traduzidas.size > 20000) traduzidas.clear();
    traduzidas.set(t, r = numeros(frase(t)));
  }
  return r;
}

/** Nomes de gente e de clube que vieram do jogo: um jogador chamado Forte continua Forte. */
function guardarNomes(o) {
  if (Array.isArray(o)) o.forEach(guardarNomes);
  else if (o && typeof o === 'object') {
    if (o.uid !== undefined && typeof o.nome === 'string') intocaveis.add(o.nome);
    for (const k of ['clube', 'time', 'cidade', 'nacao', 'emprestado']) if (typeof o[k] === 'string') intocaveis.add(o[k]);
    for (const v of Object.values(o)) if (v && typeof v === 'object') guardarNomes(v);
  }
}

function usarIdioma(qual) {
  ingles = qual === 'en';
  traduzidas.clear();
  document.documentElement.lang = ingles ? 'en' : 'pt-BR';
  for (const e of document.querySelectorAll('[data-diz]')) e.setAttribute('aria-label', tr(e.dataset.diz));
}
