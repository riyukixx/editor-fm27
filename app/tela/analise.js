'use strict';
// O desempenho na temporada: o time, a tabela dos jogadores e, na ficha de cada um, a parte Estatisticas. Aqui nada e gravado.
const estudo = { parte: 'time', comp: '', porComp: null, ordem: 4, desce: true, liga: '', lendoLiga: '', erroDaLiga: '' }; // liga: vazio para comparar com o elenco, ou o numero de um clube da liga
const MINHA_LIGA = '-1';
/** As ligas ja lidas: numero -> nome. E a lista das outras ligas do save, que so vem quando a pessoa pede. */
const ligasLidas = new Map();
let outrasLigas = null;

/** l: a linha dele na tabela dos numeros. */
const abrirEstatisticas = l => abrirPessoa(dados.elenco[l.id], 'estatisticas');

telas.analise = () => {
  const e = estudo, t = dados.time;
  return { chave: e.parte, topo: [quem('Análise', t.clube + ', ' + t.liga + ', temporada atual. Aqui nada é gravado.')], sub: partesDaTela([['Time', 'time'], ['Jogadores', 'jogadores'], ['Evolução', 'evolucao']], e.parte, v => { e.parte = v; mostrar(); }), ...(e.parte === 'time' ? doTime(t) : e.parte === 'jogadores' ? tabelaDosNumeros() : evolucaoDoTime()) };
};

function doTime(t) {
  const destaque = ([n, quemE, v]) => { const l = dados.jogadores.linhas.find(x => x.nome === quemE); return el('div', { class: 'dest' }, el('span', {}, n), l ? el('button', { clique: () => abrirEstatisticas(l) }, quemE) : el('span', {}, quemE), el('b', {}, v)); };
  return { classe: 'trio', corpo: [
    el('div', { estilo: { display: 'grid', gap: '12px' } }, t.blocos.map((b, i) => secao(b.titulo, b.linhas.map(([n, v]) => dado(n, v)), i === 0 && t.forma.length ? dado('Últimos jogos', el('span', { title: 'Do mais antigo ao mais novo' }, t.forma.map(f => el('span', { class: f }, (ingles ? { V: 'W', E: 'D', D: 'L' }[f] : f) + ' ')))) : null))),
    el('section', {}, el('h2', {}, 'Destaques'), t.destaques.map(destaque), el('h2', {}, 'Por 90 minutos'), t.por90.map(destaque), aviso(t.nota)),
    secao('O que os números dizem', t.leitura.map(f => el('p', { class: 'frase' }, f)))] };
}

function tabelaDosNumeros() {
  const e = estudo, t = daCompeticao(), ordemDe = e.ordem === -1 ? l => l.nome : e.ordem === -2 ? l => l.funcao : l => l.v[e.ordem];
  const cabeca = (nome, i, mais) => titulo(nome, e.ordem === i, e.desce, () => { if (e.ordem === i) e.desce = !e.desce; else Object.assign(e, { ordem: i, desce: i >= 0 }); mostrar(); }, mais);
  return { classe: 'cheia', corpo: [el('div', {}, filtroDeCompeticao(), aviso('Clique no nome para abrir as estatísticas dele. ' + t.nota)), el('section', { class: 'grade', 'data-rola': 'numeros' }, el('table', {},
    el('thead', {}, el('tr', {}, cabeca('Jogador', -1), cabeca('Função', -2), t.colunas.map((c, i) => cabeca(c.nome, i, { classe: 'n largo', dica: c.dica })))),
    el('tbody', {}, ordenar(t.linhas, ordemDe, e.desce).map(l => el('tr', { class: l.fraco ? 'pouco' : '' }, el('td', {}, el('button', { clique: () => abrirEstatisticas(l) }, l.nome)), el('td', {}, l.funcao), l.v.map((v, i) => el('td', { class: 'n' + (e.ordem === i ? ' ord' : '') }, numero(v, t.colunas[i].casas))))))))] };
}

/** As linhas da tabela: a temporada inteira, ou so a competicao escolhida. */
function daCompeticao() {
  const t = dados.jogadores, e = estudo, p = e.porComp, c = p && p.de === dados && p.r && p.r.competicoes.find(x => x.nome === e.comp);
  if (!c) return t;
  return { colunas: p.r.colunas, nota: 'Só ' + c.nome + '. São totais: o jogo não diz os minutos por competição.', linhas: c.linhas.map(l => ({ ...t.linhas.find(x => x.id === l.id), v: l.v, fraco: false })) };
}

