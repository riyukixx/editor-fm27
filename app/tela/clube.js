'use strict';
// O clube (dinheiro, reputacao, instalacoes e estadio) e a comissao tecnica dele. Vale para o seu clube ou para outro.
let clube = null;                    // null: o do usuario; senao { id, uid, nome }
let parteDoClube = 'clube', equipe = null, membro = null, nomeNaEquipe = ''; // equipe: { de, dados, linhas, erro } do clube na tela

telas.clube = () => {
  const mudar = c => { clube = c; membro = null; mostrar(); };
  const nome = clube ? clube.nome : dados.time.clube, sujo = t => porGravar(t).length > 0;
  const topo = [quem(nome, clube ? 'Outro clube' : 'Seu clube'), el('button', { class: 'chip', 'aria-pressed': !clube, clique: () => mudar(null) }, 'Meu clube'), el('button', { class: 'chip', 'aria-pressed': !!clube, clique: async () => { const c = await escolherClube('Qual clube?'); if (c) mudar(c); } }, clube ? 'Trocar clube' : 'Outro clube')];
  const sub = partesDaTela([['Clube', 'clube', sujo('clube')], ['Comissão técnica', 'comissao', sujo('comissao')]], parteDoClube, v => { parteDoClube = v; mostrar(); });
  return { topo, sub, ...(parteDoClube === 'clube' ? doClube() : daComissao()) };
};

function doClube() {
  const id = clube ? clube.id : -1, uid = clube ? clube.uid : 0;
  if (!F || F.tipo !== 'clube' || F.id !== id) abrirFicha('clube', id, uid, () => refazer('clube'));
  if (!pronta()) return { chave: 'clube-lendo', classe: 'vazio', corpo: semFicha() };
  F.vistas = []; F.campos = {};
  const f = F, d = T().dinheiro, e = T().estadio, um = [1000000, 10000000, 100000000];
  const dinheiros = tem('Saldo') ? T().nomesDoDinheiro.map(([c, n]) => grana(c, n, 'dinheiro', c === 'Folha', d[c], c === 'Folha' ? [100000, 1000000, 10000000] : um)) : [];
  const casa = [], campo = [];
  if (tem('Reputacao')) {
    casa.push(definir('Reputacao', { nome: 'Reputação do clube', ler: () => valor('Reputacao'), antes: () => f.valores.Reputacao, por: v => guardar('Reputacao', v), min: 1, max: 10000, campos: ['Reputacao'], parte: 'instalacoes', passos: [100, 1000], texto: v => numero(v) + ' de 10.000', nota: 'Pode levar até um mês do jogo para aparecer.' }));
    for (const [c, n] of T().instalacoes) { casa.push(nota(c, n, 'instalacoes', false)); f.campos[c].texto = v => v + ' de 20'; }
  }
  if (tem('Capacidade')) {
    // Os sentados e os limites mudam junto com a capacidade: quem faz a conta e o app.
    const capacidade = v => pedir('/api/conta', { tipo: 'clube', valores: f.valores, novos: f.novos, capacidade: v }).then(r => { f.novos = r.novos; if (F === f) mudou(); }, () => {});
    campo.push(definir('Capacidade', { nome: 'Capacidade', ler: () => valor('Capacidade'), antes: () => f.valores.Capacidade, por: capacidade, min: e.Capacidade[0], max: Math.max(e.Capacidade[1], f.valores.Capacidade), campos: ['Capacidade'], parte: 'estadio', passos: [1000, 5000], texto: v => numero(v) + ' lugares', nota: () => numero(valor('Sentados')) + ' sentados' }),
      medida('Gramado', 'Gramado', 'estadio', 2, e.Gramado, [1, 10], v => v + '%'), medida('Comprimento', 'Comprimento do campo', 'estadio', 10, e.Comprimento, [1, 5], v => numero(v) + ' m'), medida('Largura', 'Largura do campo', 'estadio', 10, e.Largura, [1, 5], v => numero(v) + ' m'));
  }
  escolherPrimeiro([...dinheiros, ...casa, ...campo]);
  const bloco = (titulo, ids, parte, falta, classe = '') => [el('h2', {}, titulo), ids.length ? el('div', { class: 'cartoes ' + classe }, ids.map(cartao)) : F.bloqueios[parte] ? null : aviso(falta), motivo(parte)];
  return { chave: 'clube' + id, classe: 'uma', edita: true, edicao: [], rodape: [], corpo: [avisoGeral(), bloco('Dinheiro', dinheiros, 'dinheiro', 'O jogo não informou o dinheiro deste clube.'), bloco('Reputação e instalações', casa, 'instalacoes', 'Falta o mapa das instalações para esta versão do FM.'),
    bloco('Estádio' + (f.infos.estadio ? ': ' + f.infos.estadio : ''), campo, 'estadio', 'O jogo não informou o estádio deste clube.', 'quatro'), campo.length ? aviso('O estádio vale para todos os times que jogam nele.') : null] };
}

