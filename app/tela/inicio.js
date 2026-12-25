'use strict';
// A primeira tela: como o elenco esta, o que pede atencao e atalhos para resolver.
const SETORES = [['Goleiro', 'o goleiro', 1], ['Defesa', 'a defesa', 4], ['Meio-campo', 'o meio-campo', 3], ['Ataque', 'o ataque', 3]];
/** Diferenca de CA para a liga: a partir de quanto, como se chama, a cor da barra e a do texto. */
const NIVEIS = [[8, 'Excelente', 'f4', 'alto'], [3, 'Forte', 'f4', 'alto'], [-3, 'Na média', 'fw', 'mudou'], [-Infinity, 'Abaixo', 'f0', 'ruim']];
const nivelDe = d => NIVEIS.find(n => d >= n[0]);

// Quantos jogam em cada posicao, pela sigla. A formacao vem do jogo; se ela nao estiver aqui, vale a primeira.
const COM_4 = { GOL: 1, LE: 1, ZAG: 2, LD: 1 }, COM_3 = { GOL: 1, ZAG: 3 };
const FORMACOES = {
  '4-2-3-1': { ...COM_4, VOL: 2, PE: 1, MEI: 1, PD: 1, ATA: 1 }, '4-3-3': { ...COM_4, VOL: 1, MC: 2, PE: 1, PD: 1, ATA: 1 }, '4-4-2': { ...COM_4, ME: 1, MC: 2, MD: 1, ATA: 2 },
  '4-1-4-1': { ...COM_4, VOL: 1, ME: 1, MC: 2, MD: 1, ATA: 1 }, '4-4-1-1': { ...COM_4, ME: 1, MC: 2, MD: 1, MEI: 1, ATA: 1 }, '4-2-4': { ...COM_4, VOL: 2, PE: 1, PD: 1, ATA: 2 }, '4-3-1-2': { ...COM_4, MC: 3, MEI: 1, ATA: 2 },
  '4-1-2-1-2': { ...COM_4, VOL: 1, MC: 2, MEI: 1, ATA: 2 }, '4-3-2-1': { ...COM_4, MC: 3, MEI: 2, ATA: 1 }, '3-4-3': { ...COM_3, ALE: 1, MC: 2, ALD: 1, PE: 1, PD: 1, ATA: 1 }, '3-5-2': { ...COM_3, ALE: 1, MC: 3, ALD: 1, ATA: 2 },
  '3-4-2-1': { ...COM_3, ALE: 1, MC: 2, ALD: 1, MEI: 2, ATA: 1 }, '3-4-1-2': { ...COM_3, ALE: 1, MC: 2, ALD: 1, MEI: 1, ATA: 2 }, '5-3-2': { ...COM_3, ALE: 1, MC: 3, ALD: 1, ATA: 2 }, '5-2-3': { ...COM_3, ALE: 1, MC: 2, ALD: 1, PE: 1, PD: 1, ATA: 1 }
};
/** Onde cada posicao fica no campinho, atacando para a direita. */
const LUGAR = { GOL: [14, 60], LE: [48, 18], ZAG: [42, 60], LD: [48, 102], ALE: [64, 14], ALD: [64, 106], VOL: [76, 60], MC: [96, 60], ME: [102, 18], MD: [102, 102], MEI: [122, 60], PE: [124, 18], PD: [124, 102], ATA: [154, 60] };
const setorDaSigla = z => z === 'GOL' ? 0 : ['ZAG', 'LD', 'LE', 'ALD', 'ALE'].includes(z) ? 1 : ['PD', 'PE', 'ATA'].includes(z) ? 3 : 2;

const mediaDe = v => { const n = v.filter(x => x !== null && x !== undefined); return n.length ? n.reduce((a, b) => a + b, 0) / n.length : null; };
/** Quem joga no time: os emprestados a outros clubes ficam de fora. */
const noTime = () => dados.elenco.filter(l => !l.emprestado);
const acabando = () => noTime().filter(l => { const d = diasAte(l); return d !== null && d <= 365; });
const lesionados = () => noTime().filter(l => l.lesionado && !l.curado);

