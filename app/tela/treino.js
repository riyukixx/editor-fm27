'use strict';
// O treino: o de cada jogador, as proximas semanas e a eficacia da tatica. Quem muda e o proprio jogo, como se fosse na tela dele:
// nada e escrito na memoria. As mudancas ficam em "novos" ate a pessoa aplicar. Os nomes das opcoes vem do FM, na lingua dele.
const treino = { de: null, parte: 'individual', novos: new Map(), volta: null, mensagem: '', ruim: false, ocupado: false, todos: false };

/** O que cada foco treina, pelo numero dele no jogo. As bolas paradas ficam de fora: nao entram na sugestao. */
const DO_FOCO = {
  9: 'Pace Acceleration', 10: 'Agility Balance', 11: 'Strength JumpingReach AerialReach', 12: 'Stamina WorkRate', 13: 'Finishing Heading LongShots Technique Anticipation Composure Movement',
  14: 'Crossing Passing Technique Decisions Flair Vision', 15: 'FirstTouch Concentration Composure Decisions Teamwork', 16: 'Dribbling Passing Anticipation Decisions Teamwork Vision', 17: 'Tackling Aggression Anticipation Decisions WorkRate',
  18: 'Marking Anticipation Concentration Positioning Teamwork', 19: 'Concentration Positioning Decisions', 20: 'Movement Anticipation Decisions', 21: 'Composure Decisions Vision', 22: 'Finishing LongShots Technique', 23: 'Passing Technique', 24: 'Crossing Technique',
  25: 'FirstTouch Dribbling Technique', 26: 'Tackling Aggression', 27: 'Marking Concentration', 28: 'Heading Bravery', 29: 'Reflexes Anticipation Positioning Agility', 30: 'AerialReach Handling Concentration Balance', 31: 'OneOnOnes Communication CommandOfArea', 32: 'Kicking Throwing FirstTouch Passing Composure Vision'
};
/** Um atributo a partir deste numero ja esta bom: treinar ele nao conta na sugestao. */
const JA_BOM = 17;
const PARTES_DO_TREINO = [['Um a um', 'individual'], ['Semanas', 'semanas'], ['Eficácia tática', 'tatica']];

const porAplicar = () => treino.de === dados ? treino.novos.size : 0;

/** A parte na tela, ou o que mostrar no lugar enquanto ela nao chega. */
function lerTreino(parte) {
  const t = treino;
  if (t.de !== dados) Object.assign(t, { de: dados, novos: new Map(), volta: null, mensagem: '', individual: null, semanas: null, tatica: null });
  if (!t[parte]) {
    const x = t[parte] = { r: null, erro: '' };
    pedir('/api/treino?parte=' + parte).then(r => { x.r = r; }, e => { x.erro = e.message; }).then(() => { if (t[parte] === x) refazer('treino'); });
  }
  return t[parte];
}

telas.treino = () => {
  const t = treino, l = lerTreino(t.parte);
  const topo = [quem('Treino', 'O FM faz a mudança, como se você escolhesse na tela dele. Só fica se você salvar o jogo.'), chip('Ler de novo', () => { t[t.parte] = null; mostrar(); }, { disabled: !l.r && !l.erro })];
  const muda = tipos => [...t.novos.values()].some(m => (m.tipo === 'semana' || m.tipo === 'sessao') === tipos), sub = partesDaTela(PARTES_DO_TREINO.map(([n, v]) => [n, v, v === 'individual' ? muda(false) : v === 'semanas' && muda(true)]), t.parte, v => { t.parte = v; mostrar(); });
  if (!l.r) return { chave: t.parte + 'lendo', topo, sub, classe: 'vazio', corpo: l.erro ? vazio('Não deu para ler o treino', l.erro) : el('p', { role: 'status' }, 'Lendo o treino...') };
  const r = t.parte === 'individual' ? umAUm(l.r) : t.parte === 'semanas' ? asSemanas(l.r) : daTatica(l.r), n = t.novos.size;
  const rodape = n || t.volta || t.mensagem ? [el('p', { class: t.ruim ? 'ruim' : t.mensagem ? 'alto' : '', role: 'status' }, t.ocupado ? 'Pedindo ao FM...' : t.mensagem || s(n, 'mudança por aplicar', 'mudanças por aplicar')),
    t.volta && !n ? chip('Desfazer', desfazerTreino, { disabled: t.ocupado, 'data-f': 'desfazer' }) : null, n ? [chip('Descartar', () => { t.novos.clear(); t.mensagem = ''; mostrar(); }, { disabled: t.ocupado }), chip('Aplicar no FM', aplicarTreino, { class: 'chip grava', disabled: t.ocupado, 'data-f': 'aplicar' })] : null].flat().filter(Boolean) : null;
  return { chave: t.parte, topo, sub, rodape, ...r };
};

