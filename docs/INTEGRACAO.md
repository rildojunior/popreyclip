# Conectar outros aplicativos ao PoPreyClip

O PoPreyClip pode avisar outros programas do mesmo PC sobre o que está acontecendo (captura ativa, jogo aberto, clipe salvo) e receber comandos deles. Serve para plugins do Stream Deck, OBS, scripts e o que mais você quiser criar.

A conexão vem **desligada**. Desligada, ela não abre nenhuma porta e não gasta nada.

## Ativar

1. No PoPreyClip, abra **Configurações → Integrações**.
2. Ligue **Permitir que outros aplicativos se conectem**.
3. Se o aplicativo também vai salvar clipes, capturar a tela ou ativar a captura, ligue **Permitir também comandos**.
4. Clique em **Copiar chave** e cole a chave no aplicativo que vai se conectar.

O endereço padrão é `ws://127.0.0.1:47821`. A porta pode ser trocada na mesma tela.

## Segurança

- Só programas do próprio PC conseguem se conectar. Nada fica aberto para a rede ou para a internet.
- Sem a chave de acesso, a conexão é fechada. Trate a chave como uma senha. **Criar chave nova** desconecta todos os aplicativos e invalida a antiga.
- Páginas abertas no navegador são recusadas (qualquer `Origin` diferente de `file://`).
- A chave fica no arquivo de configuração do PoPreyClip (`%APPDATA%\PoPreyClip\config.json`). Ela não protege contra um programa malicioso que já esteja rodando na sua conta do Windows.

## Protocolo (versão 1)

É um WebSocket comum. Cada mensagem é um texto com um objeto JSON. Mensagens enviadas ao PoPreyClip podem ter até 4096 bytes.

### 1. Autenticar

Envie a chave como **primeira mensagem**, em até 5 segundos depois de conectar:

```json
{ "type": "auth", "key": "SUA_CHAVE", "client": "Meu plugin" }
```

`client` é opcional: é o nome que aparece em Configurações → Integrações (até 40 caracteres).

A resposta vem em duas mensagens, a confirmação e o estado atual:

```json
{ "type": "ready", "protocol": 1, "app": "PoPreyClip", "version": "2.5.0" }
{ "type": "state", "capture": "active", "game": "Fortnite", "clipSeconds": 30, "commandsAllowed": true }
```

### 2. Estado

A mensagem `state` chega ao conectar e sempre que algo muda. Não é preciso ficar perguntando. Ela pode chegar repetida.

| Campo | Valor |
|---|---|
| `capture` | `"active"`: captura de clipes ativa. `"waiting"`: em espera, liga sozinha quando um jogo abrir. `"off"`: desativada |
| `game` | Nome do jogo aberto, ou `null` |
| `clipSeconds` | Duração do clipe, em segundos |
| `commandsAllowed` | `true` se **Permitir também comandos** está ligado |

Quando o PoPreyClip reinicia a captura sozinho (por exemplo, ao mudar uma opção de vídeo), `capture` sai de `"active"` por um instante e volta.

Para pedir o estado de novo: `{ "type": "get-state" }`.

### 3. Acontecimentos

```json
{ "type": "event", "event": "clip-saved", "game": "Fortnite", "path": "C:\\PoPreyClip\\...\\clipe.mp4" }
```

| `event` | Quando | Campos |
|---|---|---|
| `clip-started` | O pedido de clipe foi aceito; o arquivo ainda está sendo montado | `game` |
| `clip-saved` | O clipe está pronto | `game`, `path` |
| `clip-failed` | O clipe não foi salvo | `game`, `reason` |
| `screenshot-saved` | A captura de tela foi salva | `game`, `path` |
| `capture-failed` | A captura de clipes parou ou não ligou sozinha por causa de um erro | `reason` |

Eles chegam para qualquer origem do pedido: atalho, voz, botão do app ou outro aplicativo. Sem jogo aberto, `game` vem como `"Unknown Game"`, o nome da pasta onde o arquivo é salvo.

### 4. Comandos

Exigem **Permitir também comandos** ligado.

```json
{ "type": "command", "id": "1", "command": "save-clip" }
```

| `command` | O que faz |
|---|---|
| `save-clip` | Salva um clipe dos últimos segundos |
| `screenshot` | Captura a tela, como o atalho. Funciona com a captura de clipes desativada |
| `start-capture` | Ativa a captura de clipes |
| `stop-capture` | Desativa a captura de clipes |
| `toggle-capture` | Ativa ou desativa, conforme o estado atual |

Cada comando recebe uma resposta quando termina. `id` é opcional (texto) e volta igual, para saber qual pedido foi respondido:

```json
{ "type": "result", "id": "1", "command": "save-clip", "ok": true, "path": "C:\\PoPreyClip\\...\\clipe.mp4" }
{ "type": "result", "id": "2", "command": "save-clip", "ok": false, "error": "capture-off", "message": "A captura de clipes está desativada." }
```

`path` só vem em `save-clip` e `screenshot`. Salvar um clipe leva de 1 a 3 segundos: para responder na hora, use o acontecimento `clip-started`.

| `error` | Motivo |
|---|---|
| `commands-disabled` | **Permitir também comandos** está desligado |
| `capture-off` | `save-clip` com a captura de clipes desativada |
| `cooldown` | Outro clipe foi pedido há menos de 2 segundos |
| `busy` | A captura está ligando ou desligando, ou há mais de 4 comandos em andamento |
| `unknown-command` | Comando que não existe |
| `failed` | Deu errado. `message` explica o motivo |

Use `error` no seu código e `message` só para mostrar à pessoa: o texto pode mudar.

Uma mensagem que o PoPreyClip não entende recebe `{ "type": "error", "error": "invalid-message", ... }` e a conexão continua.

### 5. Quando a conexão fecha

| Código | Motivo | O que fazer |
|---|---|---|
| `4001` | Chave errada, ou uma chave nova foi criada | Pedir a chave de novo. Não ficar tentando com a mesma |
| `1001` | A opção foi desligada ou a porta mudou | Tentar de novo de tempos em tempos |
| `1009` | Mensagem grande demais | Corrigir a mensagem |
| Outro, ou conexão recusada | O PoPreyClip está fechado ou a opção está desligada | Tentar de novo de tempos em tempos (por exemplo, a cada 5 segundos) |

Versões novas podem acrescentar campos, acontecimentos e comandos: ignore o que você não conhece. O número em `protocol` só muda se algo existente deixar de funcionar.

## Exemplo em JavaScript (Node.js 22 ou mais novo)

```js
const ws = new WebSocket("ws://127.0.0.1:47821");

ws.onopen = () => ws.send(JSON.stringify({ type: "auth", key: "SUA_CHAVE", client: "Exemplo" }));

ws.onmessage = ({ data }) => {
  const message = JSON.parse(data);
  if (message.type === "ready") {
    ws.send(JSON.stringify({ type: "command", id: "1", command: "screenshot" }));
  } else if (message.type === "state") {
    console.log("Captura:", message.capture, "Jogo:", message.game ?? "nenhum");
  } else {
    console.log(message);
  }
};

ws.onclose = ({ code, reason }) => console.log("Conexão fechada:", code, reason);
```
