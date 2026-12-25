'use strict';
// Buscar qualquer jogador do save, com filtros ao lado, achar quem se parece com alguem, e comparar dois.
const semFiltro = () => ({ nome: '', posicoes: 0, natural: false, de: null, ate: null, ca: 0, caMax: 200, pa: 0, paMax: 200, prazo: 0, salario: null, valor: null, mercado: 0, sexo: 0, atributos: [], parecido: null, meus: false, ordem: ordemPadrao(), pagina: 0 });
const PELO_VALOR = 99, PELA_SEMELHANCA = 98, MERCADOS = ['Todos', 'À venda', 'Para empréstimo'];
/** parecido: { uid, nome, funcao, pesos: 'campo:peso,...' }. So entram os que se parecem com ele nesses atributos. */
/** Na busca, 0 e o sexo do seu time. So aparece se o save tem homens e mulheres. */
const SEXOS = [[2, 'Homens'], [3, 'Mulheres'], [1, 'Todos']];
/** A ordem: 0 PA, 1 CA, 2 idade, 3 contrato, 4 salario, 5 a media dos atributos pedidos, de 6 em diante cada um deles, e PELO_VALOR. */
const PELA_MEDIA = 5, ordemPadrao = () => legit() ? 2 : 0;
/** Tira do filtro o que nao vale agora: CA e PA no modo legit, e a ordem por um atributo que saiu. */
function acertar(f) {
  if (legit()) Object.assign(f, { ca: 0, caMax: 200, pa: 0, paMax: 200, valor: null });
  if ((f.ordem === PELO_VALOR && !legit()) || (f.ordem === PELA_SEMELHANCA && f.parecido)) return f;
  if ((legit() && f.ordem < 2) || (f.ordem >= PELA_MEDIA && f.ordem - PELA_MEDIA > f.atributos.length) || (f.ordem === PELA_MEDIA && !f.atributos.length)) f.ordem = legit() && f.atributos.length ? PELA_MEDIA : ordemPadrao();
  return f;
}
let filtro = semFiltro();
const achados = { r: null, erro: '', vez: 0, relogio: 0, de: null, velho: false, sexo: null }; // sexo: o que valeu na ultima busca, ou null se o save so tem um
const PRAZOS = ['Qualquer', 'Até 6 meses', 'Até 1 ano', 'Sem clube'];
const idadeNaBusca = () => T().idadeNaBusca;
/** Os atributos que dao para filtrar, em grupos: [titulo, [[campo, nome]]]. */
const atributosDaBusca = () => [...T().campos.map(g => [g.titulo, g.itens]), ['Goleiro', T().goleiro.slice(0, T().primeiroDoEstilo)]];
const nomeDoAtributo = c => atributosDaBusca().flatMap(g => g[1]).find(x => x[0] === c)[1];

/** No modo legit um atributo pode vir como faixa, [menor, maior]: para a conta vale o meio. */
const meio = v => Array.isArray(v) ? (v[0] + v[1]) / 2 : v;

/** Abre a busca ja filtrada pelas posicoes, dadas pela sigla, com os de maior CA primeiro. No modo legit, com os que tem os atributos que a posicao mais pede. */
function buscarPosicao(siglas) {
  filtro = semFiltro();
  filtro.ordem = 1;
  for (const z of siglas) filtro.posicoes |= 1 << T().siglas.findIndex(x => x[0] === z);
  if (legit() && siglas.length === 1) filtro.atributos = funcoesDaPosicao(T().siglas.findIndex(x => x[0] === siglas[0]))[0].e.slice(0, 4).map(k => ({ campo: dados.buscaveis[k], min: 10 }));
  achados.r = null; achados.de = null;
  ir('buscar');
}

/** Os pesos de cada atributo na comparacao: os essenciais da funcao contam 4, os que ajudam 2 e o resto 1. */
function pesosDe(funcao, gol) {
  const [, e, a] = FUNCOES[funcao] || [0, [], []], itens = [...T().campos.flatMap(g => g.itens), ...(gol ? T().goleiro.slice(0, T().primeiroDoEstilo) : [])];
  return itens.map(([c, n]) => c + ':' + (e.includes(n) ? 4 : a.includes(n) ? 2 : 1)).join(',');
}

