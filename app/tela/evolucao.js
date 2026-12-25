'use strict';
// Quem cresceu e quem caiu. O app guarda um retrato do elenco a cada leitura (em app\Guardados.cs); aqui so compara.
const PERIODOS = [['1 mês', 30], ['3 meses', 91], ['6 meses', 182], ['1 ano', 365], ['Tudo', 0]];
const crescimento = { de: null, r: null, erro: '', dias: 0, caindo: false, serie: '' };

/** Os retratos guardados deste save, ou null enquanto nao chegam. */
function retratos() {
  const c = crescimento;
  if (c.de !== dados) {
    Object.assign(c, { de: dados, r: null, erro: '' });
    const de = dados;
    pedir('/api/evolucao').then(r => { if (c.de === de) c.r = r; }, e => { if (c.de === de) c.erro = e.message; }).then(() => { if (c.de === de && (tela === 'analise' || tela === 'jogadores')) mostrar(); });
  }
  return c.r;
}

const doDia = d => new Date(d + 'T00:00:00Z');
const entre = (a, b) => Math.round((doDia(b) - doDia(a)) / 864e5);
/** Os periodos que ja tem historia. Sem um valido escolhido, vale tudo. */
function periodos(r) {
  const historia = entre(r.dias[0], r.dias[r.dias.length - 1]), p = PERIODOS.filter(([, d]) => d < historia);
  if (!p.some(x => x[1] === crescimento.dias)) crescimento.dias = 0;
  return el('div', { class: 'filtros' }, suave('Período'), opcoes(p, crescimento.dias, d => { crescimento.dias = d; mostrar(); }, 'periodo'));
}

/** O que mudou em l no periodo: { desde, sobe, cai, mudou: [[campo, de, para]], ca }. Null se ele so aparece no ultimo retrato. */
function mudancasDe(l, r) {
  const linhas = r.j[l.uid], fim = r.dias.length - 1;
  if (!linhas || !l.atributos) return null;
  let i = linhas.findIndex(Boolean);
  if (i < 0 || i >= fim) return null;
  if (crescimento.dias) for (let k = i; k < fim; k++) if (linhas[k] && entre(r.dias[k], r.dias[fim]) >= crescimento.dias) i = k;
  const antes = linhas[i], quantos = l.grupo === 0 ? dados.buscaveis.length : T().campos.reduce((t, g) => t + g.itens.length, 0), mudou = [];
  for (let k = 0; k < quantos; k++) {
    if (!antes[k] || !l.atributos[k]) continue;
    const de = exibido(antes[k]), para = exibido(l.atributos[k]);
    if (de !== para) mudou.push([dados.buscaveis[k], de, para]);
  }
  mudou.sort((a, b) => Math.abs(b[2] - b[1]) - Math.abs(a[2] - a[1]) || nomeDoCampo(a[0]).localeCompare(nomeDoCampo(b[0]), 'pt-BR'));
  const soma = f => mudou.reduce((t, [, de, para]) => t + Math.max(0, f * (para - de)), 0), ca = r.campos.indexOf('CA');
  return { desde: r.dias[i], sobe: soma(1), cai: soma(-1), mudou, ca: antes[ca] && l.ca !== null ? [antes[ca], l.ca] : null };
}

const sinal = n => n > 0 ? '+' + n : n < 0 ? '−' + -n : '0';
const corDoSinal = n => n > 0 ? 'alto' : n < 0 ? 'ruim' : 'suave';
const UM_SO = 'O app guarda como o elenco está a cada leitura. Passe alguns dias no FM, clique em Atualizar números e a comparação começa a aparecer aqui.';
const semRetratos = () => crescimento.erro ? vazio('Não deu para abrir a evolução', crescimento.erro) : el('p', { role: 'status' }, 'Abrindo os retratos do elenco...');