function filtroDeCompeticao() {
  const e = estudo;
  if (!e.porComp || e.porComp.de !== dados) {
    const p = e.porComp = { de: dados, r: null, erro: '' };
    pedir('/api/competicoes').then(r => { p.r = r; }, x => { p.erro = x.message; }).then(() => { if (e.porComp === p) refazer('analise'); });
  }
  const { r, erro } = e.porComp;
  if (!r) return erro ? el('p', { class: 'ruim', role: 'alert' }, 'Não deu para ler as competições: ' + erro) : aviso('Lendo as competições...');
  if (!r.competicoes.some(c => c.nome === e.comp)) e.comp = '';
  return el('div', { class: 'filtros' }, suave('Competição'), opcoes([['Todas', ''], ...r.competicoes.map(c => [c.nome, c.nome])], e.comp, c => { Object.assign(e, { comp: c, ordem: 4, desce: true }); mostrar(); }, 'comp'));
}

// ---------- um jogador ----------

/** Pede os numeros de p. As competicoes, so na primeira vez. Cada ficha aberta guarda os dela. */
function analisar(p) {
  const e = p.numeros, vez = ++e.vez, liga = e.liga = estudo.liga;
  e.erro = '';
  pedir('/api/jogador?id=' + p.pessoa + '&uid=' + p.uid + '&grupo=' + e.grupo + (liga ? '&liga=' + liga : '')).then(r => { if (vez === e.vez) e.r = Object.assign(r, { liga }); }, x => { if (vez === e.vez) e.erro = x.message; }).then(() => { if (vez === e.vez) refazer('jogadores'); });
  if (!e.comps) pedir('/api/competicoes?id=' + p.pessoa).then(r => r, () => ({ linhas: [] })).then(c => { e.comps = c; refazer('jogadores'); });
}

/** qual: o numero de um clube da liga; nome: como ela se chama. */
async function compararComLiga(qual, nome) {
  const e = estudo;
  if (e.lendoLiga) return;
  if (!ligasLidas.has(qual)) {
    e.lendoLiga = 'Lendo ' + nome + '. Leva até um minuto.';
    e.erroDaLiga = '';
    mostrar();
    const olhar = setInterval(() => pedir('/api/andamento').then(r => { if (r.texto && e.lendoLiga) { e.lendoLiga = r.texto; refazer('jogadores'); } }, () => {}), 700), de = dados;
    try { await pedir('/api/liga?id=' + qual); if (de === dados) ligasLidas.set(qual, nome); } catch (x) { e.erroDaLiga = x.message; }
    clearInterval(olhar);
    e.lendoLiga = '';
  }
  if (ligasLidas.has(qual)) e.liga = qual;
  refazer('jogadores');
}

async function escolherLiga() {
  const de = dados, l = await escolher('Comparar com qual liga?', 'Nome da liga ou do país', async t => {
    if (!outrasLigas || outrasLigas.de !== de) outrasLigas = { de, linhas: (await pedir('/api/ligas')).linhas };
    const r = outrasLigas.linhas.filter(x => limpo(x.nome + ' ' + x.pais).includes(limpo(t))).map(x => ({ ...x, detalhe: x.pais }));
    return r.length ? r : 'Nenhuma liga com esse nome entre as mais fortes do save.';
  });
  if (l && de === dados) compararComLiga(String(l.id), l.nome);
}

