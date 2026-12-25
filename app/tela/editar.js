'use strict';
// O motor da edicao: clica num valor, muda na barra de baixo e grava. Nada muda no jogo ate "Gravar"; quem confere e grava e o mod.
// F e a ficha na tela: os valores lidos (F.valores), o que a pessoa mudou (F.novos), as partes bloqueadas (F.bloqueios) e o campo escolhido (F.sel).
// As fichas com mudancas ficam guardadas em "fichas": da para ir a outra tela e voltar sem perder nada.
let F = null;
const fichas = new Map();

const pronta = () => F !== null && !!F.valores;
const mexida = f => !!f && !!f.valores && Object.keys(f.novos).length > 0;
const fichaDe = (tipo, id) => fichas.get(tipo + ':' + id);
const porGravar = tipo => [...fichas.values()].filter(f => mexida(f) && (!tipo || f.tipo === tipo));
const tem = c => c in F.valores;
/** No modo legit, os atributos que o jogo nao mostra com exatidao vem em F.vistos, como texto, e nao se editam. */
const visto = c => (F.vistos || {})[c];
const escondido = () => Object.keys(F.vistos || {}).length > 0;
const valor = c => c in F.novos ? F.novos[c] : F.valores[c];
const trava = parte => F.bloqueios.geral || F.bloqueios[parte];
function guardar(c, v) { if (v === F.valores[c]) delete F.novos[c]; else F.novos[c] = v; }
/** Os atributos vao de 1 a 100 na memoria e de 1 a 20 na tela. */
const exibido = v => Math.max(1, Math.floor((v + 2) / 5));

/** Alguma coisa mudou: cada pedaco da tela se atualiza, sem perder o lugar. */
function mudou() {
  if (!F) return;
  for (const v of F.vistas || []) v();
  desenharBarra();
  desenharAbas();
  desenharLista();
  marcar();
}

/** A pessoa mexeu: a mensagem da ultima gravacao nao vale mais. */
function mexer(faz) { faz(); F.mensagem = ''; F.erroAoGravar = false; mudou(); }

/** Poe a ficha na tela. Quem tem mudanca por gravar volta como estava; os outros sao lidos de novo. */
function abrirFicha(tipo, id, uid, redesenhar) {
  const chave = tipo + ':' + id, antes = fichas.get(chave);
  if (antes && (antes.gravando || mexida(antes))) { F = antes; return; }
  for (const [k, f] of fichas) if (!f.gravando && !mexida(f)) fichas.delete(k);
  const f = F = { tipo, id, uid, redesenhar, vistas: [], campos: {}, sel: antes ? antes.sel : null };
  fichas.set(chave, f);
  pedir('/api/editar?tipo=' + tipo + '&id=' + id + '&uid=' + uid).then(r => receber(f, r), e => { f.erro = e.message; }).then(() => { if (F === f) redesenhar(); });
}

function receber(f, r) {
  Object.assign(f, r, { id: f.id, novos: {}, erro: null });
  if (f.tipo === 'jogador') espelhar(f);
}

/** O que mostrar no lugar da ficha enquanto ela nao abre. */
const semFicha = () => F && F.erro ? vazio('Não deu para abrir', F.erro, el('div', { class: 'chips toda', estilo: { justifyContent: 'center', marginTop: '14px' } }, chip('Tentar de novo', () => { const f = F; abrirFicha(f.tipo, f.id, f.uid, f.redesenhar); f.redesenhar(); }))) : [el('p', { role: 'status' }, 'Conferindo com o jogo...')];

/** A linha dele no elenco acompanha a ficha, sem precisar ler tudo de novo. */
function espelhar(f) {
  const l = doMeuClube(f.id), v = f.valores;
  if (!l) return;
  for (const [de, para] of [['Situacao', 'situacao'], ['Preco', 'preco'], ['CA', 'ca'], ['PA', 'pa'], ['Moral', 'moral'], ['Salario', 'salario'], ['FimAno', 'fimAno'], ['FimDia', 'fimDia']]) if (de in v) l[para] = v[de];
  if (Number(f.infos.idade)) l.idade = Number(f.infos.idade);
  if (l.atributos) l.atributos = dados.buscaveis.map((c, i) => c in v ? v[c] : l.atributos[i]);
  T().siglas.forEach((x, i) => { if (x[2] in v) l.familiar[i] = v[x[2]]; });
}

