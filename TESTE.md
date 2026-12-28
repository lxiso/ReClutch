# Versão de teste: o que conferir no PC

Temporário, só deste ramo. Junta os PRs 18 a 38. Não é para os amigos e não está em Releases.

- Código compilado: `ba01b8cd81d55c378c9bfe7fddd446b68d8f3489`
- Arquivos: https://github.com/lxiso/ReClutch/actions/runs/52205508440 (artifact `ReClutch-teste`, 107 MB, pede login no GitHub). Com o `gh`: `gh run download 52205508440 -R lxiso/ReClutch -n ReClutch-teste -D <pasta>\app`
- Testes: 2.298 no Windows, 774 da interface e a suíte no Linux passaram.

## Antes de abrir

1. É uma cópia solta, sem instalador. Extraia em `<pasta>\app` e abra `<pasta>\app\RePlays.exe`. As configurações ficam em `<pasta>\cfg`, separadas da versão instalada. Não ponha um `Update.exe` em `<pasta>`: com ele o app usaria a configuração instalada.
2. **Crie `<pasta>\cfg\userSettings.json` antes da primeira abertura.** Sem ele, o app usa a pasta de vídeos padrão, onde podem estar as gravações reais:
   `{"storageSettings":{"videoSaveDir":"<pasta>/videos","tempSaveDir":"<pasta>/temp","autoManageSpace":false}}`
   Crie as pastas `videos` e `temp`.
3. O ReClutch instalado precisa estar fechado: só um roda por vez.
4. Depois de abrir, confira em Configurações que as duas pastas são as de teste antes de continuar.
5. A primeira abertura sem nenhuma configuração (PR 19) não deve ser testada neste PC, pelo motivo do item 2.

## Gravação e arquivos

- **18:** ponha um .mp4 de exemplo em `<pasta>\temp`, abra o app e confira que ele continua lá.
- **21:** grave uma janela de jogo ou de teste. Mude a resolução no meio, várias vezes seguidas, e feche o jogo durante a troca. Encerre e inicie logo em seguida. Todos os arquivos têm de abrir, e o app não pode ficar mostrando que grava depois do fim.
- **24:** mude configurações, feche e abra: continuam. Com o app fechado, estrague o `userSettings.json` da cópia: ao abrir, a última versão boa volta e as pastas continuam sendo as de teste. Guarde antes uma cópia do arquivo.
- **26:** mate o processo de tela do WebView2 desta cópia durante uma gravação: a tela volta e a gravação segue. A interface precisa abrir e responder em todas as telas, porque agora pedidos de outras páginas são recusados. Procure "Refused" no log.
- **29:** com gravação aberta e marcadores, saia pela bandeja: o vídeo abre e os marcadores estão lá. Repita com Replay Buffer e um clipe pedido logo antes de sair. Ponha uma cópia de um .mp4 de exemplo em `<pasta>\videos\.staging\exemplo-stg.mp4` e abra o app: deve aparecer em "Clipes recuperados". **Desligar o Windows não foi autorizado neste teste: deixe como não conferido.**
- **30:** envie um clipe para uma pasta local de teste: a cópia abre e não sobra `.part`.

## Desempenho, atalhos e detecção

- **32:** F8 e os outros atalhos com o teclado; um atalho com Mouse4 ou botão do meio; trocar de um para o outro e voltar várias vezes; os atalhos continuam depois de abrir e fechar a escolha.
- **33:** o app abre sem esperar a internet; um jogo da lista é reconhecido e um programa comum não é; os dispositivos de áudio aparecem.
- **34:** consumo parado na bandeja e gravando, comparado com a versão instalada (uma de cada vez). Duas gravações seguidas com a resolução e os quadros escolhidos, com imagem e som. O fim do jogo é percebido na hora. A janela minimizada volta normal.

## Interface

- **19:** listas vazias explicam o que fazer.
- **20:** rolar a biblioteca e voltar do player mantém a posição.
- **22 e 31:** prévia do editor, dividir com `S`, setas, imagem na lista de projetos, exportar uma montagem com música.
- **23:** Espaço depois de clicar em "Marcar" pausa e não marca de novo; `M`, `C`, setas, `?`.
- **25:** abrir "Excluir projeto" e cancelar; outra janela confirmada depois não exclui nada. Use só um projeto de teste.
- **36:** digite em um campo das Configurações enquanto uma gravação começa ou termina: o cursor continua no campo.
- **37:** nas ferramentas de desenvolvedor, se abrirem, o console mostra só os nomes das mensagens.
- **38:** no editor, a duração da montagem é a mesma do arquivo exportado; dois ajustes seguidos do volume são desfeitos um de cada vez; segurar Delete apaga um trecho só; um vídeo que não abre mostra o nome dele.
- **27:** menu "…" pelo teclado e botão direito no player perto da borda.
- **28:** tamanhos com vírgula, lixeira com jogo e data, tema claro.
- **35, tela cheia:** `Alt + F` e dois cliques entram e saem, `Esc` sai. A janela cobre a barra de tarefas. Ao sair, volta ao tamanho e à posição, também se estava maximizada. Minimize e feche para a bandeja durante a tela cheia e reabra. Com dois monitores, usa o monitor em que a janela está.

## Quem corrige

- 18, 21, 24, 26, 29, 30, 37 e problemas da junção: "Corrigir falhas escondidas no ReClutch"
- 32, 33, 34: "Deixar o ReClutch mais leve"
- 20, 22, 38: "Acelerar as telas do ReClutch"
- 19, 23, 25, 27, 28, 31, 35, 36: "Melhorar a interface do ReClutch"
