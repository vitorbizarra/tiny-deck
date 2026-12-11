<div align="center">

<img src="src/TinyDeck/Assets/TinyDeck.ico" width="72" alt="">

# TinyDeck

**Bateria dos dispositivos Bluetooth e controles de música, direto na barra de tarefas do Windows.**

[![Última release](https://img.shields.io/github/v/release/vitorbizarra/tiny-deck?label=release)](https://github.com/vitorbizarra/tiny-deck/releases/latest)
![Windows 10 | 11](https://img.shields.io/badge/Windows-10%20%7C%2011-0078D4)
![.NET 10](https://img.shields.io/badge/.NET-10-512BD4)

[English](README.md) · **Português**

<br>

<img src="docs/images/taskbar.gif" alt="TinyDeck na barra de tarefas: bateria dos dispositivos Bluetooth, capa e nome da música e controles">

<br><br>

[**Baixar para Windows**](https://github.com/vitorbizarra/tiny-deck/releases/latest/download/TinyDeck-win-Setup.exe)

</div>

---

## Recursos

<table>
<tr>
<td width="50%" valign="top">

**Na barra de tarefas**

- Bateria de cada dispositivo Bluetooth conectado
- Capa, nome e artista da música
- Anterior / tocar-pausar / próxima
- Nomes longos rolam em loop

**No painel** (clique no widget)

- Todos os dispositivos Bluetooth com a bateria
- A música tocando, com barra de progresso
- Alfinete para escolher qual app aparece na barra quando há mais de um tocando

</td>
<td width="50%" align="center">
<img src="docs/images/popup.png" alt="Painel do TinyDeck com os dispositivos Bluetooth e a música tocando" width="340">
</td>
</tr>
<tr>
<td width="50%" align="center">
<img src="docs/images/config.png" alt="Configurações do TinyDeck" width="300">
</td>
<td width="50%" valign="top">

**Configurações** (engrenagem no painel)

- Idioma: português, inglês ou o mesmo do Windows
- O que aparece na barra
- Tamanho do widget: pequeno, médio, grande ou personalizado
- Posição: ao lado da bandeja do sistema ou à esquerda
- Tema do painel: Windows, escuro ou claro
- Cor de destaque
- Iniciar com o Windows
- Atualizações automáticas

</td>
</tr>
</table>

## Instalar

1. Baixe o [`TinyDeck-win-Setup.exe`](https://github.com/vitorbizarra/tiny-deck/releases/latest/download/TinyDeck-win-Setup.exe) e execute.
2. O Windows SmartScreen pode avisar *"O Windows protegeu o computador"*, porque o
   instalador não é assinado. Clique em **Mais informações → Executar assim mesmo**.

A instalação é por usuário, em `%LocalAppData%\TinyDeck`, sem pedir administrador, e
o TinyDeck passa a iniciar com o Windows. Atualizações são baixadas em segundo plano
e aplicadas na próxima vez que ele abrir, ou na hora pelo menu de botão direito do widget.

Para desinstalar: **Configurações → Aplicativos → TinyDeck**.

### Problemas comuns

- **O widget não aparece direito na barra:** ligue **Desenhar por cima da barra** nas
  configurações, que desenha o widget por cima da barra em vez de dentro dela.
- **Um dispositivo aparece com "—":** ele não informa a bateria ao Windows.
- **Log:** `%LOCALAPPDATA%\TinyDeck\tinydeck.log`

## Limitações conhecidas

- O encaixe na barra **não é uma API oficial** e pode quebrar com atualizações do Windows.
- Barra de tarefas vertical (Windows 10) ainda não é suportada: o widget fica oculto.
- No Windows 11, a posição à esquerda pode cobrir o botão de Widgets do Windows.

## Desenvolvimento

Requer Windows 10 1809+ ou Windows 11 (x64) e o [.NET 10 SDK](https://dotnet.microsoft.com/download).

```powershell
dotnet run --project src/TinyDeck              # dentro da barra
dotnet run --project src/TinyDeck -- --overlay # por cima da barra
```

### Como funciona

| Parte | Arquivo | API |
|---|---|---|
| Encaixe na barra | `Taskbar/TaskbarHost.cs` | Win32 `SetParent` em `Shell_TrayWnd` |
| Música | `Services/MediaService.cs` | `GlobalSystemMediaTransportControlsSessionManager` |
| Bluetooth + bateria | `Services/BluetoothService.cs` | `DeviceInformation` + propriedade PnP de bateria, GATT como alternativa |
| Interface | `Views/` | WPF |

No **Windows 10** a lista de apps da barra (`MSTaskSwWClass`) é encolhida para abrir
espaço e devolvida ao sair. No **Windows 11** os ícones não podem ser empurrados,
então o widget ocupa o espaço livre ao lado da bandeja.

### Lançar uma versão

Enviar uma tag `v*.*.*` roda o `.github/workflows/release.yml`, que compila o app
self-contained, empacota com o [Velopack](https://velopack.io) e publica o
instalador, a versão portátil e os pacotes de atualização. A versão do app vem da tag.

```powershell
git tag v0.4.0
git push origin v0.4.0
```

A versão do pacote `Velopack` no `.csproj` e a do `vpk` no workflow devem ser iguais.