// O saldo do clube e a media da liga chegam depois da tela: cada um custa um pedido a mais ao jogo.
let resumoDoClube = null, setores = null;
function lerResumo() {
  const de = dados;
  if (!resumoDoClube) {
    const r = resumoDoClube = { v: null };
    pedir('/api/editar?tipo=clube&id=-1&uid=0').then(f => { r.v = f.valores; }, () => { r.v = {}; }).then(() => { if (resumoDoClube === r) refazer('inicio'); });
  }
  if (legit()) { if (!setores || setores.de !== de) setores = { de, medias: null, lendo: false }; return; } // a media da liga e de CA
  if (!setores || setores.de !== de) {
    const r = setores = { de, medias: null, lendo: true };
    pedir('/api/setores').then(x => { r.medias = x.medias; }, () => {}).then(() => { r.lendo = false; if (setores === r) refazer('inicio'); });
  }
}

telas.inicio = () => {
  lerResumo();
  const eu = noTime(), t = dados.time, medias = setores.medias || [], v = resumoDoClube.v || {}, les = lesionados(), fim = acabando().sort(maisForte);
  const nota = mediaDe(eu.map(l => l.nota));
  const st = SETORES.map(([nome, artigo, vagas], g) => {
    const dele = eu.filter(l => l.grupo === g).sort(maisForte), m = mediaDe(dele.slice(0, vagas).map(forca)), liga = medias[g] === undefined ? null : medias[g], d = m !== null && liga !== null ? m - liga : null;
    return { nome, artigo, vagas, q: dele.length, m, liga, d, n: d === null ? null : nivelDe(d) };
  });
  if (legit()) porDentro(st);
  return { classe: 'inicio', corpo: [
    el('div', { class: 'boas' }, brasao(), el('div', { class: 'ola' }, el('b', {}, 'Bem-vindo, Mister!'), suave(t.clube + (t.posicao > 0 ? ', ' + t.posicao + 'º na liga' : '') + '.' + (t.proximo ? ' Próximo jogo: ' + t.proximo + '.' : ''))),
      el('div', { class: 'ini-nums' },
        cartaoDoInicio('gente', 'Jogadores', eu.length, les.length ? s(les.length, 'lesionado', 'lesionados') : 'todos disponíveis', () => ir('elenco')),
        cartaoDoInicio('data', 'Idade média', numero(mediaDe(eu.map(l => l.idade)), 1), 'anos', () => elencoPor(2, true)),
        legit() ? cartaoDoInicio('estrela', 'Nota média', numero(nota, 2), 'na temporada', () => elencoPor(7, true)) : cartaoDoInicio('estrela', 'CA médio', numero(mediaDe(eu.map(l => l.ca))), 'do elenco', () => elencoPor(3, true)),
        cartaoDoInicio('carteira', 'Folha salarial', 'Folha' in v ? dinheiro(v.Folha * SEMANAS) : resumoDoClube.v ? '-' : '...', 'por mês', () => ir('clube')))),
    alertas(eu, les, st, v), relatorio(st), idades(eu), ...posicoesDoTime(eu, medias), contratos(fim)
  ] };
};

/** Sem o CA nao ha como comparar com a liga: cada setor se compara com os outros do proprio time. */
function porDentro(st) {
  const media = mediaDe(st.map(x => x.m));
  for (const x of st) if (x.m !== null) { x.liga = media; x.d = x.m - media; x.n = nivelLegit(x.d); }
}
const nivelLegit = d => [[0.5, 'Forte', 'f4', 'alto'], [-0.5, 'Na média', 'fw', 'mudou'], [-Infinity, 'Abaixo', 'f0', 'ruim']].find(n => d >= n[0]);

