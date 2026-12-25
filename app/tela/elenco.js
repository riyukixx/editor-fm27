'use strict';
// A tabela do elenco, com acoes para varios de uma vez: curar, renovar, moral, forma, atributos e modelos. Nada e gravado antes da lista de confirmacao.
const PRINCIPAL = 0, TODOS_OS_TIMES = -1;
const quadro = { time: PRINCIPAL, grupo: -1, ordem: 3, desce: true, marcados: new Set(), mensagem: '', erro: false, ocupado: '', feito: null };

/** Titulo, valor para ordenar, texto, comeca do maior, e numero. */
const COLUNAS = [
  ['Jogador', l => l.nome, null, false, false],
  ['Posição', l => l.grupo < 0 ? null : l.grupo, l => posicoesDe(l), false, false],
  ['Idade', l => l.idade, l => numero(l.idade), false, true],
  ['CA', l => l.ca, l => numero(l.ca), true, true],
  ['PA', l => l.pa, l => numero(l.pa), true, true],
  ['Condição', l => l.lesionado ? -1 : l.condicao, l => l.curado ? suave('Alta a caminho') : l.lesionado ? el('span', { class: 'ruim' }, 'Lesionado') : l.condicao === null ? '-' : numero(l.condicao) + '%', false, true],
  ['Moral', l => l.moral, l => numero(l.moral), true, true],
  ['Nota', l => l.nota, l => numero(l.nota, 2), true, true],
  ['Salário por mês', l => l.salario, l => l.salario === null ? '-' : dinheiro(l.salario * SEMANAS), true, true],
  ['Contrato até', l => l.fimAno === null ? null : data(l.fimAno, l.fimDia).getTime(), l => l.fimAno === null ? '-' : escrita(data(l.fimAno, l.fimDia)), false, true],
  ['Valor', l => l.valor, l => precoDe(l.valor), true, true],
  ['Mercado', l => l.situacao === null ? null : noMercado(l.situacao) || '~', l => l.situacao === null ? '-' : noMercado(l.situacao) || suave('-'), false, false]
];
/** O valor de mercado em libras; 300 milhoes quer dizer que o clube nao vende. */
const FORA_DO_MERCADO = 300000000, precoDe = v => v === null ? '-' : v === FORA_DO_MERCADO ? 'não vende' : dinheiro(v);

/** As colunas que aparecem, com o numero de cada uma: no modo legit, sem CA, PA e o valor exato. */
const colunasDoElenco = () => COLUNAS.map((c, i) => [c, i]).filter(([, i]) => !legit() || ![3, 4, 10].includes(i));

function elencoPor(coluna, desce) { Object.assign(quadro, { time: PRINCIPAL, ordem: coluna, desce, grupo: -1 }); ir('elenco'); }
function marcarNoElenco(ls, time = PRINCIPAL) { quadro.time = time; quadro.marcados = new Set(ls.map(l => l.pessoa)); quadro.grupo = -1; quadro.mensagem = ''; quadro.feito = null; ir('elenco'); }

/** Ordena pela coluna; quem nao tem valor fica sempre no fim. */
function ordenar(ls, valor, desce, nome = l => l.nome) {
  return [...ls].sort((a, b) => {
    const x = valor(a), y = valor(b), empate = nome(a).localeCompare(nome(b), 'pt-BR');
    if (x === null || y === null) return (x === null) - (y === null) || empate;
    const d = typeof x === 'string' ? x.localeCompare(y, 'pt-BR') : x - y;
    return (desce ? -d : d) || empate;
  });
}
const titulo = (nome, aqui, desce, clique, mais = {}) => el('th', { 'aria-sort': aqui ? (desce ? 'descending' : 'ascending') : 'none', scope: 'col', class: mais.classe }, el('button', { title: mais.dica, 'data-f': 'th' + nome, clique }, nome, aqui ? (desce ? ' ↓' : ' ↑') : ''));

/** "Cultural Leonesa Sub-19" vira "Sub-19"; um time B com nome proprio fica com o dele. */
const nomeDoTime = t => t.nome.startsWith(dados.time.clube + ' ') ? t.nome.slice(dados.time.clube.length + 1) : t.nome;

/** Pede ao app quem joga nesse time, uma vez por leitura. */
function lerTime(t) {
  if (t.linhas || t.lendo || t.erro) return;
  const de = dados;
  t.lendo = true;
  pedir('/api/time?id=' + t.id).then(r => { t.linhas = r.linhas.map(l => ({ ...l, time: nomeDoTime(t) })); }, e => { t.erro = e.message; }).then(() => { t.lendo = false; if (de === dados) refazer('elenco'); });
}

