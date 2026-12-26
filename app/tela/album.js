'use strict';
// O album da carreira: uma pagina por temporada, com o melhor time, os destaques, os titulos e o que a pessoa quis lembrar. Os dados vem de app\Album.cs. Nada muda no FM.
const album = { de: null, r: null, erro: '', aba: '', escrita: '' };

function lerAlbum() {
  const a = album, de = dados;
  if (a.de === de) return a.r;
  Object.assign(a, { de, r: null, erro: '', escrita: '' });
  pedir('/api/album').then(r => {
    if (a.de !== de) return;
    // Nome de liga e de taca fica como o jogo escreve.
    for (const p of r.paginas) for (const t of [p.liga, ...p.titulos]) intocaveis.add(t);
    a.r = r;
  }, e => { if (a.de === de) a.erro = e.message; }).then(() => { if (a.de === de) refazer('album'); });
  return null;
}
const relerAlbum = () => { album.de = null; mostrar(); };

// ---------- as contas ----------

const chaveDaPagina = p => p.ano + '|' + p.time;
const maisJogos = p => Math.max(1, ...p.j.map(x => x.jogos));
/** O primeiro pela ordem, entre os que passam. */
const primeiro = (gente, ordem) => [...gente].sort((a, b) => ordem(a, b) || b.jogos - a.jogos || porNome(a, b))[0] || null;
const porNota = (a, b) => b.nota - a.nota;
const quantoCustou = x => x.taxa > 0 ? 'custou ' + dinheiro(x.taxa) : 'chegou de graça';

/** Os destaques da temporada: [titulo, jogador, detalhe]. So entram os que existem. */
function destaquesDa(p) {
  const m = maisJogos(p), com = parte => p.j.filter(x => x.nota && x.jogos >= m * parte);
  const craque = primeiro(com(0.4), porNota), gol = primeiro(p.j.filter(x => x.gols), (a, b) => b.gols - a.gols || a.jogos - b.jogos), passe = primeiro(p.j.filter(x => x.assist), (a, b) => b.assist - a.assist || a.jogos - b.jogos);
  const novo = primeiro(com(0.2).filter(x => x.idade && x.idade <= 21 && x !== craque), porNota), contratado = primeiro(com(0.2).filter(x => x.taxa >= 0), porNota), muro = primeiro(p.j.filter(x => x.grupo === 0 && x.semSofrer), (a, b) => b.semSofrer - a.semSofrer);
  return [['Craque do time', craque, x => 'nota ' + numero(x.nota, 2) + ', ' + s(x.jogos, 'jogo', 'jogos')], ['Artilheiro', gol, x => s(x.gols, 'gol', 'gols') + ' em ' + s(x.jogos, 'jogo', 'jogos')], ['Garçom', passe, x => s(x.assist, 'assistência', 'assistências')],
    ['Paredão', muro, x => s(x.semSofrer, 'jogo sem sofrer gol', 'jogos sem sofrer gol')], ['Revelação', novo, x => x.idade + ' anos, nota ' + numero(x.nota, 2)], ['Contratação do ano', contratado, x => quantoCustou(x) + ', nota ' + numero(x.nota, 2)]].filter(d => d[1]).map(([t, x, f]) => [t, x, f(x)]);
}

/** Os 11 da temporada: [{ z, i, k, q, x, improvisado }], com x null onde nao ha ninguem. Os que o jogo guardou, sem formacao; se nao ha, os da nota. */
function timeDaTemporada(p) {
  const siglas = T().siglas.map(x => x[0]);
  if (p.onze.length) {
    const vagas = p.onze.map(v => ({ z: siglas[v.pos], i: v.pos, lado: v.lado, x: p.j.find(x => x.uid === v.uid) || null })).sort((a, b) => a.lado - b.lado);
    for (const v of vagas) { const iguais = vagas.filter(o => o.z === v.z); v.q = iguais.length; v.k = iguais.indexOf(v); }
    return { formacao: '', vagas };
  }
  const formacao = FORMACOES[p.formacao] ? p.formacao : formacaoDoJogo() || '4-2-3-1', m = maisJogos(p);
  const vagas = Object.entries(FORMACOES[formacao]).flatMap(([z, q]) => Array.from({ length: q }, (_, k) => ({ z, i: siglas.indexOf(z), k, q })));
  const nota = (x, v) => {
    // Quem jogou pouco so entra se nao houver outro.
    const vale = x.nota - (x.jogos < m * 0.3 ? 1 : 0) - (x.jogos < m * 0.1 ? 1 : 0);
    return x.joga >> v.i & 1 ? vale : v.z !== 'GOL' && x.grupo === setorDaSigla(v.z) ? vale - 1.2 : null;
  };
  const quem = distribuir(vagas, p.j.filter(x => x.nota), nota);
  return { formacao, vagas: vagas.map((v, j) => ({ ...v, x: quem[j], improvisado: quem[j] && !(quem[j].joga >> v.i & 1) })) };
}