/** Guarda uma mudanca, ou tira se ela voltou ao que era. */
function mudarTreino(chave, m) {
  const t = treino;
  if (m.depois === m.antes) t.novos.delete(chave); else t.novos.set(chave, m);
  t.mensagem = '';
}

// ---------- um a um ----------

const NO_JOGADOR = [['foco', 'focos', 'Foco'], ['intensidade', 'intensidades', 'Intensidade'], ['posicao', 'posicoes', 'Posição e função'], ['semBola', 'semBolas', 'Função sem a bola']];
const opcoesDele = (l, qual, r) => [...(qual === 'posicoes' ? l.propria : []), ...r.listas[l[qual]]];

/** <option> de cada opcao do jogo, com os grupos que ele usa. */
function emGrupos(itens, atual) {
  const nos = [];
  let grupo = null;
  for (const o of itens) {
    const op = el('option', { value: o.v, selected: o.v === atual, disabled: o.x && o.v !== atual, title: o.d || null }, o.n);
    if (!o.g) { nos.push(op); grupo = null; continue; }
    if (!grupo || grupo.label !== o.g) nos.push(grupo = el('optgroup', { label: o.g }));
    grupo.append(op);
  }
  return nos;
}

/** O foco que mais ajuda na funcao em que ele rende mais: os atributos que ela pede e em que ele ainda tem o que crescer. Null se nao ha o que dizer. */
function focoSugerido(l, opcoes) {
  if (!l.atributos) return null;
  const tem = l.familiar.map((f, i) => l.jogaEm >> i & 1 ? { i, e: encaixe(l, i) } : null).filter(x => x && x.e).sort((a, b) => b.e.nota - a.e.nota)[0];
  if (!tem) return null;
  const f = funcoesDaPosicao(tem.i).find(x => x.funcao === tem.e.funcao), nomes = Object.fromEntries([...T().campos.flatMap(g => g.itens), ...T().goleiro]);
  let melhor = null;
  for (const o of opcoes) {
    if (!DO_FOCO[o.v]) continue;
    const quais = DO_FOCO[o.v].split(' ').map(c => ({ c, k: dados.buscaveis.indexOf(c) })).filter(x => x.k >= 0 && l.atributos[x.k]).map(x => ({ ...x, v: exibido(l.atributos[x.k]) }));
    if (!quais.length) continue;
    const falta = x => (f.e.includes(x.k) ? 2 : f.a.includes(x.k) ? 1 : 0) * Math.max(0, JA_BOM - x.v), nota = quais.reduce((a, x) => a + falta(x), 0) / quais.length;
    if (nota > 0 && (!melhor || nota > melhor.nota)) melhor = { v: o.v, n: o.n, nota, funcao: tem.e.funcao, porque: quais.filter(x => falta(x) > 0).sort((a, b) => falta(b) - falta(a)).slice(0, 3).map(x => nomes[x.c] + ' ' + x.v).join(', ') };
  }
  return melhor;
}

