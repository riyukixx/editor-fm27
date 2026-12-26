'use strict';
// O menu, a leitura do jogo e a vigia da ligacao com o FM. Vem por ultimo: usa tudo dos outros arquivos.
const MENU = [['inicio', 'Início'], ['jogadores', 'Jogadores'], ['elenco', 'Elenco'], ['onze', 'Escalação'], ['buscar', 'Buscar'], ['comparar', 'Comparar'], ['treino', 'Treino'], ['fornada', 'Base'], ['clube', 'Clube'], ['analise', 'Análise'], ['album', 'Álbum'], ['historico', 'Histórico'], ['conexao', 'Conexão']];
let lendo = false, ligado = false, problema = '', versoes = {}, desenhado = '';

/** O menu e o quadro de ligacao, sem mexer no meio da tela. redesenhar: refaz tambem a tela de quem ainda nao leu o jogo. */
function marcar(redesenhar) {
  const sujo = { jogadores: porGravar('jogador').length, clube: porGravar('clube').length + porGravar('comissao').length, treino: porAplicar() };
  const passou = dados && F && F.infos && F.infos.hoje && F.infos.hoje !== dados.hoje, estado = JSON.stringify([tela, !!dados, sujo, lendo, ligado, problema, passou, dados && dados.hora, legit(), ingles, refazendo()]), igual = estado === desenhado;
  if (!igual) {
    desenhado = estado;
    const foco = document.activeElement && document.activeElement.dataset.f;
    encher($('menu'), MENU.map(([t, nome]) => el('button', { 'aria-pressed': tela === t, 'data-f': 'menu' + t, disabled: !dados && t !== 'conexao' && t !== 'inicio', clique: () => ir(t) }, icone(t), nome, sujo[t] ? PONTO() : null)));
    encher($('modo'), [botaoLegit(), botaoIdioma()]);
    if (foco && (foco.startsWith('menu') || foco === 'legit' || foco.startsWith('idioma'))) { const b = document.querySelector('[data-f="' + foco + '"]'); if (b) b.focus(); }
    $('atualizar').disabled = lendo || refazendo();
    $('atualizar').textContent = tr(lendo ? 'Lendo o jogo...' : 'Atualizar números');
    encher($('estado'), [el('b', { class: ligado ? 'alto' : 'ruim' }, refazendo() ? 'Refazendo os mapas' : ligado ? 'Ligado ao FM' : 'Sem ligação'), dados ? passou ? 'O dia mudou no jogo. Atualize os números.' : dados.dia + ', lido às ' + dados.hora : 'Clique para ver']);
  }
  if (!dados && (!igual || redesenhar === true)) semDados();
}

/** Antes da primeira leitura: o que esta acontecendo, ou o que falta fazer. */
function semDados() {
  for (const q of ['lista', 'topo', 'sub', 'edicao', 'rodape', 'abas']) $(q).hidden = true;
  $('meio').classList.add('sem');
  if (tela === 'conexao') { const t = telas.conexao(); corpo.className = t.classe; encher(corpo, t.corpo); return; }
  corpo.className = 'vazio';
  encher(corpo, lendo ? vazio('Lendo o jogo', 'Os números do elenco levam alguns segundos.') : vazio(problema ? 'Sem ligação com o FM' : 'Procurando o FM...', problema));
}

// ---------- voltar o save ----------

let copias = null; // { chave, r, erro, ocupado, mensagem, ruim }

function lerCopias() {
  const chave = ligado + problema; // com o FM aberto nao da para voltar: rele quando ele abre ou fecha
  if (copias && (copias.chave === chave || copias.ocupado)) return;
  const c = copias = { r: null, erro: '', mensagem: copias ? copias.mensagem : '', ruim: copias ? copias.ruim : false, ocupado: false, chave };
  pedir('/api/copias').then(r => { c.r = r; }, e => { c.erro = e.message; }).then(() => { if (copias === c) refazer('conexao'); });
}

/** '2026-12-24 21:37' como se le: 24/12/2026 às 21:37. */
const naHora = q => q.slice(8, 10) + '/' + q.slice(5, 7) + '/' + q.slice(0, 4) + ' às ' + q.slice(11);

function secaoDasCopias() {
  lerCopias();
  const c = copias, r = c.r, saves = r ? [...new Set(r.linhas.map(l => l.save))] : [];
  return el('section', { class: 'toda copias' }, el('h2', {}, 'Cópias do save'), c.mensagem ? el('p', { class: 'nota ' + (c.ruim ? 'ruim' : 'alto'), role: 'status' }, c.mensagem) : null,
    !r ? aviso(c.erro || 'Procurando as cópias...', c.erro ? 'ruim' : '') : !r.linhas.length ? aviso('Nenhuma ainda. O mod faz uma antes da primeira gravação em cada save.') : [
      aviso(r.fmAberto ? 'Para voltar o save para uma destas versões, feche o FM primeiro.' : 'Volta o save inteiro, com tudo o que havia nele, também o que não veio do editor. O save de agora vira uma cópia: dá para se arrepender.', r.fmAberto ? 'mudou' : ''),
      saves.map(s => [el('h2', {}, s), r.linhas.filter(l => l.save === s).map(l => el('div', { class: 'copia' }, el('span', {}, 'Salvo no FM em ' + naHora(l.quando), el('small', {}, (l.trocado ? 'Guardada ao voltar o save' : 'Feita antes de o editor gravar') + ', ' + numero(l.mb) + ' MB')),
        l.igual ? suave('igual ao save de agora') : chip('Voltar para esta', () => voltarSave(l), { class: 'chip menor', disabled: r.fmAberto || c.ocupado, 'data-f': 'copia' + l.arquivo })))])]);
}