/** Da ficha para a busca: quem joga onde ele joga e tem os atributos parecidos, do mais parecido para o menos. */
function buscarParecidos() {
  const f = F, gol = ehGoleiro(), funcao = P.funcao || funcoesDele()[0] || '';
  filtro = semFiltro();
  filtro.parecido = { uid: P.uid, nome: f.infos.nome || P.nome, funcao, pesos: pesosDe(funcao, gol) };
  filtro.ordem = PELA_SEMELHANCA;
  const maior = Math.max(...T().siglas.map(x => f.valores[x[2]] || 0));
  T().siglas.forEach((x, i) => { if ((f.valores[x[2]] || 0) >= Math.min(18, maior)) filtro.posicoes |= 1 << i; });
  achados.r = null; achados.de = null;
  ir('buscar');
}

/** Os filtros em uso: [texto, como tirar]. O nome nao conta. */
function emUso() {
  const f = filtro, [menor, maior] = idadeNaBusca(), r = f.parecido ? [['Parecidos com ' + f.parecido.nome, () => { f.parecido = null; if (f.ordem === PELA_SEMELHANCA) f.ordem = ordemPadrao(); }]] : [], faixa = (nome, a, b, min, max, tirar) => { if (a > min || b < max) r.push([nome + ' ' + (a > min && b < max ? a + ' a ' + b : a > min ? a + ' ou mais' : 'até ' + b), tirar]); };
  T().siglas.forEach((x, i) => { if (f.posicoes >> i & 1) r.push([x[1], () => { f.posicoes ^= 1 << i; }]); });
  if (f.natural && f.posicoes) r.push(['Só naturais', () => { f.natural = false; }]);
  faixa('Idade', f.de, f.ate, menor, maior, () => { f.de = menor; f.ate = maior; });
  faixa('CA', f.ca, f.caMax, 0, 200, () => { f.ca = 0; f.caMax = 200; });
  faixa('PA', f.pa, f.paMax, 0, 200, () => { f.pa = 0; f.paMax = 200; });
  if (f.prazo) r.push([f.prazo === 3 ? 'Sem clube' : 'Contrato: ' + PRAZOS[f.prazo].toLowerCase(), () => { f.prazo = 0; }]);
  if (f.salario !== null) r.push(['Salário até ' + dinheiro(f.salario / dados.cambio) + ' por mês', () => { f.salario = null; }]);
  if (f.valor !== null) r.push(['Valor até ' + dinheiro(f.valor / dados.cambio), () => { f.valor = null; }]);
  if (f.mercado) r.push([MERCADOS[f.mercado], () => { f.mercado = 0; }]);
  if (f.sexo) r.push([f.sexo === 1 ? 'Homens e mulheres' : SEXOS.find(x => x[0] === f.sexo)[1], () => { f.sexo = 0; }]);
  for (const a of f.atributos) r.push([nomeDoAtributo(a.campo) + ' ' + a.min + ' ou mais', () => { f.atributos = f.atributos.filter(x => x !== a); }]);
  return r;
}

/** O filtro como o servidor entende: o salario em libras por semana, e o valor em libras. */
const paraPedir = f => new URLSearchParams({ ...f, natural: f.natural ? 1 : 0, meus: f.meus ? 1 : 0, parecido: f.parecido ? f.parecido.uid : 0, pesos: f.parecido ? f.parecido.pesos : '', atributos: f.atributos.map(a => a.campo + ':' + a.min).join(','), valor: f.valor === null ? '' : Math.floor(f.valor / dados.cambio), salario: f.salario === null ? '' : Math.floor(f.salario / dados.cambio / SEMANAS) });

/** Refaz a busca. Espera um pouco quando a pessoa ainda esta digitando. */
function procurar(pagina = 0, espera = 0) {
  const f = acertar(filtro), a = achados, vez = ++a.vez;
  f.pagina = pagina;
  a.velho = true;
  a.de = dados;
  clearTimeout(a.relogio);
  a.relogio = setTimeout(async () => {
    const pedidos = f.atributos.map(a => a.campo);
    let r = null, erro = '';
    try {
      // So o nome: procura em todo mundo, o elenco tambem.
      if (limpo(f.nome).length && !emUso().length) r = await pedir('/api/buscar?nome=' + encodeURIComponent(f.nome));
      else r = await pedir('/api/reforcos?' + paraPedir(f));
    } catch (e) { erro = e.message; }
    if (vez !== a.vez) return;
    if (r) r.pedidos = r.total === undefined ? [] : pedidos;
    Object.assign(a, { r, erro, velho: false });
    if (r && r.sexo !== undefined && r.sexo !== a.sexo) { a.sexo = r.sexo; refazer('buscar'); return; }
    desenharAchados();
  }, espera);
  desenharAchados();
}