// ---------- gravar ----------

const listar = (f, alvo) => Object.entries(alvo).filter(([c, v]) => v !== f.valores[c]).map(([campo, para]) => ({ campo, de: f.valores[campo], para }));
const gravar = (f, alvo) => mandar(f, '/api/gravar', { tipo: f.tipo, id: f.id, uid: f.uid, mudancas: listar(f, alvo) });

async function mandar(f, caminho, pedido) {
  if (f.gravando) return;
  f.gravando = true;
  f.mensagem = '';
  mudou();
  let r;
  try { r = await pedir(caminho, pedido); }
  catch (e) { f.gravando = false; f.mensagem = e.message; f.erroAoGravar = true; mudou(); return; }
  f.gravando = false;
  if (r.semCopia) {
    mudou();
    if (await semCopia(r.semCopia)) await mandar(f, caminho, { ...pedido, semCopia: true });
    return;
  }
  f.erroAoGravar = false;
  f.mensagem = r.gravado;
  if (r.ficha) receber(f, r.ficha);
  else try { receber(f, await pedir('/api/editar?tipo=' + f.tipo + '&id=' + f.id + '&uid=' + f.uid)); } catch (e) { f.valores = null; f.erro = e.message; }
  resumoDoClube = null;
  if (F === f) f.redesenhar(); else mudou();
}

const semCopia = motivo => perguntar('Não consegui guardar uma cópia do save: ' + motivo + '. Gravar sem cópia?', 'Gravar sem cópia', 'Não gravar');

// ---------- campos ----------

const chamar = (x, com) => typeof x === 'function' ? x(com) : x;

/** Registra um campo da ficha que se edita na barra de baixo. o: nome, ler, por, min, max, campos, parte; e, se nao for de 1 a 20,
    passos (os botoes), texto (como se le o valor), atalhos [[nome, faz]]. preso: o motivo de nao poder mexer. mudou: se mudou, para
    quem divide o campo da memoria com outro. data: o valor e um dia, escrito como 2027-06-13. */
function definir(id, o) { F.campos[id] = o; return id; }

/** Um campo de 1 a 20: cem=true se na memoria ele vai ate 100. Voltar ao numero de antes devolve o valor exato. */
function nota(c, nome, parte, cem) {
  const menor = T().menorMelhor.includes(c);
  return definir(c, { nome: nome.replace(' (menor é melhor)', ''), menor, ler: () => cem ? exibido(valor(c)) : valor(c), por: v => guardar(c, !cem ? v : v === exibido(F.valores[c]) ? F.valores[c] : v * 5),
    antes: () => cem ? exibido(F.valores[c]) : F.valores[c], min: 1, max: 20, campos: [c], parte });
}

const alterado = o => o.mudou ? o.mudou() : o.campos.some(c => c in F.novos);
const comoTexto = (o, v) => o.texto ? o.texto(v) : String(v);

function selecionar(id) { F.sel = id; F.mensagem = F.erroAoGravar ? F.mensagem : ''; mudou(); }

/** Um botao que escolhe o campo. pinta(no, campo) roda sempre que algo muda. */
function escolhe(id, classe, montar, pinta) {
  const o = F.campos[id], b = el('button', { class: classe, clique: () => selecionar(id) }, montar);
  F.vistas.push(() => { b.classList.toggle('sel', F.sel === id); b.setAttribute('aria-pressed', F.sel === id); pinta(b, o); });
  return b;
}

/** A cor do valor: verde de 15 para cima, branco de 10 a 14, cinza abaixo; ao contrario onde menor e melhor. */
function corDaNota(o) {
  if (alterado(o)) return 'mudou';
  const v = o.menor ? 21 - o.ler() : o.ler();
  return o.neutro ? 'medio' : v >= 15 ? 'alto' : v >= 10 ? 'medio' : 'baixo';
}

