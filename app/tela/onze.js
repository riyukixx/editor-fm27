'use strict';
// Meus 11 ideais: quem jogar em cada lugar da formacao, pelos atributos que a posicao pede, e onde o elenco esta mais fraco. So le.
const onze = { formacao: '', lesionados: false, fora: new Set() };

/** Quem fica com cada vaga para a soma dos encaixes ser a maior possivel. nota(l, vaga) devolve um numero ou null. Resolve por conjuntos de vagas ja preenchidas. */
function distribuir(vagas, gente, nota) {
  const cheio = 1 << vagas.length, passos = [];
  let melhor = new Float64Array(cheio).fill(-Infinity);
  melhor[0] = 0;
  for (const l of gente) {
    const notas = vagas.map(v => nota(l, v)), novo = melhor.slice(), quem = new Int8Array(cheio).fill(-1);
    for (let m = 0; m < cheio; m++) {
      if (melhor[m] === -Infinity) continue;
      for (let v = 0; v < vagas.length; v++) {
        // Os 100 pontos por vaga: antes de tudo, nao deixar lugar vazio.
        if (m >> v & 1 || notas[v] === null) continue;
        const soma = melhor[m] + 100 + notas[v], com = m | 1 << v;
        if (soma > novo[com]) { novo[com] = soma; quem[com] = v; }
      }
    }
    melhor = novo;
    passos.push(quem);
  }
  const r = vagas.map(() => null);
  let m = melhor.reduce((b, x, i) => x > melhor[b] ? i : b, 0);
  for (let i = gente.length - 1; i >= 0; i--) { const v = passos[i][m]; if (v >= 0) { r[v] = gente[i]; m ^= 1 << v; } }
  return r;
}

/** As linhas do gramado, tambem para o album. */
const riscasDoCampo = () => el('svg', { viewBox: '0 0 172 120', 'aria-hidden': 'true', preserveAspectRatio: 'none' }, el('path', { d: 'M86 0v120M0 34h24v52H0M172 34h-24v52h24M0 50h8v20H0M172 50h-8v20h8' }), el('circle', { cx: 86, cy: 60, r: 15 }));

const formacaoDoJogo = () => { const n = dados.time.formacao.split(' ')[0]; return FORMACOES[n] ? n : ''; };

/** Os titulares e os reservas: [{ z, i, k, q, titular, reserva }], cada um { l, nota, funcao, improvisado } ou null. */
function escalar(formacao) {
  const siglas = T().siglas.map(x => x[0]), vagas = Object.entries(FORMACOES[formacao]).flatMap(([z, q]) => Array.from({ length: q }, (_, k) => ({ z, i: siglas.indexOf(z), k, q })));
  const gente = noTime().filter(l => l.atributos && !onze.fora.has(l.uid) && (onze.lesionados || !l.lesionado || l.curado)), nota = (l, v) => { const e = encaixe(l, v.i); return e && e.nota; };
  const com = (ls, v, j) => ls[j] ? { l: ls[j], ...encaixe(ls[j], v.i) } : null;
  const titulares = distribuir(vagas, gente, nota), reservas = distribuir(vagas, gente.filter(l => !titulares.includes(l)), nota);
  return vagas.map((v, j) => ({ ...v, titular: com(titulares, v, j), reserva: com(reservas, v, j) }));
}