/** A soma da carreira de cada um no album. */
function somaDaCarreira(paginas) {
  const todos = new Map();
  for (const p of paginas) for (const x of p.j) {
    const t = todos.get(x.uid) || { uid: x.uid, nome: x.nome, jogos: 0, gols: 0, assist: 0, anos: 0 };
    t.jogos += x.jogos; t.gols += x.gols; t.assist += x.assist; t.anos++;
    todos.set(x.uid, t);
  }
  return [...todos.values()];
}

// ---------- as pecas ----------

/** O nome dele; se ainda esta no clube, abre a ficha. */
const nomeNoAlbum = x => { const l = doClubeTodo().find(y => y.uid === x.uid); return l ? el('button', { class: 'nomealbum', clique: () => abrirPessoa(l) }, x.nome) : el('span', { class: 'nomealbum' }, x.nome); };
const figurinha = (titulo, x, detalhe) => el('div', { class: 'figurinha' }, rosto(x, 'medio'), el('div', {}, el('small', {}, titulo), nomeNoAlbum(x), suave(detalhe)));
const colocacao = p => p.posicao === 1 && !p.aberta ? 'Campeão da ' + p.liga : p.posicao > 0 ? p.posicao + 'º na ' + p.liga : p.liga;
const taca = t => el('span', { class: 'taca' }, icone('album'), t);

async function chamarQuemSaiu() {
  const x = await escolher('Chamar quem já saiu', 'Nome do jogador', async t => {
    const r = await pedir('/api/buscar?nome=' + encodeURIComponent(t));
    return r.curto ? 'Digite pelo menos 3 letras. Serve para vendidos e emprestados que o jogo não lista mais; quem parou de jogar pode não aparecer.' : r.linhas.map(l => ({ ...l, detalhe: [l.idade + ' anos', l.posicoes, l.clube].join(', ') }));
  });
  if (x) await mudarChamado(x.uid, true);
}
async function mudarChamado(uid, sim) {
  try { await pedir('/api/album', { uid, sim }); if (sim) album.aba = ''; relerAlbum(); } catch (e) { await perguntar(e.message, 'Entendi'); }
}

function lembranca(p) {
  const estado = el('span', { class: 'suave', role: 'status' }, album.escrita === chaveDaPagina(p) ? 'Guardada' : ''), campo = el('textarea', { class: 'cx', rows: 5, maxlength: 2000, 'aria-label': 'Sua lembrança desta temporada', placeholder: 'O gol do título, a virada, aquela contratação...', 'data-f': 'lembranca' });
  campo.value = p.lembranca;
  const guardar = async () => {
    if (campo.value.trim() === p.lembranca) return;
    try { await pedir('/api/album', { ano: p.ano, time: p.time, texto: campo.value }); p.lembranca = campo.value.trim(); album.escrita = chaveDaPagina(p); encher(estado, 'Guardada'); estado.className = 'suave'; }
    catch (e) { encher(estado, e.message); estado.className = 'ruim'; }
  };
  // Guarda sozinha pouco depois da ultima letra: fechar a janela nao perde o texto.
  campo.addEventListener('input', () => { encher(estado, ''); clearTimeout(album.espera); album.espera = setTimeout(guardar, 1200); });
  campo.addEventListener('change', guardar);
  return el('section', { class: 'lembranca' }, el('h2', {}, 'Sua lembrança'), campo, el('div', { class: 'fim' }, estado, chip('Guardar', guardar, { class: 'chip menor' })));
}

// ---------- uma temporada ----------