function umAUm(r) {
  const t = treino, linhas = r.linhas.map(l => ({ ...doElenco(l.pessoa), ...l })).filter(l => l.nome).sort((a, b) => a.grupo - b.grupo || porNome(a, b));
  if (!linhas.length) return { classe: 'vazio', corpo: vazio('Ninguém para treinar', 'O jogo não informou o treino do elenco.') };
  const sugestao = new Map(linhas.map(l => [l.uid, focoSugerido(l, opcoesDele(l, 'focos', r))]));
  const por = (l, tipo, qual, depois) => mudarTreino(tipo + '|' + l.uid, { tipo, pessoa: l.pessoa, uid: l.uid, nome: l.nome, antes: l[tipo], depois, texto: (opcoesDele(l, qual, r).find(o => o.v === depois) || {}).n });
  const escolha = (l, [tipo, qual, nome]) => {
    const m = t.novos.get(tipo + '|' + l.uid), agora = m ? m.depois : l[tipo], itens = opcoesDele(l, qual, r), forca = tipo === 'intensidade', preso = forca && !l.mudaIntensidade;
    const fora = (forca && l.intensidadeNome) || 'Outro', dito = (itens.find(o => o.v === agora) || { n: fora }).n;
    const e = el('select', { 'aria-label': nome + ' de ' + l.nome, class: m ? 'mudou' : '', disabled: !l.edita || preso || t.ocupado, title: dito + (preso ? '. O jogo não deixa mudar agora' : ''), 'data-f': tipo + l.uid, muda: () => { por(l, tipo, qual, e.value); mostrar(); } }, itens.some(o => o.v === agora) ? null : el('option', { value: agora, selected: true }, fora), emGrupos(itens, agora));
    return el('td', {}, e);
  };
  const cabem = linhas.filter(l => l.edita && sugestao.get(l.uid) && sugestao.get(l.uid).v !== l.foco && (t.todos || l.foco === '-1'));
  const todos = el('input', { type: 'checkbox', 'data-f': 'todos', muda: () => { t.todos = todos.checked; mostrar(); } });
  todos.checked = t.todos;
  const deles = linhas.filter(l => !l.meu).length;
  return { classe: 'cheia', corpo: [el('div', { class: 'filtros' }, chip('Usar as sugestões de foco', () => { for (const l of cabem) por(l, 'foco', 'focos', sugestao.get(l.uid).v); mostrar(); }, { class: 'chip', disabled: !cabem.length || t.ocupado, 'data-f': 'sugerir' }), el('label', { class: 'filtros' }, todos, 'Trocar também quem já tem foco'), el('span', { class: 'suave' }, deles ? 'O treino de ' + s(deles, 'jogador está', 'jogadores está') + ' com a comissão. Para mudar aqui, assuma em Treino, Responsabilidades, no FM.' : 'A sugestão olha os atributos que a melhor função dele pede e em que ele ainda pode crescer.')),
    el('section', { class: 'grade treinos', 'data-rola': 'treinos' }, el('table', {}, el('thead', {}, el('tr', {}, ['Jogador', 'Pos.', 'Foco', 'Foco sugerido', 'Intensidade', 'Posição e função', 'Função sem a bola', 'Carga', 'Nota'].map((n, i) => el('th', i === 8 ? { class: 'n', title: 'A nota do treino dele, de 0 a 10, dada pelo jogo' } : {}, n)))),
      el('tbody', {}, linhas.map(l => {
        const x = sugestao.get(l.uid), m = t.novos.get('foco|' + l.uid), ja = x && x.v === (m ? m.depois : l.foco), [foco, ...resto] = NO_JOGADOR.map(c => escolha(l, c));
        return el('tr', { title: l.edita ? null : l.motivo || null }, el('td', {}, rosto(l), el('button', { clique: () => abrirPessoa(l) }, l.nome)), el('td', {}, posicoesDe(l)), foco,
          el('td', {}, !x ? suave('-') : ja ? el('span', { class: 'suave', title: 'Para ' + x.funcao + ': ' + x.porque }, 'é o que ele treina') : el('button', { class: 'chip menor', title: 'Para ' + x.funcao + ': ' + x.porque, disabled: !l.edita || t.ocupado, 'data-f': 'sug' + l.uid, clique: () => { por(l, 'foco', 'focos', x.v); mostrar(); } }, x.n)), resto, el('td', {}, l.carga || '-'), el('td', { class: 'n' }, numero(l.nota, 1)));
      }))))] };
}