telas.onze = () => {
  const o = onze, nome = o.formacao || formacaoDoJogo() || '4-2-3-1', vagas = escalar(nome), cheias = vagas.filter(v => v.titular), media = mediaDe(cheias.map(v => v.titular.nota));
  const topo = [quem('Escalação', 'Os 11 em que os atributos mais combinam com as posições. Aqui nada é gravado nem muda no FM.')];
  if (!cheias.length) return { topo, classe: 'vazio', corpo: vazio('Não deu para montar o time', dados.semMemoria || 'Falta ler os atributos do elenco. Clique em Atualizar números.') };
  const formacao = el('select', { 'aria-label': 'Formação', 'data-f': 'formacao', muda: () => { o.formacao = formacao.value; mostrar(); } }, Object.keys(FORMACOES).map(f => el('option', { value: f, selected: f === nome }, f + (f === formacaoDoJogo() ? ', a do seu time' : ''))));
  const comLesao = el('input', { type: 'checkbox', 'data-f': 'lesionados', muda: () => { o.lesionados = comLesao.checked; mostrar(); } });
  comLesao.checked = o.lesionados;
  const abrir = x => { abrirPessoa(x.l, 'perfil'); P.funcao = x.funcao; mostrar(); };
  const sobrenome = n => { const p = n.split(',')[0].split(' '); return p.length > 1 ? p.slice(1).join(' ') : p[0]; }, lugar = { 1: [0], 2: [-20, 20], 3: [-30, 0, 30] };
  const noCampo = v => {
    const x = v.titular, [a, b] = LUGAR[v.z], onde = { left: a / 172 * 100 + '%', top: (b + lugar[v.q][v.k]) / 120 * 100 + '%' };
    if (!x) return el('span', { class: 'vaga', estilo: onde }, el('i', { class: 'rosto medio' }, '?'), el('b', {}, 'ninguém'), el('small', {}, v.z));
    return el('button', { class: 'vaga' + (x.improvisado ? ' fora' : ''), estilo: onde, title: x.l.nome + ', ' + nomeDaPosicao(v.i) + ': ' + x.funcao + (x.improvisado ? '. Não é a posição dele' : ''), 'data-f': 'v' + v.z + v.k, clique: () => abrir(x) }, rosto(x.l, 'medio'), el('b', {}, sobrenome(x.l.nome)), el('small', {}, v.z + ' ', el('u', {}, numero(x.nota, 1))));
  };
  const deFora = [...o.fora].map(u => dados.elenco.find(l => l.uid === u)).filter(Boolean);
  const pessoa = (v, x) => el('div', { class: 'reserva' }, el('span', { class: 'selo' }, v.z), x ? el('button', { title: x.funcao, clique: () => abrir(x) }, x.l.nome, el('small', {}, x.improvisado ? 'improvisado' : x.funcao)) : suave('ninguém'), el('b', {}, x ? numero(x.nota, 1) : '-'),
    x ? el('button', { class: 'xis', title: 'Deixar de fora desta conta', 'aria-label': 'Deixar ' + x.l.nome + ' de fora', clique: () => { o.fora.add(x.l.uid); mostrar(); } }, '×') : el('span', {}));
  const nota = x => x ? x.nota : -1, fracos = [...vagas].sort((a, b) => nota(a.titular) - nota(b.titular) || nota(a.reserva) - nota(b.reserva)), vistos = new Set(), tres = fracos.filter(v => !vistos.has(v.z) && vistos.add(v.z)).slice(0, 3);
  return { classe: 'onze', topo, corpo: [
    el('div', { class: 'filtrao toda' }, el('div', { class: 'filtros' }, suave('Formação'), formacao), el('label', { class: 'filtros so' }, comLesao, 'Contar com os lesionados'), el('div', { class: 'filtros' }, suave('Encaixe médio'), el('b', {}, numero(media, 1) + ' de 20')),
      deFora.length ? el('div', { class: 'filtros' }, suave('De fora'), deFora.map(l => chip([l.nome, ' ×'], () => { o.fora.delete(l.uid); mostrar(); }, { class: 'chip menor', title: 'Voltar a contar com ele' }))) : null),
    el('div', { class: 'pilha' }, el('div', { class: 'gramado' }, riscasDoCampo(), vagas.map(noCampo)),
      secao('Onde reforçar primeiro', el('div', { class: 'tresfracos' }, tres.map(v => el('div', { class: 'fraco' }, el('b', {}, nomeDaPosicao(v.i)), el('p', {}, v.titular ? v.titular.l.nome + (v.titular.improvisado ? ', improvisado,' : '') + ' tem ' + numero(v.titular.nota, 1) + ' de encaixe; ' : 'Ninguém para o lugar; ', v.reserva ? 'o reserva, ' + numero(v.reserva.nota, 1) + '.' : 'sem reserva.'), chip('Buscar reforço', () => buscarPosicao([v.z]), { class: 'chip menor' })))))),
    el('div', { class: 'pilha' }, secao('Titulares', vagas.map(v => pessoa(v, v.titular))), secao('Reservas', vagas.map(v => pessoa(v, v.reserva))),
      aviso('Encaixe: a média dos atributos que a posição pede, de 0 a 20; os essenciais contam em dobro. Quem não é da posição perde pontos. O app não sabe de suspensão nem de entrosamento: tire no × quem não pode jogar.'))] };
};