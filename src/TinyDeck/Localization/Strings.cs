namespace TinyDeck.Localization;

/// <summary>Todos os textos da interface, em português e em inglês, lado a lado.</summary>
static class Strings
{
    public static readonly Dictionary<string, (string Pt, string En)> Table = new()
    {
        // ----- Menu do widget -----
        ["MenuCheckUpdates"] = ("Verificar atualizações…", "Check for updates…"),
        ["MenuSettings"] = ("Configurações…", "Settings…"),
        ["MenuExit"] = ("Sair do TinyDeck", "Exit TinyDeck"),
        ["MenuUpdate"] = ("Atualizar para a versão {0} e reiniciar", "Update to version {0} and restart"),
        ["UpdateDot"] = ("Atualização disponível: clique com o botão direito", "Update available: right-click"),
        ["StartWithWindows"] = ("Iniciar com o Windows", "Start with Windows"),

        // ----- Controles de mídia -----
        ["Previous"] = ("Anterior", "Previous"),
        ["PlayPause"] = ("Tocar/Pausar", "Play/Pause"),
        ["Next"] = ("Próxima", "Next"),
        ["Untitled"] = ("Sem título", "Untitled"),

        // ----- Painel -----
        ["Back"] = ("Voltar", "Back"),
        ["Settings"] = ("Configurações", "Settings"),
        ["BluetoothDevices"] = ("Dispositivos Bluetooth", "Bluetooth devices"),
        ["BluetoothDevice"] = ("Dispositivo Bluetooth", "Bluetooth device"),
        ["NoDevices"] = ("Nenhum dispositivo conectado", "No devices connected"),
        ["NowPlaying"] = ("Tocando agora", "Now playing"),
        ["NothingPlaying"] = ("Nada tocando no momento", "Nothing playing right now"),
        ["OnTaskbar"] = ("• Na barra", "• On the taskbar"),
        ["PinTip"] = ("Mostrar esta mídia na barra de tarefas", "Show this media in the taskbar"),
        ["PinnedTip"] = ("Fixada na barra de tarefas. Clique para voltar à escolha automática.",
                         "Pinned to the taskbar. Click to go back to automatic."),

        // ----- Configurações -----
        ["General"] = ("Geral", "General"),
        ["Language"] = ("Idioma", "Language"),
        ["LanguageSystem"] = ("Mesmo do Windows", "Same as Windows"),
        ["WhatShows"] = ("O que aparece na barra", "What shows in the taskbar"),
        ["ShowDevices"] = ("Dispositivos Bluetooth e bateria", "Bluetooth devices and battery"),
        ["ShowCover"] = ("Capa da música", "Album cover"),
        ["ShowTitle"] = ("Nome da música", "Song title"),
        ["ShowArtist"] = ("Artista (abaixo do nome da música)", "Artist (below the song title)"),
        ["ShowControls"] = ("Botões de controle da música", "Music control buttons"),
        ["PinHint"] = ("Com mais de uma mídia aberta, use o alfinete no painel para escolher qual aparece na barra.",
                       "With more than one media playing, use the pin in the panel to choose which one shows in the taskbar."),
        ["Pinned"] = ("Fixada:", "Pinned:"),
        ["Unpin"] = ("Voltar ao automático", "Back to automatic"),
        ["SizeTitle"] = ("Tamanho máximo do widget", "Maximum widget size"),
        ["SizeSmall"] = ("Pequeno", "Small"),
        ["SizeMedium"] = ("Médio", "Medium"),
        ["SizeLarge"] = ("Grande", "Large"),
        ["SizeCustom"] = ("Personalizado", "Custom"),
        ["SizeHint"] = ("Pequeno mostra só a capa. Nos demais, o widget acompanha o nome da música até esse limite; nomes mais longos rolam em loop.",
                        "Small shows only the cover. In the others, the widget follows the song title up to that limit; longer titles scroll in a loop."),
        ["PlacementTitle"] = ("Posição na barra", "Position in the taskbar"),
        ["PlaceNextToTray"] = ("Ao lado da bandeja do sistema", "Next to the notification area"),
        ["PlaceLeft"] = ("À esquerda", "On the left"),
        ["Win11LeftHint"] = ("No Windows 11, à esquerda pode cobrir o botão de Widgets do Windows.",
                             "On Windows 11, the left side may cover the Windows Widgets button."),
        ["Overlay"] = ("Desenhar por cima da barra", "Draw on top of the taskbar"),
        ["OverlayHint"] = ("Use se o widget não aparecer direito dentro da barra.",
                           "Use it if the widget doesn't show up correctly inside the taskbar."),
        ["ThemeTitle"] = ("Tema deste painel", "Theme of this panel"),
        ["ThemeSystem"] = ("Windows", "Windows"),
        ["ThemeDark"] = ("Escuro", "Dark"),
        ["ThemeLight"] = ("Claro", "Light"),
        ["AccentTitle"] = ("Cor de destaque", "Accent color"),
        ["AccentBlue"] = ("Azul", "Blue"),
        ["AccentTeal"] = ("Turquesa", "Teal"),
        ["AccentGreen"] = ("Verde", "Green"),
        ["AccentOrange"] = ("Laranja", "Orange"),
        ["AccentRed"] = ("Vermelho", "Red"),
        ["AccentPink"] = ("Rosa", "Pink"),
        ["AccentPurple"] = ("Roxo", "Purple"),
        ["AccentSystem"] = ("Cor de destaque do Windows", "Windows accent color"),
        ["UpdatesTitle"] = ("Atualizações", "Updates"),
        ["AutoCheckUpdates"] = ("Procurar atualizações automaticamente", "Check for updates automatically"),
        ["CheckNow"] = ("Verificar agora", "Check now"),
        ["UpdateAndRestart"] = ("Atualizar e reiniciar", "Update and restart"),

        // ----- Estado das atualizações -----
        ["StatusNotInstalled"] = ("Atualizações só funcionam no TinyDeck instalado.", "Updates only work in the installed TinyDeck."),
        ["StatusAlreadyReady"] = ("A versão {0} já foi baixada e está pronta para instalar.", "Version {0} was already downloaded and is ready to install."),
        ["StatusChecking"] = ("Procurando atualizações…", "Checking for updates…"),
        ["StatusUpToDate"] = ("Você está na versão mais recente ({0}). Verificado às {1}.", "You're on the latest version ({0}). Checked at {1}."),
        ["StatusDownloading"] = ("Baixando a versão {0}…", "Downloading version {0}…"),
        ["StatusReady"] = ("A versão {0} está pronta para instalar.", "Version {0} is ready to install."),
        ["StatusFailed"] = ("Não foi possível verificar agora. Tente de novo mais tarde.", "Couldn't check right now. Try again later."),
    };
}
