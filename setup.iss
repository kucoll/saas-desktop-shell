#define MyAppName "SaaS桌面客户端"
#define MyAppExeName "SaaSDesktopShell.exe"
#define MyAppPublisher "YourCompany"

; 无论从 build.ps1 启动还是手动点 Inno Setup 编译，都自动从 .csproj 提取真实版本号
#ifndef MyAppVersion
  #pragma parseroption -p-
  #define VerFile AddBackslash(GetEnv("TEMP")) + "app_ver.txt"
  #expr Exec("powershell.exe", "-NoProfile -Command ""([xml](Get-Content 'SaaSDesktopShell.csproj')).Project.PropertyGroup.Version | Where-Object { $_ } | Select-Object -First 1 | Out-File -Encoding ascii '" + VerFile + "'""", SourcePath, 1, SW_HIDE)
  #define FileHandle FileOpen(VerFile)
  #define MyAppVersion Trim(FileRead(FileHandle))
  #expr FileClose(FileHandle)
  #pragma parseroption -p+
#endif

#ifndef SourceDir
  #define SourceDir "build_temp\standalone"
#endif

#ifndef OutDir
  #define OutDir "release_artifacts\v" + MyAppVersion
#endif



[Setup]
; 固定 AppId（升级时绝不能改，Inno Setup 靠它识别并覆盖同一款软件）
AppId={{8F3B2E1A-9C4D-4E5F-8A1B-2C3D4E5F6A7B}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
AppPublisher={#MyAppPublisher}
DefaultDirName={localappdata}\Programs\SaaSDesktopShell
DefaultGroupName={#MyAppName}
PrivilegesRequired=lowest
OutputDir={#OutDir}
OutputBaseFilename=SaaSDesktopShell_Setup_v{#MyAppVersion}_win-x64
; 设置安装程序本身的图标与控制面板卸载列表图标
SetupIconFile=app.ico
UninstallDisplayIcon={app}\{#MyAppExeName}
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
; 升级覆盖时自动强制关闭正在运行的旧进程
CloseApplications=force

[Languages]
;Name: "chinesesimplified"; MessagesFile: "compiler:Languages\ChineseSimplified.isl"
Name: "chinesesimplified"; MessagesFile: "ChineseSimplified.isl"

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"

[Files]
; 打包 publish 目录下的所有文件（含单文件 exe、dll 和 wwwroot），排除*.pdb,*.xml
; Source: "bin\Release\net10.0-windows\win-x64\publish\*"; DestDir: "{app}"; Excludes: "*.pdb,*.xml"; Flags: ignoreversion recursesubdirs createallsubdirs
Source: "{#SourceDir}\*"; DestDir: "{app}"; Excludes: "*.pdb,*.xml"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{group}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"
Name: "{autodesktop}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; Tasks: desktopicon

[Run]
; 注意：去掉了 skipifsilent，确保静默升级完成后自动重新拉起新版主程序！
Filename: "{app}\{#MyAppExeName}"; Description: "{cm:LaunchProgram,{#StringChange(MyAppName, '&', '&&')}}"; Flags: nowait postinstall