const brasao = () => el('svg', { class: 'brasao', viewBox: '0 0 100 120', 'aria-hidden': 'true' }, el('path', { d: 'M50 4l42 14v42c0 30-18 46-42 56C26 106 8 90 8 60V18z' }), el('path', { class: 'f', d: 'M28 11l-20 7v32L62 104c9-6 16-12 21-20z' }),
  el('path', { class: 'e', d: 'M66 26l4.5 9.5 10.5 1.3-7.7 7.2 2 10.3L66 49.2l-9.3 5.1 2-10.3-7.700-7.200 10.500-1.300z' }));
const cartaoDoInicio = (ic, titulo, valor, detalhe, clique) => el('button', { class: 'ini-num', clique }, icone(ic, 'icg'), el('span', {}, suave(titulo), el('b', {}, valor), el('small', {}, detalhe)));
const tituloDoInicio = (ic, texto, mais) => el('h2', {}, icone(ic), texto, mais);
const linhaDoInicio = (marca, titulo, detalhe, fim, clique) => el('button', { class: 'ini-lin', clique }, marca, el('span', {}, titulo, el('small', {}, detalhe)), fim);

function alertas(eu, les, st, v) {
  const nomesDe = l => l.length > 2 ? l[0].nome + ' e mais ' + (l.length - 1) : l.map(x => x.nome).join(' e '), r = [], abertos = porGravar();
  const por = (cor, sinal, titulo, detalhe, clique) => r.push(linhaDoInicio(el('i', { class: 'bola ' + cor }, sinal), titulo, detalhe, null, clique));
  if (dados.semMemoria) por('ruim', '!', 'Edição bloqueada', dados.semMemoria, () => ir('conexao'));
  if (abertos.length) por('', '!', 'Mudanças por gravar', nomesDe(abertos.map(f => ({ nome: f.infos.nome }))), () => irParaFicha(abertos[0]));
  if (les.length) por('ruim', '!', s(les.length, 'lesionado', 'lesionados'), nomesDe(les), () => marcarNoElenco(les));
  if (!dados.semMemoria) for (const x of st) if (x.q <= x.vagas) por('meio', '!', 'Pouca opção: ' + x.nome.toLowerCase(), !x.q ? 'Ninguém no elenco' : 'Só ' + s(x.q, 'jogador', 'jogadores') + ' no elenco', () => buscarPosicao(x.nome === 'Goleiro' ? ['GOL'] : []));
  const jovem = eu.filter(l => l.idade && l.idade <= 21 && (legit() ? forca(l) : l.pa)).sort(legit() ? maisForte : (a, b) => b.pa - a.pa)[0];
  if (jovem) por('info', 'i', legit() ? 'Jovem em destaque' : 'Jovem promissor', jovem.nome + ', ' + jovem.idade + ' anos, ' + (legit() ? 'encaixe ' + numero(forca(jovem), 1) + ' de 20' : 'PA ' + jovem.pa), () => abrirPessoa(jovem));
  if ('Saldo' in v) por(v.Saldo >= 0 ? 'bom' : 'ruim', v.Saldo >= 0 ? '✓' : '!', v.Saldo >= 0 ? 'Contas em dia' : 'Clube no vermelho', 'Saldo de ' + dinheiro(v.Saldo), () => ir('clube'));
  return el('section', { class: 'alertas' }, tituloDoInicio('sino', 'Alertas'), r.length ? r.slice(0, 7) : aviso('Nada pede atenção agora.'));
}

