# TinyDeck

[English](README.md) · **Português**

Widget para a barra de tarefas do Windows (10 e 11), em C#/WPF. Mostra:

- os dispositivos Bluetooth conectados e a bateria de cada um;
- a música que está tocando, com anterior / tocar-pausar / próxima.

![Widget do TinyDeck na barra de tarefas: bateria do mouse e do teclado, capa e nome da música e controles](docs/images/taskbar.png)

Clicar no widget abre um painel com os detalhes logo acima da barra:

![Painel do TinyDeck com os dispositivos Bluetooth e a música tocando](docs/images/popup.png)

Clicar com o botão direito no widget mostra a versão, a opção de iniciar com o
Windows e **Sair**.

## Instalar

Baixe o `TinyDeck-win-Setup.exe` da [última release](https://github.com/vitorbizarra/tiny-deck/releases/latest)
e execute. A instalação é por usuário (em `%LocalAppData%\TinyDeck`), não pede
administrador e cria um atalho no Menu Iniciar. O TinyDeck passa a iniciar com o
Windows; dá para desligar pelo menu de botão direito do widget.

Atualizações são baixadas sozinhas em segundo plano. Quando houver uma, o menu do
widget mostra "Atualizar para a versão X e reiniciar"; se você não clicar, ela é
instalada na próxima vez que o TinyDeck abrir.

O instalador não é assinado digitalmente, então o Windows SmartScreen pode avisar
"O Windows protegeu o computador". Clique em **Mais informações → Executar assim mesmo**.

Para desinstalar: Configurações → Aplicativos → TinyDeck.

## Requisitos

- Windows 10 1809+ ou Windows 11, x64
- [.NET 10 SDK](https://dotnet.microsoft.com/download) para compilar

## Rodar a partir do código

```powershell
dotnet run --project src/TinyDeck
```

Se o widget não aparecer direito dentro da barra, teste o modo alternativo, que
desenha o widget por cima da barra em vez de dentro dela:

```powershell
dotnet run --project src/TinyDeck -- --overlay
```

Log: `%LOCALAPPDATA%\TinyDeck\tinydeck.log`.

## Lançar uma versão

O workflow `.github/workflows/release.yml` roda quando uma tag `v*.*.*` é enviada:

```powershell
git tag v0.2.0
git push origin v0.2.0
```

Ele compila o app (self-contained, sem exigir .NET instalado), empacota com o
[Velopack](https://velopack.io) e publica a release com `TinyDeck-win-Setup.exe`,
a versão portátil e os pacotes de atualização. A versão do app vem da tag.

A versão do pacote `Velopack` no `.csproj` e a do `vpk` no workflow devem ser iguais.

## Como funciona

| Parte | Arquivo | API |
|---|---|---|
| Encaixe na barra | `Taskbar/TaskbarHost.cs` | Win32: `SetParent` em `Shell_TrayWnd` |
| Música | `Services/MediaService.cs` | `GlobalSystemMediaTransportControlsSessionManager` |
| Bluetooth + bateria | `Services/BluetoothService.cs` | `DeviceInformation` + propriedade PnP de bateria, com GATT como alternativa |
| Interface | `Views/` | WPF |

**Windows 10:** a lista de apps da barra (`MSTaskSwWClass`) é encolhida para abrir
espaço, e o widget fica à esquerda da bandeja do sistema. Ao sair, o espaço é devolvido.

**Windows 11:** a barra não deixa empurrar os ícones, então o widget ocupa o espaço
livre à esquerda da bandeja.

## Limitações conhecidas

- O encaixe na barra **não é uma API oficial** e pode quebrar com atualizações do Windows.
- Barra de tarefas vertical (Win10) ainda não é suportada: o widget fica oculto.
- Alguns dispositivos Bluetooth não informam a bateria ao Windows e aparecem com "—".
- O popup usa sempre o tema escuro.