// ---------- as semanas ----------

/** Quantos pontos uma sessao soma na conta da sugestao. E so para dividir as sessoes entre as areas; quem preve de verdade e o jogo. */
const POR_SESSAO = 6, VEZES_NA_SEMANA = 2;
const tipoDaCor = t => t >= 400 ? 'fora' : t >= 300 ? 'fisico' : t >= 200 ? 'evolui' : t >= 100 ? 'jogo' : 'tatico';
const diaDaSemana = d => new Date(d + 'T00:00:00Z'), diaEMes = d => d.toLocaleDateString(ingles ? 'en-GB' : 'pt-BR', { timeZone: 'UTC', day: 'numeric', month: 'long' });
const chaveDaSessao = (d, x) => 'sessao|' + d.dia + '|' + x.i;

/** Troca as sessoes taticas das semanas pelas das areas mais fracas. A quantidade e os dias ficam como estao, e a carga tambem. */
function sugerirSessoes(r) {
  const t = treino, valores = r.areas.map(a => a.valor);
  let trocas = 0, taticas = 0;
  for (const w of r.semanas) {
    if (!w.meu || t.novos.has('semana|' + w.inicio)) continue;
    const vagas = w.dias.flatMap(d => d.sessoes.filter(x => x.e && x.t !== undefined && +x.t < valores.length).map(x => ({ d, x }))), vezes = valores.map(() => 0);
    const pode = a => vezes[a] < VEZES_NA_SEMANA && valores[a] !== null && !(w.opcoes.find(o => o.v === String(a)) || { x: true }).x;
    const quais = [];
    taticas += vagas.length;
    for (let i = 0; i < vagas.length; i++) {
      const a = valores.map((v, k) => k).filter(pode).sort((p, q) => valores[p] - valores[q])[0];
      if (a === undefined) break;
      quais.push(a); vezes[a]++; valores[a] += POR_SESSAO;
    }
    // Quem ja esta na semana fica no lugar: menos trocas.
    const livres = vagas.filter(({ x }) => { const k = quais.indexOf(+x.t); if (k < 0) return true; quais.splice(k, 1); return false; });
    for (const v of vagas) if (!livres.includes(v)) t.novos.delete(chaveDaSessao(v.d, v.x));
    livres.forEach(({ d, x }, i) => { if (quais[i] === undefined) return; trocarSessao(d, x, String(quais[i])); trocas++; });
  }
  t.ruim = false;
  t.mensagem = trocas ? '' : taticas ? 'As sessões táticas já estão nas áreas mais fracas.' : 'Estas semanas não têm sessão tática. Escolha um plano com foco tático antes.';
}

const trocarSessao = (d, x, depois) => mudarTreino(chaveDaSessao(d, x), { tipo: 'sessao', dia: d.dia, qual: x.i, antes: x.t, depois, nome: diaEMes(diaDaSemana(d.dia)) });

async function escolherSessao(w, d, x) {
  const m = treino.novos.get(chaveDaSessao(d, x)), grupos = [...new Set(w.opcoes.map(o => o.g))];
  const r = await janela(fechar => [el('h2', {}, 'Sessão de ' + diaEMes(diaDaSemana(d.dia))), grupos.map(g => el('div', { class: 'sessoes' }, el('p', { class: 'suave' }, g), el('div', { class: 'chips' }, w.opcoes.filter(o => o.g === g).map(o => el('button', { class: 'chip menor', 'aria-pressed': o.v === (m ? m.depois : x.t), disabled: o.x && o.v !== x.t, title: o.x && o.v !== x.t ? 'A semana já tem o máximo desta sessão' : null, clique: () => fechar(o.v) }, o.n))))), el('div', { class: 'fim' }, chip('Cancelar', () => fechar(null)))]);
  if (r !== null) { trocarSessao(d, x, r); mostrar(); }
}