/** Nome de um lado, valor do outro. marca: um no antes do nome. */
function linha(id, marca) {
  const o = F.campos[id], b = el('b', {});
  if (visto(id)) return el('div', { class: 'linha visto', title: visto(id) === '-' ? 'O jogo ainda não mostra' : 'O jogo mostra só uma faixa' }, el('span', {}, marca, o.nome), el('b', { class: 'baixo' }, visto(id)));
  return escolhe(id, 'linha', [el('span', {}, marca, o.nome), b], () => {
    b.textContent = tr(comoTexto(o, o.ler()));
    b.className = o.texto ? (alterado(o) ? 'mudou' : o.classe ? o.classe() : '') : corDaNota(o);
  });
}

function cartao(id) {
  const o = F.campos[id], b = el('b', {});
  return escolhe(id, 'din', [el('span', {}, o.nome), b], () => { b.textContent = tr(comoTexto(o, o.ler())); b.className = alterado(o) ? 'mudou' : ''; });
}

const motivo = parte => { const m = F.bloqueios[parte]; return m && m !== F.bloqueios.geral ? el('p', { class: 'nota ruim' }, m) : null; };
const avisoGeral = () => F.bloqueios.geral ? el('p', { class: 'faixa-aviso toda', role: 'alert' }, F.bloqueios.geral) : null;
/** Se o campo escolhido nao esta nesta tela, escolhe o primeiro dela. */
const escolherPrimeiro = todos => { const ids = todos.filter(c => !visto(c)); if (!ids.includes(F.sel)) F.sel = ids[0] || null; };

/** Dinheiro: na memoria em libras (o que e por semana aparece por mes); na tela, na moeda do FM. */
function grana(c, nome, parte, porMes, limites, passos) {
  const fator = dados.cambio * (porMes ? SEMANAS : 1), naMoeda = v => Math.round(v * fator), [piso, teto] = [Math.min(limites[0], F.valores[c]), Math.max(limites[1], F.valores[c])];
  return definir(c, { nome, ler: () => naMoeda(valor(c)), por: v => guardar(c, v === naMoeda(F.valores[c]) ? F.valores[c] : Math.max(piso, Math.min(teto, Math.round(v / fator)))),
    antes: () => naMoeda(F.valores[c]), min: naMoeda(piso), max: naMoeda(teto), campos: [c], parte, passos, texto: v => dinheiro(v / dados.cambio) });
}

/** Uma medida guardada em outra escala (condicao de 0 a 10.000, campo em decimetros). */
function medida(c, nome, parte, fator, limites, passos, texto, mais) {
  const naEscala = v => Math.floor(v / fator + 1e-9), de = Math.min(limites[0], F.valores[c]), ate = Math.max(limites[1], F.valores[c]);
  return definir(c, { nome, ler: () => naEscala(valor(c)), por: v => guardar(c, v === naEscala(F.valores[c]) ? F.valores[c] : Math.max(de, Math.min(ate, v * fator))), antes: () => naEscala(F.valores[c]),
    min: naEscala(de), max: naEscala(ate), campos: [c], parte, passos, texto, ...mais });
}

// ---------- CA, PA e o CA recomendado ----------

function mudarHabilidade(c, v) {
  if (c === 'PA') v = Math.max(v, valor('CA'));
  else if (v > valor('PA')) guardar('PA', v);
  guardar(c, v);
}

function habilidades() {
  if (!tem('CA') || !tem('PA')) return [];
  if (legit()) return [recomendado()];
  const caixa = (c, nome, curto) => {
    definir(c, { nome, ler: () => valor(c), por: v => mudarHabilidade(c, v), antes: () => F.valores[c], min: () => c === 'PA' ? valor('CA') : 1, max: 200, campos: [c], parte: 'geral', passos: [1, 5, 10], texto: v => String(v) });
    const b = el('b', {});
    return escolhe(c, 'hab', [b, el('span', {}, curto)], (no, o) => { b.textContent = tr(o.ler()); b.className = alterado(o) ? 'mudou' : ''; });
  };
  return [caixa('CA', 'CA, capacidade atual', 'CA atual'), recomendado(), caixa('PA', 'PA, capacidade potencial', 'PA potencial')];
}

/** Os que ficam no topo da ficha, e nao numa parte dela. */
const doTopo = () => legit() ? [] : ['CA', 'PA'].filter(tem);

