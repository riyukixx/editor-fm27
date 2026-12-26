# Editor FM27

[English](README.md)

Editor de saves para o Football Manager 27, com o jogo aberto. É um app do Windows que conversa com um mod instalado no FM. O app tem português e inglês: escolha no canto de baixo, à esquerda.

**Versão de teste.** Até agora só foi usado no PC de quem fez. Faça uma cópia do seu save antes de editar. Se algo der errado, conte em Issues, na página do GitHub.

Feito para saves próprios, fora do modo online. É um projeto de fã, sem ligação com a Sports Interactive nem com a SEGA.

## O que faz
- Jogadores: atributos, ocultos, CA e PA, posições, pés, características, altura, idade, moral, lesão, contrato e transferência.
- Clube: dinheiro, reputação, instalações, estádio e comissão técnica.
- Treino: foco, intensidade, posição e as sessões da semana.
- Base: os garotos da próxima fornada antes de eles chegarem.
- Análise: estatísticas do time e dos jogadores, comparação, busca, jogadores parecidos e escalação.
- Álbum da carreira: cada temporada com o melhor time, os destaques, os títulos e a sua lembrança, mais os recordes da carreira.
- Modo legit: esconde CA, PA e ocultos para quem não quer ver.

## O que precisa ter
- Windows 10 ou 11 de 64 bits, com o Microsoft Edge.
- Football Manager 27 da Steam. Testado na versão 27.2.1, com o jogo em português e em inglês.
- Internet na primeira vez que abrir o FM depois de instalar.

O BepInEx, programa gratuito que carrega mods em jogos, já vem no pacote. O instalador põe ele no FM se faltar.

## Como instalar
1. Feche o FM.
2. Baixe o zip do Editor FM27 em https://github.com/riyukixx/editor-fm27/releases (o botão verde Code baixa só o código) e extraia numa pasta sua, como Documentos. Não use a pasta do FM nem Arquivos de Programas.
3. Dê dois cliques em "Instalar - Install.cmd". Ele acha o FM sozinho, põe o BepInEx se faltar, põe o mod e diz se deu certo.
4. Abra o FM. Se o BepInEx acabou de ser instalado, a primeira vez demora mais e precisa de internet.

Uma janela preta passa a abrir junto com o FM. É do BepInEx: não a feche, porque o jogo fecha junto.

O app não tem assinatura digital, então o Windows pode avisar que o programa é desconhecido.

## Como usar
1. Abra o FM e carregue o save.
2. Abra o "Editor FM27.exe". Ele se liga ao jogo sozinho.
3. Mude o que quiser e clique em gravar.
4. Passe um dia no jogo para ver a mudança, e salve o jogo no FM para ela ficar.

Antes da primeira gravação, o mod guarda uma cópia do save em "backups do editor", dentro da pasta de documentos do FM27. Para voltar a uma cópia, use a tela Conexão do app, com o FM fechado. Mesmo assim, faça a sua própria cópia de um save importante.

## Quando o FM atualizar
O app para de editar, porque os lugares da memória mudam. Isso é de propósito, para não estragar o save.

1. Abra o FM em português ou em inglês, carregue um save com clube e não edite nada.
2. No app, abra Conexão e clique em "Refazer o que falta". Leva de 7 a 15 minutos. Não mexa no jogo.
3. Feche e abra o FM.

O que pode continuar faltando:
- Ocultos: precisam de um save de clube grande, com bons treinadores.
- Aviso de CA: precisa ser medido em dois saves diferentes.
- Base: só num save a umas três semanas da fornada.
- Jogadores de 30 anos ou mais: só num save que já passou de uma temporada para outra.
- Treino: o botão não refaz. Precisa de uma versão nova do editor.

Se a atualização mudar demais o jogo, o botão pode não dar conta, e será preciso uma versão nova do editor.

## Se algo não funcionar
- O app não se liga ao FM: veja se o mod está instalado e se o save está carregado. Tente fechar e abrir os dois.
- O instalador diz que já existe outro carregador de mods: ele não troca o que já está lá. O editor precisa do BepInEx 6 para jogos IL2CPP (testado com a compilação 793, de https://builds.bepinex.dev/projects/bepinex_be). Veja com quem fez o seu outro mod se ele funciona com essa versão.
- Um campo aparece bloqueado: o valor da memória não bateu com o do jogo. Passe um dia e tente de novo.
- O jogo está em outro idioma: só testei em português e em inglês. O app deve funcionar, mas alguns mapas não podem ser refeitos depois de uma atualização.

## Como remover
Feche o FM e dê dois cliques em "Remover - Remove.cmd". Depois apague a pasta do app. Os saves e as cópias não são tocados.

O BepInEx fica, porque outros mods podem usar. Se quiser tirar também, apague da pasta do FM: a pasta BepInEx, a pasta dotnet, o winhttp.dll, o doorstop_config.ini e o .doorstop_version. Isso desliga todos os mods.

## Para avisar de um problema
Abra uma Issue na página do GitHub e conte: a versão do FM (aparece no menu inicial), o idioma do jogo, o que você fez e o que apareceu na tela. Se o mod não abriu, junte o arquivo BepInEx\LogOutput.log da pasta do FM. Leia o arquivo antes de mandar, porque ele pode citar pastas do seu PC.

## Privacidade e confiança
O app e o mod não mandam nada para a internet: conversam só entre si, dentro do seu PC. O BepInEx baixa arquivos do Unity na primeira vez que o FM abre com ele.

O código está todo aqui, e a cada mudança o GitHub monta o app a partir dele e roda os testes, na aba Actions.

## Apoie
O editor é grátis e vai continuar grátis. Se ele te ajudou, você pode me pagar um café em https://ko-fi.com/riyukixx. É opcional e não libera nada a mais.

## Para quem quer mexer no código
O mod fica em `mod`, o app em `app` e os scripts em `_tools`. Os textos em inglês estão em `app/tela/ingles.js`. Compila com o csc.exe que já vem no Windows, com o FM e o BepInEx instalados:

    powershell -ExecutionPolicy Bypass -File _tools\compilar.ps1
    powershell -ExecutionPolicy Bypass -File _tools\compilar_app.ps1

Para montar o zip (`_tools\empacotar.ps1`), é preciso o Python 3.12 com numpy e o zip oficial do BepInEx 793 em `_tools\pacote\bepinex`. O código é da licença MIT.

## O que vai junto
- BepInEx 6, compilação 793, o oficial e sem mudanças. As licenças e os endereços do código estão em "mod\licencas do BepInEx".
- Python e numpy, usados só para refazer os mapas. As licenças estão em medidor\python.