async function voltarSave(l) {
  if (!await perguntar('Voltar o save ' + l.save + ' para como estava em ' + naHora(l.quando) + '?' + (l.agora ? ' O save de agora, de ' + naHora(l.agora) + ', fica guardado nesta lista.' : ''), 'Voltar o save', 'Cancelar')) return;
  const c = copias;
  Object.assign(c, { ocupado: true, ruim: false, mensagem: 'Copiando. Leva alguns segundos...' });
  refazer('conexao');
  try {
    await pedir('/api/voltar', { arquivo: l.arquivo });
    c.mensagem = 'Pronto. Abra o FM e carregue o save ' + l.save + '.';
    // O que estava na tela era do save de antes.
    dados = F = P = clube = null;
    fichas.clear();
    abertas.length = 0;
  } catch (e) { c.mensagem = e.message; c.ruim = true; }
  c.ocupado = false;
  c.chave = '';
  refazer('conexao');
}

telas.conexao = () => {
  const linhas = [['Football Manager', ligado ? 'ligado' : 'sem ligação', ligado ? 'alto' : 'ruim'], ['Mod', versoes.mod || '-'], ['App', versoes.app || '-']];
  if (dados) linhas.push(['Save', dados.save], ['Dia no jogo', dados.dia], ['Números lidos às', dados.hora], ['Edição', dados.semMemoria ? 'bloqueada' : 'liberada', dados.semMemoria ? 'ruim' : 'alto']);
  return { classe: 'dupla', topo: [quem('Conexão', 'O app conversa com o mod instalado no FM. Os dois só funcionam juntos, neste PC.')], corpo: [
    secao('Agora', linhas.map(([n, v, c]) => dado(n, v, c)), problema ? aviso(problema, 'ruim') : null, dados && dados.semMemoria ? aviso(dados.semMemoria + (dados.semMemoria.includes('atualizado') ? ' Refaça os mapas aqui embaixo.' : ''), 'ruim') : null),
    secao('Como funciona', ['Abra o FM e carregue o save. O app se liga sozinho.', 'Depois de passar os dias, clique em Atualizar números.', 'O mod guarda uma cópia do save antes da primeira gravação e confere cada valor antes de mudar.', 'O que você grava só fica se você salvar o jogo no FM.', 'Quando o FM recebe atualização, a edição fica bloqueada até você refazer os mapas, aqui nesta tela.'].map(t => el('p', { class: 'frase' }, t))), secaoDosMapas(), secaoDasCopias()] };
};

/** Depois de reler, os numeros internos das pessoas podem ser outros: acha de novo cada um pelo UID. */
async function reencontrar(p) {
  try { const l = await acharPeloUid(p.uid); p.pessoa = l.pessoa; p.nome = l.nome; return true; } catch (e) { return false; }
}

async function ler() {
  if (lendo || refazendo()) return;
  if ([...fichas.values()].some(f => f.gravando) || quadro.ocupado || passado.ocupado || treino.ocupado) return;
  const sujas = porGravar();
  if (sujas.length && !await perguntar('Há mudanças não gravadas em ' + sujas.map(f => f.infos.nome).join(', ') + '. Atualizar os números descarta todas.', 'Atualizar', 'Voltar')) return;
  if (porAplicar() && !await perguntar('Há mudanças de treino por aplicar. Atualizar os números descarta todas.', 'Atualizar', 'Voltar')) return;
  lendo = true;
  problema = '';
  marcar();
  let novo = null;
  try { novo = await pedir('/api/atualizar'); ligado = true; } catch (e) { problema = e.message; }
  if (novo) {
    const outro = !dados || dados.save !== novo.save;
    dados = novo;
    fichas.clear();
    F = null;
    ligasLidas.clear();
    resumoDoClube = equipe = membro = duelo = null;
    estudo.liga = '';
    Object.assign(quadro, { mensagem: '', feito: null, marcados: new Set() });
    lateral.achados = null;
    if (outro) { abertas.length = 0; P = null; par[0] = par[1] = null; clube = null; onze.formacao = ''; onze.fora.clear(); }
    else {
      const ficam = await Promise.all(abertas.map(reencontrar));
      for (let i = abertas.length - 1; i >= 0; i--) if (!ficam[i]) abertas.splice(i, 1);
      if (P && !abertas.includes(P)) P = abertas[0] || null;
      for (const q of [0, 1]) if (par[q] && !await reencontrar(par[q])) par[q] = null;
    }
    if (lateral.onde !== 'elenco') procurarNaLista();
  }
  lendo = false;
  mostrar();
  desenharAbas();
  if (!novo && dados) corpo.prepend(el('p', { class: 'faixa-aviso toda', role: 'alert' }, problema));
}

async function vigiar() {
  if (!lendo && !refazendo()) {
    const antes = ligado;
    try { versoes = await pedir('/api/estado'); ligado = true; if (!antes) problema = ''; }
    catch (e) { ligado = false; problema = e.message; }
    if (ligado && !antes && !dados) await ler(); // o FM acabou de aparecer
    else { marcar(); if (antes !== ligado) refazer('conexao'); }
  }
  setTimeout(vigiar, 5000);
}

$('atualizar').addEventListener('click', ler);
$('estado').addEventListener('click', () => ir('conexao'));
addEventListener('beforeunload', e => { if (porGravar().length || porAplicar() || refazendo()) e.preventDefault(); });
lerPrefs().then(() => { marcar(); vigiar(); });
