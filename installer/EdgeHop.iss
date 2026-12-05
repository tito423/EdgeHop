; EdgeHop installer (Inno Setup 6). Build with installer\build.ps1, which publishes the
; self-contained exe (the .NET runtime is inside it) and passes AppVersion / SourceExe.

#ifndef AppVersion
  #define AppVersion "1.2.1"
#endif
#ifndef SourceExe
  #define SourceExe "..\dist\full\EdgeHop.exe"
#endif

[Setup]
AppId={{758F0B05-5B0F-4D35-B593-BFE2521E5C70}
AppName=EdgeHop
AppVersion={#AppVersion}
AppVerName=EdgeHop {#AppVersion}
AppPublisher=EdgeHop
AppPublisherURL=https://github.com/tito423/EdgeHop
AppSupportURL=https://github.com/tito423/EdgeHop/issues
AppUpdatesURL=https://github.com/tito423/EdgeHop/releases
VersionInfoVersion={#AppVersion}
VersionInfoProductName=EdgeHop
VersionInfoDescription=EdgeHop Setup
DefaultDirName={autopf}\EdgeHop
DefaultGroupName=EdgeHop
DisableProgramGroupPage=yes
PrivilegesRequired=admin
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0
WizardStyle=modern
SetupIconFile=..\windows\EdgeHop\app.ico
UninstallDisplayIcon={app}\EdgeHop.exe
UninstallDisplayName=EdgeHop
OutputDir=..\dist\release
OutputBaseFilename=EdgeHop-Setup
Compression=lzma2/max
SolidCompression=yes
; Running copies are stopped with taskkill in [Code]; skip the Restart Manager dialog.
CloseApplications=no
RestartApplications=no
ShowLanguageDialog=auto
LanguageDetectionMethod=uilanguage

[Languages]
Name: "arabic"; MessagesFile: "compiler:Languages\Arabic.isl"
Name: "english"; MessagesFile: "compiler:Default.isl"

[CustomMessages]
arabic.AutostartTask=شغّل EdgeHop تلقائي مع الويندوز (من غير رسالة الصلاحيات)
english.AutostartTask=Start EdgeHop automatically when I sign in (no UAC prompt)
arabic.StartupGroup=التشغيل:
english.StartupGroup=Startup:
arabic.RegisterStatus=بيضبط الجدار الناري والتشغيل التلقائي...
english.RegisterStatus=Setting up the firewall rules and autostart...

[Tasks]
Name: "autostart"; Description: "{cm:AutostartTask}"; GroupDescription: "{cm:StartupGroup}"
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked

[Files]
Source: "{#SourceExe}"; DestDir: "{app}"; DestName: "EdgeHop.exe"; Flags: ignoreversion
Source: "..\LICENSE"; DestDir: "{app}"; DestName: "LICENSE.txt"; Flags: ignoreversion

[Icons]
Name: "{autoprograms}\EdgeHop"; Filename: "{app}\EdgeHop.exe"
Name: "{autodesktop}\EdgeHop"; Filename: "{app}\EdgeHop.exe"; Tasks: desktopicon

[Run]
; Firewall rules + the "EdgeHop" logon task (Task Scheduler, RunLevel=Highest).
Filename: "{app}\EdgeHop.exe"; Parameters: "--register"; StatusMsg: "{cm:RegisterStatus}"; Flags: runhidden waituntilterminated; Tasks: autostart
Filename: "{app}\EdgeHop.exe"; Parameters: "--register --no-autostart"; StatusMsg: "{cm:RegisterStatus}"; Flags: runhidden waituntilterminated; Tasks: not autostart
; EdgeHop.exe requires elevation, and post-install entries run as the original (non-elevated)
; user, where a plain CreateProcess fails with error 740. With the logon task, start it through
; the task (elevated, no UAC prompt); otherwise go through ShellExecute so UAC can elevate it.
Filename: "{sys}\schtasks.exe"; Parameters: "/run /tn EdgeHop"; Description: "{cm:LaunchProgram,EdgeHop}"; Flags: postinstall nowait skipifsilent runhidden; Tasks: autostart
Filename: "{app}\EdgeHop.exe"; Description: "{cm:LaunchProgram,EdgeHop}"; Flags: postinstall nowait skipifsilent shellexec; Tasks: not autostart

[UninstallRun]
; Stops running copies and removes the logon task and the firewall rules.
; Settings in %APPDATA%\EdgeHop are left in place on purpose.
Filename: "{app}\EdgeHop.exe"; Parameters: "--unregister"; Flags: runhidden waituntilterminated; RunOnceId: "EdgeHopUnregister"

[Code]
procedure KillEdgeHop;
var
  ResultCode: Integer;
begin
  Exec(ExpandConstant('{sys}\taskkill.exe'), '/f /im EdgeHop.exe', '', SW_HIDE, ewWaitUntilTerminated, ResultCode);
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
begin
  KillEdgeHop;
  Result := '';
end;

function InitializeUninstall(): Boolean;
begin
  KillEdgeHop;
  Result := True;
end;