function relatorio(st) {
  if (legit()) return relatorioLegit(st);
  const com = st.filter(x => x.d !== null), geral = mediaDe(com.map(x => x.d)), selo = geral === null ? null : geral >= 3 ? ['Bom', 'bom'] : geral >= -3 ? ['Na média', 'meio'] : ['Fraco', 'ruim'];
  const ordem = [...com].sort((a, b) => b.d - a.d), pontos = x => { const n = Math.round(Math.abs(x.d)); return n === 0 ? 'igual à média da liga' : s(n, 'ponto', 'pontos') + ' de CA ' + (x.d > 0 ? 'acima' : 'abaixo') + ' da média da liga'; };
  const escala = m => (m - 60) / 120 * 100, maiuscula = x => x[0].toUpperCase() + x.slice(1);
  let texto = setores.lendo ? 'Comparando com os outros times da liga...' : 'Não deu para comparar com a liga.';
  if (ordem.length > 1) { const pior = ordem[ordem.length - 1]; texto = 'O ponto forte é ' + ordem[0].artigo + ': ' + pontos(ordem[0]) + '. ' + maiuscula(pior.artigo) + ' é o setor que mais precisa de atenção: ' + pontos(pior) + '.'; }
  return el('section', { class: 'rel' }, tituloDoInicio('analise', 'Relatório do elenco', selo ? el('b', { class: 'selinho ' + selo[1] }, selo[0]) : null), el('div', { class: 'rel2' },
    el('div', {}, st.map(x => el('div', { class: 'setor', title: x.m === null ? '' : 'CA ' + numero(x.m) + (x.liga === null ? '' : ', liga ' + numero(x.liga)) }, el('span', {}, x.nome), trilho(x.m === null ? 0 : escala(x.m), x.n ? x.n[2] : 'fx', x.liga === null ? null : escala(x.liga)), el('b', { class: x.n ? x.n[3] : 'suave' }, x.n ? x.n[1] : x.m === null ? '-' : 'CA ' + numero(x.m)))),
      el('p', { class: 'nota' }, 'CA dos melhores de cada setor.' + (com.length ? ' O risco branco é a média da liga.' : ''))),
    el('div', { class: 'leitura' }, el('p', {}, texto), chip('Ver análise', () => ir('analise')))));
}

function relatorioLegit(st) {
  const ordem = st.filter(x => x.m !== null).sort((a, b) => b.d - a.d), pior = ordem[ordem.length - 1], um = x => x.artigo + ', com ' + numero(x.m, 1) + ' de 20';
  return el('section', { class: 'rel' }, tituloDoInicio('analise', 'Relatório do elenco'), el('div', { class: 'rel2' },
    el('div', {}, st.map(x => el('div', { class: 'setor', title: x.m === null ? '' : 'Encaixe ' + numero(x.m, 1) + ', média do time ' + numero(x.liga, 1) }, el('span', {}, x.nome), trilho(x.m === null ? 0 : x.m * 5, x.n ? x.n[2] : 'fx', x.m === null ? null : x.liga * 5), el('b', { class: x.n ? x.n[3] : 'suave' }, x.n ? x.n[1] : '-'))),
      el('p', { class: 'nota' }, 'Quanto os atributos dos melhores combinam com a posição. O risco branco é a média do seu time.')),
    el('div', { class: 'leitura' }, el('p', {}, ordem.length > 1 ? 'O ponto forte é ' + um(ordem[0]) + '. O setor que mais precisa de atenção é ' + um(pior) + '.' : 'Não deu para ler os atributos do elenco.'), chip('Ver escalação', () => ir('onze')))));
}

function idades(eu) {
  const f = [['Até 20', 0, 20], ['21 a 24', 21, 24], ['25 a 28', 25, 28], ['29 a 32', 29, 32], ['33 ou mais', 33, 99]].map(([n, a, b]) => [n, eu.filter(l => l.idade !== null && l.idade >= a && l.idade <= b).length]), maior = Math.max(1, ...f.map(x => x[1]));
  return el('section', { class: 'idades' }, tituloDoInicio('data', 'Idade do elenco'), el('div', { class: 'barras', role: 'img', 'aria-label': f.map(x => x.join(': ')).join(', ') }, f.map(([n, q]) => el('div', {}, el('b', {}, q), el('i', { estilo: { height: Math.max(3, q / maior * 74) + 'px' } }), el('span', {}, n)))));
}

