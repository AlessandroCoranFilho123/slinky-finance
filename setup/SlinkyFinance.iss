; Inno Setup 6 — instalador do Slinky Finance
; Requisito: Inno Setup 6 (ISCC). Build: ISCC setup\SlinkyFinance.iss (a partir da raiz)

#define NomeApp "Slinky Finance"
#define VersaoApp "3.6.0"

[Setup]
; ATENÇÃO: AppId NÃO é um GUID válido e NÃO é um erro — é um identificador
; opaco e IMUTÁVEL do Inno Setup. NUNCA "consertar" para um GUID: mudar o AppId
; faz o instalador tratar o app como um produto diferente, quebrando upgrades
; e deixando duas instalações lado a lado. (Decisão registrada em DECISOES_PRODUTO.)
AppId={{7E1B6C2A-9F4E-4C3B-8F2A-SMARTFINANCE31}
AppName={#NomeApp}
AppVersion={#VersaoApp}
AppPublisher=Alessandro Coran Filho
DefaultDirName={autopf}\Slinky Finance
DefaultGroupName={#NomeApp}
DisableProgramGroupPage=yes
OutputDir=Output
OutputBaseFilename=SlinkyFinance-Setup-{#VersaoApp}
Compression=lzma2/max
SolidCompression=yes
WizardStyle=modern
ArchitecturesInstallIn64BitMode=x64compatible
UninstallDisplayIcon={app}\SlinkyFinance.exe
; Encerra o app em execução durante a atualização
CloseApplications=yes

[Languages]
Name: "brazilianportuguese"; MessagesFile: "compiler:Languages\BrazilianPortuguese.isl"

[Files]
Source: "..\dist\SlinkyFinance.exe"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{group}\{#NomeApp}"; Filename: "{app}\SlinkyFinance.exe"
Name: "{autodesktop}\{#NomeApp}"; Filename: "{app}\SlinkyFinance.exe"; Tasks: atalho_desktop

[Tasks]
Name: "atalho_desktop"; Description: "Criar atalho na área de trabalho"; GroupDescription: "Atalhos:"

[Run]
; Sem flags postinstall: roda também nas instalações silenciosas de atualização
; (F6), reabrindo o aplicativo após o instalador substituir os arquivos.
Filename: "{app}\SlinkyFinance.exe"; Description: "Executar o {#NomeApp}"; Flags: nowait runasoriginaluser

[UninstallDelete]
; Dados do usuário (%APPDATA%\SlinkyFinance) são PRESERVADOS na desinstalação.