function paginaDoAlbum(p) {
  const capa = el('div', { class: 'capa toda' + (p.titulos.length ? ' ouro' : '') }, el('b', { class: 'ano' }, p.ano), el('div', {}, el('b', {}, p.clube), suave(colocacao(p))),
    el('div', { class: 'tacas' }, p.aberta ? el('b', { class: 'selinho meio' }, 'Em andamento') : null, p.titulos.map(taca)));
  if (!p.j.length && p.aberta) return [capa, el('section', { class: 'toda' }, el('h2', {}, 'A temporada ainda não começou'), aviso('O time e os destaques aparecem depois do primeiro jogo que não seja amistoso.')), lembranca(p)];
  if (!p.j.length) return [capa, el('section', { class: 'toda' }, el('h2', {}, 'Ninguém desta temporada ainda está no clube'), aviso('O jogo guarda os 18 principais de cada temporada, mas não guardou os desta. Chame pelo nome quem jogou com você nesta época.'), el('div', { class: 'chips' }, chip('Chamar quem já saiu', chamarQuemSaiu))), lembranca(p)];
  const t = timeDaTemporada(p), vazias = t.vagas.filter(v => !v.x).length, doHistorico = p.j.filter(x => x.liga && !x.tudo).length, quaseTudo = p.j.filter(x => x.tudo).length;
  const sobrenome = n => { const w = n.split(',')[0].split(' '); return w.length > 1 ? w.slice(1).join(' ') : w[0]; }, lugar = { 1: [0], 2: [-20, 20], 3: [-30, 0, 30] };
  const noCampo = v => {
    const [a, b] = LUGAR[v.z], onde = { left: a / 172 * 100 + '%', top: (b + (lugar[v.q] || lugar[3])[Math.min(v.k, 2)]) / 120 * 100 + '%' };
    return !v.x ? el('span', { class: 'vaga vaziinha', estilo: onde }, el('i', { class: 'rosto medio' }, '?'), el('small', {}, v.z))
      : el('span', { class: 'vaga' + (v.improvisado ? ' fora' : ''), estilo: onde, title: v.x.nome + ', ' + nomeDaPosicao(v.i) }, rosto(v.x, 'medio'), el('b', {}, sobrenome(v.x.nome)), el('small', {}, v.z + ' ', el('u', {}, numero(v.x.nota, 2))));
  };
  return [capa,
    el('div', { class: 'pilha' }, el('div', { class: 'gramado' }, riscasDoCampo(), t.vagas.map(noCampo)),
      aviso(!t.formacao ? 'O time da temporada, como o jogo guardou.' : ['O time da temporada, pela nota média, no ' + t.formacao + '. ', vazias === 1 ? 'Falta 1 lugar: o jogo não lista quem já saiu do clube.' : vazias ? 'Faltam ' + vazias + ' lugares: o jogo não lista quem já saiu do clube.' : '']),
      vazias && t.formacao ? el('div', { class: 'chips' }, chip('Chamar quem já saiu', chamarQuemSaiu, { class: 'chip menor' })) : null, lembranca(p)),
    el('div', { class: 'pilha' }, el('section', { class: 'destaques' }, el('h2', {}, 'Destaques'), destaquesDa(p).map(d => figurinha(...d))),
      el('section', { class: 'grade doano' }, el('h2', {}, 'Quem jogou'), el('table', {}, el('thead', {}, el('tr', {}, el('th', {}, 'Jogador'), [['Jogos', 'Jogos'], ['Gols', 'Gols'], ['Assist.', 'Assistências'], ['Nota', 'Nota média']].map(([n, d]) => el('th', { class: 'n', title: d }, n)))),
        el('tbody', {}, [...p.j].sort((a, b) => b.jogos - a.jogos || porNome(a, b)).map(x => el('tr', {}, el('td', {}, nomeNoAlbum(x)), [x.jogos, x.gols, x.assist].map(v => el('td', { class: 'n' }, numero(v))), el('td', { class: 'n' }, x.nota ? numero(x.nota, 2) : '-'))))),
        quaseTudo ? aviso(['De ' + quaseTudo + ' jogadores conta todas as competições, menos nas assistências e nos jogos sem sofrer gol, que são só da liga. ', doHistorico ? 'Dos outros, só a liga.' : '']) : doHistorico === 0 ? null : aviso(doHistorico === p.j.length ? 'Do histórico do jogo: contam só os jogos da liga.' : doHistorico === 1 ? 'De 1 jogador vem do histórico do jogo, que conta só a liga.' : 'De ' + doHistorico + ' jogadores vem do histórico do jogo, que conta só a liga.')))];
}

// ---------- a carreira inteira ----------

