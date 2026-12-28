Unicode true
RequestExecutionLevel user
ManifestDPIAware true
SetCompressor zlib
CRCCheck force
AutoCloseWindow true
ShowInstDetails nevershow
Name "白龙娘"
Caption "正在安装白龙娘 v${VERSION}"
BrandingText "Koala-No"
OutFile "${TARGET}"
Icon "..\assets\Bailong.ico"
VIProductVersion "${VERSION}.0"
VIAddVersionKey /LANG=2052 "ProductName" "白龙娘"
VIAddVersionKey /LANG=2052 "FileDescription" "白龙娘桌宠安装程序 · Windows x64"
VIAddVersionKey /LANG=2052 "CompanyName" "Koala-No"
VIAddVersionKey /LANG=2052 "FileVersion" "${VERSION}"
VIAddVersionKey /LANG=2052 "ProductVersion" "${VERSION}"
VIAddVersionKey /LANG=2052 "LegalCopyright" "Copyright © 2026 Koala-No"

!include "x64.nsh"
LoadLanguageFile "${NSISDIR}\Contrib\Language files\SimpChinese.nlf"
Page instfiles

Function .onInit
    ${IfNot} ${RunningX64}
        MessageBox MB_ICONSTOP|MB_OK "白龙娘需要 64 位 Windows。" /SD IDOK
        SetErrorLevel 11
        Quit
    ${EndIf}
FunctionEnd

Section "白龙娘"
    InitPluginsDir
    SetOutPath "$PLUGINSDIR"
    File "Install.ps1"
    SetOutPath "$PLUGINSDIR\app"
    File "${PAYLOAD}\*"
    SetOutPath "$PLUGINSDIR"

    ; The x64 Windows PowerShell host shares the runtime and file checks with the ZIP installer.
    StrCpy $2 "$SYSDIR"
    ${If} ${IsWow64}
        StrCpy $2 "$WINDIR\Sysnative"
    ${EndIf}
    install:
        DetailPrint "正在校验文件并安装桌宠…"
        nsExec::ExecToStack '"$2\WindowsPowerShell\v1.0\powershell.exe" -NoLogo -NoProfile -NonInteractive -ExecutionPolicy Bypass -File "$PLUGINSDIR\Install.ps1"'
        Pop $0
        Pop $1
        ${If} $0 == 10
            MessageBox MB_ICONINFORMATION|MB_OKCANCEL "白龙娘需要 .NET 10 桌面运行时 (x64)。$\r$\n点击「确定」从微软官方下载。安装运行时后，请返回这里继续。" /SD IDCANCEL IDCANCEL missing
            ExecShell "open" "https://aka.ms/dotnet/10.0/windowsdesktop-runtime-win-x64.exe"
            MessageBox MB_ICONINFORMATION|MB_RETRYCANCEL "安装好 .NET 10 桌面运行时后，点击「重试」继续安装白龙娘。" /SD IDCANCEL IDRETRY install
            missing:
            SetErrorLevel 10
            Quit
        ${ElseIf} $0 != 0
            MessageBox MB_ICONSTOP|MB_OK "安装失败，请检查以下信息后重试。$\r$\n$1" /SD IDOK
            SetErrorLevel 1
            Quit
        ${EndIf}
    SetErrorLevel 0
SectionEnd