const AREAS = {
  'Finalização': ['Gols', 'Gols esperados (xG)', 'Chutes', 'Chutes no gol', 'Chutes que vão no gol'], 'Criação': ['Assistências', 'Assistências esperadas (xA)', 'Passes decisivos', 'Chances criadas'],
  'Com a bola': ['Passes que avançam o time', 'Passes certos', 'Dribles certos', 'Bolas perdidas'], 'Defesa': ['Desarmes', 'Interceptações', 'Bolas recuperadas', 'Cortes', 'Bloqueios', 'Disputas de cabeça ganhas'],
  'Pressão e físico': ['Pressões certas', 'Faltas cometidas', 'Faltas sofridas', 'Km corridos', 'Piques'], 'No gol': ['Gols sofridos', 'Defesas', 'Chutes defendidos', 'Gols evitados']
};
const NA_RODA = { 'Gols': 'Gols', 'Gols esperados (xG)': 'xG', 'Chutes no gol': 'Chutes', 'Assistências esperadas (xA)': 'xA', 'Passes decisivos': 'Decisivos', 'Passes que avançam o time': 'Avanço', 'Passes certos': 'Passe %', 'Dribles certos': 'Dribles', 'Bolas perdidas': 'Perdas', 'Desarmes': 'Desarmes', 'Interceptações': 'Intercep.',
  'Bolas recuperadas': 'Recup.', 'Cortes': 'Cortes', 'Disputas de cabeça ganhas': 'Cabeça', 'Pressões certas': 'Pressões', get 'Faltas cometidas'() { return ingles ? 'Fouls' : 'Faltas'; } /* so 'Faltas' seria o atributo de cobrar falta */, 'Gols sofridos': 'Sofridos', 'Defesas': 'Defesas', 'Chutes defendidos': 'Defesa %', 'Gols evitados': 'Evitados' };
const FAIXAS = [[90, 'f4', 'Elite, 90 ou mais'], [70, 'f3', 'Forte, 70 a 89'], [40, 'f2', 'Médio, 40 a 69'], [20, 'f1', 'Abaixo, 20 a 39'], [0, 'f0', 'Fraco, até 19']];
const faixaDe = p => p < 0 ? 'fx' : FAIXAS.find(f => p >= f[0])[1];