telas.buscar = () => {
  const [menor, maior] = idadeNaBusca(), f = acertar(filtro);
  f.de ??= menor; f.ate ??= maior;
  if (achados.de !== dados) { achados.r = achados.sexo = null; setTimeout(() => { if (tela === 'buscar') procurar(f.pagina); }, 0); }
  const nome = el('input', { class: 'cx', type: 'search', placeholder: 'Nome do jogador', 'aria-label': 'Nome do jogador', 'data-f': 'nome', autocomplete: 'off', spellcheck: 'false' });
  nome.value = f.nome;
  nome.addEventListener('input', () => { f.nome = nome.value; procurar(0, 250); });
  const caixa = (rotulo, chave, min, max, par, maiorQue) => {
    const e = el('input', { class: 'cx', type: 'number', min, max, 'aria-label': rotulo, 'data-f': chave, muda: () => {
      const x = Math.round(Number(e.value)), menorValor = maiorQue ? max : min;
      f[chave] = e.value === '' ? menorValor : Math.max(min, Math.min(max, x));
      if (maiorQue) f[par] = Math.min(f[par], f[chave]); else f[par] = Math.max(f[par], f[chave]);
      mostrar(); procurar();
    } });
    e.value = f[chave];
    return e;
  };
  const faixa = (rotulo, a, b, min, max) => el('div', { class: 'faixa' }, el('span', {}, rotulo), caixa(rotulo + ' de', a, min, max, b, false), suave('a'), caixa(rotulo + ' até', b, min, max, a, true));
  const marca = (rotulo, chave) => { const c = el('input', { type: 'checkbox', 'data-f': chave, muda: () => { f[chave] = c.checked; procurar(); } }); c.checked = f[chave]; return el('label', { class: 'so' }, c, rotulo); };
  const salario = el('input', { class: 'cx', type: 'number', min: 0, placeholder: 'qualquer', 'aria-label': 'Salário por mês até', 'data-f': 'salario', muda: () => { f.salario = salario.value === '' ? null : Math.max(0, Math.round(Number(salario.value))); mostrar(); procurar(); } });
  if (f.salario !== null) salario.value = f.salario;
  const valorAte = el('input', { class: 'cx', type: 'number', min: 0, placeholder: 'qualquer', 'aria-label': 'Valor de mercado até', 'data-f': 'valor', muda: () => { f.valor = valorAte.value === '' ? null : Math.max(0, Math.round(Number(valorAte.value))); mostrar(); procurar(); } });
  if (f.valor !== null) valorAte.value = f.valor;
  const moeda = dados.moeda.replace(/[\d.,\s]/g, '') || '£', umDe = (itens, chave, atual) => el('div', { class: 'chips' }, itens.map(([v, n]) => el('button', { class: 'chip menor', 'data-f': chave + v, 'aria-pressed': atual === v, clique: () => { f[chave] = v; mostrar(); procurar(); } }, n)));
  const minimoDe = a => {
    const nome = nomeDoAtributo(a.campo), e = el('input', { class: 'cx', type: 'number', min: 1, max: 20, 'aria-label': nome + ', mínimo', 'data-f': 'at' + a.campo, muda: () => { a.min = Math.max(1, Math.min(20, Math.round(Number(e.value)) || 1)); mostrar(); procurar(); } });
    e.value = a.min;
    return el('div', { class: 'faixa' }, el('span', {}, nome), e, el('button', { class: 'xis', 'aria-label': 'Tirar ' + nome, clique: () => { f.atributos = f.atributos.filter(x => x !== a); mostrar(); procurar(); } }, '×'));
  };
  const maisUm = el('select', { 'aria-label': 'Acrescentar atributo', 'data-f': 'maisAtributo', muda: () => { f.atributos = [...f.atributos, { campo: maisUm.value, min: 15 }]; if (legit() && f.ordem === 2) f.ordem = PELA_MEDIA; mostrar(); procurar(); } }, el('option', { value: '', selected: true }, 'Acrescentar atributo'),
    atributosDaBusca().map(([g, itens]) => el('optgroup', { label: g }, itens.filter(x => !f.atributos.some(a => a.campo === x[0])).map(([c, n]) => el('option', { value: c }, n)))));
  return { classe: 'busca', topo: [quem('Buscar', 'Qualquer jogador do save. ' + (legit() ? 'Atributos' : 'CA, PA, atributos') + ', salário e contrato são os do momento em que os números foram lidos.')], corpo: [
    el('section', { class: 'painel', 'data-rola': 'filtros' }, buscasSalvas(), nome, el('div', { class: 'campo', role: 'group', 'aria-label': 'Posição' }, T().siglas.map((x, i) => {
      const lugar = T().posicoes.find(p => p[0] === x[2]) || [0, 0, 5, 1], b = el('button', { class: 'pos', title: x[1], 'data-f': 'z' + i, 'aria-pressed': (f.posicoes >> i & 1) === 1, clique: () => { f.posicoes ^= 1 << i; mostrar(); procurar(); } }, el('i', {}, x[0]));
      Object.assign(b.style, { gridRow: lugar[2] + 1, gridColumn: lugar[3] + 1 });
      return b;
    })), marca('Só quem é natural na posição', 'natural'),
      faixa('Idade', 'de', 'ate', menor, maior), legit() ? null : [faixa('CA', 'ca', 'caMax', 0, 200), faixa('PA', 'pa', 'paMax', 0, 200)],
      el('div', { class: 'faixa' }, el('span', {}, 'Salário por mês até, em ' + moeda), salario), legit() ? null : el('div', { class: 'faixa' }, el('span', {}, 'Valor até, em ' + moeda), valorAte),
      achados.sexo ? umDe(SEXOS, 'sexo', f.sexo || achados.sexo) : null,
      el('h2', {}, 'Atributos, de 1 a 20'), f.atributos.map(minimoDe), f.atributos.length < 6 ? maisUm : null,
      el('h2', {}, 'Contrato acaba em'), el('div', { class: 'chips' }, PRAZOS.map((n, i) => el('button', { class: 'chip menor', 'data-f': 'prazo' + i, 'aria-pressed': f.prazo === i, clique: () => { f.prazo = i; mostrar(); procurar(); } }, n))), el('h2', {}, 'No mercado'), umDe(MERCADOS.map((n, i) => [i, n]), 'mercado', f.mercado), marca('Incluir o meu elenco', 'meus')),
    el('div', { id: 'res' }, montarAchados())] };
};

