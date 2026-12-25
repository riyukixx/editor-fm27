'use strict';
// Modelos de jogador e o ajuste de atributos que cabe no CA: na ficha de um, ou no elenco para varios. Aqui so escolhe e mostra;
// a conta e do app (api/ajustar) e nada e gravado sem a pessoa confirmar.

/** Nome: [posicoes, essenciais, ajudam]. Lista feita a mao, como a das funcoes. */
const MODELOS = {
  'Atacante rápido': [L('Atacante'), L('Finalização, Sem bola, Aceleração, Velocidade, Drible'), L('Primeiro toque, Compostura, Antecipação, Agilidade')],
  'Atacante de área': [L('Atacante'), L('Finalização, Cabeceio, Compostura, Sem bola, Impulsão, Força'), L('Antecipação, Primeiro toque, Bravura, Equilíbrio')],
  'Ponta driblador': [L('Ponta, Meia esquerda, Meia direita'), L('Drible, Técnica, Aceleração, Velocidade, Agilidade'), L('Cruzamento, Primeiro toque, Finalização, Imprevisibilidade, Equilíbrio')],
  'Meia criativo': [L('Meia-atacante, Meio-campo'), L('Passe, Visão de jogo, Técnica, Primeiro toque, Decisões'), L('Compostura, Imprevisibilidade, Sem bola, Chutes de longe')],
  'Meio-campo incansável': [L('Meio-campo, Volante'), L('Resistência, Índice de trabalho, Passe, Desarme, Trabalho em equipe'), L('Decisões, Primeiro toque, Sem bola, Posicionamento, Aceleração')],
  'Volante marcador': [L('Volante, Meio-campo'), L('Desarme, Marcação, Posicionamento, Antecipação, Concentração'), L('Força, Passe, Decisões, Resistência, Agressividade')],
  'Lateral veloz': [L('Lateral, Ala'), L('Velocidade, Aceleração, Resistência, Cruzamento, Desarme'), L('Marcação, Índice de trabalho, Posicionamento, Drible')],
  'Zagueiro forte': [L('Zagueiro'), L('Força, Impulsão, Cabeceio, Marcação, Desarme, Posicionamento'), L('Bravura, Concentração, Antecipação, Compostura')],
  'Zagueiro rápido': [L('Zagueiro'), L('Velocidade, Aceleração, Desarme, Marcação, Posicionamento'), L('Antecipação, Concentração, Força, Cabeceio')],
  'Goleiro seguro': [L('Goleiro'), L('Reflexos, Jogo de mãos, Um contra um, Alcance aéreo, Posicionamento, Agilidade'), L('Comando de área, Concentração, Decisões, Comunicação')]
};
/** Nome: quanto os essenciais e os que ajudam chegam, de 1 a 20. Quem ja passa disso fica como esta. */
const TAMANHOS = [['Bom', 15, 13], ['Muito bom', 17, 14], ['Craque', 19, 16]];
const comSigla = (texto, sigla) => texto + (legit() ? '' : ' (' + sigla + ')');
const TETOS = () => [['pa', comSigla('Até o potencial dele', 'PA')], ['ca', comSigla('Sem mudar a capacidade dele', 'CA')], ['tudo', 'Subir o que precisar']];
const EXPLICA = { pa: 'Se não couber, os atributos fora da escolha descem, no máximo 2 pontos cada um.', ca: 'Para uns subirem, os atributos fora da escolha descem, no máximo 2 pontos cada um.', tudo: 'A capacidade e o potencial sobem junto. Nenhum atributo desce.' };

const campoDoNome = n => { for (const [c, x] of [...T().campos.flatMap(g => g.itens), ...T().goleiro]) if (x === n) return c; };
const ehGol = v => v.PosGK >= 15;
/** Os atributos do modelo com o valor de memoria a que chegam. Null se ele nao serve para este jogador. */
function alvosDoModelo(o, v) {
  if (o.alvos) return o.gol !== ehGol(v) ? null : Object.fromEntries(Object.entries(o.alvos).filter(([c]) => c in v).map(([c, n]) => [c, exibido(v[c]) >= n ? v[c] : n * 5]));
  const [posicoes, essenciais, ajudam] = MODELOS[o.modelo], [, forte, medio] = TAMANHOS[o.nivel];
  if ((posicoes[0] === 'Goleiro') !== ehGol(v)) return null;
  const r = {};
  for (const [ns, n] of [[essenciais, forte], [ajudam, medio]]) for (const c of ns.map(campoDoNome)) if (c in v) r[c] = Math.max(v[c], n * 5);
  return r;
}

