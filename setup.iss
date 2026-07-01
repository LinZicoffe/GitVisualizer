; === Git 可视化 — Inno Setup 安装包脚本 (.NET 8 自包含) ===
#define MyAppName "Git 可视化"
#define MyAppNameEn "GitVisualizer"
#define MyAppVersion "1.0.0"
#define MyAppPublisher "GitVisualizer"
#define MyAppExeName "GitVisualizer.exe"

[Setup]
AppId={{3F8B7C2A-9D6E-4A1F-B5C8-7E3A2D9F4B61}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
AppVerName={#MyAppName} v{#MyAppVersion}
AppPublisher={#MyAppPublisher}

; 安装目录
DefaultDirName={autopf}\{#MyAppName}
DefaultGroupName={#MyAppName}

; 输出设置
OutputDir=Output
OutputBaseFilename=GitVisualizer_v{#MyAppVersion}
Compression=lzma2/ultra64
SolidCompression=yes

; .NET 8 自包含 → 无需额外运行时，x64 only
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
PrivilegesRequired=lowest

; 界面
WizardStyle=modern

[Languages]
Name: "chinesesimplified"; MessagesFile: "compiler:Languages\ChineseSimplified.isl"

[Tasks]
Name: "desktopicon"; Description: "创建桌面快捷方式"; GroupDescription: "附加图标:"

; === 安装文件 ===
; 注意：自包含发布目录所有文件，排除调试符号（.pdb）
; 图标已嵌入 EXE（项目 .csproj <ApplicationIcon>），无需单独 .ico 文件
[Files]
Source: "git可视化\bin\Release\net8.0-windows\win-x64\publish\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs; Excludes: "*.pdb,*.xml"

; === 快捷方式 ===
[Icons]
Name: "{group}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"
Name: "{group}\卸载 {#MyAppName}"; Filename: "{uninstallexe}"
Name: "{autodesktop}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; Tasks: desktopicon

; === 安装完成后 ===
[Run]
Filename: "{app}\{#MyAppExeName}"; Description: "启动 {#MyAppName}"; Flags: nowait postinstall skipifsilent
