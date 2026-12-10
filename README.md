# TinyDeck

Widget para a barra de tarefas do Windows (10 e 11), em C#/WPF. Mostra:

- os dispositivos Bluetooth conectados e a bateria de cada um;
- a música que está tocando, com anterior / tocar-pausar / próxima.

Clicar no widget abre um painel com os detalhes logo acima da barra. Clicar com o
botão direito mostra a opção **Sair**.

## Requisitos

- Windows 10 1809+ ou Windows 11
- [.NET 10 SDK](https://dotnet.microsoft.com/download) para compilar

## Rodar

```powershell
dotnet run --project src/TinyDeck
```

Se o widget não aparecer direito dentro da barra, teste o modo alternativo, que
desenha o widget por cima da barra em vez de dentro dela:

```powershell
dotnet run --project src/TinyDeck -- --overlay
```

Log: `%LOCALAPPDATA%\TinyDeck\tinydeck.log`.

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
- Ainda não há opção de iniciar com o Windows.