telas.elenco = () => {
  if (legit() && [3, 4, 10].includes(quadro.ordem)) Object.assign(quadro, { ordem: 7, desce: true });
  const q = quadro;
  if (q.time > 0 && !dados.times.some(t => t.id === q.time)) q.time = PRINCIPAL; // trocou de clube ou de save
  const daVez = dados.times.filter(t => q.time === t.id || q.time === TODOS_OS_TIMES);
  daVez.forEach(lerTime);
  const lendo = daVez.filter(t => t.lendo), falhou = daVez.filter(t => t.erro), gente = [...(q.time === PRINCIPAL || q.time === TODOS_OS_TIMES ? dados.elenco : []), ...daVez.flatMap(t => t.linhas || [])], ativos = gente.filter(l => !l.emprestado);
  const colunas = colunasDoElenco(), preso = !!q.ocupado, vistos = ordenar(gente.filter(l => q.grupo < 0 || l.grupo === q.grupo), COLUNAS[q.ordem][1], q.desce), todos = vistos.length > 0 && vistos.every(l => q.marcados.has(l.pessoa));
  const marcar1 = (ls, sim) => { for (const l of ls) if (sim) q.marcados.add(l.pessoa); else q.marcados.delete(l.pessoa); q.mensagem = ''; q.feito = null; mostrar(); };
  const caixa = (marcado, rotulo, f, muda) => { const c = el('input', { type: 'checkbox', 'aria-label': rotulo, 'data-f': f, disabled: preso, muda: () => muda(c.checked) }); c.checked = marcado; return el('label', {}, c); };
  const les = ativos.filter(l => l.lesionado && !l.curado), fim = ativos.filter(l => { const d = diasAte(l); return d !== null && d <= 365; }), cabeca = caixa(todos, 'Marcar todos os que aparecem', 'todos', sim => marcar1(vistos, sim));
  cabeca.firstChild.indeterminate = !todos && vistos.some(l => q.marcados.has(l.pessoa));
  const fora = gente.length - ativos.length, times = [['Principal', PRINCIPAL], ...dados.times.map(t => [nomeDoTime(t), t.id]), ['Todos', TODOS_OS_TIMES]];
  return { classe: 'cheia', topo: [quem('Elenco', s(ativos.length, 'jogador', 'jogadores') + (fora ? ' e ' + s(fora, 'emprestado', 'emprestados') + ' a outros clubes' : '') + '. Clique no nome para abrir a ficha.')],
    corpo: [
      el('div', { class: 'filtrao' }, dados.times.length ? el('div', { class: 'filtros' }, suave('Time'), opcoes(times, q.time, v => { q.time = v; mostrar(); }, 't')) : null, el('div', { class: 'filtros' }, suave('Mostrar'), opcoes(GRUPOS, q.grupo, g => { q.grupo = g; mostrar(); }, 'g')),
        el('div', { class: 'filtros' }, suave('Marcar'), chip(['Lesionados', el('b', {}, les.length)], () => marcarNoElenco(les, q.time), { disabled: preso || !les.length }), chip(['Contrato com menos de 1 ano', el('b', {}, fim.length)], () => marcarNoElenco(fim, q.time), { disabled: preso || !fim.length }))),
      el('section', { class: 'grade', 'data-rola': 'elenco' }, el('table', {},
        el('thead', {}, el('tr', {}, el('th', { class: 'caixa' }, cabeca), colunas.map(([c, i]) => titulo(c[0], q.ordem === i, q.desce, () => { if (q.ordem === i) q.desce = !q.desce; else Object.assign(q, { ordem: i, desce: c[3] }); mostrar(); }, { classe: c[4] ? 'n' : '' })))),
        el('tbody', {}, vistos.map(l => el('tr', { class: (q.marcados.has(l.pessoa) ? 'marcado' : '') + (l.emprestado ? ' pouco' : ''), title: l.emprestado ? 'Emprestado ao ' + l.emprestado : null },
          el('td', { class: 'caixa' }, caixa(q.marcados.has(l.pessoa), 'Marcar ' + l.nome, 'm' + l.pessoa, sim => marcar1([l], sim))), el('td', {}, rosto(l), el('button', { clique: () => abrirPessoa(l) }, l.nome, mexida(fichaDe('jogador', l.pessoa)) ? PONTO() : null), q.time === TODOS_OS_TIMES && l.time ? el('small', { class: 'dotime' }, l.time) : null),
          colunas.slice(1).map(([c, i]) => el('td', { class: (c[4] ? 'n' : '') + (q.ordem === i ? ' ord' : '') }, c[2](l))))))),
        lendo.length ? el('p', { class: 'nota', role: 'status' }, 'Lendo ' + lendo.map(nomeDoTime).join(' e ') + '...') : null, falhou.map(t => el('p', { class: 'nota ruim', role: 'alert' }, nomeDoTime(t) + ': ' + t.erro + ' ', chip('Tentar de novo', () => { t.erro = ''; mostrar(); }))),
        !vistos.length && !lendo.length && !falhou.length ? aviso('Ninguém aqui.') : null)
    ], edicao: acoes(), rodape: [
      el('p', { role: 'status', class: q.ocupado ? 'suave' : q.mensagem ? (q.erro ? 'ruim' : 'alto') : 'suave' }, q.ocupado || q.mensagem || 'Antes de gravar, você vê a lista do que vai mudar.'),
      q.feito && !preso ? chip('Desfazer em todos', desfazerLote) : null, q.marcados.size && !preso ? chip('Desmarcar todos', () => { q.marcados.clear(); q.mensagem = ''; mostrar(); }) : null] };
};