/** Quanto CA os atributos pedem. Abaixo disso o jogo baixa todos eles em alguma das semanas seguintes. No modo legit, sem os numeros. */
function recomendado() {
  if ((F.tipo === 'jogador' && !F.infos.desvio) || escondido()) return null;
  const f = F, n = el('b', {}, '-'), discreto = legit();
  let ultima = '', novo = 0;
  const caixa = el('button', { class: 'hab rec', disabled: true, clique: () => mexer(() => { mudarHabilidade('CA', novo); if (!discreto) f.sel = 'CA'; }) }, n, el('span', {}, discreto ? 'Atributos' : 'CA recomendado'));
  f.vistas.push(() => {
    const antes = { ...f.valores, ...f.originais }, agora = { ...f.valores, ...f.novos }, chave = JSON.stringify(agora);
    if (chave === ultima) return;
    ultima = chave;
    // A ultima conta fica na ficha: trocar de parte da ficha nao pergunta de novo.
    if (f.pedido && f.pedido.chave === chave) { pintar(f.pedido.pede, agora, antes); return; }
    clearTimeout(f.relogio);
    f.relogio = setTimeout(async () => {
      let pede;
      try { pede = (await pedir('/api/conta', { tipo: f.tipo, valores: agora, antes, desvio: f.infos.desvio || '0' })).pede; } catch (e) { return; }
      if (chave !== ultima) return;
      f.pedido = { chave, pede };
      pintar(pede, agora, antes);
    }, 120);
  });
  function pintar(pede, agora, antes) {
    const ca = agora.CA, falta = f.tipo === 'jogador' ? pede - ca >= 2 : pede > antes.CA && pede > ca;
    novo = Math.min(200, pede);
    n.textContent = tr(discreto ? (!falta ? 'Em ordem' : novo <= ca ? 'No limite' : 'Ajustar') : falta ? Math.max(novo, ca) : ca);
    caixa.classList.toggle('falta', falta);
    caixa.disabled = !falta || novo <= ca || !!trava('geral');
    if (discreto) caixa.title = tr(!falta ? 'A capacidade dele combina com os atributos' : novo <= ca ? 'Passou do máximo: o jogo deve baixar os atributos' : 'Clique para a capacidade dele acompanhar os atributos. Sem isso, o jogo deve baixar todos eles');
    else caixa.title = tr(!falta ? 'O CA combina com os atributos' : novo <= ca ? 'Passou do máximo de 200: o jogo deve baixar os atributos' : 'Clique para usar. Sem subir o CA, o jogo deve baixar os atributos');
  }
  return caixa;
}

// ---------- a barra de baixo ----------

function desenharBarra() {
  if (!pronta() || !naTelaDaFicha()) return;
  const o = F.campos[F.sel], foco = document.activeElement ? document.activeElement.dataset.f : null;
  $('edicao').hidden = !o;
  if (o) encher($('edicao'), controles(o));
  $('rodape').hidden = false;
  encher($('rodape'), rodape());
  if (foco && !document.activeElement.dataset.f) { const e = [...document.querySelectorAll('#edicao [data-f], #rodape [data-f]')].find(x => x.dataset.f === foco); if (e) e.focus({ preventScroll: true }); }
}

/** A barra e da ficha: as telas que so leem nao mostram. */
const naTelaDaFicha = () => ['jogadores', 'clube'].includes(tela);

