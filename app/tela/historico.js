'use strict';
// Tudo o que o editor gravou neste PC, do registro que o mod escreve, com o valor de antes; e a tela da ligacao com o jogo.
const passado = { quais: 'tudo', linhas: null, erro: '', mensagem: '', ruim: false, ocupado: false, vez: 0 };

function lerPassado() {
  const vez = ++passado.vez;
  pedir('/api/historico').then(r => { if (vez === passado.vez) Object.assign(passado, { linhas: r.linhas, erro: '' }); }, e => { passado.erro = e.message; }).then(() => { if (vez === passado.vez) refazer('historico'); });
}

/** As mudancas de uma gravacao, como se leem: [campo, texto]. O que muda junto (ano e dia) vira uma linha so. */
function mudancasLidas(h) {
  const tipo = h.tipo === 'estadio' ? 'clube' : h.tipo, r = [], tem = c => h.mudancas.some(m => m.campo === c);
  if (h.mudancas.some(m => m.campo.startsWith('Lesao'))) r.push(['Lesão', 'prazo mudado']);
  if (h.mudancas.some(m => /^Ite[mn]/.test(m.campo))) r.push(['Bônus e cláusulas', 'mudados']);
  for (const { campo, de, para } of h.mudancas) {
    if (campo.startsWith('Lesao') || /^Ite[mn]/.test(campo) || (campo === 'FimDia' && tem('FimAno')) || (campo === 'NascDia' && tem('NascAno')) || (/^(Lista|Motivo)/.test(campo) && tem('Situacao')) || (['Sentados', 'Limite', 'Expansao'].includes(campo) && tem('Capacidade'))) continue;
    if (campo.startsWith('Carac')) {
      const byte = Number(campo.slice(5)), mudou = T().temas.flatMap(t => t.itens).filter(([b]) => b >> 3 === byte && ((de ^ para) >> (b & 7) & 1));
      for (const [b, n] of mudou) r.push([para >> (b & 7) & 1 ? 'Ganhou' : 'Perdeu', n]);
    } else r.push([nomeDoCampo(campo), campo === 'Clube' ? 'transferido' : legit() && (campo === 'CA' || campo === 'PA') ? 'mudado' : valorDoCampo(tipo, campo, de) + ' → ' + valorDoCampo(tipo, campo, para)]);
  }
  return r;
}

telas.historico = () => {
  const p = passado;
  if (naTela !== 'historico|') { p.mensagem = ''; setTimeout(lerPassado, 0); }
  const topo = [quem('Histórico', 'O que o editor gravou neste PC, em todos os saves, com o valor de antes.'), el('div', { class: 'chips' }, opcoes([['Tudo', 'tudo'], ['Jogadores', 'jogador'], ['Clube e comissão', 'clube']], p.quais, v => { p.quais = v; mostrar(); }, 'h')), chip('Voltar o save inteiro', () => ir('conexao'))];
  if (!p.linhas) return { topo, classe: 'vazio', corpo: p.erro ? vazio('Não deu para ler o histórico', p.erro) : el('p', { role: 'status' }, 'Lendo o registro...') };
  const ls = p.linhas.filter(h => p.quais === 'tudo' || (h.tipo === 'jogador') === (p.quais === 'jogador'));
  if (!ls.length) return { topo, classe: 'vazio', corpo: vazio('Nada gravado aqui ainda', 'Quando você gravar uma mudança, ela aparece nesta tela.') };
  const quando = t => t.slice(8, 10) + '/' + t.slice(5, 7) + ' às ' + t.slice(11, 16);
  return { topo, classe: 'cheia', corpo: [p.mensagem ? el('p', { class: 'nota ' + (p.ruim ? 'ruim' : 'alto'), role: 'status' }, p.mensagem) : aviso('Desfazer devolve os valores de antes, se eles ainda forem os que o editor gravou.'),
    el('section', { class: 'grade historia', 'data-rola': 'historia' }, el('table', {}, el('thead', {}, el('tr', {}, ['Quando', 'Quem', 'O que mudou', ''].map(t => el('th', {}, t)))), el('tbody', {}, ls.map(h => {
      const m = mudancasLidas(h);
      return el('tr', {}, el('td', { class: 'quando suave' }, quando(h.quando)), el('td', {}, h.tipo === 'jogador' ? el('button', { clique: () => abrirPeloUid(h) }, h.nome) : h.nome), el('td', {}, m.slice(0, 6).map(([c, t]) => el('div', {}, suave(c + ': '), t)), m.length > 6 ? suave('e mais ' + (m.length - 6)) : null),
        el('td', { class: 'n' }, h.tipo === 'jogador' || h.tipo === 'clube' ? chip('Desfazer', () => desfazer(h, m), { class: 'chip menor', disabled: p.ocupado }) : null));
    }))))] };
};

/** Acha neste save alguem do historico, pelo UID. */
async function acharPeloUid(uid) {
  const daqui = dados.elenco.find(l => l.uid === uid);
  if (daqui) return daqui;
  const r = await pedir('/api/pessoa?uid=' + uid);
  if (!r.linhas.length) throw new Error('Este jogador não está neste save.');
  return r.linhas[0];
}

const avisarNoPassado = (mensagem, ruim) => { Object.assign(passado, { mensagem, ruim, ocupado: false }); refazer('historico'); };
const abrirPeloUid = h => acharPeloUid(h.uid).then(l => abrirPessoa(l), e => avisarNoPassado(e.message, true));

async function desfazer(h, lidas) {
  const texto = 'Desfazer em ' + h.nome + ': ' + lidas.slice(0, 4).map(x => x[0].toLowerCase()).join(', ') + (lidas.length > 4 ? ' e mais ' + (lidas.length - 4) : '') + '. Confirmar?';
  if (!await perguntar(texto, 'Desfazer', 'Cancelar')) return;
  Object.assign(passado, { ocupado: true, ruim: false, mensagem: 'Desfazendo em ' + h.nome + '. Leva alguns segundos...' });
  refazer('historico');
  try {
    let r;
    if (h.tipo === 'clube') {
      const c = (await pedir('/api/clubes?nome=' + encodeURIComponent(h.nome))).linhas.find(x => x.uid === h.uid);
      if (!c) throw new Error('Este clube não está neste save.');
      r = await voltarAtras([{ tipo: 'clube', id: c.id, uid: c.uid, nome: h.nome, mudancas: h.mudancas }], () => {});
      resumoDoClube = null;
    } else {
      const l = await acharPeloUid(h.uid);
      if (h.mudancas[0].campo === 'Clube') {
        const { de, para } = h.mudancas[0], pedido = { id: l.pessoa, uid: h.uid, clube: de }, ficha = await lerFicha('jogador', l.pessoa, h.uid);
        if (Number(ficha.infos.clubeUid) !== para) throw new Error('Ele já não está no clube para onde foi.');
        let t = await pedir('/api/transferir', pedido);
        if (t.semCopia) { if (!await semCopia(t.semCopia)) { avisarNoPassado('', false); return; } t = await pedir('/api/transferir', { ...pedido, semCopia: true }); }
        r = { certos: [1], erros: [] };
      } else r = await voltarAtras([{ tipo: 'jogador', id: l.pessoa, uid: h.uid, nome: h.nome, mudancas: h.mudancas }], () => {});
    }
    avisarNoPassado(r.erros.length ? r.erros.join(' ') : r.certos.length ? 'Desfeito em ' + h.nome + '. Salve o jogo para manter.' : '', r.erros.length > 0);
    lerPassado();
  } catch (e) { avisarNoPassado(e.message, true); }
}