function daComissao() {
  const de = clube ? clube.id : -1;
  if (!equipe || equipe.de !== de || equipe.dados !== dados) {
    const x = equipe = { de, dados, linhas: null, erro: '' };
    membro = null;
    pedir('/api/comissao?id=' + de).then(r => { x.linhas = r.linhas.sort((a, b) => a.cargo.localeCompare(b.cargo, 'pt-BR') || porNome(a, b)); }, e => { x.erro = e.message; }).then(() => { if (equipe === x) refazer('clube'); });
  }
  if (!equipe.linhas) return { chave: 'comissao-lendo', classe: 'vazio', corpo: equipe.erro ? vazio('Não deu para ler a comissão', equipe.erro) : el('p', { role: 'status' }, 'Lendo a comissão...') };
  const abrir = l => { membro = l; abrirFicha('comissao', l.pessoa, l.uid, () => refazer('clube')); mostrar(); };
  const lista = el('div', { 'data-rola': 'gente' }), busca = el('input', { class: 'cx', type: 'search', placeholder: 'Nome ou cargo', 'aria-label': 'Buscar na comissão', 'data-f': 'gente', autocomplete: 'off', spellcheck: 'false' });
  const encherLista = () => { const t = limpo(nomeNaEquipe), l = equipe.linhas.filter(x => limpo(x.nome + ' ' + x.cargo).includes(t)); encher(lista, l.length ? l.map(x => el('button', { class: 'item' + (x === membro ? ' sel' : ''), clique: () => abrir(x) }, el('span', {}, x.nome, el('small', {}, x.cargo)), mexida(fichaDe('comissao', x.pessoa)) ? PONTO() : null)) : aviso('Ninguém com esse nome.')); };
  busca.value = nomeNaEquipe;
  busca.addEventListener('input', () => { nomeNaEquipe = busca.value; encherLista(); });
  encherLista();
  const gente = el('section', { class: 'gente' }, busca, lista), tela1 = direita => ({ chave: 'comissao' + (membro ? membro.pessoa : ''), classe: 'comissao', corpo: [gente, direita] });
  if (!membro) return tela1(el('div', { class: 'nada' }, el('b', {}, 'Escolha alguém da comissão'), el('p', {}, 'Os atributos aparecem aqui para editar.')));
  if (!F || F.tipo !== 'comissao' || F.id !== membro.pessoa) abrirFicha('comissao', membro.pessoa, membro.uid, () => refazer('clube'));
  if (!pronta()) return tela1(el('div', { class: 'nada' }, semFicha()));
  F.vistas = []; F.campos = {};
  const grupos = tem('CA') ? T().comissao.map(g => ({ titulo: g.titulo, ids: g.itens.map(([c, n, cem]) => nota(c, n, 'geral', cem)) })) : [], topo = el('div', { class: 'chips' }, quem(F.infos.nome || membro.nome, F.infos.cargo || membro.cargo), habilidades());
  escolherPrimeiro([...grupos.flatMap(g => g.ids).filter(tem), ...doTopo()]);
  F.vistas.push(encherLista);
  return { ...tela1(el('div', { class: 'pessoa', 'data-rola': 'pessoa' }, avisoGeral(), topo, el('div', { class: 'colunas' }, grupos.map(g => secao(g.titulo, g.ids.map(c => linha(c))))))), edita: true, edicao: [], rodape: [] };
}

/** Abre a tela da ficha f, que tem mudancas por gravar. */
function irParaFicha(f) {
  if (f.tipo === 'jogador') { abrirPessoa({ pessoa: f.id, uid: f.uid, nome: f.infos.nome }); return; }
  if (f.tipo === 'clube') { parteDoClube = 'clube'; clube = f.id < 0 ? null : { id: f.id, uid: f.uid, nome: f.infos.nome }; }
  else { parteDoClube = 'comissao'; membro = { pessoa: f.id, uid: f.uid, nome: f.infos.nome, cargo: f.infos.cargo }; }
  ir('clube');
}