function asSemanas(r) {
  const t = treino;
  if (!r.semanas.length) return { classe: 'vazio', corpo: vazio('Sem semanas', 'O jogo não informou o calendário de treinos.') };
  const semana = w => {
    const chave = 'semana|' + w.inicio, m = t.novos.get(chave), a = diaDaSemana(w.dias[0].dia), b = diaDaSemana(w.dias[6].dia), hoje = w.dias.some(d => d.hoje), mexido = !w.planos.some(p => p.id === w.plano && p.nome === w.nome);
    const plano = el('select', { 'aria-label': 'Plano da semana de ' + diaEMes(a), class: m ? 'mudou' : '', disabled: !w.edita || t.ocupado, 'data-f': chave, muda: () => {
      for (const k of [...t.novos.keys()]) if (w.dias.some(d => k.startsWith('sessao|' + d.dia))) t.novos.delete(k); // o plano troca a semana toda
      const p = w.planos[plano.value];
      t.mensagem = '';
      if (p) t.novos.set(chave, { tipo: 'semana', dia: w.inicio, categoria: p.categoria, plano: p.id, nome: 'semana de ' + diaEMes(a), antes: { categoria: w.categoria, plano: w.plano } }); else t.novos.delete(chave);
      mostrar();
    } }, el('option', { value: '', selected: !m }, w.nome || 'Sem plano'), [...new Set(w.planos.map(p => p.grupo))].map(g => el('optgroup', { label: g }, w.planos.map((p, i) => p.grupo !== g || p.id === w.plano && !mexido ? null : el('option', { value: i, selected: !!m && m.plano === p.id }, p.nome + (p.bom ? ' (recomendado)' : ''))))));
    const novo = m && w.planos.find(p => p.id === m.plano), efeitos = (novo || w).efeitos.filter(([, v]) => v);
    const areas = r.areas.map((x, i) => ({ nome: x.nome, v: w.previsao[i] })).filter(x => x.v), lista = (sinal, texto) => { const l = areas.filter(x => Math.sign(x.v) === sinal).sort((p, q) => Math.abs(q.v) - Math.abs(p.v)); return l.length ? texto + l.map(x => x.nome + (legit() ? '' : ' (' + (x.v > 0 ? '+' : '') + x.v + ')')).join(', ') : ''; };
    const previsto = [lista(1, 'sobe em '), lista(-1, 'cai em ')].filter(Boolean).join('; ');
    const caixa = (d, x) => {
      if (x.jogo !== undefined) return el('span', { class: 'ses partida' }, x.jogo, el('small', {}, x.onde));
      const n = t.novos.get(chaveDaSessao(d, x)), nome = n ? w.opcoes.find(o => o.v === n.depois).n : x.n, cor = tipoDaCor(+(n ? n.depois : x.t));
      return el('button', { class: 'ses ' + cor + (n ? ' troca' : ''), disabled: !x.e || !w.meu || !!m || t.ocupado, 'data-f': chaveDaSessao(d, x), title: nome, clique: () => escolherSessao(w, d, x) }, nome);
    };
    return el('section', { class: 'semana' }, el('div', { class: 'filtros' }, el('h2', {}, diaEMes(a) + (ingles ? ' to ' : ' a ') + diaEMes(b) + (hoje ? ' (esta semana)' : '')), plano, suave('Intensidade média ' + numero(w.intensidade) + '%'), w.meu ? null : suave('com a comissão')),
      el('div', { class: 'dias' + (m ? ' some' : '') }, w.dias.map(d => el('div', { class: d.hoje ? 'hoje' : d.passou ? 'passou' : '' }, el('b', {}, d.sigla + ' ' + diaDaSemana(d.dia).getUTCDate()), d.sessoes.map(x => caixa(d, x))))),
      m ? aviso('As sessões deste plano aparecem depois de aplicar.') : null, efeitos.length ? el('p', { class: 'nota' }, 'O que o plano faz (verde ajuda, vermelho atrapalha): ', efeitos.map(([n, v], i) => [i ? ', ' : '', n + ' ', el('b', { class: v > 0 ? 'alto' : 'ruim' }, (v > 0 ? '+' : '') + v)])) : null, !m && previsto ? el('p', { class: 'nota' }, 'Previsão do FM para o entendimento da tática: ' + previsto + '.') : null);
  };
  return { classe: 'uma', corpo: [el('div', { class: 'filtros' }, chip('Treinar o que está mais fraco', () => { sugerirSessoes(r); mostrar(); }, { disabled: t.ocupado, 'data-f': 'fracas' }), suave('Troca as sessões táticas destas semanas pelas das áreas em que o time entende menos. A quantidade de sessões não muda.')), r.semanas.map(semana)] };
}