/** O que muda em um jogador; ou uma frase com o motivo de nao dar. v: os valores dele, com o que ja foi mudado na tela. */
async function calcularAjuste(o, v, infos) {
  const alvos = o.modelo ? alvosDoModelo(o, v) : { [o.campo]: Math.max(1, Math.min(100, o.mais ? v[o.campo] + o.mais * 5 : o.para * 5)) };
  if (!alvos) return ehGol(v) ? 'é goleiro' : 'não é goleiro';
  if (!o.modelo && !(o.campo in v)) return 'sem este atributo';
  if (!infos.desvio) return 'sem a conta do CA para ele';
  const r = await pedir('/api/ajustar', { valores: v, alvos, desvio: infos.desvio, modo: o.teto });
  return Object.keys(r.novos).length ? r : r.coube ? 'já está assim' : 'não há espaço neste limite: a capacidade dele já está toda usada';
}

const POR_VALOR = [['+1', 1, 0], ['+2', 2, 0], ['+3', 3, 0], ['+5', 5, 0], ['−1', -1, 0], ['−2', -2, 0], ...[10, 12, 14, 15, 16, 17, 18, 19, 20].map(n => ['Pôr em ' + n, 0, n])];
const ultimoAjuste = { modelo: '', nivel: 1, teto: 'pa', campo: 'Pace', valor: 0 };

/** Pergunta o modelo (ou o atributo), o tamanho e o limite. v: os valores de um so jogador, para comecar pelos modelos da posicao dele. Resolve null se desistir. */
async function pedirAjuste(comModelo, titulo, v) {
  while (true) {
    const r = await janelaDoAjuste(comModelo, titulo, v);
    if (typeof r !== 'function') return r;
    const nome = await r(); // criou, mudou ou apagou um modelo: volta para a escolha
    if (nome) ultimoAjuste.modelo = MEU + nome;
  }
}

function janelaDoAjuste(comModelo, titulo, v) {
  const u = ultimoAjuste, meus = prefs.modelos.filter(m => !v || m.gol === ehGol(v)), meu = () => meus.find(m => MEU + m.nome === u.modelo), nomesDele = v ? T().posicoes.filter(([c]) => v[c] >= 15).map(p => p[1]) : [];
  const combina = m => MODELOS[m][0].some(p => nomesDele.some(d => d === p || d.startsWith(p + ' '))) || (v && ehGol(v) && MODELOS[m][0][0] === 'Goleiro');
  const servem = Object.keys(MODELOS).filter(m => !v || (MODELOS[m][0][0] === 'Goleiro') === ehGol(v)), daPosicaoDele = servem.filter(combina);
  if (!meu() && (!servem.includes(u.modelo) || (daPosicaoDele.length && !daPosicaoDele.includes(u.modelo)))) u.modelo = daPosicaoDele[0] || servem[0];
  const escolha = (rotulo, itens, atual, muda) => { const e = el('select', { 'aria-label': rotulo, muda: () => muda(e.value) }, itens.map(([x, n]) => el('option', { value: x, selected: String(x) === String(atual) }, n))); return el('div', { class: 'dado' }, el('span', {}, rotulo), e); };
  const escolherModelo = () => {
    const op = (x, n) => el('option', { value: x, selected: x === u.modelo }, n), e = el('select', { 'aria-label': 'Modelo', muda: () => { u.modelo = e.value; contarDeNovo(); } }, meus.length ? el('optgroup', { label: 'Seus modelos' }, meus.map(m => op(MEU + m.nome, m.nome))) : null, el('optgroup', { label: 'Prontos' }, servem.map(m => op(m, m))));
    return el('div', { class: 'dado' }, el('span', {}, 'Modelo'), e);
  };
  let contarDeNovo;
  return janela(fechar => {
    const diz = aviso(''), nivel = comModelo ? escolha('Nível', TAMANHOS.map((n, i) => [i, n[0] + ', principais em ' + n[1]]), u.nivel, x => { u.nivel = Number(x); }) : null, dosMeus = el('div', { class: 'chips' });
    const contar = () => {
      const m = comModelo && meu();
      diz.textContent = tr((m ? 'Leva até: ' + Object.entries(m.alvos).map(([c, n]) => nomeDoCampo(c) + ' ' + n).join(', ') + '. ' : comModelo ? 'Sobe: ' + [...MODELOS[u.modelo][1], ...MODELOS[u.modelo][2]].join(', ') + '. ' : '') + EXPLICA[u.teto]);
      if (!comModelo) return;
      nivel.hidden = !!m;
      encher(dosMeus, [chip('Criar um modelo...', () => fechar(() => editarModelo(null, v)), { class: 'chip menor' }), m ? [chip('Editar este', () => fechar(() => editarModelo(m, v)), { class: 'chip menor' }), chip('Apagar este', () => fechar(() => apagarModelo(m)), { class: 'chip menor' })] : null]);
    };
    contarDeNovo = contar;
    contar();
    return [el('h2', {}, titulo),
      comModelo ? [escolherModelo(), nivel, dosMeus]
        : [escolha('Atributo', [...T().campos.flatMap(g => g.itens), ...T().goleiro.slice(0, T().primeiroDoEstilo)], u.campo, x => { u.campo = x; }), escolha('Quanto', POR_VALOR.map((p, i) => [i, p[0]]), u.valor, x => { u.valor = Number(x); })],
      escolha('Limite', TETOS(), u.teto, x => { u.teto = x; contar(); }), diz,
      el('div', { class: 'fim' }, chip('Cancelar', () => fechar(null)), chip('Ver o que muda', () => fechar(comModelo ? meu() ? { modelo: meu().nome, alvos: meu().alvos, gol: meu().gol, teto: u.teto } : { modelo: u.modelo, nivel: u.nivel, teto: u.teto } : { campo: u.campo, mais: POR_VALOR[u.valor][1], para: POR_VALOR[u.valor][2], teto: u.teto }), { class: 'chip grava' }))];
  });
}