function controles(o) {
  const v = o.ler(), antes = o.antes(), mexeu = alterado(o), motivoDoCampo = F.gravando ? 'Gravando...' : trava(o.parte) || chamar(o.preso) || '';
  const detalhe = (mexeu && o.novo ? 'Novo: ' + comoTexto(o, v) : mexeu ? 'De ' + comoTexto(o, antes) + ' para ' + comoTexto(o, v) : 'Atual: ' + comoTexto(o, v)) + (o.menor ? ', menor é melhor' : '');
  const nome = el('div', { class: 'nome' }, el('b', {}, o.nome), el('span', {}, detalhe));
  if (motivoDoCampo) return [nome, suave(motivoDoCampo)];
  const min = chamar(o.min), max = chamar(o.max), por = x => mexer(() => o.por(Math.max(min, Math.min(max, x))));
  if (o.opcoes) {
    const lista = el('select', { 'aria-label': o.nome, 'data-f': 'valor', muda: () => por(Number(lista.value)) }, o.opcoes.map(([x, n]) => el('option', { value: x, selected: x === v }, n)));
    return [nome, lista];
  }
  if (o.data) {
    const campo = el('input', { class: 'cx dia', type: 'date', min, max, 'aria-label': o.nome, 'data-f': 'valor', muda: () => { const x = campo.value; if (x) mexer(() => o.por(x < min ? min : x > max ? max : x)); else mudou(); } });
    campo.value = v;
    return [nome, el('div', { class: 'passos' }, campo, suave('De ' + comoTexto(o, min) + ' a ' + comoTexto(o, max) + '. ' + (chamar(o.nota) || '')))];
  }
  if (!o.passos) return [nome, el('div', { class: 'regua', role: 'group', 'aria-label': o.nome }, Array.from({ length: 20 }, (_, i) => i + 1).map(n =>
    el('button', { class: n === v ? 'on' : '', 'data-f': 'r' + n, 'aria-pressed': n === v, 'aria-label': o.nome + ' em ' + n, disabled: n < min || n > max, clique: () => por(n) }, n))),
    (o.atalhos || []).map(atalho)];
  const campo = el('input', { class: 'cx', type: 'number', 'aria-label': o.nome, 'data-f': 'valor', muda: () => { const x = Math.round(Number(campo.value)); if (campo.value !== '' && Number.isFinite(x)) por(x); else mudou(); } });
  campo.value = v;
  const passo = d => el('button', { class: 'passo', 'data-f': 'p' + d, disabled: d < 0 ? v <= min : v >= max, clique: () => por(v + d) }, (d < 0 ? '−' : '+') + curto(Math.abs(d)) + (o.unidade || ''));
  return [nome, el('div', { class: 'passos' }, o.passos.length ? [campo, [...o.passos].reverse().map(d => passo(-d)), o.passos.map(passo)] : null, (o.atalhos || []).map(atalho), o.nota ? suave(chamar(o.nota)) : null)];
}

const atalho = ([nome, faz]) => el('button', { class: 'passo', 'data-f': 'a' + nome, clique: () => mexer(faz) }, nome);
const curto = n => n >= 1e6 ? numero(n / 1e6) + ' mi' : n >= 1e4 ? numero(n / 1e3) + ' mil' : numero(n);

function rodape() {
  const f = F, nomes = [...new Set(Object.keys(f.novos).map(nomeDoCampo))], n = nomes.length;
  const texto = f.gravando ? 'Conferindo, copiando o save se for preciso e gravando...' : f.mensagem ? f.mensagem : n ? s(n, 'mudança não gravada', 'mudanças não gravadas') + ': ' + nomes.slice(0, 4).join(', ') + (n > 4 ? ' e mais ' + (n - 4) : '') : 'Nenhuma mudança. O jogo só muda quando você clicar em Gravar.';
  return [el('p', { role: 'status', class: f.gravando ? 'suave' : f.mensagem ? (f.erroAoGravar ? 'ruim' : 'alto') : n ? 'mudou' : 'suave' }, texto),
    !n && Object.keys(f.originais).length ? chip('Voltar aos originais', async () => { if (await perguntar('Voltar aos valores de antes das suas edições?', 'Voltar', 'Cancelar')) gravar(f, { ...f.originais }); }, { disabled: !!f.gravando }) : null,
    n ? chip('Descartar', () => mexer(() => { f.novos = {}; }), { 'data-f': 'descartar', disabled: !!f.gravando }) : null,
    n ? chip(f.gravando ? 'Gravando...' : 'Gravar mudanças', () => gravar(f, { ...f.novos }), { class: 'chip grava', 'data-f': 'gravar', disabled: !!f.gravando }) : null];
}

// ---------- o nome e o valor de cada campo da memoria, para as mensagens e o historico ----------

let nomes = null;