/** O campinho com as posicoes mais fortes, e as que faltam. */
function posicoesDoTime(eu, medias) {
  const nome = dados.time.formacao.split(' ')[0], vagas = FORMACOES[nome] || FORMACOES['4-2-3-1'], siglas = T().siglas.map(x => x[0]);
  const pos = Object.entries(vagas).map(([z, q]) => {
    const i = siglas.indexOf(z), dele = eu.filter(l => l.jogaEm >> i & 1).sort((a, b) => (forcaEm(b, i) || 0) - (forcaEm(a, i) || 0)), m = mediaDe(dele.slice(0, q).map(l => forcaEm(l, i))), liga = medias[setorDaSigla(z)];
    return { z, i, nome: nomeDaPosicao(i), vagas: q, dele, sobra: dele.length - q, m, cor: !dele.length ? 'f0' : liga === undefined || liga === null ? 'fx' : nivelDe(m - liga)[2] };
  });
  if (legit()) { const media = mediaDe(pos.map(x => x.m)); for (const x of pos) if (x.m !== null) x.cor = nivelLegit(x.m - media)[2]; }
  const fortes = pos.filter(x => x.sobra >= 0).sort((a, b) => b.m - a.m).slice(0, 3), faltam = [...pos].sort((a, b) => a.sobra - b.sobra || (a.m || 0) - (b.m || 0)).slice(0, 3);
  const marca = i => el('i', {}, i + 1), quantas = x => x.dele.length ? s(x.dele.length, 'opção', 'opções') : 'ninguém', cada = { 1: [0], 2: [-17, 17], 3: [-27, 0, 27] };
  return [
    el('section', { class: 'fortes' }, tituloDoInicio('clube', 'Posições mais fortes'), el('div', { class: 'rel2' },
      el('svg', { class: 'campinho', viewBox: '0 0 172 120', role: 'img', 'aria-label': 'Campo com a força de cada posição' }, el('rect', { x: 1, y: 1, width: 170, height: 118, rx: 4 }), el('path', { d: 'M86 1v118M1 34h24v52H1M171 34h-24v52h24' }), el('circle', { class: 'risca', cx: 86, cy: 60, r: 15 }),
        pos.flatMap(x => cada[x.vagas].map(d => el('circle', { class: x.cor, cx: LUGAR[x.z][0], cy: LUGAR[x.z][1] + d, r: 5.5 })))),
      el('div', {}, fortes.map((x, i) => linhaDoInicio(marca(i), x.nome, quantas(x), el('b', { class: 'selinho bom' }, textoDaForca(x.m)), () => abrirPessoa(x.dele[0])))))),
    el('section', { class: 'faltam' }, tituloDoInicio('alvo', 'O que falta'), faltam.map((x, i) => linhaDoInicio(marca(i), x.nome, quantas(x) + (x.m === null ? '' : legit() ? ', encaixe ' + numero(x.m, 1) : ', CA ' + numero(x.m)),
      el('b', { class: 'selinho ' + (x.sobra <= 0 ? 'ruim' : x.sobra === 1 ? 'meio' : '') }, x.sobra <= 0 ? 'Alta' : x.sobra === 1 ? ingles ? 'Medium' : 'Média' : 'Baixa'), () => buscarPosicao([x.z]))), aviso('Contando com a formação ' + (FORMACOES[nome] ? nome : '4-2-3-1') + '. Clique para buscar reforços.'))
  ];
}

function contratos(fim) {
  return el('section', { class: 'risco' }, tituloDoInicio('historico', 'Contratos acabando', fim.length ? el('button', { class: 'limpa', clique: () => marcarNoElenco(fim) }, 'Ver ' + fim.length) : null),
    fim.length ? fim.slice(0, 3).map(l => linhaDoInicio(rosto(l), l.nome, posicoesDe(l), el('b', {}, s(diasAte(l), 'dia', 'dias')), () => abrirPessoa(l, 'contrato'))) : aviso('Ninguém com menos de um ano de contrato.'));
}