// ---------- os modelos da pessoa ----------

/** O que vem antes do nome na lista: um modelo dela pode ter o nome de um dos prontos. */
const MEU = 'meu:';
/** Copiando de um jogador, os atributos abaixo disto ficam de fora: nao sao o que faz dele o que e. */
const MINIMO_DO_MODELO = 11, MAXIMO_DE_ALVOS = 36;
const doModelo = gol => [...T().campos.map(g => [g.titulo, g.itens]), gol ? ['Goleiro', T().goleiro.slice(0, T().primeiroDoEstilo)] : null].filter(Boolean);
/** Os atributos de quem vai virar modelo: { campo: 1 a 20 }. */
const alvosDe = v => Object.fromEntries(doModelo(ehGol(v)).flatMap(g => g[1]).filter(([c]) => c in v && exibido(v[c]) >= MINIMO_DO_MODELO).map(([c]) => [c, exibido(v[c])]));

async function apagarModelo(m) {
  if (await perguntar('Apagar o modelo ' + m.nome + '? Quem já recebeu ele fica como está.', 'Apagar', 'Cancelar')) await guardarPrefs({ modelos: prefs.modelos.filter(x => x !== m) });
}

/** Cria um modelo, ou muda o m. v: o jogador da ficha, para copiar dele; copiar: ja comeca com os atributos dele. Resolve o nome, ou null se desistir. */
async function editarModelo(m, v, copiar) {
  let gol = m ? m.gol : v ? ehGol(v) : false, alvos = m ? { ...m.alvos } : copiar ? alvosDe(v) : {}, nome = m ? m.nome : copiar ? 'Igual ao ' + copiar : '';
  const pronto = await janela(fechar => {
    const lista = el('div', { class: 'alvos' }), erro = aviso(''), campo = el('input', { class: 'cx', type: 'text', maxlength: 40, placeholder: 'Nome do modelo', 'aria-label': 'Nome do modelo', autocomplete: 'off', spellcheck: 'false' });
    campo.value = nome;
    campo.addEventListener('input', () => { nome = campo.value; });
    const base = el('select', { 'aria-label': 'Começar de', muda: () => {
      const [q, i] = base.value.split('|');
      if (q === 'dele') alvos = alvosDe(v);
      else if (q) { const [, e, a] = MODELOS[q], [, forte, medio] = TAMANHOS[i]; alvos = Object.fromEntries([...e.map(n => [campoDoNome(n), forte]), ...a.map(n => [campoDoNome(n), medio])].filter(x => x[0])); }
      else alvos = {};
      montar();
    } });
    const montarBase = () => encher(base, [el('option', { value: '' }, m || copiar ? 'Como está' : 'Nada'), v && ehGol(v) === gol ? el('option', { value: 'dele' }, 'Os atributos deste jogador') : null, ...Object.keys(MODELOS).filter(q => (MODELOS[q][0][0] === 'Goleiro') === gol).flatMap(q => TAMANHOS.map((t, i) => el('option', { value: q + '|' + i }, q + ', ' + t[0].toLowerCase())))]);
    const para = el('select', { 'aria-label': 'Para', disabled: !!v || !!m, muda: () => { gol = para.value === '1'; alvos = {}; montarBase(); montar(); } }, el('option', { value: '0', selected: !gol }, 'Jogador de linha'), el('option', { value: '1', selected: gol }, 'Goleiro'));
    const montar = () => {
      const grupos = doModelo(gol), tem = Object.keys(alvos), mais = el('select', { 'aria-label': 'Acrescentar atributo', muda: () => { alvos[mais.value] = 15; montar(); } }, el('option', { value: '', selected: true }, 'Acrescentar atributo'), grupos.map(([g, itens]) => el('optgroup', { label: g }, itens.filter(([c]) => !(c in alvos)).map(([c, n]) => el('option', { value: c }, n)))));
      encher(lista, [grupos.flatMap(g => g[1]).filter(([c]) => c in alvos).map(([c, n]) => {
        const e = el('input', { class: 'cx', type: 'number', min: 1, max: 20, 'aria-label': n, muda: () => { e.value = alvos[c] = Math.max(1, Math.min(20, Math.round(Number(e.value)) || 1)); } });
        e.value = alvos[c];
        return el('div', { class: 'faixa' }, el('span', {}, n), e, el('button', { class: 'xis', 'aria-label': 'Tirar ' + n, clique: () => { delete alvos[c]; montar(); } }, '×'));
      }), tem.length < MAXIMO_DE_ALVOS ? mais : null]);
    };
    montarBase(); montar();
    const salvar = () => {
      nome = nome.trim();
      const outro = prefs.modelos.find(x => x !== m && limpo(x.nome) === limpo(nome));
      erro.textContent = tr(!nome ? 'Dê um nome ao modelo.' : outro ? 'Já existe um modelo com esse nome.' : !Object.keys(alvos).length ? 'Escolha pelo menos um atributo.' : '');
      if (!erro.textContent) fechar(true);
    };
    return [el('h2', {}, m ? 'Editar o modelo' : 'Criar um modelo'), campo, el('div', { class: 'dado' }, el('span', {}, 'Para'), para), el('div', { class: 'dado' }, el('span', {}, 'Começar de'), base), lista,
      aviso('O número é até onde o atributo sobe, de 1 a 20. Quem já passa dele fica como está.'), erro, el('div', { class: 'fim' }, chip('Cancelar', () => fechar(false)), chip('Salvar modelo', salvar, { class: 'chip grava' }))];
  });
  if (!pronto) return null;
  const novo = { nome, gol, alvos }, i = prefs.modelos.indexOf(m);
  return await guardarPrefs({ modelos: i < 0 ? [...prefs.modelos, novo] : prefs.modelos.with(i, novo) }) ? nome : null;
}