// ---------- a eficacia da tatica ----------

const juizoDaTatica = v => v >= 80 ? ['alto', 'Muito boa', 'f4'] : v >= 60 ? ['medio', 'Boa', 'f3'] : v >= 40 ? ['aviso', 'Regular', 'f2'] : ['ruim', 'Fraca', 'f0'];
/** Uma barra de 0 a 100. No modo legit vai a palavra no lugar do numero, como o jogo faz com os ponteiros. */
const barraDaTatica = (nome, v, mais) => el('div', { class: 'setor tat' }, el('span', {}, nome, mais ? el('small', {}, mais) : null), v === null ? suave('sem informação') : trilho(legit() ? Math.round(v / 20) * 20 : v, juizoDaTatica(v)[2]), el('b', { class: v === null ? '' : juizoDaTatica(v)[0] }, v === null ? '-' : legit() ? juizoDaTatica(v)[1] : numero(v)));

function daTatica(r) {
  const areas = [...r.areas].sort((a, b) => (a.valor ?? 101) - (b.valor ?? 101)), fracas = areas.filter(a => a.valor !== null).slice(0, 3);
  return { classe: 'dupla', corpo: [
    secao(r.tatica || 'Tática', barraDaTatica('Eficácia geral', r.geral), r.partes.map(p => [el('h2', {}, p.nome), barraDaTatica('No todo', p.valor), p.fatores.map(([n, v]) => barraDaTatica(n, v)), p.conselho ? aviso(p.conselho) : null])),
    el('div', { class: 'pilha' }, secao('Entendimento por área', areas.map(a => barraDaTatica(a.nome, a.valor, legit() || a.treino === null || a.jogos === null ? '' : 'treino ' + a.treino + ', jogos ' + a.jogos)), r.conselho ? aviso(r.conselho) : null, aviso('Cada área sobe com a sessão dela no treino e com os jogos em que o time usa essa tática, e cai aos poucos sem treino.')),
      fracas.length ? secao('O que treinar primeiro', el('p', { class: 'frase' }, 'As áreas mais fracas são ' + fracas.map(a => a.nome.toLowerCase()).join(', ').replace(/, ([^,]*)$/, ' e $1') + '.'), el('div', { class: 'chips' }, chip('Montar as semanas com isso', () => { treino.parte = 'semanas'; treino.sugerir = true; mostrar(); sugerirAoChegar(); }))) : null)] };
}

/** Da eficacia para as semanas: espera elas chegarem e ja sugere. */
async function sugerirAoChegar() {
  for (let i = 0; i < 100 && treino.sugerir; i++) {
    const l = treino.semanas;
    if (l && (l.r || l.erro)) { treino.sugerir = false; if (l.r) { sugerirSessoes(l.r); refazer('treino'); } return; }
    await new Promise(ok => setTimeout(ok, 200));
  }
}

// ---------- aplicar e desfazer ----------

const NOME_DO_TIPO = { foco: 'foco', intensidade: 'intensidade', posicao: 'posição', semBola: 'função sem a bola', semana: 'plano', sessao: 'sessão' };

