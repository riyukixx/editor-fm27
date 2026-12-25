'use strict';
// A proxima fornada da base: o que o jogo diz dela e os garotos que ele ja criou e ainda nao mostra em nenhuma tela. So para ver: nada
// aqui muda o jogo. No modo legit fica so o relatorio, e o app nem manda os garotos.
const base = { de: null, r: null, erro: '', quem: 0, ordem: 6, desce: true };

const COLUNAS_DA_BASE = [
  ['Garoto', l => l.nome, null, false, false],
  ['Posição', l => l.grupo, null, false, false],
  ['Idade', l => l.nasceu, l => numero(l.idade), false, true], // pela data: entre dois de 15 anos, o mais novo
  ['Altura', l => l.altura, l => numero(l.altura / 100, 2) + ' m', true, true],
  ['Pé bom', l => peBom(l), l => peBom(l), false, false],
  ['CA', l => l.ca, l => numero(l.ca), true, true],
  ['PA', l => l.pa, l => numero(l.pa), true, true],
  ['Encaixe', l => l.melhor && l.melhor.nota, l => l.melhor ? [el('b', {}, numero(l.melhor.nota, 1)), el('small', {}, l.melhor.funcao)] : '-', true, true]
];

/** Um pe conta como bom a partir de 15, como o jogo faz. */
function peBom(l) {
  const [e, d] = T().pes.map(([c]) => exibido(l.valores[c] || 1));
  return e >= 15 && d >= 15 ? 'Os dois' : d > e ? 'Direito' : 'Esquerdo';
}

function lerBase() {
  const b = base, chave = dados.save + dados.hora + legit();
  if (b.de === chave) return;
  Object.assign(b, { de: chave, r: null, erro: '' });
  pedir('/api/fornada').then(r => {
    for (const l of r.garotos || []) {
      const notas = l.familiar.map((f, i) => l.jogaEm >> i & 1 ? encaixe(l, i) : null).filter(Boolean);
      l.melhor = notas.sort((x, y) => y.nota - x.nota)[0] || null;
      l.grupo = l.familiar.indexOf(Math.max(...l.familiar));
    }
    if (b.de === chave) b.r = r;
  }, e => { if (b.de === chave) b.erro = e.message; }).then(() => { if (b.de === chave) refazer('fornada'); });
}

telas.fornada = () => {
  lerBase();
  const b = base, r = b.r, l = r && r.garotos && r.garotos.find(g => g.uid === b.quem);
  if (l) return umDaBase(l);
  const topo = [quem('Próxima fornada da base', legit() ? 'O que o FM conta dos garotos que vão chegar.' : 'Os garotos que o FM já criou e ainda não mostra.')];
  if (!r) return { chave: 'lendo', topo, classe: 'vazio', corpo: b.erro ? vazio('Não deu para ler a fornada', b.erro, chip('Tentar de novo', () => { b.de = null; mostrar(); })) : el('p', { role: 'status' }, 'Lendo a fornada...') };
  const quando = r.dias === null ? null : el('p', { class: 'nota' }, r.dias > 0 ? ['Chega daqui a ', el('b', {}, s(r.dias, 'dia', 'dias')), dados.hoje ? ', a partir de ' + escrita(new Date(hojeNoJogo().getTime() + r.dias * 864e5)) : '', '.'] : 'A janela da fornada já abriu.');
  const garotos = r.garotos, tem = garotos && garotos.length;
  return { topo, classe: 'uma', corpo: [
    garotos ? tem ? tabelaDaBase(garotos, quando) : el('section', {}, el('h2', {}, 'Os garotos'), quando, el('p', { class: 'nota' }, 'O jogo ainda não criou ninguém. Eles aparecem aqui algumas semanas antes de chegar, junto com o relatório da base. Avance os dias e clique em Atualizar números.'))
      : legit() ? null : el('section', {}, el('h2', {}, 'Os garotos'), quando, el('p', { class: 'nota' }, 'Não deu para ler os garotos nesta versão do FM. O relatório do jogo continua valendo.')),
    relatorioDaBase(r, garotos ? null : quando)
  ] };
};

/** O que o proprio jogo diz, com as posicoes da melhor para a pior. */
function relatorioDaBase(r, quando) {
  if (!r.nota && !r.texto && !r.frases.length) return el('section', {}, el('h2', {}, 'Relatório do FM'), legit() ? quando : null, el('p', { class: 'nota' }, 'O relatório da base ainda não saiu. O jogo entrega algumas semanas antes de os garotos chegarem.'));
  const cor = n => n === null || n < 0 ? 'f1' : n >= 5 ? 'f4' : n >= 4 ? 'f3' : n >= 2 ? 'f2' : 'f0';
  return el('section', { class: 'relbase' }, el('h2', {}, 'Relatório do FM', r.nota ? ': ' + r.nota : ''), legit() ? quando : null, r.texto ? el('p', { class: 'nota' }, r.texto) : null,
    el('ul', {}, [...r.frases].sort((a, b) => (b.nota ?? -9) - (a.nota ?? -9)).map(f => el('li', { class: cor(f.nota) }, el('i', { 'aria-hidden': true }), f.texto))));
}