function acoes() {
  const q = quadro, marcados = doClubeTodo().filter(l => q.marcados.has(l.pessoa)), n = marcados.length, cura = marcados.filter(l => l.lesionado && !l.curado).length, preso = !!q.ocupado || !!dados.semMemoria;
  const botao = (texto, faz, travado) => el('button', { class: 'passo', disabled: preso || travado, clique: faz }, texto);
  return [el('div', { class: 'nome' }, el('b', {}, n ? s(n, 'marcado', 'marcados') : 'Ninguém marcado'), el('span', {}, n ? 'Escolha o que fazer' : 'Marque na tabela')),
    el('div', { class: 'passos' }, botao(cura ? 'Curar ' + s(cura, 'lesionado', 'lesionados') : 'Curar lesionados', () => lote('curar', 0), !cura), suave('Renovar por mais'), [1, 2, 3].map(a => botao(s(a, 'ano', 'anos'), () => lote('renovar', a), !n)), botao('Moral no máximo', () => lote('moral'), !n), botao('Prontos para jogar', () => lote('forma'), !n),
      botao('Atributo...', () => loteDeAtributos(false), !n), botao('Modelo...', () => loteDeAtributos(true), !n))];
}

async function loteDeAtributos(comModelo) {
  const n = quadro.marcados.size, o = await pedirAjuste(comModelo, (comModelo ? 'Usar um modelo em ' : 'Mudar um atributo em ') + s(n, 'jogador', 'jogadores'));
  if (o) lote('ajuste', o);
}

/** O que cada acao diz: a parte da ficha que precisa estar livre, os titulos, o antes e o depois de cada um e a frase do fim. */
const LOTES = {
  curar: { parte: 'lesao', titulo: n => 'Curar ' + s(n, 'jogador', 'jogadores'), linha: () => ['lesionado', 'curado'], nota: 'O editor antecipa o prazo; quem dá a alta é o jogo, em até duas semanas.', feito: n => 'Cura gravada em ' + s(n, 'jogador', 'jogadores') + '. O jogo dá a alta em até duas semanas.' },
  renovar: { parte: 'contrato', titulo: (n, anos) => 'Renovar ' + s(n, 'contrato', 'contratos') + ' por mais ' + s(anos, 'ano', 'anos'), linha: (v, a) => [v, a].map(x => escrita(data(x.FimAno, x.FimDia))), nota: 'Só a data muda. Salário, cláusulas e bônus ficam como estão.', feito: n => s(n, 'contrato renovado', 'contratos renovados') + '.' },
  moral: { parte: 'fisico', titulo: n => 'Moral no máximo em ' + s(n, 'jogador', 'jogadores'), linha: (v, a) => ['moral ' + v.Moral, a.Moral], nota: 'A moral volta a mudar sozinha com os jogos e as conversas.', feito: n => 'Moral no máximo em ' + s(n, 'jogador', 'jogadores') + '.' },
  forma: { parte: 'fisico', titulo: n => 'Deixar ' + s(n, 'jogador pronto', 'jogadores prontos') + ' para jogar', linha: (v, a) => ['Condicao' in a ? 'condição ' + Math.floor(v.Condicao / 100) + '%' : 'ritmo e cansaço', 'Condicao' in a ? '100%' : 'em dia'], nota: 'Condição e ritmo de jogo em 100%, sem cansaço. Mudam de novo com treino, jogos e descanso.', feito: n => s(n, 'jogador pronto', 'jogadores prontos') + ' para jogar.' },
  ajuste: { parte: 'geral', titulo: (n, o) => (o.modelo || nomeDoCampo(o.campo)) + ' em ' + s(n, 'jogador', 'jogadores'), nota: o => EXPLICA[o.teto], feito: (n, o) => (o.modelo ? 'Modelo gravado em ' : 'Atributo gravado em ') + s(n, 'jogador', 'jogadores') + '.' }
};

