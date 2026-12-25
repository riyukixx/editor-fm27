'use strict';
// Os mapas do jogo, na tela Conexao: quais servem para esta versao do FM e o botao que refaz os que faltam.

let mapas = null; // { chave, r, erro, mensagem }
const refazendo = () => !!(mapas && mapas.r && mapas.r.rodando);
const NO_PASSO = { fila: ['na fila', ''], fazendo: ['medindo...', 'medio'], passou: ['pronto', 'alto'], parte: ['faltou uma parte', 'medio'], falhou: ['não passou', 'ruim'], pulou: ['depende de outro que não passou', 'ruim'], outro: ['falta outro save', 'medio'] };

function lerMapas() {
  const chave = String(ligado);
  if (mapas && mapas.chave === chave) return;
  mapas = { chave, r: mapas && mapas.r, erro: '', mensagem: '' };
  if (ligado) buscarMapas();
}

async function buscarMapas() {
  const m = mapas;
  try { m.r = await pedir('/api/mapas'); m.erro = ''; } catch (e) { m.erro = e.message; }
  if (mapas !== m) return;
  refazer('conexao');
  if (refazendo()) setTimeout(buscarMapas, 1500);
  else if (m.andou) { m.andou = false; marcar(); if (!m.r.erro) ler(); }
}

async function comecarMapas() {
  if (porGravar().length || porAplicar()) { mapas.mensagem = 'Grave ou descarte as mudanças abertas antes.'; refazer('conexao'); return; }
  if (!await perguntar('O app vai medir a memória do jogo de novo. Leva de 7 a 15 minutos, conforme o tamanho do save, e não muda nada no seu save. Antes: o FM precisa estar aberto com um save seu recém-carregado, sem nenhuma edição. Prefira o do clube maior. Enquanto ele mede, não mexa no jogo nem no app.', 'Começar', 'Cancelar')) return;
  mapas.mensagem = '';
  try { mapas.r = await pedir('/api/refazer', {}); mapas.andou = true; setTimeout(buscarMapas, 1000); } catch (e) { mapas.mensagem = e.message; }
  marcar();
  refazer('conexao');
}

async function pararMapas() {
  try { await pedir('/api/parar', {}); } catch (e) { mapas.mensagem = e.message; refazer('conexao'); }
}

function secaoDosMapas() {
  lerMapas();
  const m = mapas, r = m.r;
  if (!r) return secao('Mapas do jogo', aviso(m.erro || (ligado ? 'Conferindo os mapas...' : 'Abra o FM para conferir.'), m.erro ? 'ruim' : ''));
  const correu = r.linhas.filter(l => l.passo), mostra = correu.length ? correu : r.linhas.filter(l => l.estado !== 'ok'), feitos = correu.filter(l => l.passo !== 'fila' && l.passo !== 'fazendo').length;
  return el('section', { class: 'toda copias' }, el('h2', {}, 'Mapas do jogo'),
    m.mensagem || r.erro ? el('p', { class: 'nota ruim', role: 'alert' }, m.mensagem || r.erro) : null,
    r.rodando ? el('p', { class: 'nota', role: 'status' }, 'Medindo há ' + (r.segundos < 60 ? s(r.segundos, 'segundo', 'segundos') : s(Math.floor(r.segundos / 60), 'minuto', 'minutos')) + (correu.length ? ': ' + feitos + ' de ' + correu.length + ' medidos' : '') + '. Não mexa no jogo.') : r.fim ? el('p', { class: 'nota alto', role: 'status' }, r.fim) : null,
    !r.faltam ? aviso('Os ' + r.linhas.length + ' mapas são desta versão do FM. Não há nada para refazer.')
      : !r.rodando ? aviso('Dizem ao app onde cada valor fica na memória do jogo, e só valem para uma versão do FM. ' + (r.faltam === 1 ? 'Falta 1' : 'Faltam ' + r.faltam) + ' de ' + r.linhas.length + '.' + (r.temComando ? '' : ' Para refazer, falta a pasta medidor, que vem junto com o app.')) : null,
    mostra.map(l => el('div', { class: 'copia' }, el('span', {}, l.nome, l.dica && l.passo !== 'passou' && !r.rodando ? el('small', {}, l.dica) : null, l.motivo && (l.passo === 'parte' || !l.dica) ? el('small', {}, l.passo === 'parte' ? 'Ficou de fora: ' + l.motivo + '.' : l.motivo.replace(/^fail: /, '')) : null),
      l.passo ? el('span', { class: NO_PASSO[l.passo][1] }, NO_PASSO[l.passo][0]) : suave(l.estado === 'velho' ? 'de outra versão' : l.estado === 'parte' ? 'falta uma parte' : 'falta'))),
    r.rodando ? el('div', { class: 'chips' }, chip('Cancelar', pararMapas, { 'data-f': 'pararmapas' })) : r.pode ? el('div', { class: 'chips' }, chip('Refazer o que falta', comecarMapas, { 'data-f': 'refazermapas' })) : null);
}