/** A parte Estatisticas da ficha: de quem e do elenco e de quem e de fora. */
function estatisticas() {
  const p = P;
  if (!p.numeros || p.numeros.de !== dados) p.numeros = { de: dados, grupo: -1, r: null, comps: null, erro: '', vez: 0 };
  const e = p.numeros;
  if (e.liga !== estudo.liga) analisar(p);
  if (!e.r) return { classe: 'vazio', ids: [], corpo: e.erro ? vazio('Não deu para abrir as estatísticas', e.erro, el('div', { class: 'chips', estilo: { justifyContent: 'center', marginTop: '14px' } }, chip('Tentar de novo', () => { analisar(p); mostrar(); }))) : el('p', { role: 'status' }, 'Lendo os números...') };
  const r = e.r, v = r.numeros, meu = doElenco(p.pessoa), lesionado = !!meu && meu.lesionado;
  const n = c => v[c] || 0, gol = r.grupo === 0, selo = m => m.supera < 0 ? '-' : r.liga ? String(m.supera) : m.ordem + 'º', achar = nome => r.medidas.find(m => m.nome === nome), vale = r.medidas.some(m => m.supera >= 0);
  const cartaz = (nome, texto, detalhe) => el('div', { class: 'num' }, el('span', {}, nome), el('b', {}, texto), el('span', {}, detalhe));
  const lugarDaNota = r.lugares.find(x => x.nome === 'Nota média'), jogos = Math.max(1, n('J')), erro = estudo.erroDaLiga || e.erro;
  const areas = Object.entries(AREAS).map(([a, nomes]) => [a, nomes.map(achar).filter(Boolean)]).filter(x => x[1].length);
  return { classe: 'uma', ids: [], corpo: [
    r.medidas.length ? el('div', { class: 'filtrao' }, el('div', { class: 'filtros' }, suave('Comparar com'), opcoes([['Meu elenco', ''], ['Minha liga', MINHA_LIGA], ...[...ligasLidas].filter(x => x[0] !== MINHA_LIGA).map(([q, n]) => [n, q])], r.liga, x => { estudo.erroDaLiga = ''; if (x) compararComLiga(x, 'a sua liga'); else { estudo.liga = ''; mostrar(); } }, 'liga'),
        chip('Outra liga...', () => { estudo.erroDaLiga = ''; escolherLiga(); }, { disabled: !!estudo.lendoLiga })),
      r.grupo > 0 ? el('div', { class: 'filtros' }, suave('Função'), opcoes([['Zagueiros', 1], ['Laterais', 5], ['Volantes e meias', 2], ['Meias ofensivos', 4], ['Atacantes', 3]], r.grupo, g => { e.grupo = g; analisar(p); }, 'fn')) : null, estudo.lendoLiga ? el('span', { class: 'mudou', role: 'status' }, estudo.lendoLiga) : erro ? el('span', { class: 'ruim', role: 'alert' }, erro) : null) : null,
    r.pouco && n('Min') > 0 ? el('p', { class: 'faixa-aviso' }, 'Amostra pequena: só ' + numero(n('Min')) + ' minutos. Não tire conclusões ainda.') : null,
    el('div', { class: 'nums' }, cartaz('Jogos', numero(n('J')), numero(n('Tit')) + ' como titular'), cartaz('Minutos', numero(n('Min')), numero(n('Min') / jogos) + ' por jogo'),
      gol ? [cartaz('Gols sofridos', numero(n('Sofridos')), numero(n('Sofridos') / jogos, 1) + ' por jogo'), cartaz('Sem sofrer gol', numero(n('SemSofrer')), 'jogos'), cartaz('Gols evitados', numero(n('Evitados'), 1), 'mais que o esperado')] : [cartaz('Gols', numero(n('Gols')), 'xG ' + numero(n('xG'), 1)), cartaz('Assistências', numero(n('Assist')), 'xA ' + numero(n('xA'), 1))],
      cartaz('Nota média', r.nota === null ? '-' : numero(r.nota, 2), lugarDaNota ? lugarDaNota.lugar + 'ª do elenco' : r.pouco ? 'poucos minutos' : 'na temporada'), cartaz('Melhor em campo', numero(n('MelhorEmCampo')), n('MelhorEmCampo') === 1 ? 'vez' : 'vezes'), cartaz('Condição hoje', lesionado || !v.Condicao ? '-' : numero(n('Condicao')) + '%', lesionado ? 'lesionado' : 'condição física')),
    el('div', { class: 'tres' },
      el('div', {}, r.medidas.length ? el('section', { class: 'roda' }, el('h2', {}, 'Perfil'), vale ? [roda(areas.flatMap(x => x[1]).filter(m => NA_RODA[m.nome]), selo, r.liga), el('div', { class: 'legenda' }, FAIXAS.map(f => el('span', { class: f[1] }, el('i', {}), f[2])))] : null,
        aviso(vale ? (r.liga ? 'O número diz quantos em cada 100 ele supera ou iguala.' : 'O número é o lugar dele entre os colegas.') + ' Quanto maior a fatia, melhor.' : 'Ninguém mais desta função jogou o bastante. Compare com a liga.')) : null,
        secao('Em resumo', r.frases.map(f => el('p', { class: 'frase' }, f)))),
      el('div', {}, r.medidas.length ? el('section', {}, el('h2', {}, 'Por 90 minutos'), el('div', { class: 'perc cab' }, el('span', {}), el('span', {}, 'Ele'), el('span', {}, 'Média'), el('span', {}), el('span', {}, r.liga ? '0 a 100' : 'Lugar')),
        areas.map(([a, ms]) => [el('p', { class: 'area' }, a), ms.map(m => el('div', { class: 'perc' }, el('span', {}, m.nome + (m.menorMelhor ? ' ↓' : '')), el('b', {}, m.dele), suave(m.media), m.supera < 0 ? el('span', {}) : trilho(m.supera, faixaDe(m.supera)), el('span', { class: 'selo ' + faixaDe(m.supera) }, selo(m))))]), aviso('↓ menor é melhor, e a barra já considera isso.')) : null),
      el('div', {}, r.liga && !r.pouco ? boletim(areas) : null, r.lugares.length ? secao('Lugar no elenco', r.lugares.map(x => el('div', { class: 'lug' }, el('span', { class: 'selo' + (x.lugar === 1 ? ' um' : '') }, x.lugar + 'º'), el('span', {}, x.nome, el('small', {}, x.lugar === 1 ? 'O melhor do elenco' : '1º: ' + x.primeiro)), el('b', {}, x.valor)))) : null,
        gol || n('Min') < 1 ? null : secao('Gols e assistências', esperado('Gols', n('Gols'), n('xG'), 'xG'), esperado('Assistências', n('Assist'), n('xA'), 'xA')),
        gol || n('Min') < 1 ? null : secao('Chutes', el('div', { class: 'minis' }, [['No total', numero(n('Chutes'))], ['No gol', numero(n('NoGol'))], ['Vão no gol', n('Chutes') ? numero(100 * n('NoGol') / n('Chutes')) + '%' : '-'], ['Viram gol', n('Chutes') ? numero(100 * n('Gols') / n('Chutes')) + '%' : '-']].map(([t, v]) => el('div', { class: 'mini' }, el('span', {}, t), el('b', {}, v))))),
        secao('Disciplina e erros', el('div', { class: 'minis' }, [['Amarelos', 'Amarelos'], ['Vermelhos', 'Vermelhos'], ['Faltas feitas', 'Faltas'], ['Faltas sofridas', 'FaltasSofridas'], ['Erros que viraram gol', 'Erros']].map(([t, c]) => el('div', { class: 'mini' }, el('span', {}, t), el('b', {}, numero(n(c))))))))),
    competicoes(e.comps)] };
}