/** O que muda na ficha r; ou uma frase com o motivo de ficar de fora. o: os anos a mais, ou o que veio de pedirAjuste. */
async function planejar(tipo, o, r) {
  const v = r.valores, preso = r.bloqueios.geral || r.bloqueios[LOTES[tipo].parte];
  if (preso) return preso.replace(/\.$/, '');
  if (tipo === 'ajuste') { const a = await calcularAjuste(o, v, r.infos); return typeof a === 'string' ? a : a.novos; }
  if (tipo === 'moral') return !('Moral' in v) ? 'sem a moral no mapa' : v.Moral >= 20 ? 'já está no máximo' : { Moral: 20 };
  if (tipo === 'forma') {
    const alvo = { Ritmo: 10000, Cansaco: Math.min(v.Cansaco, DESCANSADO) };
    if (r.infos.semCondicao !== '1') alvo.Condicao = 10000;
    return !('Ritmo' in v) ? 'sem os dados físicos no mapa' : Object.keys(alvo).every(c => alvo[c] === v[c]) ? 'já está pronto' : alvo;
  }
  const anos = o;
  if (tipo === 'curar') return Object.keys(r.curada).length ? { ...r.curada } : 'sem lesão para curar';
  if (!('FimAno' in v)) return 'sem contrato';
  const ano = Math.min(Number(r.infos.inicioDoContrato) + 15, v.FimAno + anos);
  return ano <= v.FimAno ? 'já está no limite' : { FimAno: ano, FimDia: diaEmOutroAno(v.FimDia, v.FimAno, ano) };
}

const lerFicha = (tipo, id, uid) => pedir('/api/editar?tipo=' + tipo + '&id=' + id + '&uid=' + uid);

/** A ficha r acabou de vir do mod: atualiza o elenco e, se ela estiver aberta com mudancas, so o que foi lido. */
function assentar(r) {
  const f = fichaDe(r.tipo, r.id);
  if (!mexida(f)) { if (r.tipo === 'jogador') espelhar(r); return; }
  f.valores = r.valores; f.originais = r.originais; f.curada = r.curada; f.bloqueios = r.bloqueios; f.infos = r.infos;
  for (const c of Object.keys(f.novos)) if (f.novos[c] === f.valores[c]) delete f.novos[c];
  if (r.tipo === 'jogador') espelhar(r);
}

/** Grava uma lista de [{ ficha, alvo }], um por um. Devolve os que deram certo e os que falharam. */
async function gravarVarios(itens, passo) {
  const certos = [], erros = [];
  let semCopiaMesmo = false;
  for (const [i, { ficha, alvo }] of itens.entries()) {
    passo(i);
    const pedido = { tipo: ficha.tipo, id: ficha.id, uid: ficha.uid, mudancas: listar(ficha, alvo) };
    try {
      let r = await pedir('/api/gravar', semCopiaMesmo ? { ...pedido, semCopia: true } : pedido);
      if (r.semCopia) {
        if (!await semCopia(r.semCopia)) break;
        semCopiaMesmo = true;
        r = await pedir('/api/gravar', { ...pedido, semCopia: true });
      }
      certos.push({ id: ficha.id, uid: ficha.uid, tipo: ficha.tipo, nome: ficha.infos.nome, mudancas: pedido.mudancas });
      assentar(r.ficha || await lerFicha(ficha.tipo, ficha.id, ficha.uid));
    } catch (e) { erros.push(ficha.infos.nome + ': ' + e.message); }
  }
  return { certos, erros };
}