function desenharAchados() { const r = $('res'); if (tela !== 'buscar' || !r) return; r.classList.toggle('velho', achados.velho && !!achados.r); encher(r, montarAchados()); }

// ---------- buscas salvas ----------

/** Um filtro sem o que nao importa para dizer se e o mesmo: a ordem, a pagina e a idade ainda por preencher. */
function chaveDaBusca(f) {
  const [menor, maior] = idadeNaBusca(), { ordem, pagina, ...x } = acertar({ ...semFiltro(), ...f });
  return JSON.stringify({ ...x, nome: limpo(x.nome || ''), de: x.de ?? menor, ate: x.ate ?? maior });
}
const qualSalva = () => prefs.buscas.find(b => chaveDaBusca(b.filtro) === chaveDaBusca(filtro));

function buscasSalvas() {
  if (!prefs.buscas.length) return null;
  const aqui = qualSalva(), conhecidos = new Set(atributosDaBusca().flatMap(g => g[1]).map(x => x[0]));
  return el('div', { class: 'salvas', role: 'group', 'aria-label': 'Buscas salvas' }, prefs.buscas.map(b => el('span', { class: 'salva' + (b === aqui ? ' aqui' : '') },
    el('button', { 'aria-pressed': b === aqui, 'data-f': 'salva' + b.nome, title: 'Usar esta busca', clique: () => {
      filtro = { ...semFiltro(), ...b.filtro, atributos: (b.filtro.atributos || []).filter(a => conhecidos.has(a.campo)).map(a => ({ ...a })), pagina: 0 };
      mostrar(); procurar();
    } }, b.nome), el('button', { class: 'xis', 'aria-label': 'Apagar a busca ' + b.nome, title: 'Apagar', clique: async () => {
      if (await perguntar('Apagar a busca salva ' + b.nome + '?', 'Apagar', 'Cancelar') && await guardarPrefs({ buscas: prefs.buscas.filter(x => x !== b) })) mostrar();
    } }, '×'))));
}

