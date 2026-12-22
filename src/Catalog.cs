using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

internal sealed class KnownApp
{
    internal readonly string Name, Family;
    internal KnownApp(string name,string family){Name=name;Family=family;}
    internal string Advice()
    {
        switch(Family){
            case "Música y vídeo":return "Prueba desactivar solo un efecto visual o una función que la app ofrezca. No apagues el servicio de audio si quieres seguir escuchando.";
            case "Navegación":return "Cierra una pestaña que no necesites o desactiva una extensión desde el navegador. No cierres renderizadores externos a mano.";
            case "Comunicación":return "Sal de llamadas o de compartir pantalla desde la propia app si ya no los usas. Revisa las opciones de inicio o actividad en segundo plano, si están disponibles.";
            case "Edición y creación":return "Guarda el proyecto. Usa las opciones internas de vista previa, procesos en segundo plano o plugins, si existen; no cierres motores ni codificadores a mano.";
            default:return "Aplica un solo cambio reversible desde los ajustes de la app. Si no hay una opción para esa función, no intentes desactivar su proceso.";
        }
    }
}
internal static class Catalog
{
    internal static readonly string[] Roles={"Informes de fallos","Captura de vídeo","Servicio de audio","Servicio de red","Interfaz / renderizado","Gráficos / GPU"};
    internal static readonly string[] Preferences={
        "Informes de errores (si hay una opción para ello)",
        "Cámara o captura de vídeo",
        "Audio, voz o reproducción",
        "Conectividad, sincronización o peticiones",
        "Interfaz o vistas que ya no uso",
        "Aceleración gráfica o efectos visuales"
    };
    internal static KnownApp Find(string exe)
    {
        KnownApp a;
        if(exe==null)return null;
        string name=exe.Trim();
        if(name.EndsWith(".exe",StringComparison.OrdinalIgnoreCase))name=name.Substring(0,name.Length-4);
        var version=System.Text.RegularExpressions.Regex.Match(name,@"^(ClearDesk|ControlDesk) [0-9.]+$",System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        if(version.Success)name=version.Groups[1].Value;
        return Names.TryGetValue(name,out a)?a:null;
    }
    internal static int Count {get{return Names.Values.Distinct().Count();}}
    internal static bool Match(Node n,ISet<string> checkedRoles)
    {
        return n!=null && n.Role!=null && Roles.Contains(n.Role) && checkedRoles.Contains(n.Role);
    }
    private static readonly Dictionary<string,KnownApp> Names=Build();
    private static Dictionary<string,KnownApp> Build()
    {
        var index=new Dictionary<string,KnownApp>(StringComparer.OrdinalIgnoreCase);
        string family="";
        foreach(string row in Data.Split('\n').Select(x=>x.Trim()).Where(x=>x.Length>0)){
            if(row[0]=='#'){family=row.Substring(1);continue;}
            var split=row.Split('|');
            var app=new KnownApp(split[0],family);
            foreach(string name in split[1].Split(','))index.Add(name,app);
        }
        return index;
    }
    private const string Data=@"
#Navegación
Google Chrome|chrome
Chromium|chromium
Microsoft Edge|msedge
Mozilla Firefox|firefox
Firefox Developer Edition|firefoxdeveloperedition
Brave|brave
Opera|opera
Opera GX|operagx
Vivaldi|vivaldi
Waterfox|waterfox
LibreWolf|librewolf
Pale Moon|palemoon
Tor Browser|torbrowser
Floorp|floorp
Arc|arc
Zen Browser|zen
DuckDuckGo|duckduckgo
#Comunicación
ChatGPT|chatgpt
Codex|codex
Claude|claude
Perplexity|perplexity
Microsoft Copilot|microsoftcopilot
Discord|discord,discordcanary,discordptb
Slack|slack
Microsoft Teams|ms-teams,teams
Zoom|zoom
WhatsApp|whatsapp
Telegram|telegram
Signal|signal
Element|element
Skype|skype
TeamSpeak|ts3client_win64,teamspeak
Mumble|mumble
Guilded|guilded
Viber|viber
LINE|line
Webex|webex,ciscowebexstart
Mattermost|mattermost
Thunderbird|thunderbird
Microsoft Outlook|outlook,olk
Proton Mail|proton mail
Mailspring|mailspring
Chatty|chatty
#Música y vídeo
Spotify|spotify
VLC|vlc
foobar2000|foobar2000
AIMP|aimp
MusicBee|musicbee
iTunes|itunes
Apple Music|applemusic
Apple TV|appletv
Plex|plex,plexmediaplayer
Jellyfin Media Player|jellyfinmediaplayer
Kodi|kodi
PotPlayer|potplayermini64,potplayermini
MPC-HC|mpc-hc64,mpc-hc
MPC-BE|mpc-be64,mpc-be
MPV|mpv
SMPlayer|smplayer
TIDAL|tidal
Deezer|deezer
Netflix|netflix
YouTube Music Desktop|youtube music desktop app,ytmdesktop
Stremio|stremio
Winamp|winamp
MediaMonkey|mediamonkey
Audacious|audacious
#Edición y creación
Adobe Photoshop|photoshop
Adobe Illustrator|illustrator
Adobe InDesign|indesign
Adobe Premiere Pro|adobe premiere pro
Adobe After Effects|afterfx
Adobe Audition|adobe audition
Adobe Lightroom|lightroom
Adobe Acrobat|acrobat,acrord32
Affinity Photo|affinityphoto
Affinity Designer|affinitydesigner
Affinity Publisher|affinitypublisher
GIMP|gimp,gimp-2.10,gimp-3.0
Krita|krita
Inkscape|inkscape
Blender|blender
DaVinci Resolve|resolve
OBS Studio|obs64,obs32
Streamlabs Desktop|streamlabs desktop,streamlabs obs
CapCut|capcut
Shotcut|shotcut
Kdenlive|kdenlive
OpenShot|openshot-qt
Paint.NET|paintdotnet
Microsoft Paint|mspaint
Figma|figma
Canva|canva
FL Studio|fl64,fl
Ableton Live|ableton live 12 suite,ableton live 11 suite
REAPER|reaper
Audacity|audacity
LMMS|lmms
Mixxx|mixxx
VirtualDJ|virtualdj
Renoise|renoise
Scribus|scribus
Darktable|darktable
RawTherapee|rawtherapee
ShareX|sharex
Snagit|snagit
Greenshot|greenshot
HandBrake|handbrake
ImageGlass|imageglass
IrfanView|i_view64,i_view32
XnView MP|xnviewmp
#Desarrollo
Visual Studio Code|code
Visual Studio Code Insiders|code - insiders
VSCodium|vscodium
Visual Studio|devenv
Cursor|cursor
Windsurf|windsurf
JetBrains IntelliJ IDEA|idea64
JetBrains PyCharm|pycharm64
JetBrains WebStorm|webstorm64
JetBrains PhpStorm|phpstorm64
JetBrains Rider|rider64
JetBrains DataGrip|datagrip64
JetBrains CLion|clion64
JetBrains GoLand|goland64
JetBrains RubyMine|rubymine64
Android Studio|studio64
NetBeans|netbeans64,netbeans
Eclipse|eclipse
Notepad++|notepad++
Sublime Text|sublime_text
Atom|atom
Zed|zed
GitHub Desktop|githubdesktop
GitKraken|gitkraken
Sourcetree|sourcetree
Postman|postman
Insomnia|insomnia
Bruno|bruno
DBeaver|dbeaver
MySQL Workbench|mysqlworkbench
HeidiSQL|heidisql
TablePlus|tableplus
pgAdmin|pgadmin4
SQLiteStudio|sqlitestudio
Docker Desktop|docker desktop
Podman Desktop|podman desktop
RStudio|rstudio
Windows Terminal|windowsterminal
PowerShell|powershell,pwsh
Selenium IDE|seleniumide
WinMerge|winmergeu
Beyond Compare|bcompare
#Productividad y utilidades
Microsoft Word|winword
Microsoft Excel|excel
Microsoft PowerPoint|powerpnt
Microsoft OneNote|onenote
Microsoft Access|msaccess
Microsoft Publisher|mspub
LibreOffice|soffice,soffice.bin
WPS Office|wps,et,wpp
ONLYOFFICE|desktopeditors
Obsidian|obsidian
Notion|notion
Logseq|logseq
Evernote|evernote
Joplin|joplin
Todoist|todoist
TickTick|ticktick
Bitwarden|bitwarden
1Password|1password
KeePass|keepass
KeePassXC|keepassxc
SumatraPDF|sumatrapdf
Foxit PDF Reader|foxitpdfreader
PDF-XChange Editor|pdfxedit
Zotero|zotero
Calibre|calibre
Anki|anki
Microsoft OneDrive|onedrive
Dropbox|dropbox
Google Drive|googledrivefs
MEGAsync|megasync
Nextcloud|nextcloud
KDE Connect|kdeconnect-app
TeamViewer|teamviewer
AnyDesk|anydesk
RustDesk|rustdesk
Parsec|parsec
7-Zip|7zfm
WinRAR|winrar
PeaZip|peazip
Everything|everything
PowerToys|powertoys
CPU-Z|cpuz
GPU-Z|gpu-z
HWiNFO|hwinfo64
MSI Afterburner|msiafterburner
OMEN Gaming Hub|omencommandcenter
Razer Synapse|razersynapse
Logitech G HUB|lghub
Corsair iCUE|icue
SteelSeries GG|steelseriesgg
Armoury Crate|armourycrate
FileZilla|filezilla
WinSCP|winscp
PuTTY|putty
qBittorrent|qbittorrent
Transmission|transmission-qt
VirtualBox|virtualbox
VMware Workstation|vmware
Rufus|rufus
balenaEtcher|balenaetcher
ControlDesk|controldesk
ClearDesk|cleardesk
Bloc de notas|notepad
#Juegos y lanzadores
Steam|steam
Epic Games Launcher|epicgameslauncher
GOG Galaxy|galaxyclient
EA app|eadesktop
Ubisoft Connect|ubisoftconnect,upc
Battle.net|battle.net
Riot Client|riotclientservices
Minecraft Launcher|minecraftlauncher
Prism Launcher|prismlauncher
Heroic Games Launcher|heroic
Playnite|playnite.desktopapp,playnite.fullscreenapp
Xbox app|xboxpcapp
Rocket League|rocketleague
Roblox|robloxplayerbeta
Roblox Studio|robloxstudiobeta
Fortnite|fortniteclient-win64-shipping
VALORANT|valorant-win64-shipping
League of Legends|leagueclient
Counter-Strike 2|cs2
Dota 2|dota2
Overwatch|overwatch
Apex Legends|r5apex
Warframe|warframe.x64
BlueStacks|hd-player
LDPlayer|dnplayer
Dolphin|dolphin
PCSX2|pcsx2-qt
RPCS3|rpcs3
RetroArch|retroarch
PPSSPP|ppssppwindows64
Cemu|cemu
";
}