function ocupar(texto) { quadro.ocupado = texto; refazer('elenco'); }
function terminar(mensagem, erros) { Object.assign(quadro, { ocupado: '', mensagem: [mensagem, ...erros].filter(Boolean).join(' '), erro: erros.length > 0 }); refazer('elenco'); }

async function lote(tipo, o) {
  const que = LOTES[tipo], alvos = doClubeTodo().filter(l => quadro.marcados.has(l.pessoa) && (tipo !== 'curar' || (l.lesionado && !l.curado))).sort(porNome), vai = [], fora = [], cura = tipo === 'curar', de = dados;
  quadro.mensagem = ''; quadro.feito = null;
  for (const [i, l] of alvos.entries()) {
    ocupar('Conferindo com o jogo: ' + (i + 1) + ' de ' + alvos.length + '...');
    try {
      const ficha = await lerFicha('jogador', l.pessoa, l.uid), alvo = await planejar(tipo, o, ficha);
      if (typeof alvo === 'string') fora.push(l.nome + ' (' + alvo + ')'); else vai.push({ ficha, alvo, l });
    } catch (e) { fora.push(l.nome + ' (' + e.message.replace(/\.$/, '') + ')'); }
  }
  if (de !== dados) { terminar('', []); return; }
  const n = vai.length;
  const linhaDe = ({ ficha, alvo, l }) => {
    if (tipo !== 'ajuste') { const [antes, depois] = que.linha(ficha.valores, alvo); return el('div', { class: 'dado' }, el('span', {}, l.nome), el('b', {}, antes + ' → ', el('span', { class: 'mudou' }, depois))); }
    const x = resumoDoAjuste(ficha.valores, alvo);
    return el('div', { class: 'dado ajuste' }, el('span', {}, l.nome, x.ca ? el('small', {}, x.ca) : null), el('span', {}, x.sobe.length ? el('span', { class: 'alto' }, 'Sobe: ' + x.sobe.join(', ')) : null, x.desce.length ? el('span', { class: 'suave' }, 'Desce: ' + x.desce.join(', ')) : null));
  };
  const sim = await janela(fechar => [
    el('h2', {}, !n ? 'Nada para mudar' : que.titulo(n, o)),
    el('div', { class: 'muda' }, vai.map(linhaDe)),
    fora.length ? el('p', { class: 'nota' }, 'De fora: ' + fora.join(', ') + '.') : null,
    n ? el('p', { class: 'nota' }, chamar(que.nota, o)) : null,
    el('div', { class: 'fim' }, chip('Voltar', () => fechar(false)), n ? chip('Gravar ' + (n > 1 ? 'nos ' + n : 'nele'), () => fechar(true), { class: 'chip grava' }) : null)]);
  if (!sim) { terminar('', []); return; }
  const { certos, erros } = await gravarVarios(vai, i => ocupar('Gravando: ' + (i + 1) + ' de ' + n + '...'));
  for (const c of certos) { quadro.marcados.delete(c.id); const l = doMeuClube(c.id); if (cura && l) l.curado = true; }
  quadro.feito = certos.length ? { cura, certos } : null;
  terminar(!certos.length ? '' : que.feito(certos.length, o) + ' Salve o jogo para manter.', erros);
}

async function desfazerLote() {
  const { cura, certos } = quadro.feito;
  quadro.feito = null;
  ocupar('Conferindo com o jogo...');
  const r = await voltarAtras(certos, i => ocupar('Desfazendo: ' + (i + 1) + ' de ' + certos.length + '...'));
  for (const c of r.certos) { const l = doMeuClube(c.id); if (cura && l) l.curado = false; }
  terminar(r.certos.length ? 'Desfeito em ' + s(r.certos.length, 'jogador', 'jogadores') + '. Salve o jogo para manter.' : '', r.erros);
}

/** Devolve os valores de antes, so onde o valor ainda e o que foi gravado. */
async function voltarAtras(certos, passo) {
  const itens = [], erros = [];
  for (const c of certos) {
    try {
      const ficha = await lerFicha(c.tipo, c.id, c.uid);
      if (c.mudancas.some(m => ficha.valores[m.campo] !== m.para)) erros.push(c.nome + ': o valor já mudou depois, então deixei como está.');
      else itens.push({ ficha, alvo: Object.fromEntries(c.mudancas.map(m => [m.campo, m.de])) });
    } catch (e) { erros.push(c.nome + ': ' + e.message); }
  }
  const r = await gravarVarios(itens, passo);
  return { certos: r.certos, erros: [...erros, ...r.erros] };
}
