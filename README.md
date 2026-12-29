<div align="center">

<img src="assets/icon.svg" width="96" height="96" alt="Logo do PoPreyClip">

# PoPreyClip

**Grave seus jogos em segundo plano e salve só os melhores momentos.**
Uma pasta para cada jogo, áudio separado por aplicativo e capturas de tela com um atalho.

[![Download](https://img.shields.io/badge/download-última%20versão-4F46E5?style=for-the-badge)](../../releases/latest)

![Windows 10/11](https://img.shields.io/badge/Windows-10%20%7C%2011-0078D4?logo=windows&logoColor=white)
![.NET 10](https://img.shields.io/badge/.NET-10-512BD4?logo=dotnet&logoColor=white)
![Licença MIT](https://img.shields.io/badge/licença-MIT-green)

<img src="docs/images/inicio.png" width="820" alt="Tela inicial do PoPreyClip">

</div>

---

## Sumário

- [Funcionalidades](#-funcionalidades)
- [Instalação](#-instalação)
- [Como usar](#-como-usar)
- [Atalhos padrão](#️-atalhos-padrão)
- [Problemas comuns](#-problemas-comuns)
- [Compilar a partir do código](#️-compilar-a-partir-do-código)
- [Privacidade](#-privacidade)
- [Licença](#-licença)

## ✨ Funcionalidades

- 🎬 **Replay instantâneo:** enquanto você joga, o PoPreyClip grava em segundo plano e, quando você aperta **F8**, salva os últimos 30 segundos (a duração é configurável).
- 🎯 **Grava só o jogo:** filma a janela do jogo, não a tela inteira. Alt-tab, outras janelas e a área de trabalho não aparecem no clipe, e o som continua sincronizado mesmo se o jogo for minimizado.
- 💤 **Modo espera:** sem jogo aberto, o app fica parado e não gasta recursos. A captura de clipes liga sozinha quando o jogo abre e desliga quando ele fecha. Um aviso no canto da tela, **Pronto para clipar**, confirma que o jogo foi detectado e mostra os atalhos.
- 👀 **Jogos e apps vigiados:** escolha qualquer janela (um jogo que não foi detectado, um emulador, um programa) para ser tratada como jogo assim que abrir.
- 📁 **Uma pasta por jogo:** o jogo aberto é detectado sozinho e cada clipe vai para `PoPrey Game Capture\<Nome do Jogo>\`, com as capturas de tela em `Screenshots` e os clipes editados em `Edits`, dentro da pasta do jogo.
- 🎧 **Áudio separado por aplicativo:** jogo, microfone, Discord e qualquer outro programa viram faixas separadas no clipe, cada uma com seu volume.
- 🎚️ **Mixer de áudio:** volume de 0 a 200%, reforço de até +30 dB para microfones baixos e um limitador que evita distorção.
- 📸 **Captura de tela com F12:** imagem PNG salva em `PoPrey Game Capture\<Nome do Jogo>\Screenshots\` e copiada para a área de transferência, pronta para colar no Discord.
- 🗂️ **Biblioteca de clipes:** miniaturas, duração, filtro por jogo, busca e botões para assistir, editar, compartilhar ou excluir.
- 📤 **Compartilhar e copiar:** copie um clipe ou captura para colar com **Ctrl+V** em qualquer programa, envie para o Discord ou o WhatsApp, use a janela Compartilhar do Windows ou arraste o cartão para outro programa. Nenhum arquivo novo é criado.
- ▶️ **Player próprio:** os clipes e as capturas abrem dentro do app, com linha do tempo, volume, tela cheia, anterior/próximo e botões para editar e compartilhar.
- ✂️ **Editor de clipes:** corte o começo e o fim, recorte a imagem (vertical 9:16 para Shorts, Reels e TikTok, quadrado, livre...), ajuste o volume de cada faixa ouvindo na hora e junte o áudio numa faixa só. Salve como vídeo novo ou substitua o original. O editor só existe enquanto está aberto: fechado, não gasta nada.
- 🎙️ **Comando de voz:** diga **"Oni, clipa isso"** para salvar um clipe sem tirar a mão do jogo, mesmo com o jogo na frente. Entende qualquer palavra, então o nome do assistente e os comandos podem ser gírias ou nomes inventados. É reconhecido no seu PC, sem internet, e vem desligado.
- ⌨️ **Atalhos configuráveis:** funcionam dentro do jogo, mesmo com Shift, Ctrl ou Alt segurados, e podem ser trocados nas configurações.
- 🔔 **Aviso na tela e som:** ao salvar um clipe ou uma captura, um aviso verde aparece no canto superior direito por cima do jogo, sem tirar o foco, junto com um som curto. No clipe, os dois vêm no instante em que você aperta a tecla, enquanto o arquivo termina de ser salvo em segundo plano. Se algo der errado ao salvar, um aviso vermelho **Clipe não salvo** explica o motivo. Aviso e som podem ser trocados ou desligados.
- 🔌 **Conexão com outros aplicativos (opcional):** um plugin do Stream Deck, o OBS ou um programa seu pode ver se a captura está ativa, qual jogo está aberto e quando um clipe é salvo, e também pedir clipes e capturas de tela. Vem desligada. Veja [como conectar](docs/INTEGRACAO.md).
- 🪟 **Visual:** player e editor abrem em painéis dentro da janela, e as perguntas e os erros aparecem em avisos do próprio app. No Windows 11 (22H2 ou mais novo) com os efeitos de transparência ligados, o app fica translúcido; desligados, ou no Windows 10, fica sólido.
- 🖥️ **Fica na bandeja:** ao fechar a janela, ele continua gravando ao lado do relógio.
- 🚀 **Inicia com o Windows (opcional):** abre sozinho ao ligar o PC, já escondido na bandeja.
- 🔄 **Atualização automática:** avisa quando sai uma versão nova e se atualiza com um clique.
- ⚡ **Leve:** usa o codificador da placa de vídeo (NVIDIA, AMD ou Intel) quando existe e o processador nos outros casos.

<table>
  <tr>
    <td><img src="docs/images/clipes.png" alt="Biblioteca de clipes"></td>
    <td><img src="docs/images/player.png" alt="Player assistindo um clipe de sinuca"></td>
  </tr>
  <tr>
    <td align="center"><b>Clipes:</b> tudo separado por jogo</td>
    <td align="center"><b>Player:</b> assista sem sair do app</td>
  </tr>
  <tr>
    <td><img src="docs/images/editor.png" alt="Editor com um clipe de HELLDIVERS 2"></td>
    <td><img src="docs/images/audio.png" alt="Tela de áudio"></td>
  </tr>
  <tr>
    <td align="center"><b>Editor:</b> corte, recorte e volume de cada faixa</td>
    <td align="center"><b>Áudio:</b> volume e reforço de cada fonte</td>
  </tr>
  <tr>
    <td><img src="docs/images/video.png" alt="Configurações de duração e qualidade do vídeo"></td>
    <td><img src="docs/images/configuracoes.png" alt="Configurações de atalhos e comando de voz"></td>
  </tr>
  <tr>
    <td align="center"><b>Vídeo:</b> duração e qualidade do clipe</td>
    <td align="center"><b>Atalhos e voz:</b> teclas e comando de voz</td>
  </tr>
</table>

## 📥 Instalação

### Requisitos

- Windows 10 (versão 2004 ou mais nova) ou Windows 11, 64 bits.
- Internet na primeira vez que abrir, para o app baixar o FFmpeg (veja o passo 2).
- Placa de vídeo NVIDIA, AMD ou Intel com codificador de vídeo é recomendada, mas não obrigatória.

### Passo 1: baixar o PoPreyClip

1. Abra a página de [**Releases**](../../releases/latest).
2. Baixe o arquivo **`PoPreyClip.exe`**. O outro arquivo, `PoPreyClip.exe.sha256`, é usado pela atualização automática e não precisa ser baixado.
3. Coloque o arquivo numa pasta fixa, por exemplo `C:\Programas\PoPreyClip\`.

Não precisa instalar mais nada: o `.exe` já traz tudo o que o app usa, inclusive o .NET.

### Passo 2: abrir

Dê dois cliques no `PoPreyClip.exe`. O app abre em espera e ativa a captura de clipes sozinho quando você abrir um jogo.

Na primeira vez, ele baixa sozinho o [FFmpeg](https://ffmpeg.org/), o programa gratuito que faz a gravação (cerca de 110 MB, leva alguns segundos). Depois, o PoPreyClip mantém o FFmpeg atualizado junto com o app, e testa cada versão nova com uma gravação curta antes de trocar: se ela não funcionar no seu PC, continua com a atual. Você não precisa instalar nada. O andamento aparece em **Configurações → Atualizações**.

> **"O Windows protegeu o computador"?** O aviso aparece porque o app não tem assinatura digital paga. Clique em **Mais informações** e depois em **Executar assim mesmo**. O código é aberto e está todo neste repositório.

Dica: clique com o botão direito no `.exe`, escolha **Enviar para → Área de trabalho (criar atalho)** e use o atalho no dia a dia.

## 🎮 Como usar

### Salvar um clipe

1. Abra o PoPreyClip. Ele fica **em espera** até um jogo abrir.
2. Abra o jogo. A captura de clipes liga sozinha, a bolinha vermelha na barra lateral acende e o aviso **Pronto para clipar** aparece no canto da tela com o nome do jogo e os atalhos.
3. Aconteceu algo bom? Aperte **F8**. Os últimos 30 segundos são salvos, e um som curto e um aviso verde no canto da tela confirmam.
4. Ao fechar o jogo, a captura de clipes desliga sozinha.

A captura de clipes não grava a partida inteira: ela só guarda os últimos segundos, e nada vira arquivo até você salvar um clipe. Passe o mouse no ícone do PoPreyClip, perto do relógio do Windows, ou clique nele com o botão direito para ver o status: **Em espera** ou **Captura de clipes ativa** com o nome do jogo.

O jogo abriu e não foi detectado? Clique em **Ativar captura de clipes**, na tela inicial ou na barra lateral. Esse botão só é necessário nesse caso. Para o jogo ser reconhecido sozinho das próximas vezes, adicione-o em **Configurações → Jogos e apps vigiados**.

Prefere deixar a captura ligada o tempo todo? Desligue **Ativar a captura de clipes só com um jogo aberto** em **Configurações → Geral → Comportamento**.

O clipe vai para:

```
C:\PoPreyClip\PoPrey Game Capture\<Nome do Jogo>\PoPreyClip<NomeDoJogo><data e hora>.mp4
```

As capturas de tela vão para `...\<Nome do Jogo>\Screenshots\` e os clipes editados salvos como vídeo novo vão para `...\<Nome do Jogo>\Edits\`.

### Salvar um clipe com a voz

1. Ligue em **Configurações → Atalhos e voz → Comando de voz**. Na primeira vez, o PoPreyClip baixa o reconhecimento de voz (cerca de 31 MB, só uma vez).
2. Com a captura de clipes ativa, faça uma pausa curta e diga o nome do assistente e um comando: **"Oni, clipa isso"** ou **"Oni, faz um clipe"**.

No mesmo cartão você troca o nome do assistente, adiciona comandos, escolhe a **Sensibilidade** (Rigorosa, Normal ou Flexível) e usa **Testar comando de voz** para ver o que o PoPreyClip entendeu e com qual confiança. O nome antes do comando evita que uma conversa normal salve um clipe sem querer.

O reconhecimento é feito pelo [Whisper](https://github.com/ggml-org/whisper.cpp) (modelo tiny), no seu PC e sem internet, com o microfone escolhido na tela **Áudio** (em **Auto**, acompanha a troca do microfone padrão do Windows). Ele entende qualquer palavra, então o nome do assistente e os comandos podem ser gírias ou nomes inventados. Funciona com o jogo na frente e só escuta enquanto a captura de clipes está ativa. Para não pesar no jogo, ele só é acionado depois de falas curtas, de até 4 segundos: silêncio e conversas longas no chat de voz não gastam processador. Por isso, faça uma pausa curta antes e depois do comando: dito no meio de uma conversa sem pausa, ele não é ouvido. Quando uma fala parece um comando, ela é ouvida de novo de outro jeito, e o clipe só é salvo se as duas vezes concordarem: isso evita clipes salvos por engano no meio de uma conversa. Dois pedidos de clipe com menos de 2 segundos de diferença, pela voz ou pelo atalho, salvam um clipe só.

### Tirar uma captura de tela

Aperte **F12**. A imagem vai para `PoPrey Game Capture\<Nome do Jogo>\Screenshots\` e também fica copiada, pronta para colar com **Ctrl+V**.

### Compartilhar ou copiar um clipe

Na tela **Clipes**, clique no botão de compartilhar do cartão (ao lado da lixeira) ou clique com o botão direito no cartão:

- **Copiar** (ou **Ctrl+C** com o mouse sobre o cartão): copia o arquivo, como no Explorador de Arquivos. Cole com **Ctrl+V** no Discord, no WhatsApp, numa pasta ou em outro programa. Nas capturas de tela, a imagem também vai junto, para colar até no Paint ou num site.
- **Enviar para o Discord** ou **Enviar para o WhatsApp:** copia o arquivo e abre o app. Escolha a conversa e cole com **Ctrl+V**. Sem o app instalado, abre o site.
- **Mais opções…:** abre a janela **Compartilhar** do Windows (WhatsApp, e-mail, Compartilhamento por Proximidade e outros apps).
- **Mostrar na pasta:** abre a pasta com o arquivo selecionado.

Também dá para **arrastar o cartão** direto para a janela do Discord, do WhatsApp ou de uma pasta.

> O Discord sem Nitro aceita arquivos de até 20 MB. Um clipe de 1 minuto em 1080p passa disso: o PoPreyClip avisa quando o clipe é grande. Corte-o no editor, envie pelo WhatsApp ou use o Nitro.

### Assistir um clipe ou uma captura

Na tela **Clipes** (ou nos últimos clipes da tela **Início**), clique em **Assistir** num clipe ou em **Abrir** numa captura. O player abre dentro do app, com linha do tempo, volume, tela cheia, anterior e próximo, e os botões **Compartilhar** e **Editar**.

| Tecla no player | Ação |
|---|---|
| `Espaço` | Reproduzir ou pausar |
| `←` `→` | Voltar ou avançar 5 segundos |
| `↑` `↓` | Volume |
| `M` | Silenciar |
| `F` | Tela cheia |
| `Page Up` `Page Down` | Clipe anterior ou próximo |
| `Ctrl+C` | Copiar o arquivo |
| `Esc` | Fechar |

### Editar um clipe

Na tela **Clipes**, clique em **Editar** no clipe. No editor:

- **Cortar o começo e o fim:** arraste as alças roxas nas pontas da linha do tempo. A **barra de espaço** reproduz e pausa.
- **Recortar a imagem:** escolha um formato em **Recortar imagem** (**9:16** para vídeo vertical, **1:1**, **4:5**, **16:9** ou **Livre**) e arraste o quadro sobre o vídeo.
- **Volume do áudio:** cada faixa tem a sua barra, de 0 a 200%, e o som muda na hora enquanto o vídeo toca. Em clipes gravados com tudo numa faixa só, aparece uma barra única.
- **Juntar o áudio em uma faixa:** para enviar a lugares que só tocam a primeira faixa, como o WhatsApp.
- **Salvar:** **Salvar como novo vídeo** cria `<nome>_edit.mp4` na pasta `Edits`, dentro da pasta do jogo, e o original continua intacto. **Substituir o original** só troca o arquivo depois que a edição termina sem erro.
- **Fechar:** no **X** ou com **Esc**. Se houver edição não salva, o app pergunta se você quer salvar, descartar ou continuar editando.

> O clipe editado sempre começa exatamente onde você marcou. Quando você corta só o final, sem recortar a imagem, o vídeo é copiado sem perder qualidade e fica pronto na hora. Se o início cai no meio do vídeo ou a imagem é recortada, o vídeo é recodificado pela placa de vídeo e leva alguns segundos.

### Ajustar o áudio

Na tela **Áudio**:

- **Modo das faixas:**
  - *Unificado:* uma faixa com tudo misturado.
  - *Separado + unificado (recomendado):* uma faixa "Mix" e uma faixa para cada fonte.
  - *Somente separado:* uma faixa por fonte.
- **Volume e reforço:** cada fonte (Jogo, Microfone, Discord...) tem o seu. O volume muda na hora, mesmo gravando.
- **Microfone baixo?** Suba o **Reforço**. Headsets costumam precisar de +10 a +15 dB.
- **Ver níveis sem gravar:** liga os medidores de cada fonte mesmo com a captura de clipes desativada, para acertar os volumes antes de jogar. Só funciona com a tela Áudio aberta e para sozinho quando a captura de clipes liga. O som do jogo aparece quando um jogo é detectado.
- **Adicionar aplicativo:** escolha um programa aberto, como o Spotify ou o navegador, para gravar o som dele numa faixa própria.

> Os players comuns tocam só a primeira faixa (a "Mix"). Para ajustar o volume de cada faixa depois de gravar, use o **editor de clipes** do PoPreyClip (botão **Editar** na tela **Clipes**).

### Mudar a pasta, os atalhos e o vídeo

As opções ficam numa página só, separadas em sete grupos: **Geral**, **Captura**, **Atalhos e voz**, **Avisos e sons**, **Jogos**, **Integrações** e **Atualizações**. Ao abrir **Configurações**, os grupos aparecem embaixo dele no menu da esquerda: clique em um para ir direto até ele. O grupo que você está vendo fica destacado.

Na tela **Configurações** você troca:

- a pasta raiz dos clipes e capturas;
- os atalhos (clique no campo e aperte as teclas);
- a duração do clipe (de 5 segundos a 5 minutos);
- o que gravar: **só a janela do jogo** (padrão) ou o **monitor inteiro**;
- o codificador e o monitor gravado;
- a **qualidade do vídeo**, em **Captura → Vídeo → Qualidade**: predefinições **Baixa qualidade** (360p, 24 FPS), **Padrão** (720p, 60 FPS) e **Alta qualidade** (1080p, 60 FPS, a padrão), ou **Personalizado** para escolher a **resolução** (de 360p a 4K), os **quadros por segundo** e o **bitrate** (de 3M a 100M). Um jogo ou monitor menor que a resolução escolhida é gravado no tamanho dele, sem ampliar;
- o aviso na tela (o do PoPreyClip, a notificação do Windows ou nenhum), em **Aviso na tela**;
- o som do clipe e o som da captura de tela, com botão **Ouvir** para testar;
- o que acontece ao fechar a janela;
- **Iniciar com o Windows**, em **Geral → Comportamento**, para o app abrir sozinho ao ligar o PC;
- o comando de voz, em **Atalhos e voz → Comando de voz**.

### Conectar outros aplicativos

Para usar o PoPreyClip com um plugin do Stream Deck, o OBS ou outro programa do mesmo PC:

1. Ligue **Permitir que outros aplicativos se conectem** em **Configurações → Integrações**.
2. Para o aplicativo também salvar clipes, capturar a tela e ativar ou desativar a captura de clipes, ligue **Permitir também comandos**. Sem isso, ele só lê as informações.
3. Clique em **Copiar chave** e cole a chave de acesso no aplicativo.

A chave funciona como uma senha: só passe para aplicativos em que você confia. **Criar chave nova** desconecta todos. Só programas do seu PC conseguem se conectar, e páginas da internet são recusadas.

Quer criar a sua própria integração? O endereço, as mensagens e um exemplo estão no [guia de integração](docs/INTEGRACAO.md).

### Sair de verdade

Fechar a janela deixa o PoPreyClip gravando na bandeja. Para sair, clique com o botão direito no ícone da bandeja e escolha **Sair**.

### Atualizações

O PoPreyClip procura versões novas sozinho: ao abrir, a cada hora e quando você abre a janela pela bandeja. Quando sai uma, aparece um aviso no topo do app:

1. Clique em **Atualizar agora**.
2. O app baixa a versão nova, confere se o arquivo veio inteiro e se reinicia já atualizado. Leva só alguns segundos.

Se você clicar no **X** do aviso, ele volta depois de 24 horas, ou antes disso se sair uma versão ainda mais nova. Com a janela fechada, a notificação de versão nova aparece perto do relógio, mas nunca no meio de uma partida: ela espera o jogo fechar.

A instalação só acontece quando você clica em **Atualizar agora**. Você pode procurar na hora ou desligar a busca automática em **Configurações → Atualizações**.

> A atualização automática funciona a partir da versão **1.0.1**. Quem tem a 1.0.0 precisa baixar a versão nova uma vez pela página de [Releases](../../releases/latest).
>
> Se o `PoPreyClip.exe` estiver numa pasta protegida (como `C:\Arquivos de Programas`), o app abre a página de download em vez de se atualizar. Por isso a recomendação é usar uma pasta sua, como `C:\Programas\PoPreyClip\`.

## ⌨️ Atalhos padrão

| Atalho | Ação |
|---|---|
| `F8` | Salvar clipe dos últimos segundos |
| `F12` | Capturar a tela |
| `Alt+Shift+F9` | Ativar ou desativar a captura de clipes |

Todos podem ser trocados em **Configurações → Atalhos e voz → Teclas de atalho**.

## ❓ Problemas comuns

<details>
<summary><b>Aparece "O FFmpeg não foi encontrado"</b></summary>

O PoPreyClip baixa o FFmpeg sozinho na primeira vez que abre. Se aparecer essa mensagem, confira a internet e clique em **Procurar agora**, em **Configurações → Atualizações**. O download pode estar bloqueado por um antivírus ou firewall.
</details>

<details>
<summary><b>O clipe saiu com a tela preta, parada ou sem o jogo</b></summary>

- Se um jogo não manda imagem pela janela, o PoPreyClip percebe sozinho em alguns segundos e passa a gravar o monitor. Você também pode escolher **Monitor inteiro** em **Configurações → Captura → Vídeo → O que gravar**.
- Alguns jogos em **tela cheia exclusiva** bloqueiam a captura. Mude o modo de vídeo do jogo para **Janela sem borda** (*Borderless* ou *Tela cheia em janela*).
</details>

<details>
<summary><b>O jogo não foi detectado e o clipe foi para "Unknown Game"</b></summary>

O PoPreyClip reconhece sozinho, em qualquer modo de janela, o Roblox, o Minecraft e os jogos instalados pela Steam ou pela Epic. Os demais contam quando ficam alguns segundos em tela cheia ou janela sem borda. Se o seu jogo não for detectado, adicione-o em **Configurações → Jogos → Jogos e apps vigiados**: com o jogo aberto, escolha a janela dele na lista, confira o nome e clique em **Vigiar**. Daí em diante ele é reconhecido assim que abrir.
</details>

<details>
<summary><b>O Discord não aceitou o clipe</b></summary>

Sem Nitro, o Discord aceita arquivos de até 20 MB, e um clipe de 1 minuto em 1080p costuma ter de 60 a 130 MB. Corte o clipe no **editor** (só a parte que importa), escolha uma qualidade menor em **Configurações → Captura → Vídeo** ou envie pelo WhatsApp.
</details>

<details>
<summary><b>O atalho não funciona</b></summary>

Outro programa pode estar usando a mesma tecla, como o Discord ou o overlay da NVIDIA. Nesse caso aparece o aviso "já é usado por outro programa" embaixo do atalho, em **Configurações → Atalhos e voz → Teclas de atalho**. Escolha outra tecla ali.

O **F12** é a exceção: ele é dividido com outros programas. Se a Steam também usa o F12 para captura de tela, um aperto gera o print nos dois.

Segurar Shift, Ctrl ou Alt junto (para correr, agachar ou falar no rádio, por exemplo) não atrapalha. A tecla Windows sim, porque o Windows usa essas combinações para outras coisas. Se outro atalho do PoPreyClip usar exatamente a combinação apertada, vale o dele: com **F9** salvando o clipe e **Alt+Shift+F9** ativando a captura de clipes, Alt+F9 salva o clipe e Alt+Shift+F9 ativa ou desativa a captura.
</details>

<details>
<summary><b>O comando de voz não funciona</b></summary>

- Use **Testar comando de voz** em **Configurações → Atalhos e voz → Comando de voz** para ver o que foi entendido.
- Faça uma pausa curta antes e depois do comando. Dito emendado no meio de uma conversa, ele não é ouvido.
- O PoPreyClip escuta o microfone escolhido na tela **Áudio**. Confira se é o microfone que você usa no jogo.
- Se o download do reconhecimento de voz falhar, confira a internet e desligue e ligue a opção de novo.
- Se o Windows bloquear o microfone, libere em **Privacidade e segurança → Microfone → Permitir que aplicativos da área de trabalho acessem o microfone**.
- Se a confiança vier baixa, mude a **Sensibilidade** para Flexível ou troque o nome do assistente por outro mais fácil de reconhecer.
- Salvou um clipe sem você pedir? Mude a **Sensibilidade** para Rigorosa.
</details>

<details>
<summary><b>Meu microfone está muito baixo no clipe</b></summary>

Na tela **Áudio**, suba o **Reforço** do microfone (+10 a +15 dB costuma bastar). O limitador evita que a voz distorça.
</details>

<details>
<summary><b>Tenho placa AMD ou Intel</b></summary>

Funciona. No modo **Automático** o PoPreyClip testa a placa ao abrir e usa o codificador AMD (AMF) ou Intel (Quick Sync) quando ela tem um. Se não der certo, grava pelo processador. Para escolher na mão, vá em **Configurações → Captura → Vídeo → Codificador**. Mantenha o driver da placa atualizado. A opção Intel ainda é experimental.
</details>

<details>
<summary><b>O antivírus reclamou do arquivo</b></summary>

Apps que leem atalhos de teclado globais e não têm assinatura digital às vezes geram falso positivo. O código é aberto e você pode [compilar o seu próprio executável](#️-compilar-a-partir-do-código).
</details>

## 🛠️ Compilar a partir do código

Para quem quer mexer no projeto.

**Requisitos:** [.NET 10 SDK](https://dotnet.microsoft.com/download) e FFmpeg.

```powershell
git clone https://github.com/rildojunior/popreyclip.git
cd popreyclip

# Rodar o app com interface
dotnet run --project src/PoPreyClip.App

# Rodar os testes
dotnet test PoPreyClip.slnx

# Gerar o executável único em dist\PoPreyClip.exe
.\publicar.cmd
```

### Lançar uma nova versão

As mudanças vão se acumulando no branch `main` e só viram versão quando você mandar. Assim quem usa o app não recebe várias atualizações pequenas no mesmo dia.

- **A cada `git push`**, o [GitHub Actions](../../actions) compila o app e roda os testes, mas não publica nada.
- **Para lançar**, vá em [Actions → Release](../../actions/workflows/release.yml), clique em **Run workflow** e confirme. Pelo terminal, o comando é `gh workflow run release.yml`. O Actions então:
  1. compila e roda os testes (se algum falhar, nada é publicado);
  2. soma 1 ao último número da versão (por exemplo, 2.0.0 vira 2.0.1), ou usa o número escolhido no projeto, se for maior;
  3. gera o `PoPreyClip.exe` e o arquivo de verificação `PoPreyClip.exe.sha256`;
  4. publica a versão em **Releases**. As notas listam todas as mudanças desde a versão anterior, com os tópicos da descrição de cada commit.

Quem já usa o app recebe o aviso de atualização.

- **Para só testar o executável**, desmarque **Publicar** ao rodar: o Actions gera uma cópia para baixar, sem lançar a versão.
- **Commits marcados com `[skip ci]`** não são compilados e ficam fora das notas.
- **Números da versão (X.Y.Z):** o **X** muda em atualizações grandes, que mudam o visual, a estrutura ou funções principais (como a 2.0.0). O **Y** muda com recursos novos ou melhorias importantes (2.0.0 → 2.1.0). O **Z** muda com correções e ajustes de desempenho (2.1.0 → 2.1.1). Para mudar o X ou o Y, coloque o número em `<Version>`, em `src/PoPreyClip.App/PoPreyClip.App.csproj`, antes de lançar.

O fluxo está em [`.github/workflows/release.yml`](.github/workflows/release.yml).

### Estrutura

| Pasta | Conteúdo |
|---|---|
| `src/PoPreyClip.Core` | Motor: captura de áudio por aplicativo, buffer de replay com FFmpeg, clipes, capturas de tela, atalhos |
| `src/PoPreyClip.App` | Interface (WPF) que gera o `PoPreyClip.exe` |
| `src/PoPreyClip.Cli` | Versão de linha de comando (`run`, `screenshot`, `remix`, `devices`) |
| `tests/PoPreyClip.Tests` | Testes automáticos |
| `assets/logo` | Logo e scripts que geram o ícone |

### Como funciona

1. Um processo do FFmpeg filma a janela do jogo (Windows Graphics Capture) ou o monitor (Desktop Duplication), com prioridade alta na placa de vídeo, e guarda trechos curtos num buffer temporário.
2. Cada fonte de áudio é capturada separada pelo Windows (WASAPI com captura por processo).
3. Um mixer alinha as fontes, aplica volume, reforço e limitador e manda cada faixa a um segundo processo do FFmpeg, só de áudio. Assim, se a imagem travar, o som não trava junto.
4. Vídeo e áudio usam o relógio do Windows como base comum. Ao salvar, os trechos recentes são juntados sem recodificar e viram um MP4 sincronizado.
5. O editor de clipes é um painel dentro do app, criado só quando é aberto. A prévia usa o mesmo FFmpeg: um processo decodifica o vídeo pela placa de vídeo, no tamanho da tela; outro decodifica todas as faixas de áudio lado a lado, e o app as mistura com o volume de cada uma e toca pelo WASAPI. Ao fechar, os processos param e a memória é devolvida.
6. O comando de voz lê o microfone por conta própria e só existe com a opção ligada e a captura de clipes ativa. Um detector de fala separa falas curtas pelo volume, e só elas passam pelo [Whisper](https://github.com/ggml-org/whisper.cpp) (modelo tiny, via [Whisper.net](https://github.com/sandrohanea/whisper.net)), primeiro com as frases como dica e, se parecer um comando, de novo sem a dica para confirmar.

## 🔒 Privacidade

O PoPreyClip funciona 100% no seu computador. Ele não tem conta, não envia nada para a internet (nem o comando de voz, que é reconhecido no próprio PC) e só grava o que fica no buffer temporário enquanto você não salva um clipe. A conexão com outros aplicativos vem desligada e, quando ligada, só aceita programas do próprio PC que tenham a chave de acesso.

As configurações ficam em `%APPDATA%\PoPreyClip\config.json` e os logs em `%LOCALAPPDATA%\PoPreyClip\logs`.

## 📄 Licença

Distribuído sob a licença [MIT](LICENSE). Você pode usar, modificar e compartilhar à vontade.

O PoPreyClip usa o [FFmpeg](https://ffmpeg.org/), baixado pelo próprio app a partir dos [builds do Gyan](https://github.com/GyanD/codexffmpeg), que tem licença própria. Este projeto não tem relação com a NVIDIA ou os jogos citados. Os nomes de jogos aparecem só como exemplo.