/** Na ficha: guarda os atributos dele como modelo, para usar em outro. */
async function virarModelo() {
  const f = F, nome = await editarModelo(null, { ...f.valores, ...f.novos }, f.infos.nome);
  if (!nome) return;
  ultimoAjuste.modelo = MEU + nome;
  if (F === f) { f.mensagem = 'Modelo ' + nome + ' guardado. Abra outro jogador e clique em Usar um modelo.'; f.erroAoGravar = false; mudou(); }
}

/** O que sobe e o que desce, como se le na tela: { sobe: [texto], desce: [texto], ca: texto }. */
function resumoDoAjuste(v, novos) {
  const r = { sobe: [], desce: [], ca: '' };
  for (const [c, n] of Object.entries(novos)) {
    if (c === 'CA' || c === 'PA') { if (!legit()) r.ca += (r.ca ? ', ' : '') + c + ' ' + v[c] + ' → ' + n; continue; }
    if (exibido(n) !== exibido(v[c])) (n > v[c] ? r.sobe : r.desce).push(nomeDoCampo(c) + ' ' + exibido(v[c]) + ' → ' + exibido(n));
  }
  return r;
}

/** Na ficha: escolhe, faz a conta e poe os numeros na tela. So grava quando a pessoa clicar em Gravar. */
async function modeloNaFicha() {
  const f = F, v = { ...f.valores, ...f.novos }, o = await pedirAjuste(true, 'Usar um modelo em ' + f.infos.nome, v);
  if (!o || F !== f) return;
  let r;
  try { r = await calcularAjuste(o, v, f.infos); } catch (e) { r = e.message.replace(/\.$/, ''); }
  if (F !== f || f.gravando) return;
  if (typeof r === 'string') { f.mensagem = r[0].toUpperCase() + r.slice(1) + '.'; f.erroAoGravar = r !== 'já está assim'; mudou(); return; }
  mexer(() => { for (const [c, n] of Object.entries(r.novos)) guardar(c, n); });
  const x = resumoDoAjuste(v, r.novos);
  f.mensagem = o.modelo + ': ' + [s(x.sobe.length, 'atributo sobe', 'atributos sobem'), x.desce.length ? s(x.desce.length, 'desce', 'descem') : '', x.ca].filter(Boolean).join(', ') + '.' + (r.coube ? '' : ' O modelo inteiro não coube no limite.') + ' Confira e clique em Gravar mudanças.';
  mudou();
}