function nomeDoCampo(c) {
  if (!nomes || nomes.de !== dados) {
    const t = T(), r = { CA: 'CA', PA: 'PA', Altura: 'Altura', Condicao: 'Condição física', Ritmo: 'Ritmo de jogo', Cansaco: 'Cansaço', Moral: 'Moral', NascAno: 'Idade', NascDia: 'Idade', Salario: 'Salário', FimAno: 'Contrato até', FimDia: 'Contrato até',
      Capacidade: 'Capacidade', Sentados: 'Capacidade', Limite: 'Capacidade', Expansao: 'Capacidade', Gramado: 'Gramado', Comprimento: 'Comprimento do campo', Largura: 'Largura do campo', Reputacao: 'Reputação', Alvo: 'Reputação', Clube: 'Clube',
      Lealdade: 'Prêmio de lealdade', Camisa: 'Camisa', Tempo: 'Tempo de jogo', Futuro0: 'Tempo de jogo futuro', Futuro1: 'Tempo de jogo futuro', Futuro2: 'Tempo de jogo futuro', Futuro3: 'Tempo de jogo futuro', Felicidade: 'Felicidade', Satisfacao: 'Satisfação com o tempo de jogo',
      Situacao: 'Situação no mercado', Lista: 'Situação no mercado', MotivoLista: 'Situação no mercado', MotivoEmprestimo: 'Situação no mercado', Preco: 'Preço pedido', DataInicio: 'Começo do contrato' };
    const cem = new Set();
    for (const g of t.comissao) for (const [k, n, ate100] of g.itens) { r[k] = n; if (ate100) cem.add('comissao' + k); }
    for (const [k, n] of [...t.campos.flatMap(g => g.itens), ...t.goleiro, ...t.pes, ...t.ocultos, ...t.nomesDoDinheiro, ...t.instalacoes]) r[k] = n.replace(' (menor é melhor)', '');
    for (const [k, n] of t.posicoes) r[k] = 'Posição ' + n.toLowerCase();
    for (const [k] of [...t.campos.flatMap(g => g.itens), ...t.goleiro, ...t.pes, ...t.ocultos.slice(0, t.primeiroDaPersonalidade)]) cem.add('jogador' + k);
    nomes = { de: dados, r, cem };
  }
  if (legit() && (c === 'CA' || c === 'PA')) return c === 'CA' ? 'Capacidade' : 'Potencial';
  return nomes.r[c] || (c.startsWith('Lesao') ? 'Lesão' : c.startsWith('Item') || c === 'Itens' ? 'Bônus e cláusulas' : c.startsWith('Carac') ? 'Características' : c.startsWith('Premio') ? 'Prêmio por título' : c);
}

/** O valor da memoria como se le na tela. */
function valorDoCampo(tipo, c, v) {
  nomeDoCampo(c);
  if (nomes.cem.has(tipo + c)) return String(exibido(v));
  if (c === 'Altura') return numero(v / 100, 2) + ' m';
  if (c === 'Condicao' || c === 'Ritmo') return Math.floor(v / 100) + '%';
  if (c === 'Cansaco') return cansaco(v);
  if (c === 'Gramado') return Math.floor(v / 2) + '%';
  if (c === 'Comprimento' || c === 'Largura') return numero(v / 10) + ' m';
  if (c === 'Tempo' || /^Futuro\d$/.test(c)) return nomeDoTempo(v);
  if (c === 'Camisa') return v === SEM_CAMISA ? 'sem número' : String(v);
  if (c === 'Salario' || c === 'Folha' || c === 'Lealdade') return dinheiro(v * SEMANAS) + ' por mês';
  if (c === 'Saldo' || c === 'Verba' || c.startsWith('Premio')) return dinheiro(v);
  if (c === 'Preco') return v < 0 ? 'nenhum' : dinheiro(v);
  if (c === 'DataInicio' || c === 'Lista') return c === 'Lista' && semHora(v) === SEM_DATA ? 'sem data' : escrita(dataDoCodigo(v));
  if (c === 'Situacao') return textoDaVenda(v) + ', ' + textoDoEmprestimo(v).toLowerCase();
  return c === 'NascAno' ? 'nascido em ' + v : c === 'FimAno' ? String(v) : numero(v);
}
const cansaco = v => v < -100 ? 'descansado' : v <= 100 ? 'normal' : 'cansado';