/** Manda as mudancas e devolve as que deram certo. A mensagem ja fica pronta para o rodape. */
async function mandarTreino(ms, feito) {
  const t = treino, minha = t.de;
  t.ocupado = true; t.mensagem = '';
  mostrar();
  let certas = [];
  try {
    const r = await pedir('/api/treinar', { linhas: ms.map(({ nome, texto, antes, ...m }) => m.tipo === 'semana' ? m : { ...m, antes }) }), erros = ms.map((m, i) => [m, r.respostas[i]]).filter(x => x[1]);
    certas = ms.filter((m, i) => !r.respostas[i]);
    t.ruim = erros.length > 0;
    t.mensagem = (certas.length ? s(certas.length, 'mudança ' + feito, 'mudanças ' + feito + 's') + ' no FM. Salve o jogo para manter.' : 'Nada mudou.') + (erros.length ? ' Não deu em ' + erros.slice(0, 3).map(([m, e]) => m.nome + ' (' + NOME_DO_TIPO[m.tipo] + '): ' + e).join('; ') + (erros.length > 3 ? '; e mais ' + (erros.length - 3) : '') + '.' : '');
  } catch (e) { t.ruim = true; t.mensagem = e.message; }
  t.ocupado = false;
  // Rele o que mudou de verdade.
  if (t.de === minha) { if (certas.some(m => m.tipo === 'semana' || m.tipo === 'sessao')) t.semanas = t.tatica = null; if (certas.some(m => m.pessoa !== undefined)) t.individual = null; }
  return certas;
}

async function aplicarTreino() {
  const t = treino, ms = [...t.novos.values()];
  // Antes de trocar o plano, guarda as sessoes: o plano de antes pode estar mexido, e so o nome dele nao traz isso de volta.
  const sessoes = ms.filter(m => m.tipo === 'semana').flatMap(m => t.semanas.r.semanas.find(w => w.inicio === m.dia).dias.flatMap(d => d.sessoes.filter(x => x.e && x.t !== undefined).map(x => ({ dia: d.dia, qual: x.i, t: x.t }))));
  const certas = await mandarTreino(ms, 'feita');
  // O que nao deu sai da lista (a mensagem diz qual foi), para o Desfazer aparecer. So fica tudo se nada mudou.
  if (!certas.length) { refazer('treino'); return; }
  t.novos.clear();
  t.volta = { ms: certas, sessoes: sessoes.filter(x => certas.some(m => m.tipo === 'semana' && x.dia >= m.dia && (diaDaSemana(x.dia) - diaDaSemana(m.dia)) / 864e5 < 7)) };
  refazer('treino');
}

async function desfazerTreino() {
  const t = treino, v = t.volta;
  t.volta = null;
  let certas = await mandarTreino(v.ms.map(m => m.tipo === 'semana' ? { ...m, ...m.antes, antes: { categoria: m.categoria, plano: m.plano } } : { ...m, antes: m.depois, depois: m.antes }), 'desfeita');
  if (v.sessoes.length && certas.some(m => m.tipo === 'semana')) {
    try {
      const r = await pedir('/api/treino?parte=semanas'), agora = new Map(r.semanas.flatMap(w => w.dias.flatMap(d => d.sessoes.filter(x => x.e && x.t !== undefined).map(x => [d.dia + '|' + x.i, x.t]))));
      const ms = v.sessoes.filter(x => agora.has(x.dia + '|' + x.qual) && agora.get(x.dia + '|' + x.qual) !== x.t).map(x => ({ tipo: 'sessao', dia: x.dia, qual: x.qual, antes: agora.get(x.dia + '|' + x.qual), depois: x.t, nome: diaEMes(diaDaSemana(x.dia)) }));
      if (ms.length) await mandarTreino(ms, 'desfeita');
    } catch (e) { t.ruim = true; t.mensagem = e.message; }
  }
  refazer('treino');
}