function evolucaoDoTime() {
  const c = crescimento, r = retratos();
  if (!r) return { classe: 'vazio', corpo: semRetratos() };
  if (r.dias.length < 2) return { classe: 'vazio', corpo: vazio('Ainda não há com o que comparar', UM_SO) };
  const filtros = periodos(r), lado = c.caindo ? -1 : 1, saldo = m => !legit() && m.ca ? m.ca[1] - m.ca[0] : m.sobe - m.cai;
  const ls = noTime().map(l => ({ l, m: mudancasDe(l, r) })).filter(x => x.m).sort((a, b) => lado * (saldo(b.m) - saldo(a.m)) || lado * (b.m.sobe - b.m.cai - a.m.sobe + a.m.cai) || porNome(a.l, b.l)), com = !legit();
  const novos = noTime().length - ls.length, inicio = ls.reduce((d, x) => x.m.desde < d ? x.m.desde : d, r.dias[r.dias.length - 1]);
  return { classe: 'cheia', corpo: [el('div', {}, el('div', { class: 'filtrao' }, filtros, el('div', { class: 'filtros' }, suave('Primeiro'), opcoes([['Quem mais cresceu', false], ['Quem mais caiu', true]], c.caindo, v => { c.caindo = v; mostrar(); }, 'lado'))),
    aviso('De ' + escrita(doDia(inicio)) + ' até hoje. Em Atributos, os pontos que subiram e os que caíram. Conta também o que você mudou pelo editor.' + (novos ? ' ' + s(novos, 'jogador ainda sem retrato antigo ficou', 'jogadores ainda sem retrato antigo ficaram') + ' de fora.' : ''))),
  el('section', { class: 'grade evolui', 'data-rola': 'evolucao' }, el('table', {}, el('thead', {}, el('tr', {}, ['Jogador', 'Posição'].map(t => el('th', {}, t)), el('th', { class: 'n' }, 'Idade'), com ? el('th', { class: 'n' }, 'CA') : null, el('th', { class: 'n' }, 'Atributos'), el('th', {}, 'O que mudou'))),
    el('tbody', {}, ls.map(({ l, m }) => el('tr', {}, el('td', {}, rosto(l), el('button', { clique: () => abrirPessoa(l, 'evolucao') }, l.nome)), el('td', {}, posicoesDe(l)), el('td', { class: 'n' }, numero(l.idade)),
      com ? el('td', { class: 'n' }, m.ca ? [suave(m.ca[0] + ' → '), m.ca[1] + ' ', el('b', { class: corDoSinal(m.ca[1] - m.ca[0]) }, sinal(m.ca[1] - m.ca[0]))] : '-') : null,
      el('td', { class: 'n' }, m.sobe || m.cai ? [m.sobe ? el('b', { class: 'alto' }, '+' + m.sobe) : null, m.sobe && m.cai ? ' ' : null, m.cai ? el('b', { class: 'ruim' }, '−' + m.cai) : null] : suave('igual')),
      el('td', { class: 'quais' }, m.mudou.length ? m.mudou.slice(0, 4).map(([k, de, para], i) => [i ? ', ' : '', nomeDoCampo(k) + ' ', el('span', { class: corDoSinal(para - de) }, de + ' → ' + para)]) : suave('nada na tela do jogo'), m.mudou.length > 4 ? suave(' e mais ' + (m.mudou.length - 4)) : null))))))] };
}

