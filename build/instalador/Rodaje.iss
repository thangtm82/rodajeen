; Instalador de RodajeEN (Inno Setup 7). Lo compila build\instalador.ps1, que pasa Version, Origen (dist\Rodaje),
; Licencia (texto armado de LICENSE, TRADEMARK.md y el aviso de Microsoft) y, si hay certificado, Firmar.
; Por usuario y sin administrador: %LOCALAPPDATA%\Programs\RodajeEN.

#ifndef Version
  #error Falta /DVersion
#endif
#ifndef Origen
  #error Falta /DOrigen
#endif
#ifndef Licencia
  #error Falta /DLicencia
#endif

[Setup]
AppId={{C297E9DB-E366-4533-82D2-9C75DD62ED97}
AppName=RodajeEN
AppVersion={#Version}
AppVerName=RodajeEN {#Version}
AppPublisher=RodajeEN contributors (based on Rodaje by Dathinel)
AppPublisherURL=https://github.com/thangtm82/rodajeen
AppSupportURL=https://github.com/thangtm82/rodajeen/issues
AppCopyright=Copyright (C) 2026 Dathinel
VersionInfoVersion={#Version}.0
VersionInfoProductName=RodajeEN
VersionInfoDescription=RodajeEN Setup
PrivilegesRequired=lowest
PrivilegesRequiredOverridesAllowed=
DefaultDirName={userpf}\RodajeEN
DisableProgramGroupPage=yes
DisableDirPage=auto
UsePreviousAppDir=yes
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.19041
LicenseFile={#Licencia}
ChangesAssociations=yes
CloseApplications=yes
RestartApplications=no
UninstallDisplayName=RodajeEN
UninstallDisplayIcon={app}\app\Rodaje.exe
WizardStyle=modern
Compression=lzma2/ultra64
SolidCompression=yes
LZMAUseSeparateProcess=yes
OutputBaseFilename=RodajeEN-{#Version}-instalador
#ifdef Firmar
SignTool=rodaje
SignedUninstaller=yes
#endif

[Languages]
Name: "en"; MessagesFile: "compiler:Default.isl"; InfoAfterFile: "network-en.txt"
Name: "es"; MessagesFile: "compiler:Languages\Spanish.isl"; InfoAfterFile: "aviso-red.txt"

[CustomMessages]
en.DesktopShortcut=Create a desktop shortcut
es.DesktopShortcut=Crear un acceso directo en el escritorio
en.ProjectOpenWith=Add RodajeEN to Open with for .rodaje projects
es.ProjectOpenWith=Añadir RodajeEN a «Abrir con» de proyectos .rodaje
en.MediaOpenWith=Add RodajeEN to Open with for video and audio
es.MediaOpenWith=Añadir RodajeEN a «Abrir con» de videos y audios
en.VideoEditor=Video editor
es.VideoEditor=Editor de video
en.ProjectType=RodajeEN project
es.ProjectType=Proyecto de RodajeEN
en.MediaType=Video or audio (RodajeEN)
es.MediaType=Video o audio (RodajeEN)
en.LaunchEditor=Open RodajeEN
es.LaunchEditor=Abrir RodajeEN
en.UnsafeInstallFolder=Choose an empty folder or the existing RodajeEN installation folder. Setup will not overwrite another installation or follow a redirected folder.
es.UnsafeInstallFolder=Elige una carpeta vacía o la instalación de RodajeEN existente. No se reemplazará otra instalación ni se usará una carpeta redirigida.
en.DeleteForkData=Also remove the settings, caches and add-ons in the following RodajeEN folder? This does not remove Rodaje data or custom locations.
es.DeleteForkData=¿Borrar también los ajustes, la caché y los complementos de la siguiente carpeta de RodajeEN? No se borrarán datos de Rodaje ni rutas personalizadas.
en.KeepRedirectedData=RodajeEN data was kept because the folder contains a redirected entry or could not be checked safely.
es.KeepRedirectedData=Se conservaron los datos de RodajeEN porque la carpeta contiene una redirección o no se pudo comprobar con seguridad.

[Tasks]
Name: "escritorio"; Description: "{cm:DesktopShortcut}"; Flags: unchecked
Name: "proyectos"; Description: "{cm:ProjectOpenWith}"
Name: "videos"; Description: "{cm:MediaOpenWith}"

[Dirs]
Name: "{app}\app"; Attribs: hidden

[Files]
Source: "{#Origen}\*"; DestDir: "{app}"; Excludes: "*.pdb,rodaje-error.txt,arranque.txt,medidas.txt"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{autoprograms}\RodajeEN"; Filename: "{app}\Rodaje.exe"; IconFilename: "{app}\app\Rodaje.exe"; Comment: "{cm:VideoEditor}"
Name: "{autodesktop}\RodajeEN"; Filename: "{app}\Rodaje.exe"; IconFilename: "{app}\app\Rodaje.exe"; Comment: "{cm:VideoEditor}"; Tasks: escritorio

[Registry]
Root: HKA; Subkey: "Software\Classes\.rodaje\OpenWithProgids"; ValueType: string; ValueName: "RodajeEN.Proyecto"; ValueData: ""; Flags: uninsdeletevalue; Tasks: proyectos
Root: HKA; Subkey: "Software\Classes\RodajeEN.Proyecto"; ValueType: string; ValueName: ""; ValueData: "{cm:ProjectType}"; Flags: uninsdeletekey; Tasks: proyectos
Root: HKA; Subkey: "Software\Classes\RodajeEN.Proyecto\shell\open\command"; ValueType: string; ValueName: ""; ValueData: """{app}\Rodaje.exe"" ""%1"""; Tasks: proyectos
Root: HKA; Subkey: "Software\Classes\RodajeEN.Medio"; ValueType: string; ValueName: ""; ValueData: "{cm:MediaType}"; Flags: uninsdeletekey; Tasks: videos
Root: HKA; Subkey: "Software\Classes\RodajeEN.Medio\shell\open"; ValueType: string; ValueName: "FriendlyAppName"; ValueData: "RodajeEN"; Tasks: videos
Root: HKA; Subkey: "Software\Classes\RodajeEN.Medio\shell\open\command"; ValueType: string; ValueName: ""; ValueData: """{app}\Rodaje.exe"" ""%1"""; Tasks: videos
#define AbrirCon(Ext) 'Root: HKA; Subkey: "Software\Classes\.' + Ext + '\OpenWithProgids"; ValueType: string; ValueName: "RodajeEN.Medio"; ValueData: ""; Flags: uninsdeletevalue; Tasks: videos'
#emit AbrirCon("mp4")
#emit AbrirCon("mkv")
#emit AbrirCon("mov")
#emit AbrirCon("m4v")
#emit AbrirCon("webm")
#emit AbrirCon("avi")
#emit AbrirCon("mts")
#emit AbrirCon("m2ts")
#emit AbrirCon("wmv")
#emit AbrirCon("3gp")
#emit AbrirCon("mp3")
#emit AbrirCon("wav")
#emit AbrirCon("m4a")
#emit AbrirCon("flac")

[Run]
Filename: "{app}\Rodaje.exe"; Description: "{cm:LaunchEditor}"; Flags: nowait postinstall skipifsilent

[UninstallDelete]
; Inno removes the files it installed. Do not delete projects or other untracked files under {app}.
Type: files; Name: "{app}\app\rodaje-error.txt"
Type: files; Name: "{app}\app\arranque.txt"
Type: files; Name: "{app}\app\medidas.txt"
Type: dirifempty; Name: "{app}\app"
Type: dirifempty; Name: "{app}"

[Code]
const
  ForkUninstallKey = 'Software\Microsoft\Windows\CurrentVersion\Uninstall\{C297E9DB-E366-4533-82D2-9C75DD62ED97}_is1';
  ReparsePoint = $400;
  DirectoryFlag = $10;
  InvalidAttributes = $FFFFFFFF;

function WindowsFileAttributes(FileName: String): LongWord;
  external 'GetFileAttributesW@kernel32.dll stdcall';

function SafeAncestors(Path: String): Boolean;
var
  Attributes: LongWord;
  Parent: String;
begin
  Result := False;
  repeat
    Attributes := WindowsFileAttributes(Path);
    if (Attributes <> InvalidAttributes) and ((Attributes and ReparsePoint) <> 0) then Exit;
    Parent := ExtractFileDir(Path);
    if (Parent = '') or (CompareText(Parent, Path) = 0) then Break;
    Path := Parent;
  until False;
  Result := True;
end;

function DirectoryIsEmpty(Path: String): Boolean;
var
  Item: TFindRec;
begin
  Result := False;
  if not FindFirst(AddBackslash(Path) + '*', Item) then Exit;
  try
    repeat
      if (Item.Name <> '.') and (Item.Name <> '..') then Exit;
    until not FindNext(Item);
    Result := True;
  finally
    FindClose(Item);
  end;
end;

function SafeDataTree(Path: String): Boolean;
var
  Item: TFindRec;
  Attributes: LongWord;
begin
  Result := False;
  Attributes := WindowsFileAttributes(Path);
  if (Attributes = InvalidAttributes) or ((Attributes and ReparsePoint) <> 0) then Exit;
  if (Attributes and DirectoryFlag) = 0 then
  begin
    Result := True;
    Exit;
  end;
  if not FindFirst(AddBackslash(Path) + '*', Item) then Exit;
  try
    repeat
      if (Item.Name <> '.') and (Item.Name <> '..') then
        if not SafeDataTree(AddBackslash(Path) + Item.Name) then Exit;
    until not FindNext(Item);
    Result := True;
  finally
    FindClose(Item);
  end;
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
var
  Target, Existing: String;
begin
  Result := CustomMessage('UnsafeInstallFolder');
  Target := RemoveBackslashUnlessRoot(ExpandFileName(WizardDirValue));
  if not SafeAncestors(Target) then Exit;
  if FileExists(Target) then Exit;
  if DirExists(Target) and not DirectoryIsEmpty(Target) then
  begin
    if not RegQueryStringValue(HKCU, ForkUninstallKey, 'InstallLocation', Existing) then Exit;
    if CompareText(Target, RemoveBackslashUnlessRoot(ExpandFileName(Existing))) <> 0 then Exit;
    if not SafeDataTree(Target) then Exit;
  end;
  Result := '';
end;

function HasExactSwitch(Value: String): Boolean;
var
  I: Integer;
begin
  Result := False;
  for I := 1 to ParamCount do
    if CompareText(ParamStr(I), Value) = 0 then
    begin
      Result := True;
      Exit;
    end;
end;

procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
var
  Data: String;
  DeleteData: Boolean;
begin
  if CurUninstallStep <> usPostUninstall then Exit;
  Data := ExpandConstant('{localappdata}\RodajeEN');
  if not DirExists(Data) then Exit;
  if UninstallSilent then
    DeleteData := HasExactSwitch('/BORRARDATOS')
  else
    DeleteData := MsgBox(CustomMessage('DeleteForkData') + #13#10#13#10 + Data,
      mbConfirmation, MB_YESNO or MB_DEFBUTTON2) = IDYES;
  if not DeleteData then Exit;
  if not SafeAncestors(Data) or not SafeDataTree(Data) then
  begin
    Log(CustomMessage('KeepRedirectedData'));
    if not UninstallSilent then MsgBox(CustomMessage('KeepRedirectedData'), mbInformation, MB_OK);
    Exit;
  end;
  if not DelTree(Data, True, True, True) then Log('Some RodajeEN data could not be removed: ' + Data);
end;