function carreiraNoAlbum(r) {
  const ps = r.paginas, todos = somaDaCarreira(ps), tacas = new Map(), um = (campo, texto) => { const x = primeiro(todos.filter(t => t[campo]), (a, b) => b[campo] - a[campo]); return x && [x, texto(x)]; };
  for (const p of ps) for (const t of p.titulos) tacas.set(t, [...(tacas.get(t) || []), p.ano]);
  const linhas = ps.flatMap(p => p.j.map(x => ({ x, p, m: maisJogos(p) }))), total = [...tacas.values()].reduce((n, a) => n + a.length, 0), naTemporada = (serve, ordem) => primeiro(linhas.filter(serve).map(l => ({ ...l.x, ano: l.p.ano })), ordem);
  const maisGols = naTemporada(l => l.x.gols, (a, b) => b.gols - a.gols), maisPasses = naTemporada(l => l.x.assist, (a, b) => b.assist - a.assist), melhorNota = naTemporada(l => l.x.nota && l.x.jogos >= l.m * 0.4, porNota), cara = naTemporada(l => l.x.taxa > 0, (a, b) => b.taxa - a.taxa);
  const recordes = [['Mais jogos', um('jogos', x => s(x.jogos, 'jogo', 'jogos') + ' em ' + s(x.anos, 'temporada', 'temporadas'))], ['Maior artilheiro', um('gols', x => s(x.gols, 'gol', 'gols') + ' em ' + s(x.jogos, 'jogo', 'jogos'))], ['Maior garçom', um('assist', x => s(x.assist, 'assistência', 'assistências'))],
    ['Mais gols numa temporada', maisGols && [maisGols, s(maisGols.gols, 'gol', 'gols') + ', ' + maisGols.ano]], ['Mais assistências numa temporada', maisPasses && [maisPasses, s(maisPasses.assist, 'assistência', 'assistências') + ', ' + maisPasses.ano]],
    ['Melhor temporada', melhorNota && [melhorNota, 'nota ' + numero(melhorNota.nota, 2) + ', ' + melhorNota.ano]], ['Contratação mais cara', cara && [cara, dinheiro(cara.taxa) + ', ' + cara.ano]]].filter(x => x[1]);
  const num = (n, v) => el('div', { class: 'num' }, el('span', {}, n), el('b', {}, v)), melhor = [...ps].sort((a, b) => b.titulos.length - a.titulos.length || (a.posicao || 99) - (b.posicao || 99))[0];
  return [
    el('div', { class: 'nums toda' }, num('Temporadas', ps.length), num('Títulos', total), num('Jogadores no álbum', todos.length), melhor && melhor.titulos.length ? num('Melhor temporada do clube', melhor.ano) : null),
    el('div', { class: 'pilha' }, secao('Temporadas', ps.map(p => el('button', { class: 'temporada', 'data-f': 'ano' + chaveDaPagina(p), clique: () => { album.aba = chaveDaPagina(p); mostrar(); } }, el('b', {}, p.ano), el('span', {}, p.clube, el('small', {}, colocacao(p) + (p.aberta ? ', em andamento' : ''))), p.titulos.length ? el('span', { class: 'taca' }, icone('album'), s(p.titulos.length, 'título', 'títulos')) : null))),
      secao('Quem já saiu do clube', aviso('Os 18 principais de cada temporada já estão aqui, mesmo quem foi vendido ou parou. Se faltou alguém, chame pelo nome.'), el('div', { class: 'chips' }, r.chamados.map(x => chip([el('span', {}, x.nome), ', ', x.temporadas ? s(x.temporadas, 'temporada', 'temporadas') : 'não jogou com você', ' ×'], () => mudarChamado(x.uid, false), { class: 'chip menor', title: 'Tirar do álbum' })), chip('Chamar quem já saiu', chamarQuemSaiu, { class: 'chip menor' })))),
    el('div', { class: 'pilha' }, total ? secao('Sala de troféus', [...tacas].sort((a, b) => b[1].length - a[1].length).map(([nome, anos]) => el('div', { class: 'trofeu' }, icone('album', 'icg'), el('span', {}, nome, el('small', {}, [...anos].reverse().join(', '))), el('b', {}, anos.length + '×')))) : null,
      recordes.length ? el('section', { class: 'destaques' }, el('h2', {}, 'Recordes'), recordes.map(([t, [x, d]]) => figurinha(t, x, d)), aviso('Das temporadas que o app não acompanhou, contam só a liga as assistências e os números de quem não foi um dos 18 principais.')) : null)];
}

telas.album = () => {
  const r = lerAlbum(), topo = [quem('Álbum da carreira', 'As suas temporadas, com o melhor time, os destaques e o que você quiser lembrar. Nada muda no FM.')];
  if (!r) return { topo, classe: 'vazio', corpo: album.erro ? vazio('Não deu para abrir o álbum', album.erro, el('p', {}, chip('Tentar de novo', relerAlbum))) : vazio('Abrindo o álbum', 'O jogo está contando o passado de cada jogador. Na primeira vez, leva até 1 minuto.') };
  if (!r.paginas.length) return { topo, classe: 'vazio', corpo: vazio('O álbum ainda está em branco', 'A primeira página aparece depois do primeiro jogo da temporada. Passe os dias no FM e clique em Atualizar números.') };
  const p = r.paginas.find(x => chaveDaPagina(x) === album.aba), repete = ano => r.paginas.filter(x => x.ano === ano).length > 1;
  if (!p) album.aba = '';
  return { chave: album.aba, topo, classe: 'album', sub: partesDaTela([['Carreira', ''], ...r.paginas.map(x => [x.ano + (repete(x.ano) ? ', ' + x.clube : ''), chaveDaPagina(x)])], album.aba, v => { album.aba = v; mostrar(); }), corpo: p ? paginaDoAlbum(p) : carreiraNoAlbum(r) };
};