/** A parte Evolucao da ficha. */
function evolucaoDele() {
  const l = doElenco(P.pessoa), so = corpo => ({ classe: 'vazio', ids: [], corpo });
  if (!l) return so(vazio('Só para o seu elenco', 'O app guarda a evolução de quem está no seu time.'));
  const c = crescimento, r = retratos();
  if (!r) return so(semRetratos());
  const m = mudancasDe(l, r);
  if (!m) return so(vazio('Ainda não há com o que comparar', r.dias.length < 2 ? UM_SO : 'Ele só aparece na última leitura. Atualize os números de novo depois de alguns dias no FM.'));
  const filtros = periodos(r), atributos = dados.buscaveis.slice(0, l.grupo === 0 ? undefined : T().campos.reduce((t, g) => t + g.itens.length, 0));
  const series = [...(legit() ? [] : [['CA', 'CA'], ['PA', 'PA']]), ['media', 'Média dos atributos'], ...atributos.map(k => [k, nomeDoCampo(k)])];
  const qual = series.some(x => x[0] === c.serie) ? c.serie : series[0][0], linhas = r.j[l.uid], coluna = k => r.campos.indexOf(k);
  const no = v => qual === 'media' ? mediaDe(atributos.map(k => v[coluna(k)] ? exibido(v[coluna(k)]) : null)) : qual === 'CA' || qual === 'PA' ? v[coluna(qual)] : exibido(v[coluna(qual)]);
  const pontos = r.dias.map((d, i) => [d, linhas[i]]).filter(x => x[1] && x[0] >= m.desde).map(([d, v]) => [d, no(v)]);
  const escolha = el('select', { 'aria-label': 'O que mostrar no gráfico', 'data-f': 'serie', muda: () => { c.serie = escolha.value; mostrar(); } }, series.map(([k, n]) => el('option', { value: k, selected: k === qual }, n)));
  const linhaDele = ([k, de, para]) => el('button', { class: 'linha' + (k === qual ? ' sel' : ''), title: 'Ver no gráfico', 'data-f': 'e' + k, clique: () => { c.serie = k; mostrar(); } }, el('span', {}, nomeDoCampo(k)), el('b', { class: corDoSinal(para - de) }, de + ' → ' + para));
  const subiu = m.mudou.filter(x => x[2] > x[1]), caiu = m.mudou.filter(x => x[2] < x[1]), bloco = (t, x) => [el('h2', {}, t), x.length ? x.map(linhaDele) : aviso('Nenhum atributo.')];
  return { classe: 'evolucao', ids: [], corpo: [el('div', { class: 'filtrao toda' }, filtros, el('div', { class: 'filtros' }, suave('Desde ' + escrita(doDia(m.desde))), !legit() && m.ca ? [suave('CA'), el('b', { class: corDoSinal(m.ca[1] - m.ca[0]) }, sinal(m.ca[1] - m.ca[0]))] : null)),
    el('section', {}, bloco('Subiu', subiu), bloco('Caiu', caiu)),
    el('section', {}, el('h2', {}, 'Ao longo do tempo'), el('div', { class: 'filtros' }, escolha), curva(pontos, qual === 'media' ? 1 : 0), aviso('Cada ponto é um dia em que o app leu o jogo. Conta também o que você mudou pelo editor.'))] };
}

/** Uma linha pelos pontos [dia, valor], com o primeiro e o ultimo escritos. */
function curva(pontos, casas) {
  const vs = pontos.map(x => x[1]), folga = casas ? 0.5 : 2, min = Math.min(...vs) - folga, max = Math.max(...vs) + folga, total = Math.max(1, entre(pontos[0][0], pontos[pontos.length - 1][0]));
  const X = d => 14 + entre(pontos[0][0], d) / total * 532, Y = v => 172 - (v - min) / (max - min) * 146, texto = (x, y, ancora, t, classe) => el('text', { x, y, 'text-anchor': ancora, class: classe }, t);
  const xy = pontos.map(([d, v]) => X(d).toFixed(1) + ' ' + Y(v).toFixed(1)), [d0, v0] = pontos[0], [d1, v1] = pontos[pontos.length - 1];
  return el('svg', { class: 'curva', viewBox: '0 0 560 204', role: 'img', 'aria-label': 'De ' + numero(v0, casas) + ' em ' + escrita(doDia(d0)) + ' para ' + numero(v1, casas) + ' em ' + escrita(doDia(d1)) }, el('path', { class: 'chao', d: 'M14 178H546' }), el('path', { d: 'M' + xy.join('L') }),
    pontos.map(([d, v]) => el('circle', { cx: X(d), cy: Y(v), r: pontos.length > 40 ? 2.5 : 4 }, el('title', {}, escrita(doDia(d)) + ': ' + numero(v, casas)))),
    texto(14, Y(v0) - 10, 'start', numero(v0, casas), 'v'), pontos.length > 1 ? texto(546, Y(v1) - 10, 'end', numero(v1, casas), 'v') : null, texto(14, 197, 'start', escrita(doDia(d0))), texto(546, 197, 'end', escrita(doDia(d1))));
}