async function salvarBusca() {
  const f = filtro, sugestao = emUso().slice(0, 2).map(x => x[0]).join(', ');
  const nome = await janela(fechar => {
    const campo = el('input', { class: 'cx', type: 'text', maxlength: 40, 'aria-label': 'Nome da busca', autocomplete: 'off', spellcheck: 'false' }), pronto = () => { if (campo.value.trim()) fechar(campo.value.trim()); };
    campo.value = sugestao.slice(0, 40);
    campo.addEventListener('keydown', e => { if (e.key === 'Enter') pronto(); });
    setTimeout(() => campo.select(), 0);
    return [el('h2', {}, 'Salvar esta busca'), campo, el('p', { class: 'nota' }, 'Fica em cima dos filtros, em qualquer save. Um nome que já existe troca a busca dele.'), el('div', { class: 'fim' }, chip('Cancelar', () => fechar(null)), chip('Salvar', pronto, { class: 'chip grava' }))];
  });
  if (!nome) return;
  const { pagina, ...guardado } = f, nova = { nome, filtro: guardado }, i = prefs.buscas.findIndex(b => limpo(b.nome) === limpo(nome));
  if (await guardarPrefs({ buscas: i < 0 ? [...prefs.buscas, nova] : prefs.buscas.with(i, nova) })) mostrar();
}