function tabelaDaBase(garotos, quando) {
  const b = base, vistos = ordenar(garotos, COLUNAS_DA_BASE[b.ordem][1], b.desce), outras = l => T().siglas.map(x => x[0]).filter((x, i) => (l.jogaEm & ~l.natural) >> i & 1);
  const celula = (l, c, i) => i === 0 ? el('td', {}, el('button', { 'data-f': 'g' + l.uid, clique: () => { b.quem = l.uid; mostrar(); } }, l.nome), el('small', {}, l.nacao + (l.cidade ? ', ' + l.cidade : '')))
    : i === 1 ? el('td', {}, posicoesDe(l), outras(l).length ? el('small', {}, 'também ' + outras(l).join(', ')) : null)
      : el('td', { class: (c[4] ? 'n' : '') + (i === 6 && l.pa >= 150 ? ' alto' : '') }, c[2](l));
  return el('section', { class: 'grade nabase' }, el('h2', {}, s(garotos.length, 'garoto a caminho', 'garotos a caminho')), quando,
    el('table', {}, el('thead', {}, el('tr', {}, COLUNAS_DA_BASE.map((c, i) => titulo(c[0], b.ordem === i, b.desce, () => { if (b.ordem === i) b.desce = !b.desce; else Object.assign(b, { ordem: i, desce: c[3] }); mostrar(); }, { classe: c[4] ? 'n' : '', dica: i === 7 ? 'De 0 a 20: quanto os atributos dele combinam com a função em que ele rende mais' : null })))),
      el('tbody', {}, vistos.map(l => el('tr', {}, COLUNAS_DA_BASE.map((c, i) => celula(l, c, i)))))),
    aviso('Clique no nome para ver os atributos. Só para ver: o app não muda ninguém daqui.'));
}

/** Um garoto, com tudo o que o jogo ja decidiu dele. */
function umDaBase(l) {
  const volta = () => { base.quem = 0; mostrar(); }, um = (c, nome, neutro) => { const v = exibido(l.valores[c]), bom = T().menorMelhor.includes(c) ? 21 - v : v; return el('div', { class: 'linha visto' }, el('span', {}, nome), el('b', { class: neutro ? 'medio' : bom >= 15 ? 'alto' : bom >= 10 ? 'medio' : 'baixo' }, v)); };
  const lista = (nome, itens, neutros = []) => { const ha = itens.filter(([c]) => l.valores[c] !== undefined); return ha.length ? secao(nome, ha.map(([c, n]) => um(c, n, neutros.includes(c)))) : null; };
  const gol = l.valores.PosGK >= 15, k = T().primeiroDoEstilo, goleiro = lista('Goleiro', T().goleiro, T().goleiro.slice(k).map(x => x[0]));
  const ocultos = lista('Ocultos', T().ocultos);
  if (ocultos) ocultos.append(aviso('A personalidade só dá para ver depois que ele chegar.'));
  const encaixes = l.familiar.map((f, i) => l.jogaEm >> i & 1 ? [i, encaixe(l, i)] : null).filter(x => x && x[1]).sort((a, b) => b[1].nota - a[1].nota);
  const campo = el('div', { class: 'campo' }, T().posicoes.map(([c, nome, y, x]) => {
    const v = l.valores[c], sigla = T().siglas.find(z => z[2] === c), e = el('div', { class: 'pos', title: nome }, el('i', { class: v >= 18 ? 'natural' : v >= 15 ? 'bem' : '' }, v), el('span', {}, sigla ? sigla[0] : nome));
    Object.assign(e.style, { gridRow: y + 1, gridColumn: x + 1 });
    return e;
  }));
  return { chave: 'g' + l.uid, classe: 'perfil', topo: [quem(l.nome, [posicoesDe(l), s(l.idade, 'ano', 'anos'), l.nacao, l.cidade].filter(Boolean).join(', ')), el('div', { class: 'hab' }, el('span', {}, 'CA'), el('b', {}, l.ca)), el('div', { class: 'hab' }, el('span', {}, 'PA'), el('b', {}, l.pa)), chip('Voltar à lista', volta, { 'data-f': 'volta' })],
    corpo: [gol ? goleiro : null, T().campos.slice(gol ? 1 : 0).map(g => lista(g.titulo, g.itens)), el('section', { class: 'posicoes' }, el('h2', {}, 'Posições'), campo),
      secao('Dele', dado('Nasceu em', l.nasceu ? escrita(new Date(l.nasceu + 'T00:00:00Z')) : '-'), dado('Altura', numero(l.altura / 100, 2) + ' m'), T().pes.map(([c, n]) => dado(n, exibido(l.valores[c])))),
      ocultos, secao('Onde encaixa', encaixes.length ? encaixes.map(([i, e]) => dado(nomeDaPosicao(i), numero(e.nota, 1) + ', ' + e.funcao)) : aviso('Sem função para a posição dele.')),
      gol ? lista(T().campos[0].titulo, T().campos[0].itens) : goleiro].flat() };
}