function competicoes(c) {
  if (!c) return aviso('Lendo as competições...');
  return c.linhas.length ? secao('Por competição', el('table', { class: 'comps' }, el('thead', {}, el('tr', {}, el('th', {}), c.colunas.map(x => el('th', { scope: 'col', title: x.dica || null }, x.nome)))), el('tbody', {}, c.linhas.map(l => el('tr', {}, el('th', {}, l.nome), l.v.map((v, i) => el('td', {}, numero(v, c.colunas[i].casas)))))))) : null;
}

function boletim(areas) {
  return secao('Boletim', areas.map(([a, ms]) => {
    const com = ms.filter(m => m.supera >= 0), p = com.length ? Math.round(com.reduce((t, m) => t + m.supera, 0) / com.length) : -1, cor = faixaDe(p);
    return el('div', { class: 'bol ' + cor }, el('span', {}, a), el('b', {}, p < 0 ? '-' : 'ABCDE'[FAIXAS.findIndex(f => p >= f[0])]), trilho(p, cor), el('span', {}, p < 0 ? '-' : p));
  }), aviso('A: 90 ou mais. B: 70. C: 40. D: 20. E: abaixo.'));
}

function esperado(nome, feito, previsto, sigla) {
  const m = Math.max(feito, previsto, 1) * 1.25, d = feito - previsto;
  return el('div', { class: 'contra' }, el('div', {}, el('span', {}, nome + ' ', el('b', {}, numero(feito))), el('span', { class: d >= 0.5 ? 'alto' : d <= -0.5 ? 'pior' : 'suave' }, (d >= 0 ? '+' : '−') + numero(Math.abs(d), 1) + ' que o esperado')), trilho(feito / m * 100, 'fm', previsto / m * 100), el('small', {}, 'O risco branco é o esperado (' + sigla + '): ' + numero(previsto, 1)));
}

/** O grafico redondo: uma fatia por medida, maior quanto melhor. */
function roda(ms, selo, naLiga) {
  const X = 160, Y = 142, R = 98, D = 27, xy = (a, r) => [(X + r * Math.sin(a)).toFixed(1), (Y - r * Math.cos(a)).toFixed(1)], q = 2 * Math.PI / ms.length;
  const texto = (classe, [x, y], ancora, t) => el('text', { class: classe, x, y: Number(y) + 4, 'text-anchor': ancora }, t);
  return el('svg', { viewBox: '0 0 320 284', role: 'img', 'aria-label': 'Gráfico com o resultado de cada medida; os números estão na tabela ao lado' }, [0.25, 0.5, 0.75, 1].map(p => el('circle', { cx: X, cy: Y, r: D + (R - D) * p })), ms.flatMap((m, i) => {
    const a = i * q + 0.02, b = (i + 1) * q - 0.02, c = (a + b) / 2, r = D + (R - D) * Math.max(4, m.supera) / 100, lado = Math.sin(c), longa = b - a > Math.PI ? 1 : 0;
    return [m.supera < 0 ? null : el('path', { class: faixaDe(m.supera), d: 'M' + xy(a, D) + 'L' + xy(a, r) + 'A' + r + ',' + r + ' 0 ' + longa + ' 1 ' + xy(b, r) + 'L' + xy(b, D) + 'A' + D + ',' + D + ' 0 ' + longa + ' 0 ' + xy(a, D) + 'Z' }),
      m.supera >= 45 ? texto('dentro', xy(c, r - 11), 'middle', selo(m)) : null, texto('', xy(c, R + 9), lado > 0.2 ? 'start' : lado < -0.2 ? 'end' : 'middle', NA_RODA[m.nome])];
  }), texto('centro', [X, Y], 'middle', naLiga ? '0 a 100' : 'Lugar'));
}