function montarAchados() {
  const a = achados, f = filtro, uso = emUso(), r = a.r, mudar = faz => () => { faz(); mostrar(); procurar(); }, limpar = mudar(() => { filtro = semFiltro(); [filtro.de, filtro.ate] = idadeNaBusca(); });
  const nada = (titulo, texto, ...mais) => el('section', { class: 'nada' }, el('b', {}, titulo), el('p', {}, texto), mais);
  const ativos = el('div', { class: 'ativos' }, r && !r.curto ? el('b', { role: 'status' }, r.total === undefined ? s(r.linhas.length, 'jogador', 'jogadores') + (r.mais ? ', e há mais: digite mais letras' : '') : numero(r.total) + (r.total === 1 ? ' jogador' : ' jogadores')) : null,
    uso.map(([n, tirar]) => chip([n, ' ×'], mudar(tirar), { class: 'chip menor', 'aria-label': 'Tirar o filtro ' + n })), uso.length ? [el('button', { class: 'limpa', clique: limpar }, 'Limpar'), qualSalva() ? null : el('button', { class: 'limpa', 'data-f': 'salvarBusca', clique: salvarBusca }, 'Salvar esta busca')] : null,
    r && r.paginas > 1 ? el('div', { class: 'paginas' }, chip('Anterior', () => procurar(f.pagina - 1), { class: 'chip menor', disabled: f.pagina === 0 }), (f.pagina + 1) + ' de ' + r.paginas, chip('Próxima', () => procurar(f.pagina + 1), { class: 'chip menor', disabled: f.pagina >= r.paginas - 1 })) : null);
  if (a.erro) return [ativos, nada('Não deu para buscar', a.erro, chip('Tentar de novo', () => procurar(f.pagina)))];
  if (!r) return [ativos, nada('Procurando...', 'Lendo os jogadores do save.')];
  if (r.curto) return [ativos, nada('Digite mais letras', 'A busca começa com 3 letras, com ou sem acento.')];
  if (!r.linhas.length) return [ativos, nada('Ninguém encontrado', uso.length ? 'Nenhum jogador do save passa em todos esses filtros.' : 'Ninguém com esse nome.', uso.length ? chip('Limpar filtros', limpar) : null)];
  const coluna = (n, i, desce) => r.total === undefined ? el('th', { class: 'n largo' }, n) : titulo(n, f.ordem === i, desce, () => { f.ordem = i; procurar(); }, { classe: 'n largo' });
  // Um hifen que so aparece se a palavra nao couber: deixa a coluna do atributo estreita.
  const partido = n => tr(n).replace(/\S{10,}/g, x => x.replace(/([aeiouáéíóúâêôãõ])(?=[bcçdfgjlmnpqrstvz][aeiouáéíóúâêôãõ])/g, '$1\u00AD'));
  const pedidos = r.pedidos || [], semCA = legit(), comMolde = r.linhas.some(l => l.semelhanca !== null && l.semelhanca !== undefined), media = semCA && pedidos.length > 1;
  return [ativos, el('section', { class: 'grade', 'data-rola': 'achados' }, el('table', {}, el('thead', {}, el('tr', {}, el('th', {}, 'Jogador'), el('th', {}, 'Posições'), comMolde ? coluna('Parecido', PELA_SEMELHANCA, true) : null, coluna('Idade', 2, false), semCA ? null : [coluna('CA', 1, true), coluna('PA', 0, true)], media ? coluna('Média', PELA_MEDIA, true) : null, pedidos.map((c, i) => coluna(partido(nomeDoAtributo(c)), pedidos.length === 1 ? PELA_MEDIA : PELA_MEDIA + 1 + i, true)), coluna('Contrato até', 3, false), coluna('Salário por mês', 4, false), semCA ? el('th', { class: 'n largo' }, 'Valor') : coluna('Valor', PELO_VALOR, true))),
    el('tbody', {}, r.linhas.map(l => el('tr', {}, el('td', {}, estrela(l), rosto(l), el('button', { clique: () => abrirPessoa(l) }, l.nome, el('small', {}, [l.clube === '-' ? 'sem clube' : l.clube, noMercado(l.situacao), l.sexo].filter(Boolean).join(', '))), el('button', { class: 'lupa', title: 'Comparar', 'aria-label': 'Comparar ' + l.nome, clique: () => comparar(l) }, icone('comparar'))), el('td', {}, l.posicoes), comMolde ? el('td', { class: 'n ord' }, l.semelhanca + '%') : null, el('td', { class: 'n' }, l.idade), semCA ? null : [el('td', { class: 'n' }, l.ca), el('td', { class: 'n' }, l.pa)], media ? el('td', { class: 'n ord' }, numero(mediaDe(l.atributos.map(meio)), 1)) : null, l.atributos.map(v => el('td', { class: 'n ord' }, Array.isArray(v) ? v.join(' a ') : v)), el('td', { class: 'n' }, l.contrato), el('td', { class: 'n' }, l.salario === null ? '-' : dinheiro(l.salario * SEMANAS)), el('td', { class: 'n' }, semCA ? faixaLida(l.faixa || '-') : precoDe(l.valor))))))), uso.length ? el('p', { class: 'nota' }, [f.parecido ? '100% é igual. Um ponto de diferença em todos os atributos dá 90%' + (f.parecido.funcao ? '; os de ' + f.parecido.funcao + ' contam mais.' : '.') : '', f.meus ? '' : 'O seu elenco não entra na lista.', legit() && (f.atributos.length || f.parecido) ? 'Os atributos aparecem como o jogo mostra; quem ele não mostra fica de fora.' : '', r.conferidos ? 'Conferi com o jogo só os ' + numero(r.conferidos) + ' de maior salário: use mais filtros para ver os outros.' : ''].filter(Boolean).join(' ')) : null];
}

// ---------- comparar ----------

const par = [null, null];
let duelo = null, parteDoDuelo = 'geral';

/** Poe alguem na comparacao: no lugar vazio, ou no segundo. */
function comparar(p) {
  if (!par.some(x => x && x.pessoa === p.pessoa)) par[par[0] ? 1 : 0] = { pessoa: p.pessoa, uid: p.uid, nome: p.nome };
  ir('comparar');
}

telas.comparar = () => {
  const trocar = async q => {
    const p = await escolherPessoa(q ? 'Segundo jogador' : 'Primeiro jogador');
    if (!p) return;
    if (par[1 - q] && par[1 - q].pessoa === p.pessoa) par[1 - q] = par[q];
    par[q] = p;
    refazer('comparar');
  };
  const chave = par.map(p => p && p.pessoa).join('-');
  if (par[0] && par[1] && (!duelo || duelo.chave !== chave || duelo.de !== dados)) {
    const d = duelo = { chave, de: dados, r: null, erro: '' };
    pedir('/api/comparar?a=' + par[0].pessoa + '&b=' + par[1].pessoa).then(r => {
      r.resumo.linhas.splice(-1, 0, { nome: 'Salário por mês', textos: r.salarios.map(v => v === null ? '-' : dinheiro(v * SEMANAS)), vence: -1 });
      r.semCA = { ...r.resumo, linhas: r.resumo.linhas.filter(l => !['CA', 'PA', 'Falta para o PA'].includes(l.nome)) };
      d.r = r;
    }, e => { d.erro = e.message; }).then(() => { if (duelo === d) refazer('comparar'); });
  }
  const completo = par[0] && par[1], r = completo ? duelo.r : null;
  const topo = [0, 1].map(q => el('div', { class: 'lutador l' + q }, par[q] ? [rosto(par[q], 'medio'), quem(par[q].nome, r ? r.detalhes[q] : ''), chip('Abrir', () => abrirPessoa(par[q])), chip('Trocar', () => trocar(q))] : [quem(q ? 'Segundo jogador' : 'Primeiro jogador', 'Ninguém escolhido'), chip('Escolher', () => trocar(q), { class: 'chip grava' })]));
  if (!completo) return { topo, classe: 'vazio', corpo: vazio('Escolha dois jogadores', 'Podem ser do seu elenco ou de qualquer clube do save.') };
  if (!r) return { topo, classe: 'vazio', corpo: duelo.erro ? vazio('Não deu para comparar', duelo.erro) : el('p', { role: 'status' }, 'Lendo os dois...') };
  const cor = (l, q) => l.vence === q ? 'g' + q : l.vence >= 0 ? 'perde' : '';
  const bloco = (b, largo) => el('section', {}, el('div', { class: 'duo cab' + (largo ? ' largo' : '') }, el('b', { class: 'g0' }, r.curtos[0]), el('h2', {}, b.titulo), el('b', { class: 'g1' }, r.curtos[1])),
    b.linhas.map(l => el('div', { class: 'duo' + (largo ? ' largo' : '') }, el('b', { class: cor(l, 0) }, l.textos[0]), el('span', {}, l.nome), el('b', { class: cor(l, 1) }, l.textos[1]))));
  const leva = q => el('section', {}, el('h2', { class: 'g' + q }, 'Onde ' + r.curtos[q] + ' leva mais vantagem'), r.leva[q].length ? r.leva[q].map(([n, t]) => dado(n, t)) : aviso('Em nenhum atributo.'));
  const pilha = (...x) => el('div', { class: 'pilha' }, ...x), [totais, por90] = r.temporada;
  const visoes = {
    geral: () => [pilha(bloco(legit() ? r.semCA : r.resumo, true), totais ? bloco(totais) : null), pilha(leva(0), leva(1), aviso(r.frase), por90 ? bloco(por90) : null), r.aviso ? el('p', { class: 'nota toda' }, r.aviso) : null],
    atributos: () => [r.atributos.map(b => bloco(b)), r.goleiro.map(b => bloco(b))],
    ocultos: () => r.ocultos.length ? r.ocultos.map(b => bloco(b)) : secao('Ocultos', aviso('Falta o mapa dos ocultos para esta versão do FM.'))
  };
  if (legit() && parteDoDuelo === 'ocultos') parteDoDuelo = 'geral';
  return { chave: chave + parteDoDuelo, topo, classe: 'dupla', sub: partesDaTela([['Visão geral', 'geral'], ['Atributos', 'atributos'], ['Ocultos', 'ocultos']].filter(x => !legit() || x[1] !== 'ocultos'), parteDoDuelo, v => { parteDoDuelo = v; mostrar(); }),
    corpo: [visoes[parteDoDuelo](), el('p', { class: 'nota toda' }, 'Colorido é o melhor dos dois. Sem cor, estão iguais ou não dá para dizer qual é melhor.')] };
};
